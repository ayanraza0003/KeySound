using System.Threading;
using System.Windows;
using KeySound.Services;
using Application = System.Windows.Application;

namespace KeySound;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\KeySound_SingleInstance_Mutex";
    private const string ShowWindowEventName = @"Local\KeySound_ShowWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private RegisteredWaitHandle? _showWindowWaitHandle;
    private KeySoundController? _controller;
    private TrayIconService? _trayService;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            SignalExistingInstance();
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown(0);
            return;
        }

        try
        {
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
            _showWindowWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _showWindowEvent,
                (_, _) => Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray()),
                state: null,
                millisecondsTimeOutInterval: -1,
                executeOnlyOnce: false);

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

    private static void SignalExistingInstance()
    {
        try
        {
            using var existingEvent = EventWaitHandle.OpenExisting(ShowWindowEventName);
            existingEvent.Set();
        }
        catch
        {
            // Existing instance may still be starting up or shutting down.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWindowWaitHandle?.Unregister(null);
        _showWindowEvent?.Dispose();
        _trayService?.Dispose();
        _controller?.Dispose();

        if (_instanceMutex is not null)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released.
            }

            _instanceMutex.Dispose();
        }

        base.OnExit(e);
    }
}
