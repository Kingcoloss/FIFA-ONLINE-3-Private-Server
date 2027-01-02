using System.Text.Json;
using System.Text.Json.Serialization;

namespace FO3.Domain.Clubs;

/// <summary>A manager's club, without its cards: the squads and the staff.</summary>
public sealed class Club
{
    public const int PresetSquads = 3;

    public Squad Squad { get; set; } = new();
    /// <summary>Squads A, B and C as they were left; the one in use (PresetIdx) is <see cref="Squad"/>.</summary>
    public List<Squad?>? Presets { get; set; }
    public int PresetIdx { get; set; }
    public List<Staff> Staffs { get; set; } = [];
    /// <summary>The staff in each role frame, in the order of <see cref="Staff.Frames"/>.</summary>
    public List<string?> StaffSlots { get; set; } = [];
    /// <summary>Matches played: a study ends after some.</summary>
    public int StaffsMc { get; set; }
    /// <summary>How many staff it may keep, when more than <see cref="Staff.DefaultLimit"/>.</summary>
    public int? StaffMax { get; set; }
    /// <summary>What phase B does not use yet, kept as it came.</summary>
    [JsonExtensionData] public Dictionary<string, JsonElement>? Rest { get; set; }
}
