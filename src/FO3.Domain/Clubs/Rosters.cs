using System.Collections.Concurrent;
using FO3.Domain.Cards;

namespace FO3.Domain.Clubs;

/// <param name="LeagueId">78: a national team.</param>
/// <param name="Name">"" where the client's database has none.</param>
public sealed record TeamInfo(int TeamId, string Name, int LeagueId, int NationId, string NationName, string Rival);

/// <summary>A real team as the client's database has it: its cards, best first, and an eleven picked from them.</summary>
public sealed record Roster(TeamInfo Info, IReadOnlyList<RosterCard> Cards, Squad Squad)
{
    private ILookup<string, int> Ratings => Squad.Positions.Join(Cards, p => p.Spid, c => c.Info.Spid, (p, c) => (p.Pos, c.Info.Rating))
        .ToLookup(x => Positions.Line(x.Pos), x => x.Rating);

    /// <summary>DF, MF and FW before a manager has the club: the average of the cards' own ratings.</summary>
    public IReadOnlyDictionary<string, int> LineRatings => new[] { "DF", "MF", "FW" }.ToDictionary(l => l, l => (int)Math.Round(Ratings[l.ToLowerInvariant()].Average()));

    /// <summary>The club's stars, 0.5 to 5 in halves: an eleven of 76 on average has 5.</summary>
    public double Stars => Math.Clamp(Math.Round((Ratings.SelectMany(r => r).Average() - 59) / 1.75) / 2, 0.5, 5);
}

public sealed record RosterCard(CardInfo Info, int Jersey)
{
    /// <summary>The card in a club: +0, known by its spid.</summary>
    public Card ToCard() => new() { Id = Info.Spid.ToString(), Spid = Info.Spid, Jersey = Jersey, JerseyName = Info.JerseyName };
}

/// <summary>Builds the squads of real teams: of the clubs a new manager picks and of every opponent.</summary>
public sealed class Rosters(CardCatalog cards)
{
    /// <summary>The league of the national teams.</summary>
    public const int NationalLeague = 78;
    /// <summary>The cards of 2016/17, the last season the client has.</summary>
    public const int CurrentSeason = 88;
    public const int MinPlayers = 18;
    private const int MaxPlayers = 30;
    /// <summary>A player in a position of his own keeps it unless another rates this much higher.</summary>
    private const int FitBonus = 4;

    /// <summary>4-4-2: position, x and y, shirt number, and the positions that are natural for it.</summary>
    public static IReadOnlyList<(int Position, double X, double Y, int Jersey, int[] Fits)> Shape { get; } =
    [
        (0, 0.5, 0.02, 1, [0]),
        (3, 0.85, 0.22, 2, [3, 2]), (4, 0.62, 0.16, 4, [4, 5, 1]), (6, 0.38, 0.16, 5, [6, 5, 1]), (7, 0.15, 0.22, 3, [7, 8]),
        (12, 0.85, 0.5, 7, [12, 23]), (13, 0.62, 0.46, 8, [13, 14, 10, 9, 11, 18]), (15, 0.38, 0.46, 6, [15, 14, 10, 11, 9, 18]), (16, 0.15, 0.5, 11, [16, 27]),
        (24, 0.62, 0.8, 9, [24, 25, 21, 20, 22, 23]), (26, 0.38, 0.8, 10, [26, 25, 21, 22, 20, 27]),
    ];

    /// <summary>The same as a formation, for a club that has none of its own.</summary>
    public static Formation Standard { get; } = new(1, "4-4-2", [.. Shape.Select(s => s.Position)], [.. Shape.Select(s => new PitchSpot(s.X, s.Y))]);

    /// <summary>The names the game shows for the clubs of its quick start (the database has none).</summary>
    private static readonly Dictionary<int, (string Name, string Rival)> Names = new()
    {
        [241] = ("FC Barcelona", "Real Madrid"), [243] = ("Real Madrid", "FC Barcelona"), [1] = ("Arsenal", "Tottenham Hotspur"),
        [9] = ("Liverpool", "Everton"), [45] = ("Juventus", "Inter"), [22] = ("Borussia Dortmund", "FC Schalke 04"),
    };
    private static readonly Dictionary<int, string> NationNames = new() { [45] = "Spanyol", [14] = "Inggris", [27] = "Italia", [21] = "Jerman" };

