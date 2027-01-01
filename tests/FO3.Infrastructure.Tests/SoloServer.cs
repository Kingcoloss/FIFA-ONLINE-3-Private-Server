using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FO3.Application.Abstractions;
using FO3.Domain.Randomness;
using FO3.Infrastructure.Catalog;
using FO3.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FO3.Infrastructure.Tests;

/// <summary>A Solo server with a database of its own, the made-up client of the golden file, a clock that stands still and dice that always fall the same, as the game and its owner use it.</summary>
internal sealed class SoloServer : IAsyncDisposable
{
    /// <summary>Made by the Python server's own code; see docs/phase-b.md, Golden files.</summary>
    public static JsonObject Golden { get; } = GoldenAnswers.Read("lobby.json").AsObject();
    public static readonly DateTimeOffset Now = new(2026, 12, 27, 14, 50, 0, TimeSpan.Zero);

    private readonly string _folder = Directory.CreateTempSubdirectory("fo3-").FullName;
    private readonly string _database;
    private WebApplication _app = null!;

    private SoloServer(PostgresTests.Postgres postgres) => _database =
        new NpgsqlConnectionStringBuilder(postgres.Container.GetConnectionString()) { Database = $"fo3_{Guid.NewGuid():N}" }.ConnectionString;

    public HttpClient Admin { get; private set; } = null!;
    public HttpClient Game { get; private set; } = null!;
    public IServiceProvider Services => _app.Services;

    public static async Task<SoloServer> StartAsync(PostgresTests.Postgres postgres)
    {
        var server = new SoloServer(postgres);
        await server.StartAsync();
        return server;
    }

    /// <summary>The same with the client's data uploaded, the golden save imported and the game signed in.</summary>
    public static async Task<SoloServer> PlayingAsync(PostgresTests.Postgres postgres, JsonNode? state = null)
    {
        var server = await StartAsync(postgres);
        await server.UploadClientAsync();
        (await server.Admin.PutAsJsonAsync("/save", state ?? Golden["state"])).EnsureSuccessStatusCode();
        (await server.Game.PostAsync("/publisher/garena/sign", null)).EnsureSuccessStatusCode();
        return server;
    }

    private async Task StartAsync()
    {
        _app = ServerApp.Build(
        [
            $"--ConnectionStrings:Fo3={_database}", $"--Fo3:Https:CertPem={Path.Combine(_folder, "server.pem")}", $"--Fo3:ClientData={Path.Combine(_folder, "client")}",
            "--Fo3:Https:Bind=127.0.0.1", "--Fo3:Https:Port=0", "--Fo3:Admin:Port=0", "--Fo3:Messenger:Port=0",
        ], services => services.AddSingleton<IClock>(new StoppedClock()).AddSingleton<Func<PyRandom>>(() => new PyRandom("dice")));
        await ServerApp.InitialiseAsync(_app.Services);
        await _app.StartAsync();
        Admin = new() { BaseAddress = new(_app.Urls.Single(u => u.StartsWith("http://"))) };
        Game = new(new HttpClientHandler { ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator }) // as the game does
        { BaseAddress = new(_app.Urls.Single(u => u.StartsWith("https://"))) };
    }

    public async Task RestartAsync()
    {
        var cookies = Game;
        await _app.DisposeAsync();
        await StartAsync();
        cookies.Dispose();
    }

    public async Task UploadClientAsync()
    {
        var client = Golden["client"]!.AsObject();
        (await Admin.PutAsync($"/clientdata/{ClientFiles.Cards}", new ByteArrayContent(CardDatabase(client)))).EnsureSuccessStatusCode();
        foreach (var (file, part) in ((string, string)[])[(ClientFiles.Formations, "formations"), (ClientFiles.Stadiums, "stadiums"), (ClientFiles.StadiumNames, "stadiumnames")])
            (await Admin.PutAsJsonAsync($"/clientdata/{file}", client[part])).EnsureSuccessStatusCode();
    }

    /// <summary>One request of the game: "POST /coach/0/default" and its body. The cookie goes with it.</summary>
    public async Task<JsonNode> AskAsync(string request, JsonNode? body = null)
    {
        var (method, path) = (request.Split(' ')[0], request.Split(' ')[1]);
        var answer = await Game.SendAsync(new(new(method), path) { Content = body is null ? null : JsonContent.Create(body) });
        return JsonNode.Parse(await answer.EnsureSuccessStatusCode().Content.ReadAsStringAsync())!;
    }

    private byte[] CardDatabase(JsonObject client)
    {
        var path = Path.Combine(_folder, "made.sqlite");
        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var all = db.BeginTransaction();
            Fill("players", string.Join(", ", client["columns"]!.AsArray()), client["players"]!);
            Fill("namestha", "playerid, jersey", client["names"]!);
            Fill("permth", "spid, licensed, transferable", client["licences"]!);
            Fill("playerhistory", "playerid, teamid", client["history"]!);
            all.Commit();

            void Fill(string table, string columns, JsonNode rows)
            {
                using var make = db.CreateCommand();
                make.CommandText = $"CREATE TABLE {table} ({columns})";
                make.ExecuteNonQuery();
                foreach (var row in rows.AsArray())
                {
                    using var insert = db.CreateCommand();
                    insert.CommandText = $"INSERT INTO {table} VALUES ({string.Join(", ", row!.AsArray().Select((v, i) => $"$v{i}"))})";
                    for (var i = 0; i < row.AsArray().Count; i++)
                        insert.Parameters.AddWithValue($"$v{i}", row[i]!.GetValueKind() == System.Text.Json.JsonValueKind.String ? (string)row[i]! : (long)row[i]!);
                    insert.ExecuteNonQuery();
                }
            }
        }
        return File.ReadAllBytes(path);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        Game.Dispose();
        Admin.Dispose();
        Directory.Delete(_folder, true);
    }

    private sealed class StoppedClock : IClock { public DateTimeOffset UtcNow => Now; }
}
