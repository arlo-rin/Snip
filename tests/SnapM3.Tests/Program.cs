using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapM3.Models;
using SnapM3.Native;
using SnapM3.Services;
using SnapM3.Theme;

namespace SnapM3.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main()
    {
        Console.WriteLine("=== SnapM3 Automated Verification Suite ===");

        Run("HotkeyBinding: default & display formatting", TestHotkeyDefaultsAndFormatting);
        Run("HotkeyBinding: validation rules (modifiers vs single keys)", TestHotkeyValidation);
        Run("CaptureGeometry: 100% single monitor mapping", TestCaptureGeometrySingleMonitor);
        Run("CaptureGeometry: 150% HiDPI & reverse drag mapping", TestCaptureGeometryHiDpiAndReverseDrag);
        Run("CaptureGeometry: multi-monitor clamping & tiny clicks", TestCaptureGeometryClamping);
        Run("CaptureGeometry: window Z-order & edge proximity auto-detection", TestWindowHitDetection);
        Run("M3ColorScheme: all 6 presets in Light and Dark modes", TestM3ColorSchemes);
        Run("M3ColorScheme: dynamic SystemAccent contrast generation", TestDynamicAccentContrast);
        Run("SettingsService: JSON round-trip persistence", TestSettingsPersistence);
        Run("ScreenCaptureService: crop & PNG save pipeline", TestCropAndPngSave);
        Run("GlobalHotkeyService: Win32 RegisterHotKey / Pause / Resume", TestGlobalHotkeyLifecycle);
        Run("ClipboardService: multi-format DIB + PNG write", TestClipboardImageCopy);

        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void TestHotkeyDefaultsAndFormatting()
    {
        var def = HotkeyBinding.Default;
        Assert(def.IsValid(), "Default hotkey must be valid");
        Assert(def.ToDisplayString() == "Alt + A", $"Expected 'Alt + A', got '{def.ToDisplayString()}'");

        var combo = HotkeyBinding.FromWpf(ModifierKeys.Control | ModifierKeys.Shift, Key.S);
        Assert(combo.ToDisplayString() == "Ctrl + Shift + S", $"Unexpected display: {combo.ToDisplayString()}");

        var prtSc = HotkeyBinding.FromWpf(ModifierKeys.None, Key.Snapshot);
        Assert(prtSc.ToDisplayString() == "PrtSc", $"Unexpected PrtSc display: {prtSc.ToDisplayString()}");
    }

    private static void TestHotkeyValidation()
    {
        Assert(!HotkeyBinding.FromWpf(ModifierKeys.None, Key.A).IsValid(), "Bare 'A' should be rejected");
        Assert(!HotkeyBinding.FromWpf(ModifierKeys.Control, Key.LeftCtrl).IsValid(), "Modifier-only should be rejected");
        Assert(!HotkeyBinding.FromWpf(ModifierKeys.Alt, Key.Escape).IsValid(), "Alt+Escape should be rejected");

        Assert(HotkeyBinding.FromWpf(ModifierKeys.None, Key.F1).IsValid(), "Single F1 should be valid");
        Assert(HotkeyBinding.FromWpf(ModifierKeys.None, Key.F13).IsValid(), "Single F13 should be valid");
        Assert(HotkeyBinding.FromWpf(ModifierKeys.None, Key.F24).IsValid(), "Single F24 should be valid");
        Assert(HotkeyBinding.FromWpf(ModifierKeys.None, Key.F24).ToDisplayString() == "F24", "F24 display string should be 'F24'");
        Assert(HotkeyBinding.FromWpf(ModifierKeys.None, Key.Snapshot).IsValid(), "Single PrtSc should be valid");
        Assert(HotkeyBinding.FromWpf(ModifierKeys.Control | ModifierKeys.Alt, Key.D1).IsValid(), "Ctrl+Alt+1 should be valid");

        var colorPickC = HotkeyBinding.DefaultColorPick;
        Assert(colorPickC.IsValidOverlayKey() && colorPickC.ToDisplayString() == "C", "Default color pick key 'C' should be valid");
        Assert(colorPickC.Matches(ModifierKeys.None, Key.C), "Default color pick key should match Key.C");
        Assert(!colorPickC.Matches(ModifierKeys.Control, Key.C), "Key.C should not match Ctrl+C");
        Assert(!HotkeyBinding.FromWpf(ModifierKeys.None, Key.Escape).IsValidOverlayKey(), "Escape must not be allowed as color pick key");
    }

    private static void TestCaptureGeometrySingleMonitor()
    {
        var rect = CaptureGeometry.MapSelectionToPhysicalRect(
            new Point(100, 200),
            new Point(500, 450),
            canvasWidth: 1920,
            canvasHeight: 1080,
            imagePixelWidth: 1920,
            imagePixelHeight: 1080);

        Assert(rect.X == 100 && rect.Y == 200 && rect.Width == 400 && rect.Height == 250,
            $"Unexpected rect: {rect}");
    }

    private static void TestCaptureGeometryHiDpiAndReverseDrag()
    {
        // 3840x2160 physical screen running at 150% DPI -> logical 2560x1440
        // Dragging bottom-right -> top-left
        var rect = CaptureGeometry.MapSelectionToPhysicalRect(
            new Point(300, 200),
            new Point(100, 100),
            canvasWidth: 2560,
            canvasHeight: 1440,
            imagePixelWidth: 3840,
            imagePixelHeight: 2160);

        Assert(rect.X == 150 && rect.Y == 150 && rect.Width == 300 && rect.Height == 150,
            $"Expected (150,150,300,150), got {rect}");
    }

    private static void TestCaptureGeometryClamping()
    {
        var clamped = CaptureGeometry.MapSelectionToPhysicalRect(
            new Point(-50, -20),
            new Point(4000, 2500),
            canvasWidth: 2986.6667,
            canvasHeight: 960,
            imagePixelWidth: 4480,
            imagePixelHeight: 1440);

        Assert(clamped.X == 0 && clamped.Y == 0 && clamped.Width == 4480 && clamped.Height == 1440,
            $"Clamped rect mismatch: {clamped}");

        var empty = CaptureGeometry.MapSelectionToPhysicalRect(
            new Point(50, 50),
            new Point(50, 50),
            canvasWidth: 1920,
            canvasHeight: 1080,
            imagePixelWidth: 1920,
            imagePixelHeight: 1080);

        Assert(empty.IsEmpty, "Zero-size selection must produce Empty rect");
    }

    private static void TestWindowHitDetection()
    {
        var frontWindow = new Int32Rect(500, 300, 400, 300);
        var backWindow = new Int32Rect(0, 0, 1400, 900);
        var windows = new[] { frontWindow, backWindow };

        // Inside front window -> picks front window
        var hit1 = CaptureGeometry.FindWindowAtPoint(windows, 650, 450, edgeSnapPixels: 10);
        Assert(hit1 == frontWindow, $"Expected frontWindow, got {hit1}");

        // Just outside front window edge (within 10px halo) -> snaps to front window
        var hit2 = CaptureGeometry.FindWindowAtPoint(windows, 493, 450, edgeSnapPixels: 10);
        Assert(hit2 == frontWindow, $"Expected edge snap to frontWindow, got {hit2}");

        // Deeper inside background window -> picks background window
        var hit3 = CaptureGeometry.FindWindowAtPoint(windows, 200, 200, edgeSnapPixels: 10);
        Assert(hit3 == backWindow, $"Expected backWindow, got {hit3}");

        // On empty desktop near background window edge -> snaps to background window
        var hit4 = CaptureGeometry.FindWindowAtPoint(windows, 1406, 500, edgeSnapPixels: 10);
        Assert(hit4 == backWindow, $"Expected edge snap to backWindow, got {hit4}");

        // Far on empty desktop -> returns Empty
        var hit5 = CaptureGeometry.FindWindowAtPoint(windows, 1700, 500, edgeSnapPixels: 10);
        Assert(hit5.IsEmpty, $"Expected Empty on open desktop, got {hit5}");
    }

    private static void TestM3ColorSchemes()
    {
        foreach (ColorSeedPreset preset in Enum.GetValues<ColorSeedPreset>())
        {
            var light = M3ColorScheme.Create(preset, isDark: false, Color.FromRgb(0x00, 0x78, 0xD4));
            var dark = M3ColorScheme.Create(preset, isDark: true, Color.FromRgb(0x00, 0x78, 0xD4));

            Assert(RelativeLuminance(light.Surface) > 0.85, $"{preset} Light Surface should be bright");
            Assert(RelativeLuminance(light.OnSurface) < 0.08, $"{preset} Light OnSurface should be dark");
            Assert(RelativeLuminance(dark.Surface) < 0.05, $"{preset} Dark Surface should be dark");
            Assert(RelativeLuminance(dark.OnSurface) > 0.65, $"{preset} Dark OnSurface should be bright");
            Assert(ContrastRatio(light.Primary, light.OnPrimary) >= 4.5, $"{preset} Light Primary contrast < 4.5");
            Assert(ContrastRatio(dark.Primary, dark.OnPrimary) >= 4.5, $"{preset} Dark Primary contrast < 4.5");
        }
    }

    private static void TestDynamicAccentContrast()
    {
        var seeds = new[]
        {
            Color.FromRgb(0xFF, 0x3B, 0x30),
            Color.FromRgb(0x34, 0xC7, 0x59),
            Color.FromRgb(0x00, 0x7A, 0xFF),
            Color.FromRgb(0xAF, 0x52, 0xDE),
            Color.FromRgb(0x88, 0x88, 0x88)
        };

        foreach (var seed in seeds)
        {
            var light = M3ColorScheme.FromSeedColor(seed, false);
            var dark = M3ColorScheme.FromSeedColor(seed, true);
            Assert(ContrastRatio(light.Surface, light.OnSurface) >= 10.0, $"Light surface contrast low for {seed}");
            Assert(ContrastRatio(dark.Surface, dark.OnSurface) >= 10.0, $"Dark surface contrast low for {seed}");
            Assert(ContrastRatio(light.PrimaryContainer, light.OnPrimaryContainer) >= 7.0, $"Light container contrast low for {seed}");
            Assert(ContrastRatio(dark.PrimaryContainer, dark.OnPrimaryContainer) >= 6.0, $"Dark container contrast low for {seed}");
        }
    }

    private static void TestSettingsPersistence()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"snapm3_test_{Guid.NewGuid():N}.json");
        try
        {
            var service = new SettingsService(tempFile);
            var original = new AppSettings
            {
                CaptureHotkey = HotkeyBinding.FromWpf(ModifierKeys.Control | ModifierKeys.Shift, Key.Q),
                ColorPickHotkey = HotkeyBinding.FromWpf(ModifierKeys.None, Key.P),
                ThemeMode = AppThemeMode.Dark,
                ColorSeed = ColorSeedPreset.SageGreen,
                ShowToastOnCopy = false,
                ShowMagnifier = true,
                IncludeCursor = true,
                AutoSaveToFolder = true,
                AutoSaveFolder = @"C:\Temp\SnapM3Test"
            };

            service.Save(original);
            var reloaded = service.Load();

            Assert(reloaded.CaptureHotkey.Equals(original.CaptureHotkey), "Hotkey did not round-trip");
            Assert(reloaded.ColorPickHotkey.Equals(original.ColorPickHotkey), "ColorPickHotkey did not round-trip");
            Assert(reloaded.ThemeMode == AppThemeMode.Dark, "ThemeMode did not round-trip");
            Assert(reloaded.ColorSeed == ColorSeedPreset.SageGreen, "ColorSeed did not round-trip");
            Assert(reloaded.ShowToastOnCopy == false, "ShowToastOnCopy did not round-trip");
            Assert(reloaded.IncludeCursor == true, "IncludeCursor did not round-trip");
            Assert(reloaded.AutoSaveFolder == @"C:\Temp\SnapM3Test", "AutoSaveFolder did not round-trip");
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    private static void TestCropAndPngSave()
    {
        const int w = 64, h = 48;
        int stride = w * 4;
        var pixels = new byte[stride * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                pixels[i] = (byte)(x * 4);     // B
                pixels[i + 1] = (byte)(y * 5); // G
                pixels[i + 2] = 0x2A;          // R
                pixels[i + 3] = 0xFF;
            }
        }

        var full = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        full.Freeze();

        var desktop = new CapturedDesktop
        {
            FullImage = full,
            BgraPixels = pixels,
            Stride = stride,
            VirtualLeft = 0,
            VirtualTop = 0,
            PhysicalWidth = w,
            PhysicalHeight = h
        };

        var sampled = desktop.SamplePixel(10, 12);
        Assert(sampled.R == 0x2A && sampled.G == 60 && sampled.B == 40, $"Pixel sample mismatch: {sampled}");

        var service = new ScreenCaptureService();
        var cropped = service.CropRegion(desktop, new Int32Rect(8, 6, 30, 20));
        Assert(cropped.PixelWidth == 30 && cropped.PixelHeight == 20, "Cropped dimensions mismatch");

        string pngPath = Path.Combine(Path.GetTempPath(), $"snapm3_crop_{Guid.NewGuid():N}.png");
        try
        {
            service.SaveAsPng(cropped, pngPath);
            Assert(File.Exists(pngPath) && new FileInfo(pngPath).Length > 64, "PNG file was not written");
        }
        finally
        {
            if (File.Exists(pngPath)) File.Delete(pngPath);
        }
    }

    private static void TestGlobalHotkeyLifecycle()
    {
        using var svc = new GlobalHotkeyService();
        var rareCombo = HotkeyBinding.FromWpf(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F11);
        bool ok = svc.TryRegister(rareCombo, out string? err);
        Assert(ok, $"Expected rare global hotkey registration to succeed, err={err}");
        Assert(svc.IsRegistered, "Service should report IsRegistered=true");

        svc.Pause();
        Assert(!svc.IsRegistered, "Service should unregister while paused");

        bool resumed = svc.Resume(out err);
        Assert(resumed && svc.IsRegistered, $"Resume failed: {err}");

        var f24 = HotkeyBinding.FromWpf(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F24);
        bool f24Ok = svc.TryRegister(f24, out err);
        Assert(f24Ok && svc.IsRegistered, $"Expected F24 global hotkey registration to succeed, err={err}");
    }

    private static void TestClipboardImageCopy()
    {
        const int w = 24, h = 16;
        int stride = w * 4;
        var pixels = new byte[stride * h];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 0xE8;
            pixels[i + 1] = 0x73;
            pixels[i + 2] = 0x1A;
            pixels[i + 3] = 0xFF;
        }

        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        bmp.Freeze();

        var clipboard = new ClipboardService();
        bool ok = clipboard.TryCopyImage(bmp, out string? err);
        Assert(ok, $"TryCopyImage failed: {err}");
        Assert(System.Windows.Forms.Clipboard.ContainsImage(), "Clipboard should contain DIB/Bitmap image");
        Assert(System.Windows.Forms.Clipboard.ContainsData("PNG"), "Clipboard should contain PNG stream format");
    }

    private static double RelativeLuminance(Color c)
    {
        static double Linear(byte channel)
        {
            double s = channel / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static double ContrastRatio(Color a, Color b)
    {
        double l1 = RelativeLuminance(a);
        double l2 = RelativeLuminance(b);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }
}
