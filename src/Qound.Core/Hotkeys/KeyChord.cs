namespace Qound.Core.Hotkeys;

/// <summary>Modifier flags matching Win32 RegisterHotKey MOD_* constants.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>Virtual-key codes (VK_*) for hotkeys, independent of WPF.</summary>
public enum HotkeyKey
{
    None = 0,
    Cancel = 0x03,
    Backspace = 0x08,
    Tab = 0x09,
    Enter = 0x0D,
    Shift = 0x10,
    Control = 0x11,
    Alt = 0x12,
    Pause = 0x13,
    CapsLock = 0x14,
    Escape = 0x1B,
    Space = 0x20,
    PageUp = 0x21,
    PageDown = 0x22,
    End = 0x23,
    Home = 0x24,
    Left = 0x25,
    Up = 0x26,
    Right = 0x27,
    Down = 0x28,
    Insert = 0x2D,
    Delete = 0x2E,

    D0 = 0x30,
    D1 = 0x31,
    D2 = 0x32,
    D3 = 0x33,
    D4 = 0x34,
    D5 = 0x35,
    D6 = 0x36,
    D7 = 0x37,
    D8 = 0x38,
    D9 = 0x39,

    A = 0x41,
    B = 0x42,
    C = 0x43,
    D = 0x44,
    E = 0x45,
    F = 0x46,
    G = 0x47,
    H = 0x48,
    I = 0x49,
    J = 0x4A,
    K = 0x4B,
    L = 0x4C,
    M = 0x4D,
    N = 0x4E,
    O = 0x4F,
    P = 0x50,
    Q = 0x51,
    R = 0x52,
    S = 0x53,
    T = 0x54,
    U = 0x55,
    V = 0x56,
    W = 0x57,
    X = 0x58,
    Y = 0x59,
    Z = 0x5A,

    LeftWin = 0x5B,
    RightWin = 0x5C,

    Num0 = 0x60,
    Num1 = 0x61,
    Num2 = 0x62,
    Num3 = 0x63,
    Num4 = 0x64,
    Num5 = 0x65,
    Num6 = 0x66,
    Num7 = 0x67,
    Num8 = 0x68,
    Num9 = 0x69,
    Multiply = 0x6A,
    Add = 0x6B,
    Subtract = 0x6D,
    Decimal = 0x6E,
    Divide = 0x6F,

    F1 = 0x70,
    F2 = 0x71,
    F3 = 0x72,
    F4 = 0x73,
    F5 = 0x74,
    F6 = 0x75,
    F7 = 0x76,
    F8 = 0x77,
    F9 = 0x78,
    F10 = 0x79,
    F11 = 0x7A,
    F12 = 0x7B,
    F13 = 0x7C,
    F14 = 0x7D,
    F15 = 0x7E,
    F16 = 0x7F,
    F17 = 0x80,
    F18 = 0x81,
    F19 = 0x82,
    F20 = 0x83,
    F21 = 0x84,
    F22 = 0x85,
    F23 = 0x86,
    F24 = 0x87,

    ScrollLock = 0x91,

    LeftShift = 0xA0,
    RightShift = 0xA1,
    LeftControl = 0xA2,
    RightControl = 0xA3,
    LeftAlt = 0xA4,
    RightAlt = 0xA5,

    Semicolon = 0xBA,
    Equals = 0xBB,
    Comma = 0xBC,
    Minus = 0xBD,
    Period = 0xBE,
    Slash = 0xBF,
    Grave = 0xC0,
    LeftBracket = 0xDB,
    Backslash = 0xDC,
    RightBracket = 0xDD,
    Quote = 0xDE,
}

