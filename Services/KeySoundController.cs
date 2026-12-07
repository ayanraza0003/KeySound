using KeySound.Models;

namespace KeySound.Services;

public sealed class KeySoundController : IDisposable
{
    private readonly StoragePaths _paths;
    private readonly SettingsService _settingsService;
    private readonly SoundLibraryService _soundLibrary;
    private readonly ProfileService _profileService;
    private readonly object _stateLock = new();

    private LowLatencyKeyboardAudio? _audio;
    private KeyboardListener? _listener;
    private long _sessionKeyPressCount;
    private bool _disposed;

    public KeySoundController(StoragePaths? paths = null, bool enableRegistryIntegration = true)
    {
        _paths = paths ?? new StoragePaths();
        _settingsService = new SettingsService(_paths, enableRegistryIntegration);
        _soundLibrary = new SoundLibraryService(_paths);
        _profileService = new ProfileService(_paths);

        Settings = _settingsService.Load();
        _soundLibrary.Initialize();
        _profileService.Initialize();

        ActiveProfile = _profileService.ResolveActiveProfile(Settings.ActiveProfileId);
        Settings.ActiveProfileId = ActiveProfile.Id;
        Settings.MasterVolume = ActiveProfile.MasterVolume;
        _settingsService.Save(Settings);
    }

    public StoragePaths Paths => _paths;
    public AppSettings Settings { get; private set; }
    public KeyboardProfile ActiveProfile { get; private set; }
    public IReadOnlyList<SoundItem> Sounds => _soundLibrary.Sounds;
    public IReadOnlyList<KeyboardProfile> Profiles => _profileService.Profiles;
    public long SessionKeyPressCount => Interlocked.Read(ref _sessionKeyPressCount);

    public bool IsListenerActive => _listener?.IsActive ?? false;
    public string? ListenerError { get; private set; }
    public bool IsAudioAvailable => _audio?.IsAvailable ?? false;
    public string AudioDeviceName => _audio?.ActiveDeviceName ?? "Initializing...";
    public string? AudioError => _audio?.LastError;

    public event EventHandler? StateChanged;
    public event EventHandler<string>? KeyPressed;
    public event EventHandler<string>? KeyReleased;

    public void StartEngines()
    {
        try
        {
            var audio = new LowLatencyKeyboardAudio(
                soundId => _soundLibrary.ResolveSoundPath(soundId),
                Settings.OutputDeviceId,
                startActive: Settings.GlobalEnabled);
            audio.AudioStateChanged += (_, _) => StateChanged?.Invoke(this, EventArgs.Empty);
            _audio = audio;
            PreloadActiveProfileSounds();
        }
        catch (Exception ex)
        {
            _audio = null;
            StateChanged?.Invoke(this, EventArgs.Empty);
            System.Diagnostics.Debug.WriteLine($"Audio init failed: {ex.Message}");
        }

        try
        {
            var listener = new KeyboardListener();
            listener.KeyDown += OnGlobalKeyDown;
            listener.KeyUp += OnGlobalKeyUp;
            listener.WakeHotkeyPressed += OnWakeHotkeyPressed;
            listener.Start(Settings.GlobalEnabled, Settings.ToggleHotkey);
            _listener = listener;
            ListenerError = null;
        }
        catch (Exception ex)
        {
            ListenerError = ex.Message;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnWakeHotkeyPressed(object? sender, EventArgs e)
    {
        if (!Settings.GlobalEnabled)
        {
            SetGlobalEnabled(true);
        }
    }

    public void PreloadActiveProfileSounds()
    {
        if (_audio is null)
        {
            return;
        }

        foreach (var sound in _soundLibrary.Sounds)
        {
            var path = _soundLibrary.GetFullPath(sound);
            _audio.PreloadSound(sound.Id, path);
        }
    }

    private void OnGlobalKeyDown(object? sender, GlobalKeyEventArgs e)
    {
        ProcessKeyEvent(e);
    }

    private void OnGlobalKeyUp(object? sender, GlobalKeyEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.KeyId))
        {
            KeyReleased?.Invoke(this, e.KeyId);
        }
    }

