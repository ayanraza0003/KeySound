namespace KeySound.Models;

public static class KeyCatalog
{
    private const uint LlkfExtended = 0x01;

    public static IReadOnlyList<KeyDefinition> AllKeys { get; }
    private static readonly Dictionary<string, KeyDefinition> ById;
    private static readonly Dictionary<(uint VirtualKey, bool IsExtended), string> PhysicalLookup;
    private static readonly Dictionary<uint, string> FallbackVirtualKeyLookup;

    static KeyCatalog()
    {
        var keys = new List<KeyDefinition>(110);

        // Main Block — Row 0 (Function row): 1 + 1.0(gap) + 4 + 0.5(gap) + 4 + 0.5(gap) + 4 = 15.0u
        keys.Add(M("Esc", "Esc", "Escape", 0x1B, 0, 0, 1.0));
        keys.Add(M("F1", "F1", "F1", 0x70, 0, 1, 1.0));
        keys.Add(M("F2", "F2", "F2", 0x71, 0, 2, 1.0));
        keys.Add(M("F3", "F3", "F3", 0x72, 0, 3, 1.0));
        keys.Add(M("F4", "F4", "F4", 0x73, 0, 4, 1.0));
        keys.Add(M("F5", "F5", "F5", 0x74, 0, 5, 1.0));
        keys.Add(M("F6", "F6", "F6", 0x75, 0, 6, 1.0));
        keys.Add(M("F7", "F7", "F7", 0x76, 0, 7, 1.0));
        keys.Add(M("F8", "F8", "F8", 0x77, 0, 8, 1.0));
        keys.Add(M("F9", "F9", "F9", 0x78, 0, 9, 1.0));
        keys.Add(M("F10", "F10", "F10", 0x79, 0, 10, 1.0));
        keys.Add(M("F11", "F11", "F11", 0x7A, 0, 11, 1.0));
        keys.Add(M("F12", "F12", "F12", 0x7B, 0, 12, 1.0));

        // Main Block — Row 1 (Number row): 13*1 + 2 = 15.0u
        keys.Add(M("OemTilde", "~\n`", "Tilde / Backtick (~ `)", 0xC0, 1, 0, 1.0));
        keys.Add(M("D1", "!\n1", "1", 0x31, 1, 1, 1.0));
        keys.Add(M("D2", "@\n2", "2", 0x32, 1, 2, 1.0));
        keys.Add(M("D3", "#\n3", "3", 0x33, 1, 3, 1.0));
        keys.Add(M("D4", "$\n4", "4", 0x34, 1, 4, 1.0));
        keys.Add(M("D5", "%\n5", "5", 0x35, 1, 5, 1.0));
        keys.Add(M("D6", "^\n6", "6", 0x36, 1, 6, 1.0));
        keys.Add(M("D7", "&\n7", "7", 0x37, 1, 7, 1.0));
        keys.Add(M("D8", "*\n8", "8", 0x38, 1, 8, 1.0));
        keys.Add(M("D9", "(\n9", "9", 0x39, 1, 9, 1.0));
        keys.Add(M("D0", ")\n0", "0", 0x30, 1, 10, 1.0));
        keys.Add(M("OemMinus", "_\n-", "Minus (- _)", 0xBD, 1, 11, 1.0));
        keys.Add(M("OemPlus", "+\n=", "Equals (= +)", 0xBB, 1, 12, 1.0));
        keys.Add(M("Backspace", "Backspace", "Backspace", 0x08, 1, 13, 2.0));

        // Main Block — Row 2 (QWERTY): 1.5 + 12*1 + 1.5 = 15.0u
        keys.Add(M("Tab", "Tab", "Tab", 0x09, 2, 0, 1.5));
        keys.Add(M("Q", "Q", "Q", 0x51, 2, 1, 1.0));
        keys.Add(M("W", "W", "W", 0x57, 2, 2, 1.0));
        keys.Add(M("E", "E", "E", 0x45, 2, 3, 1.0));
        keys.Add(M("R", "R", "R", 0x52, 2, 4, 1.0));
        keys.Add(M("T", "T", "T", 0x54, 2, 5, 1.0));
        keys.Add(M("Y", "Y", "Y", 0x59, 2, 6, 1.0));
        keys.Add(M("U", "U", "U", 0x55, 2, 7, 1.0));
        keys.Add(M("I", "I", "I", 0x49, 2, 8, 1.0));
        keys.Add(M("O", "O", "O", 0x4F, 2, 9, 1.0));
        keys.Add(M("P", "P", "P", 0x50, 2, 10, 1.0));
        keys.Add(M("OemOpenBrackets", "{\n[", "Open Bracket ([ {)", 0xDB, 2, 11, 1.0));
        keys.Add(M("OemCloseBrackets", "}\n]", "Close Bracket (] })", 0xDD, 2, 12, 1.0));
        keys.Add(M("OemPipe", "|\n\\", "Backslash (\\ |)", 0xDC, 2, 13, 1.5));

        // Main Block — Row 3 (Home row): 1.75 + 11*1 + 2.25 = 15.0u
        keys.Add(M("CapsLock", "Caps Lock", "Caps Lock", 0x14, 3, 0, 1.75));
        keys.Add(M("A", "A", "A", 0x41, 3, 1, 1.0));
        keys.Add(M("S", "S", "S", 0x53, 3, 2, 1.0));
        keys.Add(M("D", "D", "D", 0x44, 3, 3, 1.0));
        keys.Add(M("F", "F", "F", 0x46, 3, 4, 1.0));
        keys.Add(M("G", "G", "G", 0x47, 3, 5, 1.0));
        keys.Add(M("H", "H", "H", 0x48, 3, 6, 1.0));
        keys.Add(M("J", "J", "J", 0x4A, 3, 7, 1.0));
        keys.Add(M("K", "K", "K", 0x4B, 3, 8, 1.0));
        keys.Add(M("L", "L", "L", 0x4C, 3, 9, 1.0));
        keys.Add(M("OemSemicolon", ":\n;", "Semicolon (; :)", 0xBA, 3, 10, 1.0));
        keys.Add(M("OemQuotes", "\"\n'", "Quote (' \")", 0xDE, 3, 11, 1.0));
        keys.Add(M("Enter", "Enter", "Enter", 0x0D, 3, 12, 2.25));

        // Main Block — Row 4 (Bottom alpha row): 2.25 + 10*1 + 2.75 = 15.0u
        keys.Add(M("LeftShift", "Shift", "Left Shift", 0xA0, 4, 0, 2.25));
        keys.Add(M("Z", "Z", "Z", 0x5A, 4, 1, 1.0));
        keys.Add(M("X", "X", "X", 0x58, 4, 2, 1.0));
        keys.Add(M("C", "C", "C", 0x43, 4, 3, 1.0));
        keys.Add(M("V", "V", "V", 0x56, 4, 4, 1.0));
        keys.Add(M("B", "B", "B", 0x42, 4, 5, 1.0));
        keys.Add(M("N", "N", "N", 0x4E, 4, 6, 1.0));
        keys.Add(M("M", "M", "M", 0x4D, 4, 7, 1.0));
        keys.Add(M("OemComma", "<\n,", "Comma (, <)", 0xBC, 4, 8, 1.0));
        keys.Add(M("OemPeriod", ">\n.", "Period (. >)", 0xBE, 4, 9, 1.0));
        keys.Add(M("OemSlash", "?\n/", "Slash (/ ?)", 0xBF, 4, 10, 1.0));
        keys.Add(M("RightShift", "Shift", "Right Shift", 0xA1, 4, 11, 2.75, isExtended: true));

        // Main Block — Row 5 (Modifiers & Spacebar): 1.25*3 + 6.25 + 1.25*4 = 15.0u
        keys.Add(M("LeftCtrl", "Ctrl", "Left Ctrl", 0xA2, 5, 0, 1.25));
        keys.Add(M("LeftWin", "Win", "Left Windows", 0x5B, 5, 1, 1.25, isExtended: true));
        keys.Add(M("LeftAlt", "Alt", "Left Alt", 0xA4, 5, 2, 1.25));
        keys.Add(M("Space", "Space", "Spacebar", 0x20, 5, 3, 6.25));
        keys.Add(M("RightAlt", "Alt", "Right Alt", 0xA5, 5, 4, 1.25, isExtended: true));
        keys.Add(M("RightWin", "Win", "Right Windows", 0x5C, 5, 5, 1.25, isExtended: true));
        keys.Add(M("Apps", "Menu", "Menu / Apps", 0x5D, 5, 6, 1.25, isExtended: true));
        keys.Add(M("RightCtrl", "Ctrl", "Right Ctrl", 0xA3, 5, 7, 1.25, isExtended: true));

        // Navigation Cluster
        keys.Add(N("PrintScreen", "PrtSc", "Print Screen", 0x2C, 0, 0, isExtended: true));
        keys.Add(N("ScrollLock", "Scroll", "Scroll Lock", 0x91, 0, 1));
        keys.Add(N("Pause", "Pause", "Pause / Break", 0x13, 0, 2));

        keys.Add(N("Insert", "Ins", "Insert", 0x2D, 1, 0, isExtended: true));
        keys.Add(N("Home", "Home", "Home", 0x24, 1, 1, isExtended: true));
        keys.Add(N("PageUp", "PgUp", "Page Up", 0x21, 1, 2, isExtended: true));

        keys.Add(N("Delete", "Del", "Delete", 0x2E, 2, 0, isExtended: true));
        keys.Add(N("End", "End", "End", 0x23, 2, 1, isExtended: true));
        keys.Add(N("PageDown", "PgDn", "Page Down", 0x22, 2, 2, isExtended: true));

        keys.Add(N("ArrowUp", "↑", "Up Arrow", 0x26, 4, 1, isExtended: true));
        keys.Add(N("ArrowLeft", "←", "Left Arrow", 0x25, 5, 0, isExtended: true));
        keys.Add(N("ArrowDown", "↓", "Down Arrow", 0x28, 5, 1, isExtended: true));
        keys.Add(N("ArrowRight", "→", "Right Arrow", 0x27, 5, 2, isExtended: true));

        // Numeric Keypad
        keys.Add(P("NumLock", "Num", "Num Lock", 0x90, 1, 0, isExtended: true));
        keys.Add(P("NumpadDivide", "/", "Numpad /", 0x6F, 1, 1, isExtended: true));
        keys.Add(P("NumpadMultiply", "*", "Numpad *", 0x6A, 1, 2));
        keys.Add(P("NumpadSubtract", "-", "Numpad -", 0x6D, 1, 3));

        keys.Add(P("Numpad7", "7", "Numpad 7", 0x67, 2, 0));
        keys.Add(P("Numpad8", "8", "Numpad 8", 0x68, 2, 1));
        keys.Add(P("Numpad9", "9", "Numpad 9", 0x69, 2, 2));
        keys.Add(P("NumpadAdd", "+", "Numpad +", 0x6B, 2, 3, rowSpan: 2));

        keys.Add(P("Numpad4", "4", "Numpad 4", 0x64, 3, 0));
        keys.Add(P("Numpad5", "5", "Numpad 5", 0x65, 3, 1));
        keys.Add(P("Numpad6", "6", "Numpad 6", 0x66, 3, 2));

        keys.Add(P("Numpad1", "1", "Numpad 1", 0x61, 4, 0));
        keys.Add(P("Numpad2", "2", "Numpad 2", 0x62, 4, 1));
        keys.Add(P("Numpad3", "3", "Numpad 3", 0x63, 4, 2));
        keys.Add(P("NumpadEnter", "Enter", "Numpad Enter", 0x0D, 4, 3, rowSpan: 2, isExtended: true));

        keys.Add(P("Numpad0", "0", "Numpad 0", 0x60, 5, 0, columnSpan: 2));
        keys.Add(P("NumpadDecimal", ".", "Numpad .", 0x6E, 5, 2));

        AllKeys = keys;
        ById = keys.ToDictionary(k => k.KeyId, StringComparer.OrdinalIgnoreCase);

        PhysicalLookup = new Dictionary<(uint VirtualKey, bool IsExtended), string>();
        FallbackVirtualKeyLookup = new Dictionary<uint, string>();
        foreach (var key in keys)
        {
            PhysicalLookup[(key.VirtualKey, key.IsExtended)] = key.KeyId;
            FallbackVirtualKeyLookup.TryAdd(key.VirtualKey, key.KeyId);
        }

        // Additional physical mappings for Windows low-level hook edge cases:
        // Generic modifier VKs & NumLock-off numpad VKs (same VK, non-extended)
        PhysicalLookup[(0x10, false)] = "LeftShift";
        PhysicalLookup[(0x10, true)] = "RightShift";
        PhysicalLookup[(0xA1, false)] = "RightShift"; // Some drivers report VK_RSHIFT without extended flag
        PhysicalLookup[(0x11, false)] = "LeftCtrl";
        PhysicalLookup[(0x11, true)] = "RightCtrl";
        PhysicalLookup[(0x12, false)] = "LeftAlt";
        PhysicalLookup[(0x12, true)] = "RightAlt";
        PhysicalLookup[(0x90, false)] = "NumLock";
        PhysicalLookup[(0x2C, false)] = "PrintScreen";

        // Numpad keys when NumLock is OFF report nav/arrow VKs without LLKHF_EXTENDED
        PhysicalLookup[(0x2D, false)] = "Numpad0";
        PhysicalLookup[(0x2E, false)] = "NumpadDecimal";
        PhysicalLookup[(0x23, false)] = "Numpad1";
        PhysicalLookup[(0x28, false)] = "Numpad2";
        PhysicalLookup[(0x22, false)] = "Numpad3";
        PhysicalLookup[(0x25, false)] = "Numpad4";
        PhysicalLookup[(0x0C, false)] = "Numpad5"; // VK_CLEAR
        PhysicalLookup[(0x27, false)] = "Numpad6";
        PhysicalLookup[(0x24, false)] = "Numpad7";
        PhysicalLookup[(0x26, false)] = "Numpad8";
        PhysicalLookup[(0x21, false)] = "Numpad9";
    }

