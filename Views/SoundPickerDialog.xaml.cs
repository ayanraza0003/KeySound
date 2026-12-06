using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KeySound.Services;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace KeySound.Views;

public partial class SoundPickerDialog : Window
{
    private readonly KeySoundController _controller;
    private readonly string? _currentSoundId;

    public SoundPickerDialog(KeySoundController controller, string keyDisplayName, string? currentSoundId)
    {
        _controller = controller;
        _currentSoundId = currentSoundId;
        InitializeComponent();
        HeaderText.Text = $"Select Sound for \"{keyDisplayName}\"";
        RefreshList(currentSoundId);
    }

    public string? SelectedSoundId { get; private set; }

    private void RefreshList(string? selectSoundId)
    {
        var query = SearchBox.Text;
        var items = new List<SoundPickerRow>();

        if (string.IsNullOrWhiteSpace(query) || "none silent muted".Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            items.Add(new SoundPickerRow(null, "None (Silent)", "No sound plays when this key is pressed", "—", Visibility.Collapsed));
        }

        foreach (var sound in _controller.SearchSounds(query))
        {
            var subtitle = sound.IsBuiltIn ? $"{sound.FileName} • Built-in" : sound.FileName;
            items.Add(new SoundPickerRow(sound.Id, sound.Name, subtitle, sound.DurationDisplay, Visibility.Visible));
        }

        SoundsListBox.ItemsSource = items;

        var target = items.FirstOrDefault(i => string.Equals(i.SoundId, selectSoundId, StringComparison.OrdinalIgnoreCase))
            ?? items.FirstOrDefault();
        if (target is not null)
        {
            SoundsListBox.SelectedItem = target;
            SoundsListBox.ScrollIntoView(target);
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RefreshList((SoundsListBox.SelectedItem as SoundPickerRow)?.SoundId ?? _currentSoundId);

    private void PreviewItem_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is System.Windows.Controls.Button { Tag: string soundId } && !string.IsNullOrWhiteSpace(soundId))
        {
            _controller.PreviewSound(soundId);
        }
    }

    private void ImportSound_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Audio File",
            Filter = "Audio Files (*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff)|*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var imported = _controller.ImportSound(dialog.FileName);
            StatusText.Text = $"Imported \"{imported.Name}\"";
            RefreshList(imported.Id);
            _controller.PreviewSound(imported.Id);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "Import Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SoundsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e) => AssignSelected();

    private void Assign_Click(object sender, RoutedEventArgs e) => AssignSelected();

    private void AssignSelected()
    {
        if (SoundsListBox.SelectedItem is not SoundPickerRow row)
        {
            return;
        }

        SelectedSoundId = row.SoundId;
        DialogResult = true;
    }

    private sealed record SoundPickerRow(
        string? SoundId,
        string Name,
        string Subtitle,
        string DurationDisplay,
        Visibility PreviewVisibility);
}
