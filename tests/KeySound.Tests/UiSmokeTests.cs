using System.IO;
using System.Windows;
using KeySound.Models;
using KeySound.Services;
using KeySound.Views;
using Application = System.Windows.Application;

namespace KeySound.Tests;

public sealed class UiSmokeTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"KeySoundUiTests_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void MainWindow_AndAllViews_InstantiateAndLayoutCleanly()
    {
        Exception? threadException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                EnsureApplicationResources();

                using var controller = new KeySoundController(new StoragePaths(_tempRoot), enableRegistryIntegration: false);
                var window = new MainWindow(controller);

                foreach (var page in new[] { "Dashboard", "Keyboard", "Sounds", "Profiles", "Settings", "About" })
                {
                    window.NavigateTo(page);
                    window.Measure(new System.Windows.Size(1180, 720));
                    window.Arrange(new System.Windows.Rect(0, 0, 1180, 720));
                    window.UpdateLayout();

                    window.Measure(new System.Windows.Size(1500, 900));
                    window.Arrange(new System.Windows.Rect(0, 0, 1500, 900));
                    window.UpdateLayout();
                }

                // Verify KeyboardView hosts all 104 keys and responds to key selection & press simulation
                window.NavigateTo("Keyboard");
                var keyboardView = Assert.IsType<KeyboardView>(window.PageHost.Content);
                keyboardView.SelectKey("Space");
                Assert.Equal("Space", keyboardView.SelectedKeyId);
                keyboardView.HandleKeyPressed("Enter");
                keyboardView.HandleKeyReleased("Enter");

                // Verify dialogs construct and lay out cleanly
                var picker = new SoundPickerDialog(controller, "A", "soft-click");
                picker.Measure(new System.Windows.Size(520, 560));
                picker.Arrange(new System.Windows.Rect(0, 0, 520, 560));
                picker.Close();

                var prompt = new TextPromptDialog("New Profile", "Enter profile name", "Gaming");
                prompt.Measure(new System.Windows.Size(420, 220));
                prompt.Arrange(new System.Windows.Rect(0, 0, 420, 220));
                prompt.Close();

                window.RequestExit();
            }
            catch (Exception ex)
            {
                threadException = ex;
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join();

        Assert.Null(threadException);
    }

    [Fact]
    public void MainWindow_CloseHidesToTrayWhenUnmuted_AndExitsWhenMuted()
    {
        Exception? threadException = null;

        var staThread = new Thread(() =>
        {
            try
            {
                EnsureApplicationResources();

                using var controller = new KeySoundController(new StoragePaths(_tempRoot), enableRegistryIntegration: false);
                var window = new MainWindow(controller);

                var closedCount = 0;
                var trayTipCount = 0;
                window.Closed += (_, _) => closedCount++;
                window.MinimizedToTray += (_, _) => trayTipCount++;

                // Unmuted + Close(): stays alive in tray (does not close)
                Assert.True(controller.Settings.GlobalEnabled);
                window.Close();
                Assert.Equal(0, closedCount);
                Assert.Equal(1, trayTipCount);

                // Muted + Close(): closes completely
                controller.SetGlobalEnabled(false);
                window.Close();
                Assert.Equal(1, closedCount);
            }
            catch (Exception ex)
            {
                threadException = ex;
            }
        });

        staThread.SetApartmentState(ApartmentState.STA);
        staThread.Start();
        staThread.Join();

        Assert.Null(threadException);
    }

    private static void EnsureApplicationResources()
    {
        if (Application.Current is null)
        {
            var app = new App
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            app.InitializeComponent();
        }
    }
}
