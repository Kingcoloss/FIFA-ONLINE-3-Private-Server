using System.Text.Json.Nodes;
using FO3.Domain.Clubs;
using FO3.Domain.Randomness;

namespace FO3.Domain.Matches;

/// <summary>What a match is played with.</summary>
/// <param name="TimeOfDay">Day or night: every stadium has light for these two.</param>
/// <param name="HalfLength">In tenths of a minute per half: 30 is a match of 6 minutes.</param>
public sealed record MatchSettings(int Stadium, int TimeOfDay, int Weather, int HalfLength, int Ball)
{
    public const int Day = 1, Night = 3;
    public static IReadOnlyList<int> TimesOfDay { get; } = [Day, Night];
    /// <summary>Clear, rain, snow, overcast.</summary>
    public static IReadOnlyList<int> Weathers { get; } = [0, 1, 2, 3];
    /// <summary>6, 8, 10 and 12 minutes.</summary>
    public static IReadOnlyList<int> HalfLengths { get; } = [30, 40, 50, 60];
    /// <summary>The balls with a model, a name and a picture in the client.</summary>
    public static IReadOnlyList<int> Balls { get; } = [0, 6, 23, 34, 39, 40, 41, 45, 69];

    /// <summary>Snow only comes when it is picked.</summary>
    private static readonly int[] RandomWeathers = [0, 1, 3];

    /// <summary>What a new match is played with: the player's last choices.</summary>
    /// <param name="choices">By the client's names; the stadium can be "home", and it, the time and the weather "random".</param>
    /// <param name="homeTeam">Whose stadium "home" is.</param>
    public static MatchSettings Of(JsonObject choices, Stadiums stadiums, int homeTeam, PyRandom random)
    {
        var stadium = Text("stadium") switch
        {
            "home" => stadiums.HomeOf(homeTeam),
            "random" => random.Choice(Stadiums.Playable),
            _ => Known("stadium", Stadiums.Playable, Stadiums.Default),
        };
        return new(Stadiums.Playable.Contains(stadium) ? stadium : Stadiums.Default,
            Text("tod") == "random" ? random.Choice(TimesOfDay) : Known("tod", TimesOfDay, Day),
            Text("weather") == "random" ? random.Choice(RandomWeathers) : Known("weather", Weathers, Weathers[0]),
            Known("halfLength", HalfLengths, HalfLengths[0]), Known("ball", Balls, Balls[0]));

        string? Text(string name) => choices[name]?.ToString();
        int Known(string name, IReadOnlyList<int> values, int otherwise) => int.TryParse(Text(name), out var n) && values.Contains(n) ? n : otherwise;
    }
}