    public void ProcessKeyEvent(GlobalKeyEventArgs e)
    {
        if (e.IsKeyUp)
        {
            if (!string.IsNullOrEmpty(e.KeyId))
            {
                KeyReleased?.Invoke(this, e.KeyId);
            }

            return;
        }

        // Check configurable global enable/disable hotkey (only on initial non-repeat press).
        if (!e.IsRepeat && Settings.ToggleHotkey.Matches(e.CtrlDown, e.AltDown, e.ShiftDown, e.VirtualKeyCode))
        {
            ToggleGlobalEnabled();
            return;
        }

        if (Settings.IgnoreKeyRepeat && e.IsRepeat)
        {
            return;
        }

        var keyId = e.KeyId;
        if (!string.IsNullOrEmpty(keyId))
        {
            Interlocked.Increment(ref _sessionKeyPressCount);
            KeyPressed?.Invoke(this, keyId);
        }

        if (!Settings.GlobalEnabled || _audio is null)
        {
            return;
        }

        KeyAssignment assignment;
        double masterVolume;
        lock (_stateLock)
        {
            assignment = string.IsNullOrEmpty(keyId)
                ? new KeyAssignment { SoundId = ActiveProfile.FallbackSoundId, Volume = 80 }
                : ActiveProfile.GetEffectiveAssignment(keyId);
            masterVolume = Settings.MasterVolume;
        }

        if (string.IsNullOrWhiteSpace(assignment.SoundId))
        {
            return;
        }

        var gain = ComputeGain(masterVolume, assignment.Volume);
        _audio.RequestPlay(assignment.SoundId, gain);
    }

    public static float ComputeGain(double masterVolume, double keyVolume) =>
        (float)(Math.Clamp(masterVolume, 0, 100) / 100.0 * (Math.Clamp(keyVolume, 0, 100) / 100.0));

    public void TestKeySound(string keyId)
    {
        if (_audio is null)
        {
            return;
        }

        KeyAssignment assignment;
        double masterVolume;
        lock (_stateLock)
        {
            assignment = ActiveProfile.GetEffectiveAssignment(keyId);
            masterVolume = Settings.MasterVolume;
        }

        if (string.IsNullOrWhiteSpace(assignment.SoundId))
        {
            return;
        }

        _audio.RequestPlay(assignment.SoundId, ComputeGain(masterVolume, assignment.Volume));
    }

    public void PreviewSound(string soundId)
    {
        if (_audio is null || string.IsNullOrWhiteSpace(soundId))
        {
            return;
        }

        var gain = ComputeGain(Settings.MasterVolume, 100);
        _audio.RequestPlay(soundId, gain);
    }

