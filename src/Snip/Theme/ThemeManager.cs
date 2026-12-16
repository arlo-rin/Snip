using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Snip.Models;
using Snip.Native;

namespace Snip.Theme;

public static class ThemeManager
{
    public static M3ColorScheme CurrentScheme { get; private set; } =
        M3ColorScheme.Create(ColorSeedPreset.Antigravity, false);

    public static ColorSeedPreset CurrentSeedPreset { get; private set; } = ColorSeedPreset.Antigravity;

    public static bool IsDarkActive { get; private set; }

    public static Color CurrentAccentColor => CurrentScheme.Primary;

    public static event EventHandler? ThemeChanged;

    public static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch
        {
            // Fallback to light mode
        }

        return false;
    }

    public static bool IsSystemTaskbarDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("SystemUsesLightTheme") is int sysValue)
            {
                return sysValue == 0;
            }
            if (key?.GetValue("AppsUseLightTheme") is int appValue)
            {
                return appValue == 0;
            }
        }
        catch
        {
            // Fallback below
        }

        return false;
    }

    public static Color GetWindowsAccentColor()
    {
        try
        {
            var glass = SystemParameters.WindowGlassColor;
            if (glass.A > 0)
            {
                return Color.FromRgb(glass.R, glass.G, glass.B);
            }
        }
        catch
        {
            // Fallback below
        }

        return Color.FromRgb(0x1A, 0x73, 0xE8);
    }

    public static void ApplyTheme(AppThemeMode mode, ColorSeedPreset seedPreset)
    {
        bool isDark = mode switch
        {
            AppThemeMode.Light => false,
            AppThemeMode.Dark => true,
            _ => IsWindowsDarkMode()
        };

        var systemAccent = seedPreset == ColorSeedPreset.SystemAccent
            ? GetWindowsAccentColor()
            : (Color?)null;

        var scheme = M3ColorScheme.Create(seedPreset, isDark, systemAccent);
        CurrentScheme = scheme;
        CurrentSeedPreset = seedPreset;
        IsDarkActive = isDark;

        if (Application.Current is null)
            return;

        var res = Application.Current.Resources;
        SetColorAndBrush(res, "M3Primary", scheme.Primary);
        SetColorAndBrush(res, "M3OnPrimary", scheme.OnPrimary);
        SetColorAndBrush(res, "M3PrimaryContainer", scheme.PrimaryContainer);
        SetColorAndBrush(res, "M3OnPrimaryContainer", scheme.OnPrimaryContainer);
        SetColorAndBrush(res, "M3Secondary", scheme.Secondary);
        SetColorAndBrush(res, "M3OnSecondary", scheme.OnSecondary);
        SetColorAndBrush(res, "M3SecondaryContainer", scheme.SecondaryContainer);
        SetColorAndBrush(res, "M3OnSecondaryContainer", scheme.OnSecondaryContainer);
        SetColorAndBrush(res, "M3Tertiary", scheme.Tertiary);
        SetColorAndBrush(res, "M3OnTertiary", scheme.OnTertiary);
        SetColorAndBrush(res, "M3TertiaryContainer", scheme.TertiaryContainer);
        SetColorAndBrush(res, "M3OnTertiaryContainer", scheme.OnTertiaryContainer);
        SetColorAndBrush(res, "M3Error", scheme.Error);
        SetColorAndBrush(res, "M3OnError", scheme.OnError);
        SetColorAndBrush(res, "M3ErrorContainer", scheme.ErrorContainer);
        SetColorAndBrush(res, "M3OnErrorContainer", scheme.OnErrorContainer);
        SetColorAndBrush(res, "M3Surface", scheme.Surface);
        SetColorAndBrush(res, "M3OnSurface", scheme.OnSurface);
        SetColorAndBrush(res, "M3OnSurfaceVariant", scheme.OnSurfaceVariant);
        SetColorAndBrush(res, "M3SurfaceContainerLowest", scheme.SurfaceContainerLowest);
        SetColorAndBrush(res, "M3SurfaceContainerLow", scheme.SurfaceContainerLow);
        SetColorAndBrush(res, "M3SurfaceContainer", scheme.SurfaceContainer);
        SetColorAndBrush(res, "M3SurfaceContainerHigh", scheme.SurfaceContainerHigh);
        SetColorAndBrush(res, "M3SurfaceContainerHighest", scheme.SurfaceContainerHighest);
        SetColorAndBrush(res, "M3Outline", scheme.Outline);
        SetColorAndBrush(res, "M3OutlineVariant", scheme.OutlineVariant);
        SetColorAndBrush(res, "M3InverseSurface", scheme.InverseSurface);
        SetColorAndBrush(res, "M3InverseOnSurface", scheme.InverseOnSurface);
        SetColorAndBrush(res, "M3InversePrimary", scheme.InversePrimary);
        SetColorAndBrush(res, "M3Scrim", scheme.Scrim);

        // Semantic steel-cobalt accent & calm filled control tokens (switches, primary CTAs)
        SetColorAndBrush(res, "M3Accent", scheme.Primary);
        SetColorAndBrush(res, "M3OnAccent", scheme.OnPrimary);
        SetColorAndBrush(res, "M3AccentContainer", scheme.PrimaryContainer);
        SetColorAndBrush(res, "M3OnAccentContainer", scheme.OnPrimaryContainer);

        Color controlFillPrimary = seedPreset == ColorSeedPreset.Antigravity && isDark
            ? Color.FromRgb(0x32, 0x6A, 0xA8)
            : scheme.Primary;
        Color controlOnPrimary = seedPreset == ColorSeedPreset.Antigravity
            ? Colors.White
            : scheme.OnPrimary;
        SetColorAndBrush(res, "M3ControlFillPrimary", controlFillPrimary);
        SetColorAndBrush(res, "M3ControlOnPrimary", controlOnPrimary);

        Color switchTrackOff = isDark
            ? Color.FromRgb(0x2C, 0x2C, 0x2C)
            : Color.FromRgb(0xD6, 0xD6, 0xD6);
        Color switchThumbOff = isDark
            ? Color.FromRgb(0xDC, 0xDC, 0xDC)
            : Colors.White;
        SetColorAndBrush(res, "M3SwitchTrackOff", switchTrackOff);
        SetColorAndBrush(res, "M3SwitchThumbOff", switchThumbOff);

        // State layers (Material 3 standard 8% hover / 12% press overlays)
        res["M3StateHoverOnSurface"] = CreateFrozenBrush(Color.FromArgb(0x14, scheme.OnSurface.R, scheme.OnSurface.G, scheme.OnSurface.B));
        res["M3StatePressOnSurface"] = CreateFrozenBrush(Color.FromArgb(0x1F, scheme.OnSurface.R, scheme.OnSurface.G, scheme.OnSurface.B));
        res["M3StateHoverPrimary"] = CreateFrozenBrush(Color.FromArgb(0x18, controlOnPrimary.R, controlOnPrimary.G, controlOnPrimary.B));
        res["M3StatePressPrimary"] = CreateFrozenBrush(Color.FromArgb(0x28, controlOnPrimary.R, controlOnPrimary.G, controlOnPrimary.B));
        res["M3StateHoverError"] = CreateFrozenBrush(Color.FromArgb(0x18, scheme.Error.R, scheme.Error.G, scheme.Error.B));

        var backdropBrush = CreateWorkspaceBackdropBrush(scheme, isDark, seedPreset);
        res["M3WorkspaceBackdropBrush"] = backdropBrush;
        res["M3GeminiBackdropBrush"] = backdropBrush;

        foreach (Window window in Application.Current.Windows)
        {
            ApplyWindowDwmStyle(window, isDark);
        }

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void ApplyWindowDwmStyle(Window window, bool isDark)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        Win32Interop.TrySetWindowCornerPreference(hwnd, Win32Interop.DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND);
        Win32Interop.TrySetImmersiveDarkMode(hwnd, isDark);
    }

    private static void SetColorAndBrush(ResourceDictionary resources, string keyPrefix, Color color)
    {
        resources[keyPrefix + "Color"] = color;
        resources[keyPrefix + "Brush"] = CreateFrozenBrush(color);
    }

    private static Brush CreateWorkspaceBackdropBrush(M3ColorScheme scheme, bool isDark, ColorSeedPreset seedPreset)
    {
        if (seedPreset == ColorSeedPreset.Antigravity)
        {
            // Neutral workspace: pure white in light, achromatic near-black in dark
            return CreateFrozenBrush(isDark ? Color.FromRgb(0x05, 0x05, 0x05) : Colors.White);
        }

        return CreateFrozenBrush(scheme.Surface);
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
