using System.Windows;
using KeySound.Services;
using Application = System.Windows.Application;

namespace KeySound;

public partial class App : Application
{
    private KeySoundController? _controller;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            _controller = new KeySoundController();
            _mainWindow = new MainWindow(_controller);
            MainWindow = _mainWindow;

            _trayService = new TrayIconService();
            _trayService.UpdateState(_controller.Settings.GlobalEnabled, _controller.ActiveProfile.Name);
            _trayService.ShowWindowRequested += (_, _) => Dispatcher.BeginInvoke(() => _mainWindow.RestoreFromTray());
            _trayService.ToggleSoundsRequested += (_, _) => Dispatcher.BeginInvoke(() => _controller.ToggleGlobalEnabled());
            _trayService.ExitRequested += (_, _) => Dispatcher.BeginInvoke(() => _mainWindow.RequestExit());

            _mainWindow.MinimizedToTray += (_, _) => _trayService.ShowMinimizedNotification();
            _controller.StateChanged += (_, _) =>
            {
                if (!Dispatcher.HasShutdownStarted && _trayService is not null && _controller is not null)
                {
                    Dispatcher.BeginInvoke(() => _trayService.UpdateState(_controller.Settings.GlobalEnabled, _controller.ActiveProfile.Name));
                }
            };

            var startMinimized = e.Args.Any(arg => string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));
            if (!startMinimized)
            {
                _mainWindow.Show();
            }

            _ = Task.Run(() => _controller.StartEngines());
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(
                exception.ToString(),
                "KeySound startup error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayService?.Dispose();
        _controller?.Dispose();
        base.OnExit(e);
    }
}