/// <summary>
/// A hotkey combination with canonical key-chip formatting (e.g. "Ctrl+Num1", "Scroll Lock", "Pause").
/// Refuses modifier-only chords, Escape, and Backspace.
/// </summary>
public readonly record struct KeyChord
{
    private static readonly Dictionary<HotkeyKey, string> KeyNames = BuildKeyNames();
    private static readonly Dictionary<string, HotkeyKey> NamesToKeys = BuildNamesToKeys();

    public KeyChord(HotkeyModifiers modifiers, HotkeyKey key)
    {
        var normalized = NormalizeKey(key);
        if (!IsAllowed(normalized))
        {
            throw new ArgumentException($"Key '{key}' cannot be used as a hotkey.", nameof(key));
        }

        Modifiers = modifiers;
        Key = normalized;
    }

    public HotkeyModifiers Modifiers { get; }

    public HotkeyKey Key { get; }

    /// <summary>True when <paramref name="key"/> is a valid non-modifier hotkey (not Esc, Backspace, or a modifier).</summary>
    public static bool IsAllowed(HotkeyKey key)
    {
        var normalized = NormalizeKey(key);
        return normalized != HotkeyKey.None
            && normalized != HotkeyKey.Escape
            && normalized != HotkeyKey.Backspace
            && !IsModifierKey(normalized);
    }

    /// <summary>Builds a chord from a Windows virtual-key code and modifiers, or null if disallowed.</summary>
    public static KeyChord? TryFromVirtualKey(HotkeyModifiers modifiers, int virtualKey)
    {
        var key = NormalizeKey((HotkeyKey)virtualKey);
        return Enum.IsDefined(key) && IsAllowed(key) ? new KeyChord(modifiers, key) : null;
    }

    /// <summary>Parses a key-chip string such as "Ctrl+Num1" or "Scroll Lock".</summary>
    public static KeyChord Parse(string text) =>
        TryParse(text, out var chord) ? chord : throw new FormatException($"Invalid hotkey '{text}'.");

    /// <summary>Tries to parse a key-chip string such as "Ctrl+Num1" or "Scroll Lock".</summary>
    public static bool TryParse(string? text, out KeyChord chord)
    {
        chord = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (!TryParseModifier(parts[i], out var mod))
            {
                return false;
            }

            modifiers |= mod;
        }

        var keyToken = parts[^1];
        if (!NamesToKeys.TryGetValue(keyToken, out var key) || !IsAllowed(key))
        {
            return false;
        }

        chord = new KeyChord(modifiers, key);
        return true;
    }

    public override string ToString()
    {
        if (Key == HotkeyKey.None)
        {
            return "";
        }

        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Win))
        {
            parts.Add("Win");
        }

        parts.Add(KeyNames.TryGetValue(Key, out var label) ? label : Key.ToString());
        return string.Join('+', parts);
    }

    private static HotkeyKey NormalizeKey(HotkeyKey key) =>
        key == HotkeyKey.Cancel ? HotkeyKey.Pause : key;

    private static bool IsModifierKey(HotkeyKey key) => key is
        HotkeyKey.Shift or HotkeyKey.Control or HotkeyKey.Alt or
        HotkeyKey.LeftWin or HotkeyKey.RightWin or
        HotkeyKey.LeftShift or HotkeyKey.RightShift or
        HotkeyKey.LeftControl or HotkeyKey.RightControl or
        HotkeyKey.LeftAlt or HotkeyKey.RightAlt;

    private static bool TryParseModifier(string token, out HotkeyModifiers modifier)
    {
        modifier = token.ToUpperInvariant() switch
        {
            "CTRL" or "CONTROL" => HotkeyModifiers.Control,
            "ALT" => HotkeyModifiers.Alt,
            "SHIFT" => HotkeyModifiers.Shift,
            "WIN" or "WINDOWS" => HotkeyModifiers.Win,
            _ => HotkeyModifiers.None,
        };
        return modifier != HotkeyModifiers.None;
    }

    private static Dictionary<HotkeyKey, string> BuildKeyNames()
    {
        var map = new Dictionary<HotkeyKey, string>
        {
            [HotkeyKey.Tab] = "Tab",
            [HotkeyKey.Enter] = "Enter",
            [HotkeyKey.Pause] = "Pause",
            [HotkeyKey.CapsLock] = "Caps Lock",
            [HotkeyKey.Space] = "Space",
            [HotkeyKey.PageUp] = "Page Up",
            [HotkeyKey.PageDown] = "Page Down",
            [HotkeyKey.End] = "End",
            [HotkeyKey.Home] = "Home",
            [HotkeyKey.Left] = "Left",
            [HotkeyKey.Up] = "Up",
            [HotkeyKey.Right] = "Right",
            [HotkeyKey.Down] = "Down",
            [HotkeyKey.Insert] = "Insert",
            [HotkeyKey.Delete] = "Delete",
            [HotkeyKey.Multiply] = "Num*",
            [HotkeyKey.Add] = "Num+",
            [HotkeyKey.Subtract] = "Num-",
            [HotkeyKey.Decimal] = "Num.",
            [HotkeyKey.Divide] = "Num/",
            [HotkeyKey.ScrollLock] = "Scroll Lock",
            [HotkeyKey.Semicolon] = ";",
            [HotkeyKey.Equals] = "=",
            [HotkeyKey.Comma] = ",",
            [HotkeyKey.Minus] = "-",
            [HotkeyKey.Period] = ".",
            [HotkeyKey.Slash] = "/",
            [HotkeyKey.Grave] = "`",
            [HotkeyKey.LeftBracket] = "[",
            [HotkeyKey.Backslash] = "\\",
            [HotkeyKey.RightBracket] = "]",
            [HotkeyKey.Quote] = "'",
        };

        for (var i = 0; i <= 9; i++)
        {
            map[HotkeyKey.D0 + i] = i.ToString();
            map[HotkeyKey.Num0 + i] = $"Num{i}";
        }

        for (var i = 0; i < 26; i++)
        {
            map[HotkeyKey.A + i] = ((char)('A' + i)).ToString();
        }

        for (var i = 1; i <= 24; i++)
        {
            map[HotkeyKey.F1 + (i - 1)] = $"F{i}";
        }

        return map;
    }

    private static Dictionary<string, HotkeyKey> BuildNamesToKeys()
    {
        var map = new Dictionary<string, HotkeyKey>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, label) in KeyNames)
        {
            map[label] = key;
            map[key.ToString()] = key;
        }

        map["Scroll"] = HotkeyKey.ScrollLock;
        map["Cancel"] = HotkeyKey.Pause;
        map["Return"] = HotkeyKey.Enter;
        map["Prior"] = HotkeyKey.PageUp;
        map["Next"] = HotkeyKey.PageDown;
        return map;
    }
}
