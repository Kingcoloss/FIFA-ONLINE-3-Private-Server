using System.Net;
using System.Security.Cryptography;
using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using FO3.Domain.Randomness;
using FO3.Infrastructure;
using FO3.Infrastructure.Catalog;
using FO3.Infrastructure.Persistence;
using FO3.Infrastructure.Security;
using FO3.Server.Admin;
using FO3.Server.Fallback;
using FO3.Server.Game;
using FO3.Server.Messenger;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FO3.Server;

/// <summary>
/// The composition root: https://APSEODESK172:443 for the game, the messenger, and a plain http
/// admin port on loopback. A game request no endpoint handles gets a generic answer and is counted.
/// </summary>
public static class ServerApp
{
    /// <param name="replace">Last word on the services: a test's clock and dice.</param>
    public static WebApplication Build(string[] args, Action<IServiceCollection>? replace = null)
    {
        // appsettings.json next to the binaries, whatever folder `dotnet run` starts in
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
        builder.Services.Configure<Fo3Options>(builder.Configuration.GetSection("Fo3"));
        var o = builder.Configuration.GetSection("Fo3").Get<Fo3Options>() ?? new Fo3Options();
        var database = builder.Configuration.GetConnectionString("Fo3");
        if (string.IsNullOrWhiteSpace(database))
            throw new InvalidOperationException("No database: set ConnectionStrings__Fo3 (see README.md).");

        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Listen(IPAddress.Parse(o.Https.Bind), o.Https.Port, listen =>
            {
                listen.Protocols = HttpProtocols.Http1; // the client's libcurl 7.48 speaks HTTP/1.1
                listen.UseHttps(ServerCertificate.LoadOrCreate(RootPath(o.Https.CertPem), DateTimeOffset.UtcNow));
            });
            k.Listen(IPAddress.Parse(o.Admin.Bind), o.Admin.Port);
        });

        builder.Services.AddFo3Infrastructure(database);
        builder.Services.AddScoped<EnsureSoloAccount>();
        builder.Services.AddScoped<SignIn>();
        builder.Services.AddSingleton(new ResponseFiles(RootPath(Path.Combine(o.Data, "responses"))));
        builder.Services.AddSingleton(new Pictures(RootPath(o.Data)));
        builder.Services.AddSingleton(new ClientData(RootPath(o.ClientData)));
        builder.Services.AddSingleton<PlayTime>();
        builder.Services.AddSingleton<Func<PyRandom>>(() => new PyRandom(RandomNumberGenerator.GetString("0123456789abcdef", 32)));
        builder.Services.AddSingleton<FallbackMonitor>();
        builder.Services.AddSingleton<MessengerServer>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<MessengerServer>());

        replace?.Invoke(builder.Services);

        var app = builder.Build();
        app.MapWhen(ctx => !ctx.Request.IsHttps, MapAdmin); // the game's port is always https, the admin port never
        app.Use(NeverFail);
        app.Use(FilesFirst);
        app.UseRouting(); // after the admin branch, or the fallback below would answer there too
        app.MapStart();
        app.MapTables();
        app.MapManagers();
        var files = app.Services.GetRequiredService<ResponseFiles>();
        var rules = new GameRules(files);
        app.MapLobby(files);
        app.MapSquad();
        app.MapLeague(rules);
        app.MapMatch(rules);
        app.MapSwitchedOff();
        app.MapFallback("{*path}", GenericAnswer); // the default pattern leaves out a path with a dot
        return app;
    }

    /// <summary>An error is logged and answered: the game closes itself when a request gets no JSON.</summary>
    private static async Task NeverFail(HttpContext http, RequestDelegate next)
    {
        try { await next(http); }
        catch (Exception e) when (!http.RequestAborted.IsCancellationRequested && !http.Response.HasStarted)
        {
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("FO3.Server.Game")
                .LogError(e, "{Method} {Path} failed", http.Request.Method, http.Request.Path);
            http.Response.Clear();
            await Reply.Refused().ExecuteAsync(http);
        }
    }

    /// <summary>Pictures and the answers that are files, before any endpoint.</summary>
    private static async Task FilesFirst(HttpContext http, RequestDelegate next)
    {
        var path = http.Request.Path.Value ?? "/";
        if (path.StartsWith("/cdn/", StringComparison.Ordinal))
            await (http.RequestServices.GetRequiredService<Pictures>().Find(path["/cdn/".Length..]) is var (type, bytes)
                ? Results.Bytes(bytes, type) : Results.NotFound()).ExecuteAsync(http);
        else if (http.RequestServices.GetRequiredService<ResponseFiles>().Find(path) is { } file)
            await Results.Bytes(file, "application/json").ExecuteAsync(http);
        else
            await next(http);
    }

    /// <summary>Brings the database to this version's schema and applies the deploy mode. Run before the server starts.</summary>
    public static async Task InitialiseAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Fo3DbContext>().Database.MigrateAsync(ct);
        var mode = scope.ServiceProvider.GetRequiredService<IOptions<Fo3Options>>().Value.Mode;
        await scope.ServiceProvider.GetRequiredService<EnsureSoloAccount>().RunAsync(mode, ct);
    }

    private static void MapAdmin(IApplicationBuilder admin) => admin.Use(AdminEndpoints.OnlyLocal).UseRouting().UseEndpoints(e =>
    {
        // clientData false: the game gets no further than its sign-in until PUT /clientdata/fifadb.sqlite
        e.MapGet("/health", async (Fo3DbContext db, IOptions<Fo3Options> o, ClientData client, CancellationToken ct) =>
        {
            var database = await db.Database.CanConnectAsync(ct);
            return Results.Json(new { mode = o.Value.Mode.ToString(), database, clientData = client.Current is not null },
                statusCode: database ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });
        e.MapGet("/fallbacks", (FallbackMonitor m) => m.Snapshot());
        e.MapClientData();
        e.MapSave();
    });

    /// <summary>
    /// What an endpoint nobody handles answers, as on the Python server: {} (a wrong shape such as
    /// [] crashes the client), and {"result": true} to a POST.
    /// </summary>
    private static IResult GenericAnswer(HttpRequest request, FallbackMonitor monitor, IClock clock)
    {
        monitor.Record(request.Method, request.Path.Value ?? "/", clock.UtcNow);
        return Results.Text(HttpMethods.IsPost(request.Method) ? "{\"result\": true}" : "{}", "application/json");
    }

    /// <summary>A configured path: as given when absolute, else under the repository (the folder with FO3.slnx), else under the working folder.</summary>
    private static string RootPath(string path)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "FO3.slnx")))
                return Path.GetFullPath(path, d.FullName);
        return Path.GetFullPath(path);
    }
}
