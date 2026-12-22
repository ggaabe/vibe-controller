using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vibe;

[Flags]
enum Pad : uint
{
    None = 0, A = 1, B = 2, X = 4, Y = 8, View = 16, Home = 32, Menu = 64,
    L3 = 128, R3 = 256, LB = 512, RB = 1024, Up = 2048, Down = 4096,
    Left = 8192, Right = 16384, Share = 32768, Touchpad = 65536, LT = 131072, RT = 262144
}

enum ActionKind
{
    None, Shortcut, LeftClick, RightClick, MiddleClick, DoubleClick, Drag,
    ScrollUp, ScrollDown, SweepLeft, SweepRight, SweepUp, SweepDown
}

record Binding(ActionKind Action, string Keys = "", bool Repeat = false)
{
    public static readonly Binding Unassigned = new(ActionKind.None);
    public static Binding Shortcut(string keys) => new(ActionKind.Shortcut, keys);

    public string Label => Action switch
    {
        ActionKind.Shortcut => Keys,
        ActionKind.None => "Unassigned",
        ActionKind.Drag => "Hold to drag",
        _ => string.Concat(Action.ToString().Select((c, i) =>
            i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString()))
    };
}

// A profile is replaced, never mutated, while the input worker is reading it.
record Profile(float Primary, float Precision, float DeadZone, float Curve, float Smoothing,
               bool Acceleration, bool SwapSticks, bool FlickBoost, bool Vibration,
               Dictionary<string, Binding> Bindings)
{
    public int Version { get; init; } = 1;
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static string Address(Pad key, Pad layer, string app) =>
        $"{app.ToLowerInvariant()}/{layer}/{key}";

    public Binding Resolve(Pad key, Pad layer = Pad.None, string app = "")
    {
        Binding? Find(Pad modifier, string scope) => Bindings.GetValueOrDefault(Address(key, modifier, scope));
        var match = Find(layer, app) ?? Find(layer, "");
        // Never fall back to Escape or right-click for an unbound two-bumper chord.
        if (match != null || (layer != Pad.None && (key & Engine.Bumpers) != 0))
            return match ?? Binding.Unassigned;
        return Find(Pad.None, app) ?? Find(Pad.None, "") ?? Binding.Unassigned;
    }

    public Profile Change(Pad key, Pad layer, string app, Binding? value)
    {
        var next = new Dictionary<string, Binding>(Bindings);
        string id = Address(key, layer, app);
        if (value == null) next.Remove(id);
        else next[id] = value;
        return this with { Bindings = next };
    }

    public static Profile Load(string path)
    {
        var data = JsonSerializer.Deserialize<Profile>(File.ReadAllBytes(path), Json);
        if (data is not { Version: 1, Primary: >= 100 and <= 5000, Precision: >= 50 and <= 2500,
              DeadZone: >= 0 and <= .5f, Curve: >= 1 and <= 3, Smoothing: >= 0 and <= 1,
              Bindings: { Count: <= 4096 } })
            throw new InvalidDataException("Choose a Windows or Linux Vibe Controller profile.");
        foreach (var (address, binding) in data.Bindings)
        {
            var parts = address.Split('/');
            if (parts.Length != 3 || parts[0].Length > 128 ||
                parts[1] is not ("None" or "LB" or "RB") ||
                !Enum.TryParse<Pad>(parts[2], out var pad) || !Enum.IsDefined(pad) || pad == Pad.None ||
                binding?.Keys == null || !Enum.IsDefined(binding.Action) ||
                (binding.Action == ActionKind.Shortcut && !KeyCodes.Valid(binding.Keys)))
                throw new InvalidDataException("Invalid button or shortcut in profile.");
        }
        return data;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(this, Json));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    // Consume the same source snapshot as the Mac app. Translate platform-specific
    // gestures by intent rather than sending Apple's virtual key codes to a PC.
    public static Profile Defaults(bool windows)
    {
        using var stream = typeof(Profile).Assembly.GetManifestResourceStream("GAPE.json")!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var cursor = root.GetProperty("cursor");
        float Value(string name) => cursor.GetProperty(name).GetSingle();
        var map = new Dictionary<string, Binding>();
        void Add(JsonElement mappings, Pad layer)
        {
            foreach (var entry in mappings.EnumerateObject())
            {
                var key = Control(entry.Name);
                var action = entry.Value.GetProperty("actionType").GetString();
                var binding = action switch
                {
                    "keyboardShortcut" => Translate(entry.Value.GetProperty("shortcut"), windows),
                    "leftMouseHold" => new Binding(ActionKind.Drag),
                    "switchSpaceLeft" => Binding.Shortcut(windows ? "Super+Ctrl+Left" : "Ctrl+Alt+Left"),
                    "switchSpaceRight" => Binding.Shortcut(windows ? "Super+Ctrl+Right" : "Ctrl+Alt+Right"),
                    _ => new Binding(Enum.Parse<ActionKind>(action!.Replace("crossEdge", "Sweep"), true))
                };
                map[Address(key, layer, "")] = binding with
                {
                    Repeat = entry.Value.GetProperty("triggerMode").GetString() == "repeatWhileHeld"
                };
            }
        }
        Add(root.GetProperty("mappings"), Pad.None);
        foreach (var layer in root.GetProperty("modifierLayers").EnumerateArray())
            Add(layer.GetProperty("mappings"), Control(layer.GetProperty("modifierControl").GetString()!));

        return new(Value("primarySpeed"), Value("precisionSpeed"), Value("deadZone"),
            Value("responseCurve"), Value("smoothing"), cursor.GetProperty("accelerationEnabled").GetBoolean(),
            cursor.GetProperty("primaryStick").GetString() == "right",
            cursor.GetProperty("flickBoostEnabled").GetBoolean(), true, map);
    }

    static Pad Control(string name) => name switch
    {
        "buttonSouth" => Pad.A, "buttonEast" => Pad.B, "buttonWest" => Pad.X, "buttonNorth" => Pad.Y,
        "options" => Pad.View, "leftThumbstickButton" => Pad.L3, "rightThumbstickButton" => Pad.R3,
        "leftShoulder" => Pad.LB, "rightShoulder" => Pad.RB, "leftTrigger" => Pad.LT, "rightTrigger" => Pad.RT,
        "touchpadButton" => Pad.Touchpad,
        _ => Enum.Parse<Pad>(name.Replace("dpad", ""), true)
    };

    static Binding Translate(JsonElement shortcut, bool windows)
    {
        var code = shortcut.GetProperty("keyCode").GetInt32();
        var mods = shortcut.GetProperty("modifiers").EnumerateArray().Select(m => m.GetString()).ToArray();
        if (code == 63) return windows ? Binding.Shortcut("Super+H") : Binding.Unassigned;
        if (code == 54) return Binding.Unassigned; // dual Command (App Shot)
        if (code == 21 && mods.Contains("command"))
            return Binding.Shortcut(windows ? "Super+Shift+S" : "Shift+Print");
        if (code == 19 && mods.Contains("command"))
            return windows ? Binding.Shortcut("Super+Shift+T") : Binding.Unassigned;
        if (code == 9 && mods.Contains("control")) return Binding.Shortcut("Ctrl+Shift+V");

        var key = code switch
        {
            8 => "C", 9 => "V", 13 => "W", 17 => "T", 19 => "2", 21 => "4", 36 => "Enter",
            44 => "Slash", 47 => "Period", 48 => "Tab", 49 => "Space", 51 => "Backspace", 53 => "Esc",
            _ => throw new InvalidDataException($"Untranslated Gabe shortcut: {code}")
        };
        return Binding.Shortcut((mods.Contains("command") ? "Ctrl+" : "") +
                                (mods.Contains("shift") ? "Shift+" : "") + key);
    }
}
