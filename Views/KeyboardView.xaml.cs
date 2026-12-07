using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KeySound.Models;
using KeySound.Services;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using UserControl = System.Windows.Controls.UserControl;

namespace KeySound.Views;

public partial class KeyboardView : UserControl
{
    private const double KeyUnit = 46;
    private const double KeyGap = 4;
    private const double FRowSpacer = 12;

    private static readonly SolidColorBrush DefaultBg = new(Color.FromRgb(40, 46, 61));
    private static readonly SolidColorBrush DefaultBorder = new(Color.FromRgb(60, 69, 91));
    private static readonly SolidColorBrush CustomBorder = new(Color.FromRgb(109, 132, 204));
    private static readonly SolidColorBrush SelectedBg = new(Color.FromRgb(124, 92, 255));
    private static readonly SolidColorBrush SelectedBorder = new(Color.FromRgb(193, 178, 255));
    private static readonly SolidColorBrush PressedBg = new(Color.FromRgb(62, 104, 255));
    private static readonly SolidColorBrush PressedBorder = new(Color.FromRgb(140, 178, 255));

    private readonly KeySoundController _controller;
    private readonly Dictionary<string, Button> _buttonsByKeyId = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _currentlyPressed = new(StringComparer.OrdinalIgnoreCase);
    private string _selectedKeyId = "A";
    private bool _suppressSliderEvents;

    public KeyboardView(KeySoundController controller)
    {
        _controller = controller;
        InitializeComponent();
        BuildKeyboard();
        RefreshAll();
    }

    public string SelectedKeyId => _selectedKeyId;

    public void RefreshAll()
    {
        _suppressSliderEvents = true;
        try
        {
            MasterVolumeSlider.Value = _controller.Settings.MasterVolume;
            MasterVolumeText.Text = $"{_controller.Settings.MasterVolume:0}%";
            FollowKeyPressCheck.IsChecked = _controller.Settings.FollowKeyPresses;
        }
        finally
        {
            _suppressSliderEvents = false;
        }

        AudioDeviceHint.Text = $"Output: {_controller.AudioDeviceName}";
        ActiveProfileNameText.Text = _controller.ActiveProfile.Name;
        var customCount = _controller.ActiveProfile.KeyAssignments.Count;
        ProfileSummaryText.Text = customCount == 1 ? "1 custom key assignment" : $"{customCount} custom key assignments";

        QuickSoundList.ItemsSource = _controller.Sounds.ToList();
        UpdateKeycapStyles();
        UpdateSelectedKeyPanel();
    }

    public void HandleKeyPressed(string keyId)
    {
        _currentlyPressed.Add(keyId);
        if (_controller.Settings.FollowKeyPresses && _buttonsByKeyId.ContainsKey(keyId))
        {
            _selectedKeyId = keyId;
            UpdateSelectedKeyPanel();
        }

        UpdateSingleKeycapStyle(keyId);
    }

    public void HandleKeyReleased(string keyId)
    {
        if (_currentlyPressed.Remove(keyId))
        {
            UpdateSingleKeycapStyle(keyId);
        }
    }

    public void SelectKey(string keyId)
    {
        if (!_buttonsByKeyId.ContainsKey(keyId))
        {
            return;
        }

        var previous = _selectedKeyId;
        _selectedKeyId = keyId;
        UpdateSingleKeycapStyle(previous);
        UpdateSingleKeycapStyle(_selectedKeyId);
        UpdateSelectedKeyPanel();
    }

