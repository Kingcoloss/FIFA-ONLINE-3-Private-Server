using System.Text.Json;
using System.Text.Json.Serialization;

namespace FO3.Domain.Clubs;

/// <summary>A member of a club's staff; one at work boosts starters.</summary>
public sealed class Staff
{
    public const int DefaultLimit = 30, TopGrade = 10;

    /// <summary>The role frames of Team > Staff.</summary>
    public static IReadOnlyList<string> Frames { get; } = ["FW", "MF", "DF", "PREMIUM", "GK", "MEDICAL", "FRONT"];

    [JsonPropertyName("_id")] public required string Id { get; init; }
    public required int StfId { get; init; }
    public int Grade { get; set; }
    public int Exp { get; set; }
    /// <summary>Matches left in the contract.</summary>
    public int Life { get; set; }
    public string? Status { get; set; }
    public List<StaffEffect> Effect { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Who the staff boosts: a line of the team or, the other kinds, everybody.</summary>
    [JsonIgnore] public string Position => StfId switch
    {
        4905 => "MEDICAL",
        4901 => "FW",
        4902 => "MF",
        4903 => "DF",
        4904 => "GK",
        < 2000 => "FW",
        < 3000 => "MF",
        < 4000 => "DF",
        < 5000 => "GK",
        < 9000 or >= 9507 => "MEDICAL",
        < 9500 => "PREMIUM",
        _ => "FRONT",
    };

    /// <summary>Only there to be used up by another staff's upgrade.</summary>
    [JsonIgnore] public bool IsMaterial => StfId is >= 4901 and <= 4905;
    /// <summary>The EXP that takes it to the next grade: 0 at the top.</summary>
    [JsonIgnore] public int GradeUpTo => Grade < TopGrade ? Grade * 100 : 0;
    [JsonIgnore] public bool Works => Status == "appointed" && Life > 0;

    public bool Boosts(string line) => Position is "MEDICAL" or "PREMIUM" or "FRONT" || Position.Equals(line, StringComparison.OrdinalIgnoreCase);
}

/// <param name="Effect">An attribute, or "ovr": all of them.</param>
public sealed record StaffEffect(string Effect, int Amount);
