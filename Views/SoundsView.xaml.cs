using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using KeySound.Models;
using KeySound.Services;
using Button = System.Windows.Controls.Button;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class SoundsView : UserControl
{
    private readonly KeySoundController _controller;
    private readonly Func<string> _getSelectedKeyId;
    private readonly Action _onLibraryOrAssignmentChanged;

    public SoundsView(
        KeySoundController controller,
        Func<string> getSelectedKeyId,
        Action onLibraryOrAssignmentChanged)
    {
        _controller = controller;
        _getSelectedKeyId = getSelectedKeyId;
        _onLibraryOrAssignmentChanged = onLibraryOrAssignmentChanged;
        InitializeComponent();
        RefreshAll();
    }

    public void RefreshAll()
    {
        var keyId = _getSelectedKeyId();
        var def = KeyCatalog.GetById(keyId);
        SelectedKeyHintText.Text = $"Target key: {def?.DisplayName ?? keyId}";

        var rows = _controller.SearchSounds(SearchBox.Text)
            .Select(s => new SoundRow(
                s.Id,
                s.Name,
                s.FileName,
                s.DurationDisplay,
                s.IsBuiltIn ? "Built-in starter sound" : "Imported audio file",
                !s.IsBuiltIn))
            .ToList();

        SoundsList.ItemsSource = rows;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshAll();

    private void AddSound_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Audio Files",
            Multiselect = true,
            Filter = "Audio Files (*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff)|*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        ImportFiles(dialog.FileNames);
    }

    private void ImportFiles(IEnumerable<string> paths)
    {
        var errors = new List<string>();
        SoundItem? lastImported = null;

        foreach (var path in paths)
        {
            try
            {
                lastImported = _controller.ImportSound(path);
            }
            catch (Exception ex)
            {
                errors.Add($"{System.IO.Path.GetFileName(path)}: {ex.Message}");
            }
        }

        RefreshAll();
        _onLibraryOrAssignmentChanged();

        if (lastImported is not null)
        {
            _controller.PreviewSound(lastImported.Id);
        }

        if (errors.Count > 0)
        {
            System.Windows.MessageBox.Show(
                Window.GetWindow(this),
                string.Join(Environment.NewLine, errors),
                "Some files could not be imported",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string soundId })
        {
            _controller.PreviewSound(soundId);
        }
    }

    private void AssignToSelected_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string soundId })
        {
            return;
        }

        var keyId = _getSelectedKeyId();
        _controller.AssignKeySound(keyId, soundId);
        _onLibraryOrAssignmentChanged();
        _controller.TestKeySound(keyId);
    }

    private void SetAllKeys_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string soundId })
        {
            return;
        }

        var sound = _controller.GetSound(soundId);
        var confirm = System.Windows.MessageBox.Show(
            Window.GetWindow(this),
            $"Assign \"{sound?.Name ?? soundId}\" to every key in profile \"{_controller.ActiveProfile.Name}\"?",
            "Apply to All Keys",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        _controller.ApplySoundToAllKeys(soundId);
        _onLibraryOrAssignmentChanged();
        _controller.PreviewSound(soundId);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string soundId })
        {
            return;
        }

        var sound = _controller.GetSound(soundId);
        if (sound is null || sound.IsBuiltIn)
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            Window.GetWindow(this),
            $"Remove \"{sound.Name}\" from the Sound Library? Keys using it will revert to the profile default.",
            "Remove Sound",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        _controller.RemoveSound(soundId);
        RefreshAll();
        _onLibraryOrAssignmentChanged();
    }

    private void OpenSoundsFolder_Click(object sender, RoutedEventArgs e)
    {
        _controller.Paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo
        {
            FileName = _controller.Paths.SoundsDirectory,
            UseShellExecute = true
        });
    }

    private void UserControl_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void UserControl_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            ImportFiles(files);
        }
    }

    private sealed record SoundRow(
        string Id,
        string Name,
        string FileName,
        string DurationDisplay,
        string OriginLabel,
        bool CanDelete);
}
