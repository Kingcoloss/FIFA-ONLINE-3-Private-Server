using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using FO3.Application.Saves;
using Microsoft.Extensions.DependencyInjection;

namespace FO3.Infrastructure.Tests;

/// <summary>From an imported save to the lobby, over real sockets and a real PostgreSQL (needs Docker).</summary>
public sealed partial class LobbyTests(PostgresTests.Postgres postgres) : IClassFixture<PostgresTests.Postgres>
{
    /// <summary>
    /// The answers of the Python server to the same requests, on the same made-up client and save.
    /// What may differ is listed with each request: what is off until a later step.
    /// </summary>
    [Fact]
    public async Task The_lobby_gets_the_reference_servers_answers()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var controls = SoloServer.Golden["controls"]!.AsObject();
        foreach (var step in SoloServer.Golden["steps"]!.AsArray())
        {
            var body = step!["body"]?.DeepClone();
            if (step["fill"] is not null) // only what is not a default is in the file
                body!["controlOption"] = Filled(body["controlOption"]!.AsObject());
            var answer = await server.AskAsync((string)step["request"]!, body);
            var expected = step["answer"]!;
            if (step["fill"] is not null)
                (answer, expected) = (answer["resources"]![0]!["body"]!["controlOption"]!, Filled(expected["option"]!.AsObject()));
            var other = step["other"]!.AsArray().Select(o => (string)o!).ToHashSet();
            None(Differences(expected, answer).Where(d => !other.Contains(Index().Replace(d.Split(':')[0], "[]"))).Select(d => $"{step["request"]} {d}"));
        }

