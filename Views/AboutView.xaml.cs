using System.Diagnostics;
using System.Windows;
using KeySound.Services;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class AboutView : UserControl
{
    private readonly KeySoundController _controller;

    public AboutView(KeySoundController controller)
    {
        _controller = controller;
        InitializeComponent();
        DataDirText.Text = controller.Paths.RootDirectory;
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        _controller.Paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo
        {
            FileName = _controller.Paths.RootDirectory,
            UseShellExecute = true
        });
    }
}
