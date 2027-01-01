using System.Text.Json;
using System.Text.Json.Serialization;

namespace FO3.Domain.Clubs;

/// <summary>
/// How the save and the game's shapes are written: the names are the client's own, which are also
/// the Python server's state.json's (lower case, no separators). A name that starts in lower case
/// is the client's already, as it is.
/// </summary>
public static class SaveJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = new LowerCase(),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed class LowerCase : JsonNamingPolicy
    {
        public override string ConvertName(string name) => char.IsLower(name[0]) || name[0] == '_' ? name : name.ToLowerInvariant();
    }
}
