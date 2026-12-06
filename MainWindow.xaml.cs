using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using KeySound.Services;
using KeySound.Views;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;

namespace KeySound;

public partial class MainWindow : Window
{
    private static readonly Brush ActiveNavBackground = new SolidColorBrush(Color.FromRgb(48, 42, 82));
    private static readonly Brush InactiveNavForeground = new SolidColorBrush(Color.FromRgb(185, 192, 208));

    private readonly KeySoundController _controller;
    private readonly DashboardView _dashboardView;
    private readonly KeyboardView _keyboardView;
    private readonly SoundsView _soundsView;
    private readonly ProfilesView _profilesView;
    private readonly SettingsView _settingsView;
    private readonly AboutView _aboutView;

    private string _currentPage = "Keyboard";
    private bool _allowExit;
    private bool _shownTrayTip;

    public MainWindow(KeySoundController controller)
    {
        _controller = controller;
        InitializeComponent();

        _keyboardView = new KeyboardView(_controller);
        _dashboardView = new DashboardView(_controller, NavigateTo);
        _soundsView = new SoundsView(_controller, () => _keyboardView.SelectedKeyId, RefreshAllViews);
        _profilesView = new ProfilesView(_controller, RefreshAllViews);
        _settingsView = new SettingsView(_controller, RefreshAllViews);
        _aboutView = new AboutView(_controller);

        _controller.StateChanged += OnControllerStateChanged;
        _controller.KeyPressed += OnControllerKeyPressed;
        _controller.KeyReleased += OnControllerKeyReleased;

        StateChanged += OnWindowStateChanged;
        Closing += OnWindowClosing;

        NavigateTo("Keyboard");
        RefreshHeaderAndSidebar();
    }

    public event EventHandler? MinimizedToTray;

