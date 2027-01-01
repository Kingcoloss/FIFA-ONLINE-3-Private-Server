using System.Text.Json.Nodes;

namespace FO3.Server.Game;

/// <summary>Every answer to the game is JSON with status 200: an empty or a failed one makes it quit.</summary>
public static class Reply
{
    public static IResult Json(JsonNode body) => Results.Text(body.ToJsonString(), "application/json");
    public static IResult Ok() => Json(new JsonObject { ["result"] = true });
    public static IResult Refused() => Json(new JsonObject { ["result"] = false });
}