    private void BuildKeyboard()
    {
        MainKeyboardHost.Children.Clear();
        NavigationHost.Children.Clear();
        NumpadHost.Children.Clear();
        _buttonsByKeyId.Clear();

        // Row 0 (F-row)
        var fRowSpecs = new List<(KeyDefinition? Key, double Units)>
        {
            (KeyCatalog.GetById("Esc"), 1.0),
            (null, 1.0),
            (KeyCatalog.GetById("F1"), 1.0), (KeyCatalog.GetById("F2"), 1.0), (KeyCatalog.GetById("F3"), 1.0), (KeyCatalog.GetById("F4"), 1.0),
            (null, 0.5),
            (KeyCatalog.GetById("F5"), 1.0), (KeyCatalog.GetById("F6"), 1.0), (KeyCatalog.GetById("F7"), 1.0), (KeyCatalog.GetById("F8"), 1.0),
            (null, 0.5),
            (KeyCatalog.GetById("F9"), 1.0), (KeyCatalog.GetById("F10"), 1.0), (KeyCatalog.GetById("F11"), 1.0), (KeyCatalog.GetById("F12"), 1.0)
        };
        AddMainRow(fRowSpecs, bottomMargin: FRowSpacer);

        for (var row = 1; row <= 5; row++)
        {
            var rowKeys = KeyCatalog.AllKeys
                .Where(k => k.Section == KeySection.Main && k.Row == row)
                .OrderBy(k => k.Column)
                .Select(k => ((KeyDefinition?)k, k.Units));
            AddMainRow(rowKeys, bottomMargin: 0);
        }

        ConfigureSectionGrid(NavigationHost, columns: 3);
        foreach (var key in KeyCatalog.AllKeys.Where(k => k.Section == KeySection.Navigation))
        {
            AddGridKey(NavigationHost, key);
        }

        ConfigureSectionGrid(NumpadHost, columns: 4);
        foreach (var key in KeyCatalog.AllKeys.Where(k => k.Section == KeySection.Numpad))
        {
            AddGridKey(NumpadHost, key);
        }
    }

