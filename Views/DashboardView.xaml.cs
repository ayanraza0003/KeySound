using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KeySound.Models;
using KeySound.Services;
using Color = System.Windows.Media.Color;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class DashboardView : UserControl
{
    private readonly KeySoundController _controller;
    private readonly Action<string> _navigate;
    private bool _suppressEvents;

    public DashboardView(KeySoundController controller, Action<string> navigate)
    {
        _controller = controller;
        _navigate = navigate;
        InitializeComponent();
        RefreshAll();
    }

    public void RefreshAll()
    {
        _suppressEvents = true;
        try
        {
            var enabled = _controller.Settings.GlobalEnabled;
            GlobalStateText.Text = enabled ? "Enabled" : "Muted";
            GlobalStateText.Foreground = new SolidColorBrush(enabled ? Color.FromRgb(77, 225, 139) : Color.FromRgb(255, 178, 80));
            ToggleGlobalButton.Content = enabled ? "Mute Sounds" : "Enable Sounds";
            HotkeyHintText.Text = $"Hotkey: {_controller.Settings.ToggleHotkey.ToDisplayString()}";

            ProfileNameText.Text = _controller.ActiveProfile.Name;
            var customCount = _controller.ActiveProfile.KeyAssignments.Count;
            CustomKeysCountText.Text = customCount == 1 ? "1 custom key" : $"{customCount} custom keys";

            var totalSounds = _controller.Sounds.Count;
            var importedCount = _controller.Sounds.Count(s => !s.IsBuiltIn);
            SoundCountText.Text = totalSounds == 1 ? "1 Sound" : $"{totalSounds} Sounds";
            ImportedCountText.Text = importedCount == 1 ? "1 imported file" : $"{importedCount} imported files";

            PressCountText.Text = _controller.SessionKeyPressCount.ToString("N0");

            MasterVolumeSlider.Value = _controller.Settings.MasterVolume;
            MasterVolumeValueText.Text = $"{_controller.Settings.MasterVolume:0}%";

            ProfileCombo.ItemsSource = _controller.Profiles.ToList();
            ProfileCombo.SelectedItem = _controller.Profiles.FirstOrDefault(p => p.Id == _controller.ActiveProfile.Id);

            if (!enabled)
            {
                ListenerStatusText.Text = "Paused (Hook Uninstalled while Muted)";
                ListenerStatusText.Foreground = new SolidColorBrush(Color.FromRgb(255, 178, 80));

                AudioStatusText.Text = "Idle (Audio Stream Stopped while Muted)";
                AudioStatusText.Foreground = new SolidColorBrush(Color.FromRgb(255, 178, 80));
            }
            else
            {
                ListenerStatusText.Text = _controller.IsListenerActive
                    ? "Active (Global Low-Level Hook)"
                    : $"Unavailable: {_controller.ListenerError ?? "Not started"}";
                ListenerStatusText.Foreground = new SolidColorBrush(_controller.IsListenerActive
                    ? Color.FromRgb(77, 225, 139)
                    : Color.FromRgb(255, 178, 80));

                AudioStatusText.Text = _controller.IsAudioAvailable
                    ? "Ready (WASAPI Event-Driven Mixer)"
                    : $"Unavailable: {_controller.AudioError ?? "No output device"}";
                AudioStatusText.Foreground = new SolidColorBrush(_controller.IsAudioAvailable
                    ? Color.FromRgb(77, 225, 139)
                    : Color.FromRgb(255, 178, 80));
            }
            AudioDeviceText.Text = _controller.AudioDeviceName;
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    public void UpdateTriggerCount() =>
        PressCountText.Text = _controller.SessionKeyPressCount.ToString("N0");

    private void ToggleGlobal_Click(object sender, RoutedEventArgs e)
    {
        _controller.ToggleGlobalEnabled();
        RefreshAll();
    }

    private void MasterVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents)
        {
            return;
        }

        MasterVolumeValueText.Text = $"{e.NewValue:0}%";
        _controller.SetMasterVolume(e.NewValue);
    }

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || ProfileCombo.SelectedItem is not KeyboardProfile profile)
        {
            return;
        }

        _controller.SelectProfile(profile.Id);
        RefreshAll();
    }

    private void OpenKeyboard_Click(object sender, RoutedEventArgs e) => _navigate("Keyboard");
    private void OpenSounds_Click(object sender, RoutedEventArgs e) => _navigate("Sounds");
    private void OpenProfiles_Click(object sender, RoutedEventArgs e) => _navigate("Profiles");
}
