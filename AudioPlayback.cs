using System.Collections.Concurrent;
using System.IO;
using System.Threading.Channels;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace KeySound;

public sealed record AudioDeviceInfo(string Id, string Name, bool IsDefault);

internal sealed class LowLatencyKeyboardAudio : IDisposable
{
    public static readonly WaveFormat TargetFormat = WaveFormat.CreateIeeeFloatWaveFormat(44_100, 2);
    private const int QueueCapacity = 256;
    private const int MaxConcurrentVoices = 48;

    private readonly Channel<PlayCommand> _playRequests = Channel.CreateBounded<PlayCommand>(
        new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

    private readonly ConcurrentDictionary<string, CachedSound> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<string, string?> _pathResolver;
    private readonly object _outputLock = new();
    private readonly MMDeviceEnumerator? _deviceEnumerator;
    private readonly DeviceNotificationClient? _notificationClient;
    private readonly Task _worker;

    private MixingSampleProvider _mixer;
    private VoiceCounter _voiceCounter = new();
    private WasapiOut? _output;
    private string? _selectedDeviceId;
    private bool _playbackActive = true;
    private long _droppedRequests;
    private bool _disposed;

    public LowLatencyKeyboardAudio(Func<string, string?> pathResolver, string? outputDeviceId = null, bool startActive = true)
    {
        _pathResolver = pathResolver;
        _selectedDeviceId = string.IsNullOrWhiteSpace(outputDeviceId) ? null : outputDeviceId;
        _playbackActive = startActive;
        _mixer = new MixingSampleProvider(TargetFormat) { ReadFully = true };

        try
        {
            _deviceEnumerator = new MMDeviceEnumerator();
            _notificationClient = new DeviceNotificationClient(this);
            _deviceEnumerator.RegisterEndpointNotificationCallback(_notificationClient);
        }
        catch
        {
            // Device notifications are optional; playback still works if registration fails.
        }

        if (_playbackActive)
        {
            InitializeOutput(_selectedDeviceId);
        }
        else
        {
            ActiveDeviceName = ResolveDefaultDeviceName();
        }

        _worker = Task.Run(PlayQueuedSoundsAsync);
    }

    public bool IsAvailable { get; private set; }
    public bool IsPlaybackActive => Volatile.Read(ref _playbackActive);
    public string ActiveDeviceName { get; private set; } = "System Default";
    public string? LastError { get; private set; }
    public long DroppedRequests => Interlocked.Read(ref _droppedRequests);

    public event EventHandler? AudioStateChanged;

    public static IReadOnlyList<AudioDeviceInfo> GetOutputDevices()
    {
        var devices = new List<AudioDeviceInfo>
        {
            new(string.Empty, "System Default", true)
        };

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? defaultId = null;
            try
            {
                using var defaultDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                defaultId = defaultDevice.ID;
            }
            catch
            {
                // No default endpoint currently available.
            }

            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (device)
                {
                    devices.Add(new AudioDeviceInfo(
                        device.ID,
                        device.FriendlyName,
                        string.Equals(device.ID, defaultId, StringComparison.OrdinalIgnoreCase)));
                }
            }
        }
        catch
        {
            // Return at least the System Default placeholder when COM audio enumeration fails.
        }

