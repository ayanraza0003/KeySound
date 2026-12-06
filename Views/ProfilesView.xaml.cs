using System.Windows;
using System.Windows.Controls;
using KeySound.Models;
using KeySound.Services;
using Button = System.Windows.Controls.Button;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class ProfilesView : UserControl
{
    private readonly KeySoundController _controller;
    private readonly Action _onProfileChanged;
    private string _selectedProfileId;
    private bool _suppressEvents;

    public ProfilesView(KeySoundController controller, Action onProfileChanged)
    {
        _controller = controller;
        _onProfileChanged = onProfileChanged;
        _selectedProfileId = controller.ActiveProfile.Id;
        InitializeComponent();
        RefreshAll();
    }

    public void RefreshAll()
    {
        _suppressEvents = true;
        try
        {
            var rows = _controller.Profiles.Select(p =>
            {
                var isActive = string.Equals(p.Id, _controller.ActiveProfile.Id, StringComparison.OrdinalIgnoreCase);
                var fallback = _controller.GetSound(p.FallbackSoundId)?.Name ?? "Silent";
                return new ProfileRow(
                    p.Id,
                    p.Name,
                    $"{p.KeyAssignments.Count} custom keys • Default: {fallback} • Volume: {p.MasterVolume:0}%",
                    isActive ? Visibility.Visible : Visibility.Collapsed,
                    isActive ? Visibility.Collapsed : Visibility.Visible);
            }).ToList();

            ProfilesList.ItemsSource = rows;

            var selectedRow = rows.FirstOrDefault(r => string.Equals(r.Id, _selectedProfileId, StringComparison.OrdinalIgnoreCase))
                ?? rows.FirstOrDefault(r => string.Equals(r.Id, _controller.ActiveProfile.Id, StringComparison.OrdinalIgnoreCase))
                ?? rows.FirstOrDefault();

            if (selectedRow is not null)
            {
                _selectedProfileId = selectedRow.Id;
                ProfilesList.SelectedItem = selectedRow;
            }

            UpdateDetailPanel();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void UpdateDetailPanel()
    {
        var profile = _controller.Profiles.FirstOrDefault(p => string.Equals(p.Id, _selectedProfileId, StringComparison.OrdinalIgnoreCase))
            ?? _controller.ActiveProfile;
        _selectedProfileId = profile.Id;

        var isActive = string.Equals(profile.Id, _controller.ActiveProfile.Id, StringComparison.OrdinalIgnoreCase);
        SelectedProfileName.Text = profile.Name;
        SelectedProfileStats.Text = $"{profile.KeyAssignments.Count} custom key assignments • Master Volume {profile.MasterVolume:0}%";
        SetActiveButton.IsEnabled = !isActive;
        DeleteProfileButton.IsEnabled = _controller.Profiles.Count > 1;

        var fallbackOptions = new List<FallbackOption> { new(null, "None (Silent for unassigned keys)") };
        fallbackOptions.AddRange(_controller.Sounds.Select(s => new FallbackOption(s.Id, s.Name)));

        FallbackSoundCombo.ItemsSource = fallbackOptions;
        FallbackSoundCombo.SelectedItem = fallbackOptions.FirstOrDefault(o =>
            string.Equals(o.SoundId, profile.FallbackSoundId, StringComparison.OrdinalIgnoreCase)) ?? fallbackOptions[0];
        FallbackSoundCombo.IsEnabled = isActive;
    }

    private void ProfilesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || ProfilesList.SelectedItem is not ProfileRow row)
        {
            return;
        }

        _selectedProfileId = row.Id;
        _suppressEvents = true;
        try
        {
            UpdateDetailPanel();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void ActivateProfile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string profileId })
        {
            _selectedProfileId = profileId;
            _controller.SelectProfile(profileId);
            RefreshAll();
            _onProfileChanged();
        }
    }

    private void SetSelectedActive_Click(object sender, RoutedEventArgs e)
    {
        _controller.SelectProfile(_selectedProfileId);
        RefreshAll();
        _onProfileChanged();
    }

    private void CreateProfile_Click(object sender, RoutedEventArgs e)
    {
        var prompt = new TextPromptDialog("New Profile", "Enter a name for the new keyboard profile (e.g., Gaming, Office, Mechanical):", "New Profile")
        {
            Owner = Window.GetWindow(this)
        };

        if (prompt.ShowDialog() != true)
        {
            return;
        }

        var created = _controller.CreateProfile(prompt.ResultText);
        _selectedProfileId = created.Id;
        RefreshAll();
        _onProfileChanged();
    }

    private void RenameProfile_Click(object sender, RoutedEventArgs e)
    {
        var current = _controller.Profiles.FirstOrDefault(p => p.Id == _selectedProfileId);
        if (current is null)
        {
            return;
        }

        var prompt = new TextPromptDialog("Rename Profile", "Enter a new name for this profile:", current.Name)
        {
            Owner = Window.GetWindow(this)
        };

        if (prompt.ShowDialog() != true)
        {
            return;
        }

        _controller.RenameProfile(current.Id, prompt.ResultText);
        RefreshAll();
        _onProfileChanged();
    }

    private void DuplicateProfile_Click(object sender, RoutedEventArgs e)
    {
        var current = _controller.Profiles.FirstOrDefault(p => p.Id == _selectedProfileId);
        if (current is null)
        {
            return;
        }

        var copy = _controller.DuplicateProfile(current.Id, $"{current.Name} Copy");
        _selectedProfileId = copy.Id;
        RefreshAll();
        _onProfileChanged();
    }

    private void DeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        var current = _controller.Profiles.FirstOrDefault(p => p.Id == _selectedProfileId);
        if (current is null || _controller.Profiles.Count <= 1)
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            Window.GetWindow(this),
            $"Delete profile \"{current.Name}\"? This action cannot be undone.",
            "Delete Profile",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        _controller.DeleteProfile(current.Id);
        _selectedProfileId = _controller.ActiveProfile.Id;
        RefreshAll();
        _onProfileChanged();
    }

    private void ExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var current = _controller.Profiles.FirstOrDefault(p => p.Id == _selectedProfileId);
        if (current is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Export Profile",
            FileName = $"{current.Name}.keysound.json",
            Filter = "KeySound Profile (*.json)|*.json"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            _controller.ExportProfile(current.Id, dialog.FileName);
            System.Windows.MessageBox.Show(Window.GetWindow(this), $"Profile \"{current.Name}\" exported successfully.", "Export Profile", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, "Export Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import KeySound Profile",
            Filter = "KeySound Profile (*.json)|*.json|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            var imported = _controller.ImportProfile(dialog.FileName);
            _selectedProfileId = imported.Id;
            RefreshAll();
            _onProfileChanged();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, "Import Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void FallbackSoundCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents || FallbackSoundCombo.SelectedItem is not FallbackOption option)
        {
            return;
        }

        _controller.SetProfileFallbackSound(option.SoundId);
        RefreshAll();
        _onProfileChanged();
    }

    private sealed record ProfileRow(
        string Id,
        string Name,
        string Summary,
        Visibility ActiveBadgeVisibility,
        Visibility ActivateButtonVisibility);

    private sealed record FallbackOption(string? SoundId, string Label);
}
