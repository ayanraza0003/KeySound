using System.IO;
using KeySound.Models;
using NAudio.Wave;

namespace KeySound.Services;

public sealed class SoundLibraryService
{
    public static readonly string[] SupportedExtensions = [".wav", ".mp3", ".m4a", ".wma", ".aac", ".aiff", ".aif"];
    private readonly StoragePaths _paths;
    private readonly List<SoundItem> _sounds = [];

    public SoundLibraryService(StoragePaths paths)
    {
        _paths = paths;
    }

    public IReadOnlyList<SoundItem> Sounds => _sounds;

    public void Initialize()
    {
        _paths.EnsureDirectories();
        var builtIns = BuiltInSoundGenerator.EnsureBuiltInSounds(_paths.SoundsDirectory);

        List<SoundItem>? saved = null;
        try
        {
            saved = StoragePaths.ReadJson<List<SoundItem>>(_paths.SoundLibraryFilePath);
        }
        catch
        {
            saved = null;
        }

        _sounds.Clear();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (saved is not null)
        {
            foreach (var item in saved)
            {
                if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.FileName))
                {
                    continue;
                }

                var path = GetFullPath(item);
                if (!File.Exists(path))
                {
                    continue;
                }

                if (seenIds.Add(item.Id))
                {
                    _sounds.Add(item);
                }
            }
        }

        foreach (var builtIn in builtIns)
        {
            if (seenIds.Add(builtIn.Id))
            {
                _sounds.Add(builtIn);
            }
        }

        Save();
    }

    public SoundItem? GetById(string? soundId) =>
        string.IsNullOrWhiteSpace(soundId)
            ? null
            : _sounds.FirstOrDefault(s => string.Equals(s.Id, soundId, StringComparison.OrdinalIgnoreCase));

    public string GetFullPath(SoundItem sound) =>
        Path.Combine(_paths.SoundsDirectory, sound.FileName);

    public string? ResolveSoundPath(string? soundId)
    {
        var item = GetById(soundId);
        if (item is null)
        {
            return null;
        }

        var path = GetFullPath(item);
        return File.Exists(path) ? path : null;
    }

    public IReadOnlyList<SoundItem> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _sounds.ToList();
        }

        var trimmed = query.Trim();
        return _sounds
            .Where(s => s.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase) ||
                        s.FileName.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public SoundItem ImportSound(string sourceFilePath, string? displayName = null)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException("The selected audio file could not be found.", sourceFilePath);
        }

        var extension = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        if (!SupportedExtensions.Contains(extension))
        {
            throw new NotSupportedException($"Audio format '{extension}' is not supported. Use WAV, MP3, M4A, WMA, AAC, or AIFF.");
        }

        _paths.EnsureDirectories();

        // Validate decoding and measure duration before storing in the managed Sounds library.
        double durationSeconds;
        using (var reader = new AudioFileReader(sourceFilePath))
        {
            durationSeconds = Math.Round(reader.TotalTime.TotalSeconds, 3);
        }

        var baseName = string.IsNullOrWhiteSpace(displayName)
            ? Path.GetFileNameWithoutExtension(sourceFilePath)
            : displayName.Trim();
        var sanitizedBase = SanitizeFileName(baseName);
        var uniqueId = $"{sanitizedBase}-{Guid.NewGuid().ToString("N")[..8]}";
        var targetFileName = $"{uniqueId}{extension}";
        var targetPath = Path.Combine(_paths.SoundsDirectory, targetFileName);

        File.Copy(sourceFilePath, targetPath, overwrite: true);

        var item = new SoundItem
        {
            Id = uniqueId,
            Name = baseName,
            FileName = targetFileName,
            DurationSeconds = durationSeconds,
            IsBuiltIn = false,
            AddedUtc = DateTime.UtcNow
        };

        _sounds.Add(item);
        Save();
        return item;
    }

    public bool RemoveSound(string soundId)
    {
        var item = GetById(soundId);
        if (item is null || item.IsBuiltIn)
        {
            return false;
        }

        _sounds.Remove(item);
        Save();

        var fullPath = GetFullPath(item);
        if (File.Exists(fullPath))
        {
            try
            {
                File.Delete(fullPath);
            }
            catch
            {
                // Ignore transient file lock; metadata removal already succeeded.
            }
        }

        return true;
    }

    public void Save()
    {
        _paths.EnsureDirectories();
        StoragePaths.WriteJsonAtomic(_paths.SoundLibraryFilePath, _sounds);
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name
            .ToLowerInvariant()
            .Select(ch => invalid.Contains(ch) || char.IsWhiteSpace(ch) ? '-' : ch)
            .ToArray();
        var result = new string(chars).Trim('-');
        return string.IsNullOrWhiteSpace(result) ? "sound" : result;
    }
}