    private readonly ILookup<int, CardInfo> _clubs = cards.All.Where(c => c.Licensed).ToLookup(c => c.ClubId);
    private readonly ILookup<int, CardInfo> _nations = cards.All.Where(c => c.Licensed).ToLookup(c => c.NationalTeamId);
    private readonly ConcurrentDictionary<int, Roster?> _built = [];

    /// <summary>A team's roster, or null when it has fewer than eleven players.</summary>
    public Roster? Find(int teamId) => _built.GetOrAdd(teamId, Build);

    private Roster? Build(int teamId)
    {
        if (teamId <= 0)
            return null;
        // this season's cards; older ones and the engine's templates only for a team with too few
        var candidates = _clubs[teamId].Union(_nations[teamId])
            .OrderBy(c => c.Season != CurrentSeason).ThenBy(c => c.Season == 0).ThenBy(c => c.Spid).ToList();
        var players = new Dictionary<int, CardInfo>();
        foreach (var card in candidates)
            if (card.Season == CurrentSeason || players.Count < MinPlayers)
                players.TryAdd(card.PlayerId, card);
        var squad = players.Values.OrderBy(c => c.Season != CurrentSeason).ThenByDescending(c => c.OverallRating).Take(MaxPlayers).ToList();
        if (squad.Count < 11)
            return null;

        var eleven = Pick(squad);
        var positions = Shape.Select(s => new SquadPosition
        {
            Id = eleven[s.Position].Spid.ToString(), Spid = eleven[s.Position].Spid, Pos = s.Position, Starting = [1, 1, s.X, s.Y],
        }).ToList();
        var numbers = Shape.ToDictionary(s => eleven[s.Position].Spid, s => s.Jersey);
        var next = 12;
        var national = candidates.Exists(c => c.NationalTeamId == teamId);
        var nation = MostCommon(squad.Select(c => c.Nationality));
        var (name, rival) = Names.GetValueOrDefault(teamId, ("", ""));
        return new(
            new(teamId, name, national ? NationalLeague : MostCommon(squad.Select(c => c.LeagueId)), nation, NationNames.GetValueOrDefault(nation, ""), rival),
            [.. squad.Select(c => new RosterCard(c, numbers.TryGetValue(c.Spid, out var n) ? n : next++))],
            new() { Positions = positions, Captain = squad[0].Spid.ToString(), Kickers = [.. positions.TakeLast(Squad.KickerCount).Select(p => p.Id)], Formation = Standard.FormationId });
    }

    /// <summary>The best (player, position) pairs first; only a goalkeeper in goal.</summary>
    private static Dictionary<int, CardInfo> Pick(List<CardInfo> squad)
    {
        var pick = new Dictionary<int, CardInfo>();
        var pairs = from i in Enumerable.Range(0, squad.Count)
                    from s in Shape
                    where (s.Position == 0) == (squad[i].Position == 0)
                    let rating = squad[i].RatingAt(s.Position) + (s.Fits.Contains(squad[i].Position) ? FitBonus : 0)
                    orderby rating descending, i descending, s.Position descending
                    select (Card: squad[i], s.Position);
        foreach (var (card, position) in pairs)
            if (!pick.ContainsKey(position) && !pick.ContainsValue(card))
                pick[position] = card;
        foreach (var s in Shape)
            if (!pick.ContainsKey(s.Position))
                pick[s.Position] = squad.Where(c => !pick.ContainsValue(c)).MaxBy(c => c.RatingAt(s.Position))!;
        return pick;
    }

    private static int MostCommon(IEnumerable<int> values) => values.GroupBy(v => v).MaxBy(g => g.Count())!.Key;
}
