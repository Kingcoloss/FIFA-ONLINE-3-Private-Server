using System.Globalization;

namespace FO3.Domain;

/// <summary>Python's arithmetic where .NET's differs.</summary>
public static class PyMath
{
    /// <summary>round(x, digits): by the exact value of the double, ties to even. Math.Round(7.55, 1) is 7.6, though the double is a little less than 7.55.</summary>
    public static double Round(double x, int digits)
    {
        var halves = x * (2 << digits); // whole for everything that can be a tie
        return halves == Math.Floor(halves) ? Math.Round(x, digits)
            : double.Parse(x.ToString($"F{digits}", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }
}
