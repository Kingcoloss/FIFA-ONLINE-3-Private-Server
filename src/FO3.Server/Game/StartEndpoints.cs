using System.Text.Json.Nodes;
using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using Microsoft.Extensions.Options;

namespace FO3.Server.Game;

/// <summary>What the game asks from its start up to the sign-in, and the addresses it is told to use.</summary>
public static class StartEndpoints
{
    /// <summary>The name matters: the game copies this cookie's value into the messenger's sessionid.</summary>
    public const string SessionCookie = "connect.sid";

    public static void MapStart(this IEndpointRouteBuilder game)
    {
        // language is the game's own code (WebCache.setBaseUrl), url its base for pictures
        game.Map("/info/server/locale", () => Reply.Json(new JsonObject
        {
            ["result"] = true, ["language"] = "tha", ["url"] = "https://APSEODESK172/cdn/",
        }));
        // nothing listens on these two ports and the game works (docs/3sea-client.md, Ports)
        game.Map("/info/server/config", (IOptions<Fo3Options> o) => Reply.Json(new JsonObject
        {
            ["redirector"] = new JsonObject { ["host"] = o.Value.Address, ["port"] = 28000 },
            ["notification"] = new JsonObject { ["host"] = o.Value.Address, ["port"] = 28001 },
            ["region"] = "TH",
            ["status"] = "ok",
        }));
        game.Map("/info/my/services/messenger/2", (IOptions<Fo3Options> o) => Reply.Json(new JsonObject
        {
            ["result"] = true, ["address"] = o.Value.Address, ["port"] = o.Value.Messenger.Port,
        }));
        // timezone in minutes as JavaScript's getTimezoneOffset counts it: UTC+7
        game.Map("/info/server/time", (IClock clock) => Reply.Json(new JsonObject
        {
            ["timestamp"] = clock.UtcNow.ToUnixTimeMilliseconds(), ["timezone"] = -420,
        }));
        game.Map("/game/my/ipaddress", () => Reply.Json(new JsonObject { ["result"] = true, ["ipaddress"] = "127.0.0.1" }));
        // the page of a login notice, an event, ...: a missing url crashes the game
        game.Map("/game/inweburl/{name}", (string name) => Reply.Json(new JsonObject { ["result"] = true, ["url"] = "about:blank" }));

        game.Map("/publisher/garena/sign", async (HttpContext http, SignIn signIn, IOptions<Fo3Options> o, CancellationToken ct) =>
        {
            if (await signIn.RunAsync(o.Value.Mode, ct) is not { } session)
                return Reply.Refused();
            http.Response.Cookies.Append(SessionCookie, session.SessionId, new CookieOptions { Path = "/" });
            return Reply.Json(new JsonObject { ["result"] = "ok", ["token"] = "LOCAL-SIGNED-TOKEN", ["uid"] = session.AccountId });
        });
    }

    /// <summary>Static tables that are no file: one answer for many paths, or one that carries a date.</summary>
    public static void MapTables(this IEndpointRouteBuilder game)
    {
        // a tutorial script goes to native code as it is ({} crashed its parser): always the one that does nothing
        game.Map("/static/bescript/{name}", (string name, ResponseFiles files) =>
            Results.Bytes(files["static_bescript_camera_controller"], "application/json"));
        // no boosted players; an expired table would be asked for again and read while null
        game.Map("/static/db/LIVEBOOST", (IClock clock) => Reply.Json(new JsonObject
        {
            ["weekid"] = 0, ["expiretime"] = W3c(clock.UtcNow.AddDays(365)), ["liveplayers"] = new JsonObject(),
        }));
    }

    /// <summary>A date as the game's W3C parser takes it.</summary>
    internal static string W3c(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'.000Z'");
}
