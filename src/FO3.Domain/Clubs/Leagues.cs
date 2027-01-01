using FO3.Domain.Cards;

namespace FO3.Domain.Clubs;

public sealed record League(int LeagueId, IReadOnlyList<int> Teams);
public sealed record Nation(int NationId, IReadOnlyList<League> Leagues);

/// <summary>The clubs the game offers to pick from, and who plays in a league.</summary>
public sealed class Leagues(CardCatalog cards)
{
    /// <summary>A season of Single > League: the club and nine others.</summary>
    public const int Size = 10;
    private const int MinPlayers = 16;
    /// <summary>The client's team for players of unlicensed clubs.</summary>
    private const int RestOfWorld = 999998;

    private readonly Lazy<IReadOnlyList<Nation>> _nations = new(() => Index(cards));

    /// <summary>
    /// Every nation with its leagues and their clubs, strongest first (by the best eleven of this
    /// season's cards). The national teams are a league of their own, in the last nation.
    /// </summary>
    public IReadOnlyList<Nation> Nations => _nations.Value;

    private static IReadOnlyList<Nation> Index(CardCatalog cards)
    {
        var current = cards.All.Where(c => c.Licensed && c.Season == Rosters.CurrentSeason).ToList();
        var nationOf = current.GroupBy(c => c.LeagueId).ToDictionary(g => g.Key, g => g.GroupBy(c => c.Nationality).MaxBy(n => n.Count())!.Key);
        var leagues = current.Select(c => (c.LeagueId, TeamId: c.ClubId, Card: c))
            .Concat(current.Where(c => c.NationalTeamId > 0).Select(c => (LeagueId: Rosters.NationalLeague, TeamId: c.NationalTeamId, Card: c)))
            .Distinct() // some national teams are a club as well
            .GroupBy(x => (x.LeagueId, x.TeamId), x => x.Card.Rating)
            .Where(g => g.Count() >= MinPlayers && g.Key.TeamId != RestOfWorld)
            .Select(g => (g.Key.LeagueId, g.Key.TeamId, Power: g.OrderDescending().Take(11).Sum()))
            .GroupBy(t => t.LeagueId)
            .Select(g => (League: new League(g.Key, [.. g.OrderByDescending(t => t.Power).ThenByDescending(t => t.TeamId).Select(t => t.TeamId)]), Power: g.Max(t => t.Power)));
        return [.. leagues.GroupBy(l => nationOf[l.League.LeagueId])
            .OrderBy(n => n.Any(l => l.League.LeagueId == Rosters.NationalLeague)).ThenByDescending(n => n.Max(l => l.Power))
            .Select(n => new Nation(n.Key, [.. n.OrderByDescending(l => l.Power).ThenByDescending(l => l.League.LeagueId).Select(l => l.League)]))];
    }

    /// <summary>A club and the strongest others of a league, by the engine's own cards (season 0): what a League season is played with.</summary>
    public IReadOnlyList<int> Opponents(int leagueId, int teamId) =>
    [
        teamId,
        .. cards.All.Where(c => c.Licensed && c.Season == 0 && c.LeagueId == leagueId).GroupBy(c => c.ClubId)
            .Where(g => g.Count() >= MinPlayers && g.Key != teamId)
            .OrderByDescending(g => g.Max(c => c.OverallRating)).ThenBy(g => g.Key).Take(Size - 1).Select(g => g.Key),
    ];
}