    public static KeyDefinition? GetById(string? keyId) =>
        keyId is not null && ById.TryGetValue(keyId, out var key) ? key : null;

    public static string? ResolveKeyId(uint virtualKeyCode, uint scanCode, uint flags)
    {
        var isExtended = (flags & LlkfExtended) != 0;

        // Right Shift uses scan code 0x36 even when some virtual machines omit LLKHF_EXTENDED.
        if (virtualKeyCode == 0xA1 || (virtualKeyCode == 0x10 && scanCode == 0x36))
        {
            return "RightShift";
        }

        if (PhysicalLookup.TryGetValue((virtualKeyCode, isExtended), out var exactId))
        {
            return exactId;
        }

        return FallbackVirtualKeyLookup.TryGetValue(virtualKeyCode, out var fallbackId)
            ? fallbackId
            : null;
    }

    public static string FormatVirtualKeyName(uint virtualKey)
    {
        if (FallbackVirtualKeyLookup.TryGetValue(virtualKey, out var keyId) && ById.TryGetValue(keyId, out var def))
        {
            return def.DisplayName;
        }

        return $"VK 0x{virtualKey:X2}";
    }

    private static KeyDefinition M(string id, string label, string displayName, uint vk, int row, int col, double units, bool isExtended = false) =>
        new(id, label, displayName, vk, isExtended, KeySection.Main, row, col, units);

    private static KeyDefinition N(string id, string label, string displayName, uint vk, int row, int col, bool isExtended = false) =>
        new(id, label, displayName, vk, isExtended, KeySection.Navigation, row, col, 1.0, 1, 1);

    private static KeyDefinition P(string id, string label, string displayName, uint vk, int row, int col, int columnSpan = 1, int rowSpan = 1, bool isExtended = false) =>
        new(id, label, displayName, vk, isExtended, KeySection.Numpad, row, col, 1.0, columnSpan, rowSpan);
}
