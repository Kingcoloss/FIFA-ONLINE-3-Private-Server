using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using FO3.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace FO3.Server.Tests;

/// <summary>The server over real sockets, without a database: what a request nobody handles gets.</summary>
public sealed class ServerTests : IAsyncLifetime
{
    private readonly string _certificate = Path.Combine(Path.GetTempPath(), $"fo3-{Guid.NewGuid():N}", "server.pem");
    private WebApplication _app = null!;
    private HttpClient _game = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _app = ServerApp.Build(
        [
            "--ConnectionStrings:Fo3=Host=127.0.0.1;Port=1", $"--Fo3:Https:CertPem={_certificate}", "--Fo3:Https:Bind=127.0.0.1",
            "--Fo3:Https:Port=0", "--Fo3:Admin:Port=0", "--Fo3:Messenger:Port=0",
        ]);
        await _app.StartAsync();
        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        _admin = new HttpClient { BaseAddress = new Uri(addresses.Single(a => a.StartsWith("http://"))) };
        // the game accepts the self-signed certificate; here only the one the server made
        _game = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, sent, _, _) =>
                sent!.Thumbprint == X509Certificate2.CreateFromPemFile(_certificate).Thumbprint,
        }) { BaseAddress = new Uri(addresses.Single(a => a.StartsWith("https://"))) };
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        Directory.Delete(Path.GetDirectoryName(_certificate)!, true);
    }

    [Fact]
    public async Task An_unhandled_request_gets_the_answer_that_does_not_crash_the_client()
    {
        var get = await _game.GetAsync("/static/db/PLAYER_EXTRA_GROWTH");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal("application/json", get.Content.Headers.ContentType?.MediaType);
        Assert.Equal("{}", await get.Content.ReadAsStringAsync());
        Assert.Equal("{}", await (await _game.PutAsync("/worldcup/me/team", new StringContent("{}"))).Content.ReadAsStringAsync());
        Assert.Equal("{\"result\": true}", await (await _game.PostAsync("/telemetry/x", new StringContent("{}"))).Content.ReadAsStringAsync());
    }

    /// <summary>Recorded with the real client; routing took the dot for a file name and answered 404.</summary>
    [Fact]
    public async Task An_unhandled_path_with_a_dot_gets_it_too() =>
        Assert.Equal("{}", await _game.GetStringAsync("/static/db/STATICVALUES/PlayerLock.duration"));

    /// <summary>
    /// Spike S2: the ClientHello fifazf.exe sent on 2026-12-27 (its random bytes zeroed). An alert
    /// or a closed connection instead of a ServerHello means that the game cannot connect any more.
    /// </summary>
    [Fact]
    public async Task The_games_own_ClientHello_gets_a_TLS_1_2_ServerHello()
    {
        var hello = Convert.FromHexString(Golden.Load("clienthello.json").GetProperty("hello").GetString()!);
        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", _game.BaseAddress!.Port);
        await tcp.GetStream().WriteAsync(hello);
        var answer = new byte[11]; // record header (5), handshake header (4), ServerHello version (2)
        await tcp.GetStream().ReadExactlyAsync(answer);
        Assert.Equal("16 02 0303", $"{answer[0]:x2} {answer[5]:x2} {answer[9]:x2}{answer[10]:x2}");
    }

    [Fact]
    public async Task The_addresses_the_game_is_told_are_the_configured_one()
    {
        foreach (var path in new[] { "/info/server/config", "/info/my/services/messenger/2" })
            Assert.Contains("\"127.0.0.1\"", await _game.GetStringAsync(path));
        Assert.Equal("tha", (await _game.GetFromJsonAsync<JsonElement>("/info/server/locale")).GetProperty("language").GetString());
    }

    [Theory]
    [InlineData("/static/db/PLAYLIMIT", "static_db_PLAYLIMIT")]
    [InlineData("/static/db/STATICVALUES/max_coachlevel", "static_db_STATICVALUES_max_coachlevel")]
    [InlineData("/static/initialize", "static_initialize")]
    [InlineData("/static/bescript/anything", "static_bescript_camera_controller")] // {} crashed the game's parser
    public async Task A_constant_answer_is_its_file(string path, string file)
    {
        var answer = await _game.GetAsync(path);
        Assert.Equal("application/json", answer.Content.Headers.ContentType?.MediaType);
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(Repository(), "responses", file + ".json")), await answer.Content.ReadAsByteArrayAsync());
    }

    [Theory]
    [InlineData("externalAssets/staffs/3109.png")] // a file of the repository
    [InlineData("externalAssets/countries/10.png")] // packed in cdn/fo3id-cdn.zip
    [InlineData("externalAssets/countries/smallFlags/10.png")]
    [InlineData("externalAssets/shop/staffpack_3109.png")]
    [InlineData("externalAssets/balls/ball_0.png")]
    [InlineData("externalAssets/crests/small/s0.png")] // only its large size exists
    public async Task A_picture_or_its_stand_in_is_served(string path)
    {
        var answer = await _game.GetAsync("/cdn/" + path);
        Assert.Equal("image/png", answer.Content.Headers.ContentType?.MediaType);
        Assert.Equal([0x89, 0x50, 0x4e, 0x47], (await answer.Content.ReadAsByteArrayAsync())[..4]);
    }

    [Theory]
    [InlineData("externalAssets/nothing.png")]
    [InlineData("README.md")]
    [InlineData("externalAssets/..%5c..%5cREADME.md")]
    [InlineData("externalAssets/..%2f..%2fREADME.md")]
    public async Task No_picture_is_a_404_and_no_other_file_is_reachable(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _game.GetAsync("/cdn/" + path)).StatusCode);

    /// <summary>Without a database the sign-in throws: the game must get JSON all the same.</summary>
    [Fact]
    public async Task An_error_is_answered_with_json_and_status_200()
    {
        var answer = await _game.PostAsync("/publisher/garena/sign", new StringContent("{\"token\":\"x\"}"));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("{\"result\":false}", await answer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unhandled_requests_are_counted_on_the_admin_port()
    {
        await _game.GetAsync("/worldcup/me/team");
        await _game.GetAsync("/worldcup/me/team");
        await _game.PostAsync("/telemetry/x", new StringContent("{}"));
        var hits = await _admin.GetFromJsonAsync<JsonElement>("/fallbacks");
        Assert.Equal(["GET /worldcup/me/team 2", "POST /telemetry/x 1"],
            hits.EnumerateArray().Select(h => $"{h.GetProperty("method")} {h.GetProperty("path")} {h.GetProperty("count")}"));
    }

    [Fact]
    public async Task The_game_port_shows_no_admin_page()
    {
        Assert.Equal("{}", await _game.GetStringAsync("/fallbacks"));
        Assert.Equal("{}", await _game.GetStringAsync("/health"));
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.GetAsync("/account")).StatusCode);
    }

    [Fact]
    public async Task Health_says_when_the_database_is_away() =>
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _admin.GetAsync("/health")).StatusCode);

    [Fact]
    public void The_certificate_is_made_once_for_the_hosts_name()
    {
        using var first = ServerCertificate.LoadOrCreate(_certificate, DateTimeOffset.UtcNow);
        using var again = ServerCertificate.LoadOrCreate(_certificate, DateTimeOffset.UtcNow);
        Assert.Equal(first.Thumbprint, again.Thumbprint);
        Assert.True(first.HasPrivateKey);
        Assert.True(first.MatchesHostname("APSEODESK172"));
    }

    [Fact]
    public void An_unknown_mode_or_no_database_stops_the_start()
    {
        Assert.Throws<InvalidOperationException>(() => ServerApp.Build(["--ConnectionStrings:Fo3=Host=x", "--Fo3:Mode=Both"]));
        Assert.Throws<InvalidOperationException>(() => ServerApp.Build([]));
    }

    private static string Repository()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "FO3.slnx")))
            folder = Path.GetDirectoryName(folder.TrimEnd('/', '\\'))!;
        return folder;
    }
}
