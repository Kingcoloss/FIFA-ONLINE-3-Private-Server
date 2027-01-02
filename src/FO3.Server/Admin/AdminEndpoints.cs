using System.Text.Json;
using System.Text.Json.Nodes;
using FO3.Application.Accounts;
using FO3.Application.Saves;
using FO3.Infrastructure.Catalog;
using Microsoft.AspNetCore.Http.Metadata;

namespace FO3.Server.Admin;

/// <summary>
/// What the server's owner (today) and the launcher (PR 6 of phase B) do on the admin port: bring
/// the client's data, and take the save in and out.
/// </summary>
public static class AdminEndpoints
{
    public static void MapClientData(this IEndpointRouteBuilder admin) =>
        admin.MapPut("/clientdata/{name}", async (string name, HttpRequest request, ClientData client, CancellationToken ct) =>
            !ClientFiles.Names.Contains(name) ? Results.NotFound(new { error = $"Send one of: {string.Join(", ", ClientFiles.Names)}." })
            : await client.ReplaceAsync(name, request.Body, ct) is { } wrong ? Results.BadRequest(new { error = $"This is no {name}: {wrong}" })
            : Results.NoContent())
        .WithMetadata(new NoSizeLimit()); // the card database is 50 MB

    /// <summary>The Solo account's save in the shape of the Python server's state.json: GET is a backup, PUT an import.</summary>
    public static void MapSave(this IEndpointRouteBuilder admin)
    {
        admin.MapGet("/save", async (IAccountRepository accounts, ISaveStore saves, CancellationToken ct) =>
            Results.Text(StateJson.Write(await saves.ReadAsync((await accounts.SoloAsync(ct)).Id, ct)).ToJsonString(), "application/json"));
        admin.MapPut("/save", async (HttpRequest request, IAccountRepository accounts, ISaveStore saves, CancellationToken ct, bool replace = false) =>
        {
            Domain.Clubs.Save save;
            try { save = StateJson.Read((await JsonNode.ParseAsync(request.Body, cancellationToken: ct))!.AsObject()); }
            catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentException or NullReferenceException)
            {
                return Results.BadRequest(new { error = $"This is no state.json: {e.Message}" });
            }
            var account = (await accounts.SoloAsync(ct)).Id;
            if (!replace && (await saves.ReadAsync(account, ct)).Managers.Count > 0)
                return Results.Conflict(new { error = "There is a save already. Keep a copy of it (GET /save), then send this one to /save?replace=true." });
            await saves.ReplaceAsync(account, save, ct);
            return Results.Ok(new { managers = save.Managers.Select(m => new { m.Name, cards = m.Cards.Count }) });
        });
    }

    /// <summary>
    /// Only this PC's own programs: a web page that points its own name at 127.0.0.1 sends that name,
    /// and a page of any other kind cannot send a PUT without asking first.
    /// </summary>
    public static async Task OnlyLocal(HttpContext http, RequestDelegate next)
    {
        if (http.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]")
            await next(http);
        else
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
    }

    private sealed class NoSizeLimit : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => null;
    }
}
