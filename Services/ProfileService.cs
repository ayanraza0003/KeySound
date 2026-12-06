using System.IO;
using KeySound.Models;

namespace KeySound.Services;

public sealed class ProfileService
{
    private readonly StoragePaths _paths;
    private readonly List<KeyboardProfile> _profiles = [];

    public ProfileService(StoragePaths paths)
    {
        _paths = paths;
    }

    public IReadOnlyList<KeyboardProfile> Profiles => _profiles;

    public void Initialize()
    {
        _paths.EnsureDirectories();
        _profiles.Clear();

        foreach (var file in Directory.EnumerateFiles(_paths.ProfilesDirectory, "*.json"))
        {
            try
            {
                var profile = StoragePaths.ReadJson<KeyboardProfile>(file);
                if (profile is not null && !string.IsNullOrWhiteSpace(profile.Id))
                {
                    profile.KeyAssignments = new Dictionary<string, KeyAssignment>(
                        profile.KeyAssignments ?? new Dictionary<string, KeyAssignment>(),
                        StringComparer.OrdinalIgnoreCase);
                    _profiles.Add(profile);
                }
            }
            catch
            {
                // Skip malformed profile files rather than crashing startup.
            }
        }

        if (_profiles.Count == 0)
        {
            var defaultProfile = CreateDefaultProfile();
            _profiles.Add(defaultProfile);
            SaveProfile(defaultProfile);
        }

        _profiles.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
    }

    public KeyboardProfile? GetById(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : _profiles.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public KeyboardProfile ResolveActiveProfile(string? preferredId) =>
        GetById(preferredId) ?? _profiles[0];

    public KeyboardProfile CreateProfile(string name, string? description = null, string? fallbackSoundId = "soft-click")
    {
        var trimmedName = string.IsNullOrWhiteSpace(name) ? "New Profile" : name.Trim();
        var profile = new KeyboardProfile
        {
            Id = GenerateProfileId(trimmedName),
            Name = trimmedName,
            Description = description?.Trim() ?? string.Empty,
            MasterVolume = 80,
            FallbackSoundId = fallbackSoundId,
            UpdatedUtc = DateTime.UtcNow
        };

        _profiles.Add(profile);
        SaveProfile(profile);
        return profile;
    }

    public KeyboardProfile DuplicateProfile(string sourceProfileId, string? newName = null)
    {
        var source = GetById(sourceProfileId)
            ?? throw new InvalidOperationException($"Profile '{sourceProfileId}' was not found.");

        var copy = source.Clone();
        copy.Name = string.IsNullOrWhiteSpace(newName) ? $"{source.Name} Copy" : newName.Trim();
        copy.Id = GenerateProfileId(copy.Name);
        copy.UpdatedUtc = DateTime.UtcNow;

        _profiles.Add(copy);
        SaveProfile(copy);
        return copy;
    }

    public void RenameProfile(string profileId, string newName)
    {
        var profile = GetById(profileId)
            ?? throw new InvalidOperationException($"Profile '{profileId}' was not found.");
        if (string.IsNullOrWhiteSpace(newName))
        {
            throw new ArgumentException("Profile name cannot be empty.", nameof(newName));
        }

        profile.Name = newName.Trim();
        SaveProfile(profile);
    }

    public void SaveProfile(KeyboardProfile profile)
    {
        _paths.EnsureDirectories();
        profile.UpdatedUtc = DateTime.UtcNow;
        StoragePaths.WriteJsonAtomic(GetProfilePath(profile.Id), profile);
    }

    public bool DeleteProfile(string profileId)
    {
        if (_profiles.Count <= 1)
        {
            return false;
        }

        var profile = GetById(profileId);
        if (profile is null)
        {
            return false;
        }

        _profiles.Remove(profile);
        var path = GetProfilePath(profile.Id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return true;
    }

    public void ExportProfile(string profileId, string destinationFilePath)
    {
        var profile = GetById(profileId)
            ?? throw new InvalidOperationException($"Profile '{profileId}' was not found.");
        StoragePaths.WriteJsonAtomic(destinationFilePath, profile);
    }

    public KeyboardProfile ImportProfile(string sourceFilePath)
    {
        var imported = StoragePaths.ReadJson<KeyboardProfile>(sourceFilePath)
            ?? throw new InvalidDataException("The selected file is not a valid KeySound profile.");

        imported.Name = string.IsNullOrWhiteSpace(imported.Name)
            ? Path.GetFileNameWithoutExtension(sourceFilePath)
            : imported.Name.Trim();
        imported.Id = GenerateProfileId(imported.Name);
        imported.UpdatedUtc = DateTime.UtcNow;
        imported.KeyAssignments = new Dictionary<string, KeyAssignment>(
            imported.KeyAssignments ?? new Dictionary<string, KeyAssignment>(),
            StringComparer.OrdinalIgnoreCase);

        _profiles.Add(imported);
        SaveProfile(imported);
        return imported;
    }

    public void RemoveSoundReferences(string soundId)
    {
        foreach (var profile in _profiles)
        {
            var modified = false;
            if (string.Equals(profile.FallbackSoundId, soundId, StringComparison.OrdinalIgnoreCase))
            {
                profile.FallbackSoundId = "soft-click";
                modified = true;
            }

            var matchingKeys = profile.KeyAssignments
                .Where(kv => string.Equals(kv.Value.SoundId, soundId, StringComparison.OrdinalIgnoreCase))
                .Select(kv => kv.Key)
                .ToList();

            foreach (var key in matchingKeys)
            {
                profile.KeyAssignments.Remove(key);
                modified = true;
            }

            if (modified)
            {
                SaveProfile(profile);
            }
        }
    }

    private string GetProfilePath(string profileId) =>
        Path.Combine(_paths.ProfilesDirectory, $"{profileId}.json");

    private string GenerateProfileId(string name)
    {
        var slug = new string(name.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray())
            .Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = "profile";
        }

        return $"{slug}-{Guid.NewGuid().ToString("N")[..6]}";
    }

    private static KeyboardProfile CreateDefaultProfile() => new()
    {
        Id = "default",
        Name = "Default",
        Description = "Balanced starter profile with distinct sounds for Space, Enter, and Backspace.",
        MasterVolume = 80,
        FallbackSoundId = "soft-click",
        KeyAssignments = new Dictionary<string, KeyAssignment>(StringComparer.OrdinalIgnoreCase)
        {
            ["Space"] = new KeyAssignment { SoundId = "deep-thock", Volume = 100 },
            ["Enter"] = new KeyAssignment { SoundId = "typewriter-return", Volume = 75 },
            ["NumpadEnter"] = new KeyAssignment { SoundId = "typewriter-return", Volume = 75 },
            ["Backspace"] = new KeyAssignment { SoundId = "delete-click", Volume = 85 }
        }
    };
}
