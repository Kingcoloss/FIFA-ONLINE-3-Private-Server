using System.Text.Json.Nodes;

namespace FO3.Domain.Clubs;

/// <summary>Team > Tactics: six to choose from, each as it was saved or as the client's own.</summary>
public static class Tactics
{
    public const int Count = 6;

    public static IEnumerable<JsonObject> Of(Manager manager) => Enumerable.Range(0, Count).Select(i => Of(manager, i));
    public static JsonObject Of(Manager manager, int i) => Valid(manager.Tactics.GetValueOrDefault(i.ToString())?.DeepClone().AsObject() ?? Default(i));

    public static void Save(Manager manager, int i, JsonObject tactic)
    {
        tactic = tactic.DeepClone().AsObject();
        tactic.Remove("_method");
        tactic["id"] = i;
        manager.Tactics[i.ToString()] = Valid(tactic);
    }

    /// <summary>The sliders go from 1 to 100. Without a name the client writes its own.</summary>
    public static JsonObject Default(int i) => new()
    {
        ["id"] = i, ["name"] = "", ["teammentality"] = 3,
        ["bus"] = new JsonObject { ["buildupspeed"] = 50, ["passing"] = 50, ["positioning"] = 1 },
        ["cc"] = new JsonObject { ["passing"] = 50, ["crossing"] = 50, ["shooting"] = 50, ["positioning"] = 1 },
        ["def"] = new JsonObject { ["mentality"] = 50, ["aggression"] = 50, ["teamwidth"] = 50, ["defenderline"] = 1 },
    };

    /// <summary>These three are 1 or 2: the engine takes 1 off, and a 0 became 255.</summary>
    private static JsonObject Valid(JsonObject tactic)
    {
        foreach (var (part, key) in ((string, string)[])[("bus", "positioning"), ("cc", "positioning"), ("def", "defenderline")])
            if (tactic[part] is JsonObject values)
                values[key] = values[key] is JsonValue v && v.TryGetValue(out double n) ? Math.Clamp((int)n, 1, 2) : 1;
        return tactic;
    }
}
