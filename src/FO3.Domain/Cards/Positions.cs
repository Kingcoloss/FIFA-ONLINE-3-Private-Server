using static FO3.Domain.Cards.Stat;

namespace FO3.Domain.Cards;

/// <summary>
/// The client's Enums.PLAYERPOSITION: 0 goalkeeper, 1..8 defence, 9..19 midfield, 20..27 attack,
/// 28 substitute, above that reserve; and the rating it shows for a card in each of them.
/// </summary>
public static class Positions
{
    public const int Sub = 28;

    public static bool IsStarter(int position) => position is >= 0 and < Sub;

    public static string Line(int position) => position switch { 0 => "gk", <= 8 => "df", <= 19 => "mf", _ => "fw" };

    /// <summary>The weights (in percent) of Enums.calcPosOvr at each position.</summary>
    public static IReadOnlyList<(Stat Stat, int Weight)> Weights(int position) => ByPosition[position];

    /// <summary>The attributes that count in any position's rating.</summary>
    public static IReadOnlyList<Stat> Rated { get; }

    private static readonly (Stat, int)[][] ByPosition;

    static Positions()
    {
        (Stat, int)[] gk = [(GkDiving, 21), (GkHandling, 21), (GkKicking, 5), (GkPositioning, 21), (GkReflexes, 21), (Reactions, 11)];
        (Stat, int)[] sw = [(Aggression, 8), (BallControl, 5), (HeadingAccuracy, 10), (Jumping, 4), (Marking, 15), (Reactions, 5),
            (ShortPassing, 5), (SlidingTackle, 15), (StandingTackle, 15), (Strength, 10), (Interceptions, 8)];
        (Stat, int)[] wb = [(Acceleration, 4), (BallControl, 8), (Crossing, 12), (Dribbling, 4), (Marking, 7), (Reactions, 8),
            (ShortPassing, 10), (SlidingTackle, 11), (SprintSpeed, 6), (Stamina, 10), (StandingTackle, 8), (Interceptions, 12)];
        (Stat, int)[] fb = [(Acceleration, 5), (BallControl, 7), (Crossing, 9), (HeadingAccuracy, 4), (Marking, 8), (Reactions, 8),
            (ShortPassing, 7), (SlidingTackle, 14), (SprintSpeed, 7), (Stamina, 8), (StandingTackle, 11), (Interceptions, 12)];
        (Stat, int)[] cb = [(Aggression, 7), (BallControl, 4), (HeadingAccuracy, 10), (Jumping, 3), (Marking, 14), (Reactions, 5),
            (ShortPassing, 5), (SlidingTackle, 17), (SprintSpeed, 2), (StandingTackle, 10), (Strength, 10), (Interceptions, 13)];
        (Stat, int)[] dm = [(Aggression, 5), (BallControl, 10), (LongPassing, 10), (Marking, 9), (Reactions, 7), (ShortPassing, 14),
            (SlidingTackle, 5), (Stamina, 6), (StandingTackle, 12), (Strength, 4), (Interceptions, 14), (Vision, 4)];
        (Stat, int)[] wm = [(Acceleration, 7), (BallControl, 13), (Crossing, 10), (Dribbling, 15), (Finishing, 6), (LongPassing, 5),
            (Positioning, 8), (Reactions, 7), (ShortPassing, 11), (SprintSpeed, 6), (Stamina, 5), (Vision, 7)];
        (Stat, int)[] cm = [(BallControl, 14), (Dribbling, 7), (Finishing, 2), (LongPassing, 13), (LongShots, 4), (Positioning, 6),
            (Reactions, 8), (ShortPassing, 17), (Stamina, 6), (StandingTackle, 5), (Interceptions, 5), (Vision, 13)];
        (Stat, int)[] am = [(Acceleration, 4), (Agility, 3), (BallControl, 15), (Dribbling, 13), (Finishing, 7), (LongPassing, 4),
            (LongShots, 5), (Positioning, 9), (Reactions, 7), (ShortPassing, 16), (SprintSpeed, 3), (Vision, 14)];
        (Stat, int)[] cf = [(Acceleration, 5), (BallControl, 15), (Dribbling, 14), (Finishing, 11), (HeadingAccuracy, 2), (LongShots, 4),
            (Positioning, 13), (Reactions, 9), (ShortPassing, 9), (ShotPower, 5), (SprintSpeed, 5), (Vision, 8)];
        (Stat, int)[] w = [(Acceleration, 7), (Agility, 3), (BallControl, 14), (Crossing, 9), (Dribbling, 16), (Finishing, 10),
            (LongShots, 4), (Positioning, 9), (Reactions, 7), (ShortPassing, 9), (SprintSpeed, 6), (Vision, 6)];
        (Stat, int)[] st = [(Acceleration, 4), (BallControl, 10), (Dribbling, 7), (Finishing, 18), (HeadingAccuracy, 10), (LongShots, 3),
            (Positioning, 13), (Reactions, 8), (ShortPassing, 5), (ShotPower, 10), (SprintSpeed, 5), (Strength, 5), (Volleys, 2)];
        ByPosition = [gk, sw, wb, fb, cb, cb, cb, fb, wb, dm, dm, dm, wm, cm, cm, cm, wm, am, am, am, cf, cf, cf, w, st, st, st, w];
        Rated = [.. ByPosition.SelectMany(p => p).Select(p => p.Item1).Distinct()];
    }
}
