using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KeySound.Models;
using KeySound.Services;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class SettingsView : UserControl
{
    private readonly KeySoundController _controller;
    private readonly Action _onSettingsChanged;
    private bool _suppressEvents;
    private bool _capturingHotkey;

    public SettingsView(KeySoundController controller, Action onSettingsChanged)
    {
        _controller = controller;
        _onSettingsChanged = onSettingsChanged;
        InitializeComponent();
        RefreshAll();
    }

    public void RefreshAll()
    {
        _suppressEvents = true;
        try
        {
            var s = _controller.Settings;
            GlobalEnabledCheck.IsChecked = s.GlobalEnabled;
            MasterVolumeSlider.Value = s.MasterVolume;
            MasterVolumeLabel.Text = $"{s.MasterVolume:0}%";
            IgnoreRepeatCheck.IsChecked = s.IgnoreKeyRepeat;
            FollowKeyCheck.IsChecked = s.FollowKeyPresses;
            StartWithWindowsCheck.IsChecked = s.StartWithWindows;
            MinimizeToTrayCheck.IsChecked = s.MinimizeToTray;
            CloseToTrayCheck.IsChecked = s.CloseToTray;
            HotkeyDisplayText.Text = _capturingHotkey ? "Press any key combination..." : s.ToggleHotkey.ToDisplayString();
            DataPathText.Text = $"Storage location: {_controller.Paths.RootDirectory}";
            LayoutCombo.SelectedIndex = 0;

            RefreshAudioDevices();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void RefreshAudioDevices()
    {
        var devices = LowLatencyKeyboardAudio.GetOutputDevices();
        OutputDeviceCombo.ItemsSource = devices;

        var selected = devices.FirstOrDefault(d =>
            string.Equals(d.Id, _controller.Settings.OutputDeviceId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            ?? devices.FirstOrDefault();
        OutputDeviceCombo.SelectedItem = selected;
    }

    private void SettingCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressEvents)
        {
            return;
        }

        _controller.UpdateSettings(s =>
        {
            s.GlobalEnabled = GlobalEnabledCheck.IsChecked == true;
            s.IgnoreKeyRepeat = IgnoreRepeatCheck.IsChecked == true;
            s.FollowKeyPresses = FollowKeyCheck.IsChecked == true;
            s.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
            s.MinimizeToTray = MinimizeToTrayCheck.IsChecked == true;
            s.CloseToTray = CloseToTrayCheck.IsChecked == true;
        });

        _onSettingsChanged();
    }

    private void MasterVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents)
        {
            return;
        }

        MasterVolumeLabel.Text = $"{e.NewValue:0}%";
        _controller.SetMasterVolume(e.NewValue);
        _onSettingsChanged();
    }

    private void OutputDeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || OutputDeviceCombo.SelectedItem is not AudioDeviceInfo device)
        {
            return;
        }

        var targetId = string.IsNullOrWhiteSpace(device.Id) ? null : device.Id;
        _controller.UpdateSettings(s => s.OutputDeviceId = targetId, reinitializeAudio: true);
        _onSettingsChanged();
    }

    private void RefreshDevices_Click(object sender, RoutedEventArgs e)
    {
        _suppressEvents = true;
        try
        {
            RefreshAudioDevices();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void LayoutCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || LayoutCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _controller.UpdateSettings(s => s.KeyboardLayout = item.Content?.ToString() ?? "ANSI 104-Key (US)");
    }

    private void CaptureHotkey_Click(object sender, RoutedEventArgs e)
    {
        _capturingHotkey = !_capturingHotkey;
        CaptureHotkeyButton.Content = _capturingHotkey ? "Cancel" : "Change Hotkey";
        HotkeyDisplayText.Text = _capturingHotkey
            ? "Press modifier + key (e.g., Ctrl + Alt + K)..."
            : _controller.Settings.ToggleHotkey.ToDisplayString();
        Focus();
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_capturingHotkey)
        {
            return;
        }

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        if (key == Key.Escape)
        {
            _capturingHotkey = false;
            CaptureHotkeyButton.Content = "Change Hotkey";
            HotkeyDisplayText.Text = _controller.Settings.ToggleHotkey.ToDisplayString();
            return;
        }

        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        var mods = Keyboard.Modifiers;
        var binding = new HotkeyBinding
        {
            Ctrl = mods.HasFlag(ModifierKeys.Control),
            Alt = mods.HasFlag(ModifierKeys.Alt),
            Shift = mods.HasFlag(ModifierKeys.Shift),
            VirtualKey = vk
        };

        _capturingHotkey = false;
        CaptureHotkeyButton.Content = "Change Hotkey";
        _controller.UpdateSettings(s => s.ToggleHotkey = binding);
        HotkeyDisplayText.Text = binding.ToDisplayString();
        _onSettingsChanged();
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        _controller.Paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo
        {
            FileName = _controller.Paths.RootDirectory,
            UseShellExecute = true
        });
    }

    private void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        var confirm = System.Windows.MessageBox.Show(
            Window.GetWindow(this),
            "Reset all application settings (volume, hotkey, tray, startup, and audio output device) to their default values? Your profiles and sound library will be kept.",
            "Reset Settings",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        _controller.ResetSettings();
        RefreshAll();
        _onSettingsChanged();
    }
}
