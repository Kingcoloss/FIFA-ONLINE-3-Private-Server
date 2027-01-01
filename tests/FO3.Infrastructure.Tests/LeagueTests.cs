using System.Text.Json.Nodes;
using static FO3.Infrastructure.Tests.GoldenAnswers;

namespace FO3.Infrastructure.Tests;

/// <summary>From the squad screens through a match to a League season's end, as the game asks for it (needs Docker).</summary>
public sealed class LeagueTests(PostgresTests.Postgres postgres) : IClassFixture<PostgresTests.Postgres>
{
    /// <summary>The Python server's answers to the same requests, with the same dice. A match's id is random: "{match}" stands for it.</summary>
    [Fact]
    public async Task Squad_and_league_get_the_reference_servers_answers()
    {
        var state = SoloServer.Golden["state"]!.DeepClone();
        state["coaches"]![0]!["levelinfo"]!["exp"] = 1590; // the first match takes the manager to a new level
        await using var server = await SoloServer.PlayingAsync(postgres, state);
        var (match, wrong) = ("", new List<string>());
        foreach (var line in Read("league.json").AsArray())
        {
            var request = ((string)line!["request"]!).Replace("{match}", match);
            var answer = await server.AskAsync(request, line["body"]?.DeepClone());
            if (request == "POST /league2/match" && (bool)answer["result"]!)
                match = (string)answer["resources"]![0]!["body"]!["id"]!;
            var step = JsonNode.Parse(line.ToJsonString().Replace("{match}", match))!;
            wrong.AddRange(Wrong(step, step["answer"]!, answer));
        }
        None(wrong);
    }

    /// <summary>The end of a season pays once, however often the game asks, and another match than the one played is refused.</summary>
    [Fact]
    public async Task A_season_ends_once_and_only_its_own_match_counts()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        Assert.False((bool)(await server.AskAsync("POST /league2/end"))["result"]!); // none started
        await server.AskAsync("POST /league2/calendar", new JsonObject { ["difficulty"] = 10, ["sponsor"] = "1" });
        var fixture = new JsonObject { ["home"] = 11, ["away"] = 10, ["round"] = 0 };
        Assert.False((bool)(await server.AskAsync("POST /league2/match", new JsonObject { ["home"] = 11, ["away"] = 73, ["round"] = 0 }))["result"]!); // of another league
        var match = (await server.AskAsync("POST /league2/match", fixture))["resources"]![0]!;
        Assert.False((bool)(await server.AskAsync("POST /match/5/player/ready"))["result"]!);
        await server.AskAsync("POST /match/5/end", new JsonObject { ["home"] = new JsonObject { ["id"] = 11, ["score"] = 9 } });
        Assert.Empty((await server.AskAsync("GET /league2/me"))["league"]!["matchrecords"]!.AsArray());
        await server.AskAsync($"POST {match["uri"]}/end", new JsonObject { ["home"] = new JsonObject { ["id"] = 11, ["score"] = 1 }, ["away"] = new JsonObject { ["id"] = 10, ["score"] = 0 } });
        Assert.Equal(1, (int)(await server.AskAsync("GET /league2/me"))["league"]!["matchrecords"]![0]!["goals"]!["home"]!);

        Assert.True((bool)(await server.AskAsync("PUT /league2/end"))["result"]!);
        var ep = (long)(await server.AskAsync("GET /coach/me"))["money"]!["ep"]!;
        Assert.False((bool)(await server.AskAsync("PUT /league2/end"))["result"]!);
        Assert.Equal(ep, (long)(await server.AskAsync("GET /coach/me"))["money"]!["ep"]!);
    }

    /// <summary>The tutorial's match is played without being kept.</summary>
    [Fact]
    public async Task The_training_ground_changes_nothing()
    {
        await using var server = await SoloServer.PlayingAsync(postgres);
        var me = await server.AskAsync("GET /coach/me");
        var match = (await server.AskAsync("POST /match/campaign"))["resources"]![0]!;
        Assert.Equal(("League_league", "created", 11), ((string)match["body"]!["type"]!, (string)match["body"]!["stage"]!, (int)match["body"]!["side"]!["left"]!["team"]!["teamid"]!));
        Assert.True((bool)(await server.AskAsync($"PUT {match["uri"]}/end", new JsonObject { ["home"] = new JsonObject { ["score"] = 1 } }))["result"]!);
        Assert.True(JsonNode.DeepEquals(me, await server.AskAsync("GET /coach/me")));
    }
}
