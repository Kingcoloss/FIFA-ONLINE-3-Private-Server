using FO3.Application.Abstractions;
using FO3.Application.Accounts;
using FO3.Application.Saves;
using FO3.Domain;
using FO3.Domain.Clubs;
using FO3.Domain.Randomness;
using FO3.Infrastructure.Catalog;

namespace FO3.Server.Game;

/// <summary>A request of a player who signed in: his save, the client's data and what he asks.</summary>
public sealed record Turn(Save Save, GameData Data, GameRequest Request, RouteValueDictionary Route, DateTimeOffset Now, PyRandom Random)
{
    public string this[string routeValue] => (string)Route[routeValue]!;
    public int Number(string routeValue) => int.Parse(this[routeValue]);
}

public static class TurnEndpoints
{
    /// <summary>An answer made from the save. Null is a refusal: {"result": false}.</summary>
    public static void MapRead(this IEndpointRouteBuilder game, string path, Func<Turn, object?> answer) =>
        game.Map(path, http => Answer(http, answer, changes: false));

    /// <summary>A request that changes the save, in one transaction with every other change of it waiting.</summary>
    public static void MapChange(this IEndpointRouteBuilder game, string path, Func<Turn, object?> change) =>
        game.Map(path, http => Answer(http, change, changes: true));

    private static async Task Answer(HttpContext http, Func<Turn, object?> answer, bool changes)
    {
        var services = http.RequestServices;
        var ct = http.RequestAborted;
        object? body = null;
        if (services.GetRequiredService<ClientData>().Current is not { } data)
            Log(http, "the client's card database is not here yet (README.md, Client data)");
        else if (await services.GetRequiredService<SignIn>().AccountOfAsync(http.Request.Cookies[StartEndpoints.SessionCookie], ct) is not { } account)
            Log(http, "no session: the game has to sign in again");
        else
        {
            var request = await GameRequest.BindAsync(http);
            var now = services.GetRequiredService<IClock>().UtcNow;
            var saves = services.GetRequiredService<ISaveStore>();
            var random = services.GetRequiredService<Func<PyRandom>>()();
            var played = services.GetRequiredService<PlayTime>();
            played.Note(account, now);
            object? Of(Save save) => answer(new(save, data, request, http.Request.RouteValues, now, random));
            body = changes
                ? await saves.ChangeAsync(account, save =>
                {
                    if (save.Current is { } manager)
                        manager.Details.PlayTime += played.Take(account);
                    return Of(save);
                }, ct)
                : Of(await saves.ReadAsync(account, ct));
        }
        await (body is null ? Reply.Refused() : Reply.Json(body)).ExecuteAsync(http);
    }

    private static void Log(HttpContext http, string why) => http.RequestServices.GetRequiredService<ILoggerFactory>()
        .CreateLogger("FO3.Server.Game").LogWarning("{Method} {Path} refused: {Why}", http.Request.Method, http.Request.Path, why);
}
