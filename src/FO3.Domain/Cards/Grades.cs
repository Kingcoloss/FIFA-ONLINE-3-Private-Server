namespace FO3.Domain.Cards;

/// <summary>A card's + level, +0 to +10: what it adds to every attribute and what it does to the price.</summary>
public static class Grades
{
    public const int Top = 10;
    private static readonly int[] Boosts = [0, 5, 6, 7, 8, 10, 12, 14, 17, 20, 24]; // = responses/static_db_PLAYERGRADE.json
    private static readonly double[] PriceFactors = [0, 1, 2.65, 7.1, 19.6, 53, 162, 420, 1090, 2680, 6290];

    public static int Boost(int grade) => Boosts[grade];

    /// <summary>
    /// The EP value of a card from its rating and grade alone; +0 (a club's first players) is worth
    /// nothing. The curve is a fit of the Indonesian server's prices: 65 is about 17,000, 85 about 160,000.
    /// </summary>
    public static long Price(int rating, int grade) =>
        TwoDigits(TwoDigits(Math.Max(1000, Math.Exp(2.53 + 0.1113 * rating))) * PriceFactors[grade]);

    /// <summary>The whole part of a number, rounded half to even to its first two digits; below 1,000 as it is.</summary>
    public static long TwoDigits(double value)
    {
        var whole = (long)value;
        if (whole < 1000)
            return whole;
        long unit = 1;
        for (var rest = whole; rest >= 100; rest /= 10)
            unit *= 10;
        var (units, over) = Math.DivRem(whole, unit);
        return (over * 2 > unit || (over * 2 == unit && units % 2 == 1) ? units + 1 : units) * unit;
    }
}