    public void SetGlobalEnabled(bool enabled)
    {
        Settings.GlobalEnabled = enabled;
        _settingsService.Save(Settings);
        _audio?.SetPlaybackActive(enabled);
        _listener?.SetListeningMode(enabled, Settings.ToggleHotkey);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleGlobalEnabled() => SetGlobalEnabled(!Settings.GlobalEnabled);

    public void SetMasterVolume(double volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        lock (_stateLock)
        {
            Settings.MasterVolume = clamped;
            ActiveProfile.MasterVolume = clamped;
        }

        _settingsService.Save(Settings);
        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void AssignKeySound(string keyId, string? soundId, double? volume = null)
    {
        lock (_stateLock)
        {
            var current = ActiveProfile.GetEffectiveAssignment(keyId);
            ActiveProfile.KeyAssignments[keyId] = new KeyAssignment
            {
                SoundId = string.IsNullOrWhiteSpace(soundId) ? null : soundId,
                Volume = Math.Clamp(volume ?? current.Volume, 0, 100)
            };
        }

        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetKeyVolume(string keyId, double volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        lock (_stateLock)
        {
            var current = ActiveProfile.GetEffectiveAssignment(keyId);
            ActiveProfile.KeyAssignments[keyId] = new KeyAssignment
            {
                SoundId = current.SoundId,
                Volume = clamped
            };
        }

        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearKeyOverride(string keyId)
    {
        lock (_stateLock)
        {
            ActiveProfile.KeyAssignments.Remove(keyId);
        }

        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplySoundToAllKeys(string? soundId)
    {
        lock (_stateLock)
        {
            ActiveProfile.FallbackSoundId = string.IsNullOrWhiteSpace(soundId) ? null : soundId;
            foreach (var key in KeyCatalog.AllKeys)
            {
                ActiveProfile.KeyAssignments[key.KeyId] = new KeyAssignment
                {
                    SoundId = ActiveProfile.FallbackSoundId,
                    Volume = 80
                };
            }
        }

        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetProfileFallbackSound(string? soundId)
    {
        lock (_stateLock)
        {
            ActiveProfile.FallbackSoundId = string.IsNullOrWhiteSpace(soundId) ? null : soundId;
        }

        _profileService.SaveProfile(ActiveProfile);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public SoundItem? GetSound(string? soundId) => _soundLibrary.GetById(soundId);

    public IReadOnlyList<SoundItem> SearchSounds(string? query) => _soundLibrary.Search(query);

    public SoundItem ImportSound(string filePath, string? displayName = null)
    {
        var item = _soundLibrary.ImportSound(filePath, displayName);
        _audio?.PreloadSound(item.Id, _soundLibrary.GetFullPath(item));
        StateChanged?.Invoke(this, EventArgs.Empty);
        return item;
    }

    public bool RemoveSound(string soundId)
    {
        if (!_soundLibrary.RemoveSound(soundId))
        {
            return false;
        }

        _audio?.InvalidateSound(soundId);
        _profileService.RemoveSoundReferences(soundId);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void SelectProfile(string profileId)
    {
        var profile = _profileService.GetById(profileId);
        if (profile is null)
        {
            return;
        }

        lock (_stateLock)
        {
            ActiveProfile = profile;
            Settings.ActiveProfileId = profile.Id;
            Settings.MasterVolume = profile.MasterVolume;
        }

        _settingsService.Save(Settings);
        PreloadActiveProfileSounds();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public KeyboardProfile CreateProfile(string name, string? description = null)
    {
        var profile = _profileService.CreateProfile(name, description, ActiveProfile.FallbackSoundId);
        SelectProfile(profile.Id);
        return profile;
    }

    public KeyboardProfile DuplicateProfile(string profileId, string? newName = null)
    {
        var copy = _profileService.DuplicateProfile(profileId, newName);
        SelectProfile(copy.Id);
        return copy;
    }

    public void RenameProfile(string profileId, string newName)
    {
        _profileService.RenameProfile(profileId, newName);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool DeleteProfile(string profileId)
    {
        var wasActive = string.Equals(ActiveProfile.Id, profileId, StringComparison.OrdinalIgnoreCase);
        if (!_profileService.DeleteProfile(profileId))
        {
            return false;
        }

        if (wasActive)
        {
            SelectProfile(_profileService.Profiles[0].Id);
        }
        else
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    public void ExportProfile(string profileId, string destinationFilePath) =>
        _profileService.ExportProfile(profileId, destinationFilePath);

    public KeyboardProfile ImportProfile(string sourceFilePath)
    {
        var imported = _profileService.ImportProfile(sourceFilePath);
        SelectProfile(imported.Id);
        return imported;
    }

    public void UpdateSettings(Action<AppSettings> mutate, bool reinitializeAudio = false)
    {
        mutate(Settings);
        _settingsService.Save(Settings);

        if (reinitializeAudio)
        {
            _audio?.SetOutputDevice(Settings.OutputDeviceId);
        }

        _audio?.SetPlaybackActive(Settings.GlobalEnabled);
        _listener?.SetListeningMode(Settings.GlobalEnabled, Settings.ToggleHotkey);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ResetSettings()
    {
        var activeProfileId = ActiveProfile.Id;
        Settings = _settingsService.ResetToDefaults();
        Settings.ActiveProfileId = activeProfileId;
        _settingsService.Save(Settings);
        _audio?.SetOutputDevice(Settings.OutputDeviceId);
        _audio?.SetPlaybackActive(Settings.GlobalEnabled);
        _listener?.SetListeningMode(Settings.GlobalEnabled, Settings.ToggleHotkey);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_listener is not null)
        {
            _listener.KeyDown -= OnGlobalKeyDown;
            _listener.KeyUp -= OnGlobalKeyUp;
            _listener.WakeHotkeyPressed -= OnWakeHotkeyPressed;
            _listener.Dispose();
        }

        _audio?.Dispose();
    }
}
