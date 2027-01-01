using System.Text.Json.Nodes;

namespace FO3.Domain.Clubs;

/// <summary>
/// The game's options as the client keeps them on the server. It shows and applies what it gets
/// without a check: a missing volume is silence, a missing camera value cannot be changed, and
/// missing key lists crash its input thread. So every answer is complete.
/// </summary>
public static class GameOptions
{
    private const string Control = "controlOption", Sound = "soundOption", Camera = "cameraOption";
    private const string Controller = "Controller", Type = "Type";
    /// <summary>Set by the patched controls screen on a change of device: its Type is the player's choice.</summary>
    private const string Swapped = "selected";

    /// <summary>The devices: their highest key preset, and the field the patched screen keeps their last one in.</summary>
    private static readonly (int Top, string Field)[] Devices = [(7, "selectedIndex"), (2, "index")]; // keyboard, gamepad

    private static readonly JsonObject SoundDefaults = new(
        ((string[])["Master", "Commentary", "PAVolume", "PlayerCalls", "SFX", "Crowd", "BGM"]).Select(k => KeyValuePair.Create(k, (JsonNode?)10)));
    private static readonly JsonObject CameraDefaults = new()
    {
        ["Camera"] = 0, ["CamDetail"] = 0, ["CamHeight"] = 10, ["CamZoom"] = 10, ["CamProZoom"] = 10, ["CamProSpeed"] = 10, ["CamProSwing"] = 10,
    };
    private static readonly JsonObject ControlDefaults = MakeControlDefaults();

    /// <summary>The options to send: the saved ones over the given, each one complete.</summary>
    public static JsonObject Shown(SaveDetails save, JsonObject given)
    {
        var options = (JsonObject)given.DeepClone();
        foreach (var (name, value) in save.Option)
            options[name] = value.DeepClone();
        options[Sound] = Over(SoundDefaults, options[Sound] as JsonObject, _ => true);
        // a value changed while it was missing came back as null: it gets the default
        options[Camera] = Over(CameraDefaults, options[Camera] as JsonObject, v => v is JsonValue n && n.TryGetValue(out double _));

        var control = options[Control] is JsonObject saved && IsComplete(saved) ? (JsonObject)saved.DeepClone() : (JsonObject)ControlDefaults.DeepClone();
        var device = (int)control[Controller]!;
        if (!IsPreset(device, (int)control[Type]!))
            control[Type] = Remembered(save, device);
        for (var d = 0; d < Devices.Length; d++)
            control[Devices[d].Field] = d == device ? (int)control[Type]! : Remembered(save, d);
        options[Control] = control;
        return options;
    }

    /// <summary>
    /// Keeps what the client sent. Controls that are not complete leave the saved ones as they are.
    /// Each device keeps its own key preset: the client's screen forgets the other device's.
    /// </summary>
    public static void Store(SaveDetails save, JsonObject sent)
    {
        var old = save.Option.GetValueOrDefault(Control);
        save.Option = sent.Where(o => o.Key.EndsWith("Option", StringComparison.Ordinal) && o.Key != Control && o.Value is JsonObject)
            .ToDictionary(o => o.Key, o => (JsonObject)o.Value!.DeepClone());
        if (sent[Control] is JsonObject control && IsComplete(control))
            old = Remember(save, (JsonObject)control.DeepClone(), old is not null && IsComplete(old) ? old : ControlDefaults);
        if (old is not null)
            save.Option[Control] = old;
    }

    /// <summary>The new controls with the right preset for their device, and both devices' presets put down.</summary>
    private static JsonObject Remember(SaveDetails save, JsonObject control, JsonObject before)
    {
        var swapped = control[Swapped] is JsonValue s && s.TryGetValue(out bool chosen) && chosen;
        var device = (int)control[Controller]!;
        var other = 1 - device;
        var others = control[Devices[other].Field];
        foreach (var field in (string[])[.. Devices.Select(d => d.Field), Swapped]) // Shown adds them again
            control.Remove(field);

        // a preset the old device does not have is the other device's (the beginner's guide flips Controller alone)
        var (was, type) = ((int)before[Controller]!, (int)before[Type]!);
        if (((int[])[was, 1 - was]).Where(d => IsPreset(d, type)).Cast<int?>().FirstOrDefault() is { } owner)
            save.ControlType.TryAdd(owner.ToString(), type);

        type = (int)control[Type]!;
        var reset = !swapped && device != was && type == 0 && (SameKeys(control, before, device) || SameKeys(control, ControlDefaults, device));
        if (reset || !IsPreset(device, type))
            type = Remembered(save, device);
        control[Type] = save.ControlType[device.ToString()] = type;
        if (others is JsonValue v && v.TryGetValue(out int preset) && IsPreset(other, preset))
            save.ControlType[other.ToString()] = preset;
        return control;
    }

