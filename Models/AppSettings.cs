namespace KeySound.Models;

public sealed class AppSettings
{
    public double MasterVolume { get; set; } = 80;
    public bool GlobalEnabled { get; set; } = true;
    public string? OutputDeviceId { get; set; }
    public HotkeyBinding ToggleHotkey { get; set; } = new() { Ctrl = true, Alt = true, Shift = false, VirtualKey = 0x4B }; // Ctrl + Alt + K
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool IgnoreKeyRepeat { get; set; } = true;
    public bool FollowKeyPresses { get; set; }
    public string ActiveProfileId { get; set; } = "default";
    public string KeyboardLayout { get; set; } = "ANSI 104-Key (US)";

    public AppSettings Clone() => new()
    {
        MasterVolume = MasterVolume,
        GlobalEnabled = GlobalEnabled,
        OutputDeviceId = OutputDeviceId,
        ToggleHotkey = ToggleHotkey.Clone(),
        MinimizeToTray = MinimizeToTray,
        CloseToTray = CloseToTray,
        StartWithWindows = StartWithWindows,
        IgnoreKeyRepeat = IgnoreKeyRepeat,
        FollowKeyPresses = FollowKeyPresses,
        ActiveProfileId = ActiveProfileId,
        KeyboardLayout = KeyboardLayout
    };
}

public sealed class HotkeyBinding
{
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public uint VirtualKey { get; set; }

    public HotkeyBinding Clone() => new()
    {
        Ctrl = Ctrl,
        Alt = Alt,
        Shift = Shift,
        VirtualKey = VirtualKey
    };

    public string ToDisplayString()
    {
        var parts = new List<string>(4);
        if (Ctrl) parts.Add("Ctrl");
        if (Alt) parts.Add("Alt");
        if (Shift) parts.Add("Shift");
        parts.Add(KeyCatalog.FormatVirtualKeyName(VirtualKey));
        return string.Join(" + ", parts);
    }

    public bool Matches(bool ctrlDown, bool altDown, bool shiftDown, uint virtualKey) =>
        VirtualKey != 0 &&
        Ctrl == ctrlDown &&
        Alt == altDown &&
        Shift == shiftDown &&
        VirtualKey == virtualKey;
}