    private void AddMainRow(IEnumerable<(KeyDefinition? Key, double Units)> items, double bottomMargin)
    {
        var rowGrid = new Grid
        {
            Width = 690,
            Height = KeyUnit,
            Margin = new Thickness(0, 0, 0, bottomMargin)
        };

        var col = 0;
        foreach (var (key, units) in items)
        {
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(units * KeyUnit) });
            if (key is not null)
            {
                var button = CreateKeyButton(key, units * KeyUnit - KeyGap, KeyUnit - KeyGap);
                Grid.SetColumn(button, col);
                rowGrid.Children.Add(button);
            }
            col++;
        }

        MainKeyboardHost.Children.Add(rowGrid);
    }

    private static void ConfigureSectionGrid(Grid grid, int columns)
    {
        grid.ColumnDefinitions.Clear();
        grid.RowDefinitions.Clear();

        for (var c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(KeyUnit) });
        }

        // Row 0 + gap row + Rows 1..5
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(KeyUnit) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(FRowSpacer) });
        for (var r = 1; r <= 5; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(KeyUnit) });
        }
    }

    private void AddGridKey(Grid grid, KeyDefinition key)
    {
        var actualRow = key.Row == 0 ? 0 : key.Row + 1;
        var width = key.ColumnSpan * KeyUnit - KeyGap;
        var height = key.RowSpan * KeyUnit - KeyGap;

        var button = CreateKeyButton(key, width, height);
        Grid.SetColumn(button, key.Column);
        Grid.SetRow(button, actualRow);
        Grid.SetColumnSpan(button, key.ColumnSpan);
        Grid.SetRowSpan(button, key.RowSpan);
        grid.Children.Add(button);
    }

    private Button CreateKeyButton(KeyDefinition key, double width, double height)
    {
        var button = new Button
        {
            Content = new TextBlock
            {
                Text = key.Label,
                TextAlignment = TextAlignment.Center,
                LineHeight = 12.5
            },
            Tag = key.KeyId,
            ToolTip = key.DisplayName,
            Style = (Style)FindResource("KeyButtonStyle"),
            Width = width,
            Height = height,
            Margin = new Thickness(KeyGap / 2.0),
            Focusable = false
        };
        button.Click += (_, _) => SelectKey(key.KeyId);
        _buttonsByKeyId[key.KeyId] = button;
        return button;
    }

    private void UpdateKeycapStyles()
    {
        foreach (var keyId in _buttonsByKeyId.Keys)
        {
            UpdateSingleKeycapStyle(keyId);
        }
    }

    private void UpdateSingleKeycapStyle(string keyId)
    {
        if (!_buttonsByKeyId.TryGetValue(keyId, out var button))
        {
            return;
        }

        if (_currentlyPressed.Contains(keyId))
        {
            button.Background = PressedBg;
            button.BorderBrush = PressedBorder;
            return;
        }

        if (string.Equals(keyId, _selectedKeyId, StringComparison.OrdinalIgnoreCase))
        {
            button.Background = SelectedBg;
            button.BorderBrush = SelectedBorder;
            return;
        }

        var hasCustom = _controller.ActiveProfile.KeyAssignments.ContainsKey(keyId);
        button.Background = DefaultBg;
        button.BorderBrush = hasCustom ? CustomBorder : DefaultBorder;
    }

    private void UpdateSelectedKeyPanel()
    {
        var def = KeyCatalog.GetById(_selectedKeyId);
        SelectedKeyTitle.Text = def?.DisplayName ?? _selectedKeyId;
        SelectedKeyBadge.Text = _selectedKeyId;

        var hasCustom = _controller.ActiveProfile.KeyAssignments.TryGetValue(_selectedKeyId, out var customAssignment);
        var effective = _controller.ActiveProfile.GetEffectiveAssignment(_selectedKeyId);
        var sound = _controller.GetSound(effective.SoundId);

        if (string.IsNullOrWhiteSpace(effective.SoundId))
        {
            AssignedSoundName.Text = "None (Silent)";
            AssignedSoundDetail.Text = hasCustom ? "Custom muted key" : "No fallback sound configured";
        }
        else if (sound is not null)
        {
            AssignedSoundName.Text = sound.Name;
            AssignedSoundDetail.Text = hasCustom
                ? $"Custom key assignment • {sound.DurationDisplay}"
                : $"Profile default • {sound.DurationDisplay}";
        }
        else
        {
            AssignedSoundName.Text = "Missing Sound";
            AssignedSoundDetail.Text = "Reassign a sound from your library";
        }

        ResetKeyButton.IsEnabled = hasCustom;

        _suppressSliderEvents = true;
        try
        {
            KeyVolumeSlider.Value = effective.Volume;
            KeyVolumeText.Text = $"{effective.Volume:0}%";
        }
        finally
        {
            _suppressSliderEvents = false;
        }
    }

    private void ChangeSound_Click(object sender, RoutedEventArgs e)
    {
        var def = KeyCatalog.GetById(_selectedKeyId);
        var effective = _controller.ActiveProfile.GetEffectiveAssignment(_selectedKeyId);
        var dialog = new SoundPickerDialog(_controller, def?.DisplayName ?? _selectedKeyId, effective.SoundId)
        {
            Owner = Window.GetWindow(this)
        };

        if (dialog.ShowDialog() == true)
        {
            _controller.AssignKeySound(_selectedKeyId, dialog.SelectedSoundId);
            RefreshAll();
            _controller.TestKeySound(_selectedKeyId);
        }
    }

    private void TestSound_Click(object sender, RoutedEventArgs e) => _controller.TestKeySound(_selectedKeyId);

    private void ResetKey_Click(object sender, RoutedEventArgs e)
    {
        _controller.ClearKeyOverride(_selectedKeyId);
        RefreshAll();
    }

    private void KeyVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents)
        {
            return;
        }

        _suppressSliderEvents = true;
        try
        {
            KeyVolumeText.Text = $"{e.NewValue:0}%";
            _controller.SetKeyVolume(_selectedKeyId, e.NewValue);
        }
        finally
        {
            _suppressSliderEvents = false;
        }
    }

    private void MasterVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents)
        {
            return;
        }

        _suppressSliderEvents = true;
        try
        {
            MasterVolumeText.Text = $"{e.NewValue:0}%";
            _controller.SetMasterVolume(e.NewValue);
        }
        finally
        {
            _suppressSliderEvents = false;
        }
    }

    private void FollowKeyPressCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressSliderEvents)
        {
            return;
        }

        var follow = FollowKeyPressCheck.IsChecked == true;
        _controller.UpdateSettings(s => s.FollowKeyPresses = follow);
    }

    private void ImportSound_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Audio File",
            Filter = "Audio Files (*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff)|*.wav;*.mp3;*.m4a;*.wma;*.aac;*.aiff|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        try
        {
            var imported = _controller.ImportSound(dialog.FileName);
            _controller.AssignKeySound(_selectedKeyId, imported.Id);
            RefreshAll();
            _controller.TestKeySound(_selectedKeyId);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, "Import Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void QuickPreview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string soundId })
        {
            _controller.PreviewSound(soundId);
        }
    }

    private void QuickAssign_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string soundId })
        {
            _controller.AssignKeySound(_selectedKeyId, soundId);
            RefreshAll();
            _controller.TestKeySound(_selectedKeyId);
        }
    }
}
