namespace Vibe;

// Windows virtual key, X11 keysym and Linux evdev code. Keys name physical
// US-layout positions for uinput; X11 resolves symbols using its keyboard map.
readonly record struct KeyCodes(int Windows, int X11, int Linux, bool Extended = false)
{
    public static readonly string[] Modifiers = ["Ctrl", "Alt", "Shift", "Super"];
    public static readonly Dictionary<string, KeyCodes> All = Build();

    public static bool Valid(string? chord)
    {
        if (string.IsNullOrEmpty(chord)) return false;
        var parts = chord.Split('+');
        return parts.Length is >= 1 and <= 5 && parts.Distinct().Count() == parts.Length &&
               parts[..^1].All(Modifiers.Contains) && !Modifiers.Contains(parts[^1]) && All.ContainsKey(parts[^1]);
    }

    static Dictionary<string, KeyCodes> Build()
    {
        var keys = new Dictionary<string, KeyCodes>
        {
            ["Ctrl"] = new(0x11, 0xffe3, 29), ["Alt"] = new(0x12, 0xffe9, 56),
            ["Shift"] = new(0x10, 0xffe1, 42), ["Super"] = new(0x5b, 0xffeb, 125, true),
            ["Enter"] = new(13, 0xff0d, 28), ["Esc"] = new(27, 0xff1b, 1),
            ["Tab"] = new(9, 0xff09, 15), ["Space"] = new(32, 32, 57),
            ["Backspace"] = new(8, 0xff08, 14), ["Delete"] = new(46, 0xffff, 111, true),
            ["Print"] = new(44, 0xff61, 99, true), ["Left"] = new(37, 0xff51, 105, true),
            ["Up"] = new(38, 0xff52, 103, true), ["Right"] = new(39, 0xff53, 106, true),
            ["Down"] = new(40, 0xff54, 108, true), ["Home"] = new(36, 0xff50, 102, true),
            ["End"] = new(35, 0xff57, 107, true), ["PageUp"] = new(33, 0xff55, 104, true),
            ["PageDown"] = new(34, 0xff56, 109, true), ["Slash"] = new(0xbf, '/', 53),
            ["Period"] = new(0xbe, '.', 52), ["Comma"] = new(0xbc, ',', 51),
            ["Minus"] = new(0xbd, '-', 12), ["Equal"] = new(0xbb, '=', 13),
            ["BracketLeft"] = new(0xdb, '[', 26), ["BracketRight"] = new(0xdd, ']', 27),
            ["Backslash"] = new(0xdc, '\\', 43), ["Grave"] = new(0xc0, 96, 41),
            ["Semicolon"] = new(0xba, ';', 39), ["Quote"] = new(0xde, 39, 40)
        };
        int[] linux = [30,48,46,32,18,33,34,35,23,36,37,38,50,49,24,25,16,19,31,20,22,47,17,45,21,44];
        for (int i = 0; i < 26; i++) keys[((char)('A' + i)).ToString()] = new('A'+i, 'a'+i, linux[i]);
        for (int i = 0; i < 10; i++) keys[i.ToString()] = new('0'+i, '0'+i, i == 0 ? 11 : i + 1);
        for (int i = 1; i <= 12; i++) keys[$"F{i}"] = new(111+i, 0xffbd+i, i < 11 ? 58+i : 76+i);
        return keys;
    }
}
