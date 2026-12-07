using System.IO;
using KeySound.Models;
using KeySound.Services;
using NAudio.Wave;

namespace KeySound.Tests;

public sealed class ServicesAndAudioTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"KeySoundTests_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void SoundLibrary_InitializesBuiltIns_AndPersistsImportedWav()
    {
        var paths = new StoragePaths(_tempRoot);
        var library = new SoundLibraryService(paths);
        library.Initialize();

        Assert.Equal(6, library.Sounds.Count);
        Assert.All(library.Sounds, s =>
        {
            Assert.True(s.IsBuiltIn);
            Assert.True(s.DurationSeconds > 0);
            Assert.True(File.Exists(library.GetFullPath(s)));
        });

        var externalWav = Path.Combine(_tempRoot, "custom-click.wav");
        CreateTestWav(externalWav, sampleRate: 22_050, channels: 1, samples: 2_205);

        var imported = library.ImportSound(externalWav, "Custom Click");
        Assert.False(imported.IsBuiltIn);
        Assert.Equal("Custom Click", imported.Name);
        Assert.True(imported.DurationSeconds >= 0.09);

        // Reload from disk to verify persistence.
        var reloaded = new SoundLibraryService(paths);
        reloaded.Initialize();
        Assert.NotNull(reloaded.GetById(imported.Id));
        Assert.Single(reloaded.Search("Custom"));

        Assert.False(reloaded.RemoveSound("soft-click")); // Built-in protected
        Assert.True(reloaded.RemoveSound(imported.Id));
        Assert.Null(reloaded.GetById(imported.Id));
    }

    [Fact]
    public void SoundLibrary_RejectsUnsupportedExtension()
    {
        var paths = new StoragePaths(_tempRoot);
        var library = new SoundLibraryService(paths);
        library.Initialize();

        var badFile = Path.Combine(_tempRoot, "notes.txt");
        File.WriteAllText(badFile, "not audio");

        Assert.Throws<NotSupportedException>(() => library.ImportSound(badFile));
    }

    [Fact]
    public void ProfileService_SupportsCreateDuplicateRenameExportImportDelete()
    {
        var paths = new StoragePaths(_tempRoot);
        var profiles = new ProfileService(paths);
        profiles.Initialize();

        Assert.Single(profiles.Profiles);
        var defaultProfile = profiles.Profiles[0];
        Assert.False(profiles.DeleteProfile(defaultProfile.Id)); // Cannot delete last remaining profile

        var gaming = profiles.CreateProfile("Gaming");
        gaming.KeyAssignments["W"] = new KeyAssignment { SoundId = "mechanical-tap", Volume = 95 };
        profiles.SaveProfile(gaming);

        var copy = profiles.DuplicateProfile(gaming.Id, "Gaming Copy");
        Assert.Equal(95, copy.KeyAssignments["W"].Volume);

        profiles.RenameProfile(copy.Id, "FPS Setup");
        Assert.Equal("FPS Setup", profiles.GetById(copy.Id)!.Name);

        var exportPath = Path.Combine(_tempRoot, "exported-profile.json");
        profiles.ExportProfile(copy.Id, exportPath);
        Assert.True(File.Exists(exportPath));

        var imported = profiles.ImportProfile(exportPath);
        Assert.Equal("FPS Setup", imported.Name);
        Assert.NotEqual(copy.Id, imported.Id);

        Assert.True(profiles.DeleteProfile(imported.Id));
        Assert.Null(profiles.GetById(imported.Id));
    }

    [Fact]
    public void KeySoundController_PersistsAssignments_AndCleansRemovedSoundReferences()
    {
        var paths = new StoragePaths(_tempRoot);
        var controller = new KeySoundController(paths, enableRegistryIntegration: false);

        var externalWav = Path.Combine(_tempRoot, "pop.wav");
        CreateTestWav(externalWav, sampleRate: 44_100, channels: 1, samples: 1_500);
        var sound = controller.ImportSound(externalWav, "Pop");

        controller.AssignKeySound("A", sound.Id, volume: 65);
        controller.SetMasterVolume(70);

        // Reload controller from disk
        var reloaded = new KeySoundController(paths, enableRegistryIntegration: false);
        var assignment = reloaded.ActiveProfile.GetEffectiveAssignment("A");
        Assert.Equal(sound.Id, assignment.SoundId);
        Assert.Equal(65, assignment.Volume);
        Assert.Equal(70, reloaded.Settings.MasterVolume);

        // Removing sound cleans up key assignment reference
        Assert.True(reloaded.RemoveSound(sound.Id));
        Assert.False(reloaded.ActiveProfile.KeyAssignments.ContainsKey("A"));
    }

    [Fact]
    public void KeySoundController_HandlesHotkeyAndRepeatFiltering()
    {
        var paths = new StoragePaths(_tempRoot);
        var controller = new KeySoundController(paths, enableRegistryIntegration: false);

        Assert.True(controller.Settings.GlobalEnabled);

        // Trigger default Ctrl + Alt + K hotkey
        controller.ProcessKeyEvent(new GlobalKeyEventArgs(0x4B, 0x25, 0, "K", isKeyUp: false, isRepeat: false, ctrlDown: true, altDown: true, shiftDown: false));
        Assert.False(controller.Settings.GlobalEnabled);
        Assert.Equal(0, controller.SessionKeyPressCount);

        // Repeat should be ignored when IgnoreKeyRepeat = true
        controller.ProcessKeyEvent(new GlobalKeyEventArgs(0x41, 0x1E, 0, "A", isKeyUp: false, isRepeat: false, ctrlDown: false, altDown: false, shiftDown: false));
        controller.ProcessKeyEvent(new GlobalKeyEventArgs(0x41, 0x1E, 0, "A", isKeyUp: false, isRepeat: true, ctrlDown: false, altDown: false, shiftDown: false));
        Assert.Equal(1, controller.SessionKeyPressCount);
    }

    [Fact]
    public void CachedSound_ResamplesMono22k_ToStereo44kFloat_AndAppliesGain()
    {
        Directory.CreateDirectory(_tempRoot);
        var wavPath = Path.Combine(_tempRoot, "mono22k.wav");
        CreateTestWav(wavPath, sampleRate: 22_050, channels: 1, samples: 2_205, amplitude: 0.5);

        var cached = new CachedSound(wavPath, LowLatencyKeyboardAudio.TargetFormat);
        Assert.Equal(44_100, cached.WaveFormat.SampleRate);
        Assert.Equal(2, cached.WaveFormat.Channels);
        Assert.True(cached.AudioData.Length > 8_000); // ~0.1s * 44100 * 2 channels

        var completed = false;
        var provider = new CachedSoundSampleProvider(cached, gain: 0.5f, () => completed = true);
        var buffer = new float[cached.AudioData.Length + 128];

        var firstRead = provider.Read(buffer, 0, cached.AudioData.Length);
        Assert.Equal(cached.AudioData.Length, firstRead);
        Assert.Equal(cached.AudioData[100] * 0.5f, buffer[100], precision: 4);

        var secondRead = provider.Read(buffer, 0, 128);
        Assert.Equal(0, secondRead);
        Assert.True(completed);
    }

    [Fact]
    public void MixingSampleProvider_WithCachedSoundSampleProvider_NeverLeaksVoiceCountAcrossManyRapidPlays()
    {
        Directory.CreateDirectory(_tempRoot);
        var wavPath = Path.Combine(_tempRoot, "short-click.wav");
        CreateTestWav(wavPath, sampleRate: 44_100, channels: 1, samples: 2_866); // ~65ms like Soft Click

        var cached = new CachedSound(wavPath, LowLatencyKeyboardAudio.TargetFormat);
        var mixer = new NAudio.Wave.SampleProviders.MixingSampleProvider(LowLatencyKeyboardAudio.TargetFormat)
        {
            ReadFully = true
        };

        var activeVoices = 0;
        var mixBuffer = new float[4096];

        // Play 120 overlapping/rapid sounds (> MaxConcurrentVoices of 48) through MixingSampleProvider.
        for (var i = 0; i < 120; i++)
        {
            Interlocked.Increment(ref activeVoices);
            mixer.AddMixerInput(new CachedSoundSampleProvider(
                cached,
                gain: 0.8f,
                onCompleted: () => Interlocked.Decrement(ref activeVoices)));

            // Mix one WASAPI-sized chunk every few keystrokes to simulate rapid overlapping typing.
            if (i % 3 == 0)
            {
                mixer.Read(mixBuffer, 0, mixBuffer.Length);
            }
        }

        // Drain remaining audio from mixer.
        for (var drain = 0; drain < 32 && Volatile.Read(ref activeVoices) > 0; drain++)
        {
            mixer.Read(mixBuffer, 0, mixBuffer.Length);
        }

        Assert.Equal(0, Volatile.Read(ref activeVoices));
    }

    [Fact]
    public void DefaultSettings_EnableCloseToTrayWhenUnmuted_AndDisableAutoStart()
    {
        var defaults = new AppSettings();
        Assert.True(defaults.CloseToTray);
        Assert.False(defaults.MinimizeToTray);
        Assert.False(defaults.StartWithWindows);
    }

    [Fact]
    public void KeyboardListener_UnhooksWhenMuted_AndRehooksWhenUnmuted()
    {
        var hotkey = new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x4B };
        using var listener = new KeyboardListener();
        listener.Start(hookActive: true, wakeHotkey: hotkey);
        Assert.True(listener.IsActive);

        listener.SetListeningMode(hookActive: false, wakeHotkey: hotkey);
        SpinWait.SpinUntil(() => !listener.IsActive, TimeSpan.FromSeconds(2));
        Assert.False(listener.IsActive);

        listener.SetListeningMode(hookActive: true, wakeHotkey: hotkey);
        SpinWait.SpinUntil(() => listener.IsActive, TimeSpan.FromSeconds(2));
        Assert.True(listener.IsActive);
    }

    [Fact]
    public void ComputeGain_ScalesMasterAndPerKeyVolumeCorrectly()
    {
        Assert.Equal(0.32f, KeySoundController.ComputeGain(80, 40), precision: 4);
        Assert.Equal(0f, KeySoundController.ComputeGain(0, 100), precision: 4);
        Assert.Equal(1.0f, KeySoundController.ComputeGain(100, 100), precision: 4);
    }

    private static void CreateTestWav(string path, int sampleRate, int channels, int samples, double amplitude = 0.25)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var pcm = new short[samples * channels];
        for (var i = 0; i < pcm.Length; i++)
        {
            var t = (i / channels) / (double)sampleRate;
            pcm[i] = (short)(Math.Sin(2 * Math.PI * 880 * t) * short.MaxValue * amplitude);
        }

        using var writer = new WaveFileWriter(path, new WaveFormat(sampleRate, 16, channels));
        writer.WriteSamples(pcm, 0, pcm.Length);
    }
}
