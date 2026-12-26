using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using FO3.Application.Accounts;
using FO3.Infrastructure.Persistence;
using FO3.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace FO3.Infrastructure.Tests;

/// <summary>The server on a real, empty PostgreSQL (needs Docker), the image compose.yaml uses.</summary>
public sealed class PostgresTests(PostgresTests.Postgres postgres) : IClassFixture<PostgresTests.Postgres>, IDisposable
{
    public sealed class Postgres : IAsyncLifetime
    {
        public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("postgres:18-alpine").Build();
        public Task InitializeAsync() => Container.StartAsync();
        public Task DisposeAsync() => Container.DisposeAsync().AsTask();
    }

    private readonly string _certificate = Path.Combine(Path.GetTempPath(), $"fo3-{Guid.NewGuid():N}.pem");
    // each test gets its own database; the server makes it at the first start
    private readonly string _database =
        new NpgsqlConnectionStringBuilder(postgres.Container.GetConnectionString()) { Database = $"fo3_{Guid.NewGuid():N}" }.ConnectionString;

    public void Dispose() => File.Delete(_certificate);

    private WebApplication Server(string mode, int adminPort = 0) => ServerApp.Build(
    [
        $"--ConnectionStrings:Fo3={_database}", $"--Fo3:Mode={mode}", $"--Fo3:Https:CertPem={_certificate}",
        "--Fo3:Https:Bind=127.0.0.1", "--Fo3:Https:Port=0", $"--Fo3:Admin:Port={adminPort}", "--Fo3:Messenger:Port=0",
    ]);

    private static async Task<List<string>> AccountNames(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<Fo3DbContext>().Accounts.Select(a => a.Name).ToListAsync();
    }

    [Fact]
    public async Task Starting_makes_the_schema_and_a_restart_changes_nothing()
    {
        for (var start = 0; start < 2; start++)
        {
            await using var app = Server("Solo");
            await ServerApp.InitialiseAsync(app.Services);
            Assert.Equal([EnsureSoloAccount.AccountName], await AccountNames(app));
        }
    }

    [Fact]
    public async Task Private_starts_with_no_account()
    {
        await using var app = Server("Private");
        await ServerApp.InitialiseAsync(app.Services);
        Assert.Empty(await AccountNames(app));
    }

    [Fact]
    public async Task The_migrations_cover_the_whole_model()
    {
        await using var app = Server("Solo");
        await using var scope = app.Services.CreateAsyncScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<Fo3DbContext>().Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Health_reports_the_mode_and_the_database()
    {
        var port = FreePort();
        await using var app = Server("Private", port);
        await ServerApp.InitialiseAsync(app.Services);
        await app.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        var up = await http.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("Private", up.GetProperty("mode").GetString());
        Assert.True(up.GetProperty("database").GetBoolean());
        await app.StopAsync();
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