        JsonObject Filled(JsonObject some)
        {
            var all = (JsonObject)controls.DeepClone();
            foreach (var (key, value) in some)
                all[key] = value?.DeepClone();
            return all;
        }
    }

    [Fact]
    public async Task A_save_goes_out_as_it_came_in()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var saved = await server.Admin.GetFromJsonAsync<JsonNode>("/save");
        None(Differences(SoloServer.Golden["state"]!, saved!).Where(d => !SameSave().IsMatch(d)));
        await server.RestartAsync();
        Assert.True(JsonNode.DeepEquals(saved, await server.Admin.GetFromJsonAsync<JsonNode>("/save")));
    }

    [Fact]
    public async Task A_save_is_only_replaced_when_asked_to_and_a_wrong_file_changes_nothing()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var state = SoloServer.Golden["state"]!;
        Assert.Equal(HttpStatusCode.Conflict, (await server.Admin.PutAsJsonAsync("/save", state)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await server.Admin.PutAsJsonAsync("/save?replace=true", new { coaches = (int[])[1] })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await server.Admin.PutAsJsonAsync("/save?replace=true", state)).StatusCode);
        Assert.Equal(2, (await server.Admin.GetFromJsonAsync<JsonNode>("/save"))!["coaches"]!.AsArray().Count);
    }

    /// <summary>A web page that gives 127.0.0.1 its own name must not read or replace the save.</summary>
    [Fact]
    public async Task The_admin_port_answers_only_by_its_local_name()
    {
        await using var server = await SoloServer.StartAsync(postgres);
        var request = new HttpRequestMessage(HttpMethod.Get, "/save") { Headers = { Host = "example.com" } };
        Assert.Equal(HttpStatusCode.Forbidden, (await server.Admin.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Without_the_clients_cards_or_a_session_the_game_is_refused()
    {
        await using var server = await SoloServer.StartAsync(postgres);
        await server.AskAsync("POST /publisher/garena/sign");
        Assert.False((bool)(await server.AskAsync("GET /coach/me"))["result"]!);
        Assert.Equal(HttpStatusCode.BadRequest, (await server.Admin.PutAsync("/clientdata/fifadb.sqlite", new StringContent("no database"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await server.Admin.PutAsync("/clientdata/..%2Fstate.json", new StringContent("{}"))).StatusCode);
        Assert.False((bool)(await server.Admin.GetFromJsonAsync<JsonNode>("/health"))!["clientData"]!);

        await server.UploadClientAsync();
        Assert.True((bool)(await server.Admin.GetFromJsonAsync<JsonNode>("/health"))!["clientData"]!);
        Assert.Empty((await server.AskAsync("GET /coaches"))["coachlist"]!.AsArray());
        using var stranger = new HttpClient(new HttpClientHandler { UseCookies = false, ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) { BaseAddress = server.Game.BaseAddress };
        Assert.False((await stranger.GetFromJsonAsync<JsonElement>("/coaches")).GetProperty("result").GetBoolean());
    }

    /// <summary>The order the client's two creation screens ask in: players, manager, choose him.</summary>
    [Fact]
    public async Task A_new_player_makes_a_manager_and_gets_the_picked_players()
    {
        await using var server = await SoloServer.StartAsync(postgres);
        await server.UploadClientAsync();
        await server.AskAsync("POST /publisher/garena/sign");
        var all = (await server.AskAsync("GET /static/info/authentic/team/licensed/73"))["team"]!["players"]!.AsArray();
        var picked = new JsonArray([.. all.Take(18).Select(p => p!["spid"]!.DeepClone())]);

        var club = await server.AskAsync("POST /coach/1/new/step/3", new JsonObject { ["id"] = 73, ["spids"] = picked });
        Assert.Equal(18, club["team"]!["players"]!.AsArray().Count);
        Assert.True((bool)(await server.AskAsync("POST /coach/1", new JsonObject { ["id"] = 73, ["coachName"] = "ผู้จัดการ" }))["result"]!);
        var me = (await server.AskAsync("PUT /coach/1/default"))["resources"]![0]!["body"]!;
        Assert.Equal(("ผู้จัดการ", 1, 1_000_000), ((string)me["name"]!, (int)me["slot"]!, (int)me["money"]!["ep"]!));
        Assert.Equal(18, me["team"]!["players"]!.AsArray().Count);
        Assert.Equal(11, me["team"]!["squad"]!["positions"]!.AsArray().Count(p => (int)p!["pos"]! < 28));

        Assert.False((bool)(await server.AskAsync("POST /coach/1", new JsonObject { ["id"] = 73, ["coachName"] = "again" }))["result"]!); // taken
        Assert.False((bool)(await server.AskAsync("POST /coach/0", new JsonObject { ["id"] = 424242, ["coachName"] = "nobody" }))["result"]!); // no such team
    }

    [Fact]
    public async Task A_deleted_manager_can_be_taken_back()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        await server.AskAsync("POST /coach/1/postponed", new JsonObject { ["_method"] = "PUT" });
        var gone = (await server.AskAsync("GET /coaches"))["coachlist"]![1]!;
        Assert.Equal(("postpone", "2026-12-27T14:55:00.000Z"), ((string)gone["state"]!, (string)gone["hideat"]!));
        Assert.False((bool)(await server.AskAsync("PUT /coach/1/default"))["result"]!);

        await server.AskAsync($"POST /coach/{gone["_id"]}/postponed", new JsonObject { ["_method"] = "DELETE" });
        Assert.Equal("active", (string)(await server.AskAsync("GET /coaches"))["coachlist"]![1]!["state"]!);
    }

    /// <summary>The game sends several requests at once; the Python server lost a change that way.</summary>
    [Fact]
    public async Task Changes_of_one_save_wait_for_each_other_and_a_failed_one_leaves_nothing()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var account = (long)(await server.AskAsync("POST /publisher/garena/sign"))["uid"]!;
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => ChangeAsync(save => save.Current!.Ep += 1)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeAsync(save =>
        {
            save.Current!.Ep = 0;
            save.Current.Cards.Clear();
            throw new InvalidOperationException();
        }));
        var me = await server.AskAsync("GET /coach/me");
        Assert.Equal(9_758_020, (int)me["money"]!["ep"]!);
        Assert.Equal(36, me["team"]!["players"]!.AsArray().Count);

        async Task ChangeAsync(Func<Domain.Clubs.Save, long> change)
        {
            await using var scope = server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISaveStore>().ChangeAsync(account, change);
        }
    }

    /// <summary>A manager whose restore time is over makes room for a new one in the same slot.</summary>
    [Fact]
    public async Task A_new_manager_takes_the_slot_of_a_gone_one()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var account = (long)(await server.AskAsync("POST /publisher/garena/sign"))["uid"]!;
        await using (var scope = server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ISaveStore>().ChangeAsync(account, save => save.InSlot(0)!.DeletedAt = SoloServer.Now);
        Assert.True((bool)(await server.AskAsync("POST /coach/0", new JsonObject { ["id"] = 73, ["coachName"] = "new" }))["result"]!);
        var managers = await server.AskAsync("GET /coaches");
        Assert.Equal(["new", "B"], managers["coachlist"]!.AsArray().Select(m => (string)m!["name"]!));
        Assert.Equal("", (string)managers["defaultcoachid"]!);
    }

    private static void None(IEnumerable<string> differences)
    {
        var first = differences.Take(10).ToList();
        Assert.True(first.Count == 0, string.Join(Environment.NewLine, first));
    }

    private static IEnumerable<string> Differences(JsonNode? a, JsonNode? b, string path = "")
    {
        switch (a, b)
        {
            case (JsonObject x, JsonObject y):
                foreach (var key in x.Select(p => p.Key).Union(y.Select(p => p.Key)))
                    if (!y.ContainsKey(key))
                        yield return $"{path}.{key}: missing {x[key]?.ToJsonString()}";
                    else if (!x.ContainsKey(key))
                        yield return $"{path}.{key}: added {y[key]?.ToJsonString()}";
                    else
                        foreach (var d in Differences(x[key], y[key], $"{path}.{key}"))
                            yield return d;
                break;
            case (JsonArray x, JsonArray y) when x.Count == y.Count:
                for (var i = 0; i < x.Count; i++)
                    foreach (var d in Differences(x[i], y[i], $"{path}[{i}]"))
                        yield return d;
                break;
            case (JsonValue x, JsonValue y) when x.GetValueKind() == JsonValueKind.Number && y.GetValueKind() == JsonValueKind.Number && (double)x == (double)y:
                break;
            default:
                if (!JsonNode.DeepEquals(a, b))
                    yield return $"{path}: {a?.ToJsonString()} -> {b?.ToJsonString()}";
                break;
        }
    }

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex Index();

    /// <summary>A default written out, a null left out, the price nobody reads, and card ids that are always texts now.</summary>
    [GeneratedRegex(@": added|\.price: missing|: missing $|\.squad\.(captain|kickers\[\d\]): ")]
    private static partial Regex SameSave();
}
