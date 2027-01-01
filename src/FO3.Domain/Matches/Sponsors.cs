namespace FO3.Domain.Matches;

/// <summary>The sponsors of a League season: each pays for one goal (/static/db/LEAGUE2SPONSOR has their texts).</summary>
public static class Sponsors
{
    /// <summary>"1", "2" and "3", with the mission of each and its target.</summary>
    public static IReadOnlyList<Sponsor> All { get; } =
    [
        new("1", "2", 3), // end in the first three
        new("2", "3", 3), // three wins in a row
        new("3", "4", 2), // two matches in a row without conceding
    ];

    public static Sponsor Of(Season season) => All.FirstOrDefault(s => s.SponsorId == season.Sponsor?.ToString()) ?? All[0];

    /// <summary>How far the club is, and if that is enough.</summary>
    public static (int Progress, bool Achieved) ProgressOf(Season season, int me)
    {
        var (league, sponsor) = (season.League ?? new(), Of(season));
        var mine = league.MatchRecords.Where(r => r.Home == me || r.Away == me).OrderBy(r => r.Round)
            .Select(r => r.Home == me ? r.Goals : new Goals(r.Goals.Away, r.Goals.Home)).ToList();
        if (sponsor == All[0])
        {
            var rank = league.Statistics.GetValueOrDefault(me)?.Rank ?? 0;
            return (rank, mine.Count > league.MaxRound && rank > 0 && rank <= sponsor.Target);
        }
        var (run, best) = (0, 0);
        foreach (var goals in mine)
            best = Math.Max(best, run = (sponsor == All[1] ? goals.Home > goals.Away : goals.Away == 0) ? run + 1 : 0);
        return (best, best >= sponsor.Target);
    }
}

public sealed record Sponsor(string SponsorId, string Mission, int Target);
