using System.Text.Json.Nodes;
using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Domain.Matches;

/// <summary>Attempts of something, as the game counts them: [done, tried].</summary>
public readonly record struct Attempts(int Done, int Tried);

/// <summary>What a player did in a match.</summary>
/// <param name="Spid">The card, or only the player (spid % 1,000,000).</param>
/// <param name="Rating">0: he did not play.</param>
public sealed record PlayerReport(int Spid, int Role, double Rating, int Goals, int Assists, int Saves, Attempts Passes, Attempts Tackles);

/// <summary>
/// The report the game sends after a match ("matchStats"): home and away with their score and players.
/// It goes back to the game as the match's result, so it is kept as it came, completed where needed.
/// </summary>
public sealed class MatchReport(JsonObject stats)
{
    private const int PlayerIds = 1_000_000;

    public JsonObject Stats { get; } = stats;

    public string MyTeam => (string?)Stats["myTeam"] ?? "home";
    public string OpponentTeam => (string?)Stats["opponentTeam"] ?? "away";
    public int GoalsOf(string side) => Number(Side(side)["score"]);
    public int TeamOf(string side) => Number(Side(side)["id"]);

    private JsonObject Side(string side) => Stats[side] as JsonObject ?? [];

    public IEnumerable<PlayerReport> Players(string side) => Objects(Side(side)["players"]).Select(p => new PlayerReport(
        Number(p["spid"]), Number(p["role"]), (double?)(p["rating"] as JsonValue) ?? 0, Number(p["goals"]), Number(p["assists"]), Number(p["saves"]), Pair(p["passes"]), Pair(p["tackles"])));

    /// <summary>
    /// The game knows a player by his id, not by his card, and gives some no position. The result screen
    /// takes the season on a label from the card and puts a player without a position in goal.
    /// </summary>
    public void Complete(int homeTeam, Squad home, int awayTeam, Squad away)
    {
        foreach (var (side, other) in ((string, Squad)[])[("home", home), ("away", away)])
        {
            var team = TeamOf(side);
            var squad = team == homeTeam && team != awayTeam ? home : team == awayTeam && team != homeTeam ? away : other;
            var players = Objects(Side(side)["players"]).ToList();
            foreach (var (player, place) in players.Zip(squad.Positions))
                if (Number(player["role"]) == 0)
                    player["role"] = place.Pos;
            var cards = new Dictionary<int, int>();
            foreach (var p in squad.Positions)
                cards[p.Spid % PlayerIds] = p.Spid;
            var best = Stats["motm"] is JsonObject m && (string?)m["team"] == side ? m : null;
            foreach (var entry in players.Concat(Objects(Side(side)["substitutes"])).Append(best).OfType<JsonObject>())
                if (Number(entry["spid"]) is > 0 and var spid && cards.TryGetValue(spid % PlayerIds, out var card))
                    entry["spid"] = card;
        }
    }

    /// <summary>The manager's cards that were in the match; of two cards of a player the one on the team sheet.</summary>
    public IReadOnlyList<(Card Card, PlayerReport Report)> CardsOf(Manager manager)
    {
        var cards = new List<(Card, PlayerReport)>();
        foreach (var report in Players(MyTeam))
            if (manager.Cards.Where(c => c.Spid % PlayerIds == report.Spid % PlayerIds && !cards.Exists(x => x.Item1 == c))
                    .OrderByDescending(c => manager.Club.Squad.Has(c.Id)).FirstOrDefault() is { } card)
                cards.Add((card, report));
        return cards;
    }

    private static IEnumerable<JsonObject> Objects(JsonNode? list) => (list as JsonArray ?? []).OfType<JsonObject>();
    private static int Number(JsonNode? value) => value is JsonValue v ? v.TryGetValue(out double d) ? (int)d : int.TryParse(v.ToString(), out var n) ? n : 0 : 0;
    private static Attempts Pair(JsonNode? value) => value is JsonArray a ? new(Number(a.ElementAtOrDefault(0)), Number(a.ElementAtOrDefault(1))) : default;
}
