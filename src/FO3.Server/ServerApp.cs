using System.Net;
using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using FO3.Infrastructure;
using FO3.Infrastructure.Persistence;
using FO3.Infrastructure.Security;
using FO3.Server.Fallback;
using FO3.Server.Messenger;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FO3.Server;

/// <summary>
/// The composition root: https://APSEODESK172:443 for the game, the messenger, and a plain http
/// admin port on loopback. No game endpoint is ported yet (phase B), so every game request gets
/// the generic answer and is counted.
/// </summary>
public static class ServerApp
{
    public static WebApplication Build(string[] args)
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
        builder.Services.AddSingleton<FallbackMonitor>();
        builder.Services.AddSingleton<MessengerServer>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<MessengerServer>());

        var app = builder.Build();
        app.MapWhen(ctx => !ctx.Request.IsHttps, MapAdmin); // the game's port is always https, the admin port never
        app.UseRouting(); // after the admin branch, or the fallback below would answer there too
        app.MapFallback(GenericAnswer);
        return app;
    }

    /// <summary>Brings the database to this version's schema and applies the deploy mode. Run before the server starts.</summary>
    public static async Task InitialiseAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Fo3DbContext>().Database.MigrateAsync(ct);
        var mode = scope.ServiceProvider.GetRequiredService<IOptions<Fo3Options>>().Value.Mode;
        await scope.ServiceProvider.GetRequiredService<EnsureSoloAccount>().RunAsync(mode, ct);
    }

    private static void MapAdmin(IApplicationBuilder admin) => admin.UseRouting().UseEndpoints(e =>
    {
        e.MapGet("/health", async (Fo3DbContext db, IOptions<Fo3Options> o, CancellationToken ct) =>
        {
            var database = await db.Database.CanConnectAsync(ct);
            return Results.Json(new { mode = o.Value.Mode.ToString(), database },
                statusCode: database ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
        });
        e.MapGet("/fallbacks", (FallbackMonitor m) => m.Snapshot());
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
