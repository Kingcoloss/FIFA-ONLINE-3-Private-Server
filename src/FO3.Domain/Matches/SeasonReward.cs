using FO3.Domain.Cards;
using FO3.Domain.Clubs;

namespace FO3.Domain.Matches;

/// <param name="PromoteRank">So many of the first go up a level.</param>
/// <param name="DemoteRank">So many of the last go down.</param>
/// <param name="SponsorEp">What each mission pays at this level.</param>
public sealed record SeasonLevel(int PromoteRank, int DemoteRank, IReadOnlyDictionary<string, int> SponsorEp);

/// <param name="Value">A rating, goals, ...: what the list shows.</param>
/// <param name="Ep">What he brings.</param>
public sealed record Leader(int Spid, double Value, int Ep = 0);

/// <summary>What the end of a League season gives.</summary>
/// <param name="EpBefore">The manager's EP before it.</param>
/// <param name="Leaders">The eleven by line and the best of each statistic, by the client's names.</param>
public sealed record SeasonReward(
    int Level, int NextLevel, LevelGain Manager, long EpBefore, int PlaceEp, int SponsorEp, int LeaderEp, int Progress, bool Achieved, IReadOnlyDictionary<string, IReadOnlyList<Leader>> Leaders)
{
    private const int PlaceWorthEp = 2000, PlaceWorthExp = 100;

    /// <summary>Ends the season: the manager gets his rewards, once, and the next season is at the level his place leads to.</summary>
    /// <param name="levels">What reaching a level gives him.</param>
    public static SeasonReward Give(Season season, Manager manager, Team team, SeasonLevel rules, Func<int, IReadOnlyList<ItemCount>> levels, DateTimeOffset now)
    {
        var (league, level) = (season.League!, season.DifficultySelect);
        var mine = league.Statistics[manager.TeamId];
        var next = mine.Rank <= rules.PromoteRank ? level + 1 : mine.Rank > league.Teams.Count - rules.DemoteRank ? level - 1 : level;
        var (progress, achieved) = Sponsors.ProgressOf(season, manager.TeamId);
        var leaders = LeadersOf(team, mine.Goals);
        var places = Leagues.Size - mine.Rank + 1;
        var (ep, sponsorEp, leaderEp) = (places * PlaceWorthEp, achieved ? rules.SponsorEp.GetValueOrDefault(Sponsors.Of(season).Mission) : 0, leaders.Values.Sum(l => l.Sum(x => x.Ep)));
        var reward = new SeasonReward(level, next, manager.GainExp(places * PlaceWorthExp, levels, now), manager.Ep, ep, sponsorEp, leaderEp, progress, achieved, leaders);

        var record = manager.Details.RecordOf("league");
        var (wins, best) = level >= Season.UltimateLevel ? ("ultimatewins", "ultimatebest") : ("normalwins", "noramlbest"); // the client's spelling
        record.Increase(wins, mine.Rank == 1 ? 1 : 0);
        record.AtLeast(best, Math.Max(level, next) + 1); // it shows it less 10 or 20
        season.DifficultySelect = next;
        season.SponsorOffice = new(new("finished"));
        manager.Ep += ep + sponsorEp + leaderEp;
        return reward;
    }

    /// <summary>The reward screen's players: the manager's eleven with a rating made from their cards', and values that follow from the team's goals.</summary>
    private static Dictionary<string, IReadOnlyList<Leader>> LeadersOf(Team team, int goals)
    {
        const int played = 2 * (Leagues.Size - 1);
        var eleven = team.Eleven.Select(p => (p.Card.Spid, Line: Positions.Line(p.Position), Rating: team.RatingOf(p.Card))).ToList();
        int Best(string line) => eleven.Where(p => p.Line == line).OrderByDescending(p => p.Rating).FirstOrDefault().Spid;
        var leaders = new[] { "GK", "DF", "MF", "FW" }.ToDictionary(line => line, line => (IReadOnlyList<Leader>)
            [.. eleven.Where(p => p.Line == line.ToLowerInvariant()).Select(p => new Leader(p.Spid, PyMath.Round(Math.Min(9.9, 6 + (p.Rating - 80) / 25.0), 1)))]);
        leaders["ratings"] = [new(Best("fw"), 7.5, 3000)];
        leaders["goals"] = [new(Best("fw"), Math.Max(1, goals / 2), 3000)];
        leaders["assists"] = [new(Best("mf"), Math.Max(1, goals / 3), 2000)];
        leaders["tackles"] = [new(Best("df"), played * 3, 2000)];
        leaders["passes"] = [new(Best("mf"), 0.85, 1000)]; // the share that arrived
        leaders["saves"] = [new(Best("gk"), played * 2, 1000)];
        return leaders;
    }
}
