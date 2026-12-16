using System;
using System.IO;
using System.Text.Json.Serialization;

namespace Snip.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppThemeMode
{
    System,
    Light,
    Dark
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ColorSeedPreset
{
    Antigravity,
    OceanBlue,
    MaterialViolet,
    SageGreen,
    TerracottaRose,
    WarmAmber,
    SystemAccent
}

public sealed class AppSettings
{
    public HotkeyBinding CaptureHotkey { get; set; } = HotkeyBinding.Default;
    public HotkeyBinding ColorPickHotkey { get; set; } = HotkeyBinding.DefaultColorPick;
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public ColorSeedPreset ColorSeed { get; set; } = ColorSeedPreset.Antigravity;

    public bool ShowToastOnCopy { get; set; } = true;
    public bool ShowMagnifier { get; set; } = true;
    public bool AutoDetectWindows { get; set; } = true;
    public bool IncludeCursor { get; set; } = false;
    public bool HideMainWindowOnCapture { get; set; } = true;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool AutoSaveToFolder { get; set; } = false;
    public string AutoSaveFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "Snip");
}