    private static bool IsPreset(int device, int type) => type >= 0 && type <= Devices[device].Top;

    private static int Remembered(SaveDetails save, int device) =>
        save.ControlType.GetValueOrDefault(device.ToString()) is var type && IsPreset(device, type) ? type : 0;

    /// <summary>The same keys on the device's first preset.</summary>
    private static bool SameKeys(JsonObject a, JsonObject b, int device) => ((string[])["Att", "Def", "Mov"])
        .Select(k => $"{(device == 0 ? "Key" : "Joy")}{k}Type1").All(k => JsonNode.DeepEquals(a[k], b[k]));

    /// <summary>Every field is there: numbers, and lists of numbers that are not empty.</summary>
    private static bool IsComplete(JsonObject control) => ControlDefaults.All(f => f.Value is JsonArray
            ? control[f.Key] is JsonArray { Count: > 0 } keys && keys.All(IsInt) : IsInt(control[f.Key]))
        && (int)control[Controller]! is 0 or 1;

    private static bool IsInt(JsonNode? n) => n is JsonValue v && v.TryGetValue(out int _);

    private static JsonObject Over(JsonObject defaults, JsonObject? values, Predicate<JsonNode?> counts)
    {
        var all = (JsonObject)defaults.DeepClone();
        foreach (var (key, value) in values ?? [])
            if (counts(value))
                all[key] = value?.DeepClone();
        return all;
    }

    /// <summary>
    /// The controls screen's own defaults (OptionManager.setDefaultControllerSetting). Keys are Flash
    /// key codes, 256 to 258 the mouse buttons.
    /// </summary>
    private static JsonObject MakeControlDefaults()
    {
        int[] wasd = [87, 65, 68, 83, 81, 90, 67, 69], third = [69, 65, 68, 83, 81, 90, 67, 87], left = [80, 75, 186, 76, 73, 190, 191, 79];
        int[] arrows = [38, 40, 37, 39, 256, 257, 258], leftMoves = [87, 83, 65, 68, 256, 257, 258];
        int[][] attack = [wasd, wasd, third, left, wasd, wasd, third, left];
        int[][] defence =
        [
            wasd, [87, 65, 83, 81, 68, 90, 67, 69], third, left,
            [87, 65, 68, 32, 81, 90, 67, 69], [87, 65, 83, 32, 68, 90, 67, 69], [69, 65, 68, 32, 81, 90, 67, 87], [80, 75, 186, 32, 73, 190, 191, 79],
        ];
        int[][] moves = [arrows, arrows, arrows, leftMoves, arrows, arrows, arrows, leftMoves];
        int[][] pad = [[4, 3, 2, 1, 5, 7, 6, 8], [4, 2, 3, 1, 5, 6, 8, 7], [4, 3, 2, 1, 5, 7, 6, 8]];
        int[][] padMoves = [[9, 11, 10], [9, 11, 10], [11, 9, 10]];

        var options = new JsonObject { [Controller] = 0, [Type] = 0 };
        Add("KeyAtt", attack);
        Add("KeyDef", defence);
        Add("KeyMov", moves);
        Add("JoyAtt", pad);
        Add("JoyDef", pad);
        Add("JoyMov", padMoves);
        return options;

        void Add(string name, int[][] presets)
        {
            for (var i = 0; i < presets.Length; i++)
                options[$"{name}Type{i + 1}"] = new JsonArray([.. presets[i].Select(k => (JsonNode)k)]);
        }
    }
}
