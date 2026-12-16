using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using Snip.Models;

namespace Snip.Services;

public sealed class SettingsService
{
    private const string StartupRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "Snip";
    private const string LegacyStartupValueName = "SnapM3";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _settingsFilePath;

    public SettingsService(string? customSettingsFilePath = null)
    {
        if (customSettingsFilePath is not null)
        {
            _settingsFilePath = customSettingsFilePath;
            return;
        }

        _settingsFilePath = ResolveSettingsPath();
        MigrateLegacyStartupEntry();
    }

    private static string ResolveSettingsPath()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string current = Path.Combine(root, "Snip", "settings.json");
        string legacy = Path.Combine(root, "SnapM3", "settings.json");
        if (!File.Exists(current) && File.Exists(legacy))
        {
            try
            {
                string? dir = Path.GetDirectoryName(current);
                if (!string.IsNullOrWhiteSpace(dir))
                    Directory.CreateDirectory(dir);
                File.Copy(legacy, current, overwrite: false);
            }
            catch
            {
                return legacy;
            }
        }

        return current;
    }

    private static void MigrateLegacyStartupEntry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKeyPath, writable: true);
            if (key?.GetValue(LegacyStartupValueName) is not string legacy || string.IsNullOrWhiteSpace(legacy))
                return;

            if (key.GetValue(StartupValueName) is null)
            {
                string? exePath = Environment.ProcessPath;
                key.SetValue(
                    StartupValueName,
                    string.IsNullOrWhiteSpace(exePath) ? legacy : $"\"{exePath}\" --tray");
            }

            key.DeleteValue(LegacyStartupValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Leave the previous startup entry in place if the registry cannot be updated.
        }
    }

    public string SettingsFilePath => _settingsFilePath;

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    if (loaded.CaptureHotkey is null || !loaded.CaptureHotkey.IsValid())
                        loaded.CaptureHotkey = HotkeyBinding.Default;
                    if (loaded.ColorPickHotkey is null || !loaded.ColorPickHotkey.IsValidOverlayKey())
                        loaded.ColorPickHotkey = HotkeyBinding.DefaultColorPick;
                    if (string.IsNullOrWhiteSpace(loaded.AutoSaveFolder))
                        loaded.AutoSaveFolder = new AppSettings().AutoSaveFolder;
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to default settings if file is corrupted
        }

        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Non-fatal persistence failure
        }
    }

    public bool TrySetStartWithWindows(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKeyPath, writable: true);
            if (key is null) return false;

            if (enable)
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath)) return false;
                key.SetValue(StartupValueName, $"\"{exePath}\" --tray");
                key.DeleteValue(LegacyStartupValueName, throwOnMissingValue: false);
            }
            else
            {
                key.DeleteValue(StartupValueName, throwOnMissingValue: false);
                key.DeleteValue(LegacyStartupValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool IsStartWithWindowsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKeyPath, writable: false);
            return key?.GetValue(StartupValueName) is string val && !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }
}