    public void RequestExit()
    {
        _allowExit = true;
        Close();
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    public void NavigateTo(string pageName)
    {
        _currentPage = pageName;
        PageHost.Content = pageName switch
        {
            "Dashboard" => _dashboardView,
            "Keyboard" => _keyboardView,
            "Sounds" => _soundsView,
            "Profiles" => _profilesView,
            "Settings" => _settingsView,
            "About" => _aboutView,
            _ => _keyboardView
        };

        (PageTitleText.Text, PageSubtitleText.Text) = pageName switch
        {
            "Dashboard" => ("Dashboard", "Overview of engine health, active profile, and quick controls."),
            "Keyboard" => ("Keyboard Studio", "Click any key to assign custom sounds and individual volume levels."),
            "Sounds" => ("Sound Library", "Import, preview, and manage your collection of audio files."),
            "Profiles" => ("Profiles", "Create, switch, duplicate, and share complete keyboard sound setups."),
            "Settings" => ("Settings", "Configure audio output, hotkeys, system tray behavior, and startup."),
            "About" => ("About KeySound", "Application architecture, privacy details, and local storage info."),
            _ => ("Keyboard Studio", "Click any key to assign custom sounds and individual volume levels.")
        };

        UpdateSidebarButtonStyle(NavDashboard, pageName == "Dashboard");
        UpdateSidebarButtonStyle(NavKeyboard, pageName == "Keyboard");
        UpdateSidebarButtonStyle(NavSounds, pageName == "Sounds");
        UpdateSidebarButtonStyle(NavProfiles, pageName == "Profiles");
        UpdateSidebarButtonStyle(NavSettings, pageName == "Settings");
        UpdateSidebarButtonStyle(NavAbout, pageName == "About");

        RefreshCurrentPage();
    }

    private static void UpdateSidebarButtonStyle(Button button, bool isActive)
    {
        button.Background = isActive ? ActiveNavBackground : System.Windows.Media.Brushes.Transparent;
        button.Foreground = isActive ? System.Windows.Media.Brushes.White : InactiveNavForeground;
    }

    private void RefreshAllViews()
    {
        RefreshHeaderAndSidebar();
        _dashboardView.RefreshAll();
        _keyboardView.RefreshAll();
        _soundsView.RefreshAll();
        _profilesView.RefreshAll();
        _settingsView.RefreshAll();
    }

    private void RefreshCurrentPage()
    {
        RefreshHeaderAndSidebar();
        switch (_currentPage)
        {
            case "Dashboard": _dashboardView.RefreshAll(); break;
            case "Keyboard": _keyboardView.RefreshAll(); break;
            case "Sounds": _soundsView.RefreshAll(); break;
            case "Profiles": _profilesView.RefreshAll(); break;
            case "Settings": _settingsView.RefreshAll(); break;
        }
    }

    private void RefreshHeaderAndSidebar()
    {
        SidebarProfileText.Text = _controller.ActiveProfile.Name;
        SidebarHotkeyText.Text = _controller.Settings.ToggleHotkey.ToDisplayString();

        var enabled = _controller.Settings.GlobalEnabled;
        GlobalToggleButton.Content = enabled ? "Sounds: ON" : "Sounds: MUTED";
        GlobalToggleButton.Foreground = enabled
            ? System.Windows.Media.Brushes.White
            : new SolidColorBrush(Color.FromRgb(255, 178, 80));

        if (!_controller.IsListenerActive)
        {
            ListenerIndicator.Text = "Listener Unavailable";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(255, 178, 80));
            StatusBadge.Background = new SolidColorBrush(Color.FromRgb(56, 40, 22));
            StatusBadge.ToolTip = _controller.ListenerError;
        }
        else if (!_controller.IsAudioAvailable)
        {
            ListenerIndicator.Text = "Audio Unavailable";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(255, 178, 80));
            StatusBadge.Background = new SolidColorBrush(Color.FromRgb(56, 40, 22));
            StatusBadge.ToolTip = _controller.AudioError;
        }
        else if (!enabled)
        {
            ListenerIndicator.Text = "Muted";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(255, 178, 80));
            StatusBadge.Background = new SolidColorBrush(Color.FromRgb(52, 42, 24));
            StatusBadge.ToolTip = "Press your global hotkey or click Sounds: MUTED to re-enable.";
        }
        else
        {
            ListenerIndicator.Text = "Listener Active";
            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(77, 225, 139));
            StatusBadge.Background = new SolidColorBrush(Color.FromRgb(27, 52, 43));
            StatusBadge.ToolTip = $"Output: {_controller.AudioDeviceName}";
        }
    }

    private void OnControllerStateChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.HasShutdownStarted)
        {
            Dispatcher.BeginInvoke(RefreshAllViews);
        }
    }

    private void OnControllerKeyPressed(object? sender, string keyId)
    {
        if (!Dispatcher.HasShutdownStarted)
        {
            Dispatcher.BeginInvoke(() =>
            {
                _keyboardView.HandleKeyPressed(keyId);
                if (_currentPage == "Dashboard")
                {
                    _dashboardView.UpdateTriggerCount();
                }
            });
        }
    }

    private void OnControllerKeyReleased(object? sender, string keyId)
    {
        if (!Dispatcher.HasShutdownStarted)
        {
            Dispatcher.BeginInvoke(() => _keyboardView.HandleKeyReleased(keyId));
        }
    }

    private void NavButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string page })
        {
            NavigateTo(page);
        }
    }

    private void GlobalToggleButton_Click(object sender, RoutedEventArgs e) =>
        _controller.ToggleGlobalEnabled();

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _controller.Settings.MinimizeToTray)
        {
            Hide();
            if (!_shownTrayTip)
            {
                _shownTrayTip = true;
                MinimizedToTray?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowExit && _controller.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            if (!_shownTrayTip)
            {
                _shownTrayTip = true;
                MinimizedToTray?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        _controller.StateChanged -= OnControllerStateChanged;
        _controller.KeyPressed -= OnControllerKeyPressed;
        _controller.KeyReleased -= OnControllerKeyReleased;
    }
}