        return devices;
    }

    public void SetPlaybackActive(bool active)
    {
        lock (_outputLock)
        {
            if (_playbackActive == active)
            {
                return;
            }

            _playbackActive = active;
            if (!active)
            {
                // Drain queued requests and stop WASAPI stream completely so audio hardware can sleep.
                while (_playRequests.Reader.TryRead(out _)) { }
                DisposeOutputOnly();
                LastError = null;
            }
            else
            {
                InitializeOutput(_selectedDeviceId);
            }
        }

        AudioStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetOutputDevice(string? deviceId)
    {
        var normalized = string.IsNullOrWhiteSpace(deviceId) ? null : deviceId;
        lock (_outputLock)
        {
            _selectedDeviceId = normalized;
            if (_playbackActive)
            {
                InitializeOutput(_selectedDeviceId);
            }
        }

        AudioStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void PreloadSound(string soundId, string filePath)
    {
        if (string.IsNullOrWhiteSpace(soundId) || string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        _cache.GetOrAdd(soundId, _ => new CachedSound(filePath, TargetFormat));
    }

    public void InvalidateSound(string soundId)
    {
        if (!string.IsNullOrWhiteSpace(soundId))
        {
            _cache.TryRemove(soundId, out _);
        }
    }

    // Safe to call from the keyboard-hook callback path: never blocks on I/O or audio device locks.
    public void RequestPlay(string soundId, float gain)
    {
        if (_disposed || !Volatile.Read(ref _playbackActive) || string.IsNullOrWhiteSpace(soundId) || gain <= 0.001f)
        {
            return;
        }

        var clampedGain = Math.Clamp(gain, 0f, 1.5f);
        if (!_playRequests.Writer.TryWrite(new PlayCommand(soundId, clampedGain)))
        {
            Interlocked.Increment(ref _droppedRequests);
        }
    }

    private void InitializeOutput(string? deviceId)
    {
        DisposeOutputOnly();

        try
        {
            _mixer = new MixingSampleProvider(TargetFormat) { ReadFully = true };
            _voiceCounter = new VoiceCounter();

            MMDevice? targetDevice = null;
            if (!string.IsNullOrWhiteSpace(deviceId) && _deviceEnumerator is not null)
            {
                try
                {
                    targetDevice = _deviceEnumerator.GetDevice(deviceId);
                    if (targetDevice.State != DeviceState.Active)
                    {
                        targetDevice.Dispose();
                        targetDevice = null;
                    }
                }
                catch
                {
                    targetDevice = null;
                }
            }

            if (targetDevice is not null)
            {
                ActiveDeviceName = targetDevice.FriendlyName;
                _output = new WasapiOut(targetDevice, AudioClientShareMode.Shared, useEventSync: true, latency: 40);
            }
            else
            {
                ActiveDeviceName = ResolveDefaultDeviceName();
                _output = new WasapiOut(AudioClientShareMode.Shared, useEventSync: true, latency: 40);
            }

            _output.PlaybackStopped += OnOutputPlaybackStopped;
            _output.Init(_mixer);
            _output.Play();
            IsAvailable = true;
            LastError = null;
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            LastError = ex.Message;
            DisposeOutputOnly();
        }
    }

    private string ResolveDefaultDeviceName()
    {
        try
        {
            if (_deviceEnumerator is not null)
            {
                using var dev = _deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                return $"System Default ({dev.FriendlyName})";
            }
        }
        catch
        {
            // Ignore lookup failure.
        }

        return "System Default";
    }

    private void OnOutputPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (_disposed || e.Exception is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(350).ConfigureAwait(false);
            if (_disposed)
            {
                return;
            }

            lock (_outputLock)
            {
                if (!_disposed && _playbackActive)
                {
                    InitializeOutput(_selectedDeviceId);
                }
            }

            AudioStateChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private void HandleDeviceTopologyChanged()
    {
        if (_disposed)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(250).ConfigureAwait(false);
            if (_disposed)
            {
                return;
            }

            lock (_outputLock)
            {
                if (!_disposed && _playbackActive)
                {
                    InitializeOutput(_selectedDeviceId);
                }
            }

            AudioStateChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private async Task PlayQueuedSoundsAsync()
    {
        await foreach (var command in _playRequests.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (_disposed)
            {
                break;
            }

            try
            {
                var cached = ResolveOrLoadSound(command.SoundId);
                if (cached is null)
                {
                    continue;
                }

                var voiceCounter = _voiceCounter;
                if (voiceCounter.Count >= MaxConcurrentVoices)
                {
                    Interlocked.Increment(ref _droppedRequests);
                    continue;
                }

                lock (_outputLock)
                {
                    if (!_playbackActive)
                    {
                        continue;
                    }

                    if (!IsAvailable)
                    {
                        InitializeOutput(_selectedDeviceId);
                    }

                    if (IsAvailable)
                    {
                        var currentCounter = _voiceCounter;
                        if (currentCounter.Count >= MaxConcurrentVoices)
                        {
                            Interlocked.Increment(ref _droppedRequests);
                            continue;
                        }

                        currentCounter.Increment();
                        try
                        {
                            _mixer.AddMixerInput(new CachedSoundSampleProvider(cached, command.Gain, currentCounter.Decrement));
                        }
                        catch
                        {
                            currentCounter.Decrement();
                            throw;
                        }
                    }
                }
            }
            catch
            {
                // Keep playback worker alive even if a single sound file fails to load.
            }
        }
    }

    private sealed class VoiceCounter
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public void Increment() => Interlocked.Increment(ref _count);
        public void Decrement() => Interlocked.Decrement(ref _count);
    }

    private CachedSound? ResolveOrLoadSound(string soundId)
    {
        if (_cache.TryGetValue(soundId, out var existing))
        {
            return existing;
        }

        var path = _pathResolver(soundId);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        var loaded = new CachedSound(path, TargetFormat);
        return _cache.GetOrAdd(soundId, loaded);
    }

    private void DisposeOutputOnly()
    {
        if (_output is null)
        {
            return;
        }

        _output.PlaybackStopped -= OnOutputPlaybackStopped;
        try
        {
            _output.Stop();
        }
        catch
        {
            // Ignore stop failures during device removal.
        }

        _output.Dispose();
        _output = null;
        _voiceCounter = new VoiceCounter();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _playRequests.Writer.TryComplete();
        try
        {
            _worker.GetAwaiter().GetResult();
        }
        catch
        {
            // Ignore shutdown worker exceptions.
        }

        if (_deviceEnumerator is not null && _notificationClient is not null)
        {
            try
            {
                _deviceEnumerator.UnregisterEndpointNotificationCallback(_notificationClient);
            }
            catch
            {
                // Ignore COM unregister errors on exit.
            }

            _deviceEnumerator.Dispose();
        }

        lock (_outputLock)
        {
            DisposeOutputOnly();
        }
    }

    private readonly record struct PlayCommand(string SoundId, float Gain);

    private sealed class DeviceNotificationClient(LowLatencyKeyboardAudio owner) : IMMNotificationClient
    {
        public void OnDeviceStateChanged(string deviceId, DeviceState newState) => owner.HandleDeviceTopologyChanged();
        public void OnDeviceAdded(string pwstrDeviceId) => owner.HandleDeviceTopologyChanged();
        public void OnDeviceRemoved(string deviceId) => owner.HandleDeviceTopologyChanged();
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow == DataFlow.Render && owner._selectedDeviceId is null)
            {
                owner.HandleDeviceTopologyChanged();
            }
        }
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}

internal sealed class CachedSound
{
    public CachedSound(string audioFileName, WaveFormat targetFormat)
    {
        using var reader = new AudioFileReader(audioFileName);
        ISampleProvider pipeline = reader;

        if (pipeline.WaveFormat.SampleRate != targetFormat.SampleRate)
        {
            pipeline = new WdlResamplingSampleProvider(pipeline, targetFormat.SampleRate);
        }

        if (pipeline.WaveFormat.Channels == 1 && targetFormat.Channels == 2)
        {
            pipeline = new MonoToStereoSampleProvider(pipeline);
        }
        else if (pipeline.WaveFormat.Channels > 2 && targetFormat.Channels == 2)
        {
            pipeline = new MultiChannelToStereoSampleProvider(pipeline);
        }

        WaveFormat = pipeline.WaveFormat;

        var samples = new List<float>();
        var readBuffer = new float[WaveFormat.SampleRate * WaveFormat.Channels];
        int read;
        while ((read = pipeline.Read(readBuffer, 0, readBuffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                samples.Add(readBuffer[i]);
            }
        }

        AudioData = samples.ToArray();
    }

    public float[] AudioData { get; }
    public WaveFormat WaveFormat { get; }
}

internal sealed class MultiChannelToStereoSampleProvider(ISampleProvider source) : ISampleProvider
{
    private float[] _sourceBuffer = [];

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);

    public int Read(float[] buffer, int offset, int count)
    {
        var sourceChannels = source.WaveFormat.Channels;
        var framesRequested = count / 2;
        var sourceSamplesNeeded = framesRequested * sourceChannels;
        if (_sourceBuffer.Length < sourceSamplesNeeded)
        {
            _sourceBuffer = new float[sourceSamplesNeeded];
        }

        var samplesRead = source.Read(_sourceBuffer, 0, sourceSamplesNeeded);
        var framesRead = samplesRead / sourceChannels;
        for (var frame = 0; frame < framesRead; frame++)
        {
            var srcIndex = frame * sourceChannels;
            var dstIndex = offset + frame * 2;
            buffer[dstIndex] = _sourceBuffer[srcIndex];
            buffer[dstIndex + 1] = _sourceBuffer[srcIndex + 1];
        }

        return framesRead * 2;
    }
}

internal sealed class CachedSoundSampleProvider : ISampleProvider
{
    private readonly CachedSound _sound;
    private readonly float _gain;
    private readonly Action? _onCompleted;
    private long _position;
    private int _completedNotified;

    public CachedSoundSampleProvider(CachedSound sound, float gain = 1.0f, Action? onCompleted = null)
    {
        _sound = sound;
        _gain = gain;
        _onCompleted = onCompleted;
    }

    public WaveFormat WaveFormat => _sound.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        var availableSamples = _sound.AudioData.Length - _position;
        var samplesToCopy = (int)Math.Min(availableSamples, count);
        if (samplesToCopy <= 0)
        {
            NotifyCompletedOnce();
            return 0;
        }

        if (Math.Abs(_gain - 1.0f) < 0.0001f)
        {
            Array.Copy(_sound.AudioData, _position, buffer, offset, samplesToCopy);
        }
        else
        {
            var source = _sound.AudioData;
            var pos = (int)_position;
            for (var i = 0; i < samplesToCopy; i++)
            {
                buffer[offset + i] = source[pos + i] * _gain;
            }
        }

        _position += samplesToCopy;

        // MixingSampleProvider removes an input immediately when Read returns fewer than `count`
        // samples, and does not call Read again to observe 0. Notify on exhaustion too.
        if (_position >= _sound.AudioData.Length || samplesToCopy < count)
        {
            NotifyCompletedOnce();
        }

        return samplesToCopy;
    }

    private void NotifyCompletedOnce()
    {
        if (Interlocked.Exchange(ref _completedNotified, 1) == 0)
        {
            _onCompleted?.Invoke();
        }
    }
}
