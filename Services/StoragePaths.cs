using System.IO;
using System.Text.Json;

namespace KeySound.Services;

public sealed class StoragePaths
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public StoragePaths(string? rootDirectory = null)
    {
        RootDirectory = string.IsNullOrWhiteSpace(rootDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeySound")
            : rootDirectory;
        SoundsDirectory = Path.Combine(RootDirectory, "Sounds");
        ProfilesDirectory = Path.Combine(RootDirectory, "Profiles");
        SettingsFilePath = Path.Combine(RootDirectory, "settings.json");
        SoundLibraryFilePath = Path.Combine(RootDirectory, "sounds.json");
    }

    public string RootDirectory { get; }
    public string SoundsDirectory { get; }
    public string ProfilesDirectory { get; }
    public string SettingsFilePath { get; }
    public string SoundLibraryFilePath { get; }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(SoundsDirectory);
        Directory.CreateDirectory(ProfilesDirectory);
    }

    public static T? ReadJson<T>(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return default;
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<T>(json, JsonOptions);
    }

    public static void WriteJsonAtomic<T>(string filePath, T value)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = filePath + ".tmp";
        var json = JsonSerializer.Serialize(value, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, filePath, overwrite: true);
    }
}
