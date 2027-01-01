using FO3.Domain.Clubs;
using FO3.Domain.Randomness;

namespace FO3.Domain.Matches;

/// <summary>What a played match gives: EP, EXP for the manager and for each of his players in it, and one of three cards.</summary>
/// <param name="Cards">The three reward cards, as EP; the first is the manager's.</param>
public sealed record MatchReward(int Ep, LevelGain Manager, IReadOnlyList<(Card Card, LevelGain Gain)> Players, IReadOnlyList<int> Cards)
{
    private const int GoalExp = 20, AssistExp = 10;
    private static readonly (int Ep, int Manager, int Player) Win = (2000, 300, 150), Draw = (1000, 200, 100), Loss = (500, 100, 60);
    private static readonly int[] CardEp = [1000, 3000, 5000, 10_000];
    private static readonly double[] CardWeights = [30, 25, 15, 8];

    /// <summary>Gives it to the manager.</summary>
    /// <param name="levels">What reaching a level gives him.</param>
    public static MatchReward Give(Manager manager, MatchReport report, Func<int, IReadOnlyList<ItemCount>> levels, PyRandom random, DateTimeOffset now)
    {
        var margin = report.GoalsOf(report.MyTeam) - report.GoalsOf(report.OpponentTeam);
        var (ep, managerExp, playerExp) = margin > 0 ? Win : margin == 0 ? Draw : Loss;
        var level = manager.GainExp(managerExp, levels, now);
        var players = report.CardsOf(manager).Select(p =>
        {
            var exp = playerExp + GoalExp * p.Report.Goals + AssistExp * p.Report.Assists;
            var before = (Level: Levels.Player.Shown(p.Card.Level), p.Card.Exp);
            (p.Card.Level, p.Card.Exp) = Levels.Player.Gain(before.Level, before.Exp, exp);
            return (p.Card, new LevelGain(exp, before, (p.Card.Level, p.Card.Exp)));
        }).ToList();
        var cards = random.Choices(CardEp, CardWeights, 3);
        manager.Ep += ep + cards[0];
        return new(ep, level, players, cards);
    }
}
