using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FO3.Domain.Clubs;

namespace FO3.Application.Saves;

/// <summary>
/// The Python server's save file, state.json, in and out. Going out and in again changes nothing:
/// what this server does not know is kept in the Rest of the part it belongs to.
/// </summary>
public static class StateJson
{
    private static readonly JsonSerializerOptions Json = SaveJson.Options;

    /// <exception cref="JsonException">It is no state.json.</exception>
    public static Save Read(JsonObject state)
    {
        if (state["coaches"] is not JsonArray coaches)
            throw new JsonException("No \"coaches\": this is not a state.json.");
        var rest = (JsonObject)state.DeepClone();
        foreach (var key in (string[])["coaches", "defaultcoachid", "teams", "tactics"])
            rest.Remove(key);
        return new()
        {
            CurrentManagerId = (string?)state["defaultcoachid"] ?? "",
            Managers = [.. coaches.Select(c => ReadManager(c!.AsObject(), state))],
            Details = rest.Deserialize<SaveDetails>(Json)!,
        };
    }

    private static Manager ReadManager(JsonObject coach, JsonObject state)
    {
        var slot = (int)coach["slot"]!;
        var team = state["teams"]?[slot.ToString()] as JsonObject ?? [];
        var level = coach["levelinfo"];
        return new()
        {
            Id = (string)coach["_id"]!,
            Slot = slot,
            Name = (string?)coach["name"] ?? "",
            TeamId = (int)coach["teamid"]!,
            Ep = (long?)coach["ep"] ?? Manager.StartingEp,
            Level = (int?)level?["level"] ?? 1,
            Exp = (int?)level?["exp"] ?? 0,
            AppointedAt = coach["appat"] is { } at ? DateTimeOffset.Parse((string)at!, CultureInfo.InvariantCulture) : DateTimeOffset.UnixEpoch,
            DeletedAt = coach["deleteat"] is { } gone ? DateTimeOffset.UnixEpoch.AddSeconds((double)gone!) : null,
            Club = ReadClub(team),
            Cards = ReadCards(team["players"] as JsonArray ?? []),
            Tactics = (state["tactics"]?[slot.ToString()] as JsonObject)?.Deserialize<Dictionary<string, JsonObject>>(Json) ?? [],
            // teamvalue and summary were only ever placeholders
            Details = Without(coach, "_id", "slot", "name", "state", "teamid", "teamvalue", "levelinfo", "summary", "appat", "deleteat", "ep").Deserialize<ManagerDetails>(Json)!,
        };
    }

    private static Club ReadClub(JsonObject team)
    {
        var club = Without(team, "teamid", "players", "formations");
        foreach (var squad in (club["presets"] as JsonArray ?? []).Append(club["squad"]).OfType<JsonObject>())
        {
            // the first squad of a club has no card ids, and numbers where later ones have texts
            foreach (var p in (squad["positions"] as JsonArray ?? []).OfType<JsonObject>())
                p["id"] = (p["id"] ?? p["spid"])!.ToString();
            squad["captain"] = squad["captain"]?.ToString() ?? "";
            squad["kickers"] = new JsonArray([.. (squad["kickers"] as JsonArray ?? []).Select(k => (JsonNode)(k?.ToString() ?? ""))]);
        }
        return club.Deserialize<Club>(Json)!;
    }

    private static List<Card> ReadCards(JsonArray players)
    {
        var ids = new HashSet<string>();
        return [.. players.Select(p =>
        {
            var card = p!.AsObject();
            var level = card["levelinfo"];
            var spid = (int)card["spid"]!;
            var id = (string?)card["_id"] ?? spid.ToString(); // a first player has no id of his own
            return new Card
            {
                Id = ids.Add(id) ? id : Card.NewId(),
                Spid = spid,
                Grade = Math.Clamp((int?)card["grade"] ?? 0, 0, Domain.Cards.Grades.Top),
                SecondTeam = (bool?)card["team2"] ?? false,
                Level = (int?)level?["level"] ?? 1,
                Exp = (int?)level?["exp"] ?? 0,
                Jersey = (int?)card["jersey"] ?? 0,
                JerseyName = (string?)card["jerseyname"] ?? "",
                // expandme goes with every card, and price was never read
                Details = Without(card, "_id", "spid", "grade", "team2", "levelinfo", "jersey", "jerseyname", "expandme", "price").Deserialize<Dictionary<string, JsonElement>>(Json)!,
            };
        })];
    }

    public static JsonObject Write(Save save)
    {
        var state = JsonSerializer.SerializeToNode(save.Details, Json)!.AsObject();
        state["coaches"] = new JsonArray([.. save.Managers.Select(WriteManager)]);
        state["defaultcoachid"] = save.CurrentManagerId;
        state["teams"] = new JsonObject(save.Managers.Select(m => KeyValuePair.Create(m.Slot.ToString(), (JsonNode?)WriteClub(m))));
        state["tactics"] = new JsonObject(save.Managers.Select(m => KeyValuePair.Create(m.Slot.ToString(), JsonSerializer.SerializeToNode(m.Tactics, Json))));
        return state;
    }

    private static JsonObject WriteManager(Manager m)
    {
        var coach = JsonSerializer.SerializeToNode(m.Details, Json)!.AsObject();
        coach["_id"] = m.Id;
        coach["slot"] = m.Slot;
        coach["name"] = m.Name;
        coach["state"] = m.IsActive ? "active" : "postpone";
        coach["teamid"] = m.TeamId;
        coach["teamvalue"] = new JsonObject { ["val"] = 0 };
        coach["levelinfo"] = new JsonObject { ["level"] = m.Level, ["exp"] = m.Exp };
        coach["summary"] = new JsonObject();
        coach["appat"] = m.AppointedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'.000Z'", CultureInfo.InvariantCulture);
        coach["ep"] = m.Ep;
        if (m.DeletedAt is { } gone)
            coach["deleteat"] = (gone - DateTimeOffset.UnixEpoch).TotalSeconds;
        return coach;
    }

    private static JsonObject WriteClub(Manager m)
    {
        var team = JsonSerializer.SerializeToNode(m.Club, Json)!.AsObject();
        team["teamid"] = m.TeamId;
        team["players"] = new JsonArray([.. m.Cards.Select(c =>
        {
            var card = JsonSerializer.SerializeToNode(c.Details, Json)!.AsObject();
            card["_id"] = c.Id;
            card["spid"] = c.Spid;
            card["expandme"] = "player";
            card["grade"] = c.Grade;
            card["jersey"] = c.Jersey;
            card["jerseyname"] = c.JerseyName;
            card["levelinfo"] = new JsonObject { ["level"] = c.Level, ["exp"] = c.Exp };
            if (c.SecondTeam)
                card["team2"] = true;
            return card;
        })]);
        return team;
    }

    private static JsonObject Without(JsonObject from, params ReadOnlySpan<string> keys)
    {
        var copy = (JsonObject)from.DeepClone();
        foreach (var key in keys)
            copy.Remove(key);
        return copy;
    }
}
