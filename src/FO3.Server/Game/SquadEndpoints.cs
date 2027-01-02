using System.Text.Json;
using System.Text.Json.Nodes;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Server.Game;

/// <summary>The Team screens: formation, roles, tactics, first and second team.</summary>
public static class SquadEndpoints
{
    public static void MapSquad(this IEndpointRouteBuilder game)
    {
        // a squad that cannot be: the client gets the one it had back
        game.MapClub("/coach/me/squad", (t, m) =>
        {
            Arrange(t, m);
            return CoachMe.Changed(t);
        });
        game.MapClub("/game/my/team/captain", (t, m) => m.GiveRole(null, CardOf(t)) ? CoachMe.Changed(t) : null);
        game.MapClub("/game/my/team/kickers/{kicker:int:range(0,4)}", (t, m) => m.GiveRole(t.Number("kicker"), CardOf(t)) ? CoachMe.Changed(t) : null);
        game.MapClub("/player/{card}/move/{team:regex(^(firstteam|secondteam)$)}", (t, m) =>
            m.Move(t["card"], t["team"] == "secondteam") is { } reason ? new { result = false, reason } : CoachMe.Changed(t));

        game.MapRead("/game/my/tactic/all", t => t.Save.Current is { } m ? Tactics.Of(m) : null);
        // a PUT with the tactic saves it, a DELETE takes the client's own back, a GET (the reset during a match) is the tactic itself
        game.MapClub("/game/my/tactic/{tactic:int:range(0,5)}", (t, m) =>
        {
            var i = t.Number("tactic");
            if (t.Request.Body.ContainsKey("bus"))
            {
                Tactics.Save(m, i, t.Request.Body);
                return new { result = true };
            }
            if (t.Request.Method != "DELETE")
                return Tactics.Of(m, i);
            m.Tactics.Remove(i.ToString());
            return new { result = true, resources = (object[])[new { uri = $"/game/my/tactic/{i}", body = Tactics.Default(i) }] };
        });
    }

    /// <summary>A change of the club of the manager who plays.</summary>
    public static void MapClub(this IEndpointRouteBuilder game, string path, Func<Turn, Manager, object?> change) =>
        game.MapChange(path, t => t.Save.Current is { } manager ? change(t, manager) : null);

    /// <summary>Puts the squad of a request on the manager's team sheet: {squad: {positions, formation, workrate}, captain, kickers, presetidx}.</summary>
    public static bool Arrange(Turn t, Manager m)
    {
        var body = t.Request.Body;
        var squad = body["squad"] as JsonObject ?? [];
        return m.Arrange(new()
        {
            Positions = [.. (squad["positions"] as JsonArray ?? []).OfType<JsonObject>().Where(p => p["id"] is not null).Select(p => new SquadPosition
            {
                Id = p["id"]!.ToString(), Spid = 0, Pos = (int?)p["pos"] ?? Positions.Sub + 1, Starting = p["starting"]?.Deserialize<double[]>(),
            })],
            Formation = (int?)squad["formation"],
            WorkRate = squad["workrate"]?.Deserialize<JsonElement>(),
            Captain = body["captain"]?.ToString() ?? "",
            Kickers = [.. (body["kickers"] as JsonArray ?? []).Select(k => k?.ToString() ?? "")],
        }, t.Request.Int("presetidx"));
    }

    private static string CardOf(Turn t) => t.Request.Body["id"]?.ToString() ?? "";
}
