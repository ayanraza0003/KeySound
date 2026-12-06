using System.Diagnostics;
using System.IO;
using KeySound.Models;
using Microsoft.Win32;

namespace KeySound.Services;

public sealed class SettingsService
{
    private const string RunRegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegistryValueName = "KeySound";
    private readonly StoragePaths _paths;
    private readonly bool _enableRegistryIntegration;

    public SettingsService(StoragePaths paths, bool enableRegistryIntegration = true)
    {
        _paths = paths;
        _enableRegistryIntegration = enableRegistryIntegration;
    }

    public AppSettings Load()
    {
        _paths.EnsureDirectories();
        try
        {
            var settings = StoragePaths.ReadJson<AppSettings>(_paths.SettingsFilePath) ?? new AppSettings();
            settings.MasterVolume = Math.Clamp(settings.MasterVolume, 0, 100);
            if (string.IsNullOrWhiteSpace(settings.ActiveProfileId))
            {
                settings.ActiveProfileId = "default";
            }

            if (settings.ToggleHotkey is null)
            {
                settings.ToggleHotkey = new HotkeyBinding { Ctrl = true, Alt = true, VirtualKey = 0x4B };
            }

            if (_enableRegistryIntegration)
            {
                settings.StartWithWindows = IsStartupEnabledInRegistry();
            }

            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        _paths.EnsureDirectories();
        settings.MasterVolume = Math.Clamp(settings.MasterVolume, 0, 100);
        StoragePaths.WriteJsonAtomic(_paths.SettingsFilePath, settings);

        if (_enableRegistryIntegration)
        {
            SetStartupInRegistry(settings.StartWithWindows);
        }
    }

    public AppSettings ResetToDefaults()
    {
        var defaults = new AppSettings();
        Save(defaults);
        return defaults;
    }

    private static bool IsStartupEnabledInRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: false);
            return key?.GetValue(AppRegistryValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    private static void SetStartupInRegistry(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunRegistryKeyPath, writable: true);
            if (key is null)
            {
                return;
            }

            if (enable)
            {
                var processPath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(processPath) && File.Exists(processPath))
                {
                    key.SetValue(AppRegistryValueName, $"\"{processPath}\" --minimized");
                }
            }
            else
            {
                key.DeleteValue(AppRegistryValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Registry access may be restricted by group policy; ignore without failing app settings save.
        }
    }
}
