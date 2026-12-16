using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snip.Models;
using Snip.Native;
using Snip.Services;
using Snip.Theme;

namespace Snip.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main()
    {
        Console.WriteLine("=== Snip Automated Verification Suite ===");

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
        Run("AnnotationGeometry: square/circle lock, polygons, arrow, hit-test & clone", TestAnnotationGeometryAndShapes);
        Run("CropRegionHelper: resize, move & aspect ratio clamping", TestSecondaryCropHelper);
        Run("ImageRenderService: vector annotation compositing & secondary crop", TestImageRenderAndCropPipeline);
        Run("OcrService: CJK spacing & end-to-end Windows OCR recognition", TestOcrLineFormattingAndRecognition);
        Run("SettingsService: unknown fields ignored on legacy JSON load", TestSettingsUnknownFieldsIgnored);
        Run("WPF Views: M3 resources, MainWindow & ImageEditorWindow initialization", TestWpfViewsInitialization);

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
            Console.WriteLine($"[FAIL] {name}: {ex.Message}\n{ex.StackTrace}");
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

        var side1 = HotkeyBinding.FromMouseButton(ModifierKeys.None, MouseButton.XButton1);
        Assert(side1.IsValid() && side1.IsMouseButton && side1.VirtualKey == HotkeyBinding.VkXButton1, "XButton1 should be valid");
        Assert(side1.ToDisplayString() == "侧键1", $"Expected '侧键1', got '{side1.ToDisplayString()}'");
        Assert(side1.Matches(ModifierKeys.None, MouseButton.XButton1), "XButton1 should match XButton1");
        Assert(!side1.Matches(ModifierKeys.None, MouseButton.XButton2), "XButton1 should not match XButton2");

        var ctrlSide2 = HotkeyBinding.FromMouseButton(ModifierKeys.Control, MouseButton.XButton2);
        Assert(ctrlSide2.IsValid() && ctrlSide2.ToDisplayString() == "Ctrl + 侧键2", $"Expected 'Ctrl + 侧键2', got '{ctrlSide2.ToDisplayString()}'");
        Assert(ctrlSide2.Matches(ModifierKeys.Control, MouseButton.XButton2), "Ctrl+XButton2 should match Ctrl+XButton2");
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
            Assert(ContrastRatio(light.Tertiary, light.OnTertiary) >= 4.5, $"{preset} Light Tertiary contrast < 4.5");
            Assert(ContrastRatio(dark.Tertiary, dark.OnTertiary) >= 4.5, $"{preset} Dark Tertiary contrast < 4.5");
            Assert(ContrastRatio(light.SecondaryContainer, light.OnSecondaryContainer) >= 7.0, $"{preset} Light SecondaryContainer contrast < 7.0");
            Assert(ContrastRatio(dark.SecondaryContainer, dark.OnSecondaryContainer) >= 7.0, $"{preset} Dark SecondaryContainer contrast < 7.0");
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
        string tempFile = Path.Combine(Path.GetTempPath(), $"snip_test_{Guid.NewGuid():N}.json");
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
                AutoSaveFolder = @"C:\Temp\SnipTest"
            };

            service.Save(original);
            var reloaded = service.Load();

            Assert(reloaded.CaptureHotkey.Equals(original.CaptureHotkey), "Hotkey did not round-trip");
            Assert(reloaded.ColorPickHotkey.Equals(original.ColorPickHotkey), "ColorPickHotkey did not round-trip");
            Assert(reloaded.ThemeMode == AppThemeMode.Dark, "ThemeMode did not round-trip");
            Assert(reloaded.ColorSeed == ColorSeedPreset.SageGreen, "ColorSeed did not round-trip");
            Assert(reloaded.ShowToastOnCopy == false, "ShowToastOnCopy did not round-trip");
            Assert(reloaded.IncludeCursor == true, "IncludeCursor did not round-trip");
            Assert(reloaded.AutoSaveFolder == @"C:\Temp\SnipTest", "AutoSaveFolder did not round-trip");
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

        string pngPath = Path.Combine(Path.GetTempPath(), $"snip_crop_{Guid.NewGuid():N}.png");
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

    private static void TestAnnotationGeometryAndShapes()
    {
        // Reverse drag square lock: (100,100) -> (60,80) must produce side=40 -> (60,60)
        var (sqStart, sqEnd) = AnnotationGeometryHelper.NormalizeShapeDrag(
            new Point(100, 100), new Point(60, 80), forceEqualAspect: true);
        Assert(Math.Abs(sqEnd.X - 60) < 0.01 && Math.Abs(sqEnd.Y - 60) < 0.01,
            $"Square lock failed: {sqStart} -> {sqEnd}");

        // 45-degree snap for arrows/lines
        var snapped = AnnotationGeometryHelper.SnapAngle45(new Point(0, 0), new Point(100, 12));
        Assert(Math.Abs(snapped.Y) < 0.01 && snapped.X > 95, $"Expected 0-deg horizontal snap, got {snapped}");

        // Common polygons vertex counts
        var box = new Rect(10, 20, 100, 80);
        Assert(AnnotationGeometryHelper.BuildPolygonPoints(AnnotationShapeKind.Triangle, box).Count == 3, "Triangle must have 3 vertices");
        Assert(AnnotationGeometryHelper.BuildPolygonPoints(AnnotationShapeKind.Diamond, box).Count == 4, "Diamond must have 4 vertices");
        Assert(AnnotationGeometryHelper.BuildPolygonPoints(AnnotationShapeKind.Pentagon, box).Count == 5, "Pentagon must have 5 vertices");
        Assert(AnnotationGeometryHelper.BuildPolygonPoints(AnnotationShapeKind.Hexagon, box).Count == 6, "Hexagon must have 6 vertices");
        var star = AnnotationGeometryHelper.BuildPolygonPoints(AnnotationShapeKind.Star, box);
        Assert(star.Count == 10 && Math.Abs(star[0].Y - box.Top) < 0.01, "Star must have 10 vertices starting at top tip");

        // Arrow keeps the original notched head, only slightly larger than the old ~14px wingspan.
        var (shaftEnd, headPts) = AnnotationGeometryHelper.ComputeArrowGeometry(new Point(10, 50), new Point(150, 50), 4.0);
        double wingSpan = AnnotationGeometryHelper.Distance(headPts[1], headPts[3]);
        Assert(headPts.Length == 4 && shaftEnd.X < 150 && shaftEnd.X > 10 && wingSpan > 18 && wingSpan < 34,
            $"Arrow geometry invalid: span {wingSpan}");

        // Hit testing & cloning
        var square = new ShapeAnnotation
        {
            ShapeKind = AnnotationShapeKind.Square,
            StartPoint = new Point(20, 20),
            EndPoint = new Point(80, 80),
            FillMode = ShapeFillMode.Solid
        };
        Assert(square.HitTest(new Point(50, 50), 5.0), "Solid square center should hit");
        square.Translate(10, -5);
        Assert(square.NormalizedRect.X == 30 && square.NormalizedRect.Y == 15, "Translate failed");
        var cloned = (ShapeAnnotation)square.Clone();
        Assert(cloned.Id == square.Id && cloned.NormalizedRect == square.NormalizedRect, "Clone mismatch");
    }

    private static void TestSecondaryCropHelper()
    {
        var initial = new Rect(100, 100, 200, 150);

        // Free resize right edge
        var resizedFree = CropRegionHelper.ResizeCropRect(
            initial, CropHandle.Right, new Vector(50, 0), 800, 600, aspectRatio: null);
        Assert(Math.Abs(resizedFree.Width - 250) < 0.1 && Math.Abs(resizedFree.Height - 150) < 0.1,
            $"Unexpected free resize: {resizedFree}");

        // 1:1 locked resize
        var resized1x1 = CropRegionHelper.ResizeCropRect(
            new Rect(100, 100, 120, 120), CropHandle.BottomRight, new Vector(40, 10), 800, 600, aspectRatio: 1.0);
        Assert(Math.Abs(resized1x1.Width - resized1x1.Height) < 0.5 && Math.Abs(resized1x1.Width - 160) < 0.5,
            $"1:1 aspect resize failed: {resized1x1}");

        // Move clamping at bottom-right boundary
        var moved = CropRegionHelper.MoveCropRect(new Rect(700, 500, 100, 100), new Vector(50, 80), 800, 600);
        Assert(moved.X == 700 && moved.Y == 500, $"Expected clamped move at (700,500), got {moved}");

        // Enforce 16:9 inside 800x600
        var enforced = CropRegionHelper.EnforceAspectRatio(new Rect(0, 0, 800, 600), 800, 600, 16.0 / 9.0);
        Assert(Math.Abs((enforced.Width / enforced.Height) - (16.0 / 9.0)) < 0.02,
            $"16:9 enforcement failed: {enforced}");
    }

    private static void TestImageRenderAndCropPipeline()
    {
        const int w = 240, h = 160;
        int stride = w * 4;
        var whitePixels = new byte[stride * h];
        Array.Fill(whitePixels, (byte)0xFF);

        var baseImg = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, whitePixels, stride);
        baseImg.Freeze();

        var annotations = new List<AnnotationItem>
        {
            new ShapeAnnotation
            {
                ShapeKind = AnnotationShapeKind.Square,
                StartPoint = new Point(20, 20),
                EndPoint = new Point(80, 80),
                Color = Color.FromRgb(0xEF, 0x44, 0x44),
                FillMode = ShapeFillMode.Solid
            },
            new ShapeAnnotation
            {
                ShapeKind = AnnotationShapeKind.Circle,
                StartPoint = new Point(100, 20),
                EndPoint = new Point(160, 80),
                Color = Color.FromRgb(0x25, 0x63, 0xEB),
                StrokeThickness = 4.0,
                FillMode = ShapeFillMode.Outline
            },
            new ShapeAnnotation
            {
                ShapeKind = AnnotationShapeKind.Star,
                StartPoint = new Point(170, 20),
                EndPoint = new Point(220, 70),
                Color = Color.FromRgb(0xF5, 0x9E, 0x0B),
                StrokeThickness = 3.0
            },
            new BrushAnnotation
            {
                Color = Color.FromRgb(0x22, 0xC5, 0x5E),
                StrokeThickness = 5.0,
                Points = new List<Point> { new(20, 120), new(80, 140), new(140, 115) }
            },
            new ArrowAnnotation
            {
                StartPoint = new Point(150, 130),
                EndPoint = new Point(220, 100),
                Color = Color.FromRgb(0x93, 0x33, 0xEA),
                StrokeThickness = 4.0
            },
            new TextAnnotation
            {
                Position = new Point(20, 90),
                Text = "Test 标注",
                Color = Colors.Black,
                FontSize = 18.0,
                IsBold = true,
                BackdropMode = TextBackdropMode.Pill
            }
        };

        var renderService = new ImageRenderService();
        var rendered = renderService.RenderAnnotatedBitmap(baseImg, annotations);
        Assert(rendered.PixelWidth == w && rendered.PixelHeight == h, "Rendered bitmap dimensions mismatch");
        Assert(rendered.Format == PixelFormats.Bgr32, $"Expected Bgr32, got {rendered.Format}");

        // Sample pixel at (50, 50) inside solid red square (#EF4444)
        var outPixels = new byte[stride * h];
        rendered.CopyPixels(outPixels, stride, 0);
        int idx = 50 * stride + 50 * 4;
        byte b = outPixels[idx];
        byte g = outPixels[idx + 1];
        byte r = outPixels[idx + 2];
        Assert(r == 0xEF && g == 0x44 && b == 0x44, $"Expected red square pixel at (50,50), got RGB({r},{g},{b})");

        // Secondary crop on rendered image
        var cropped = renderService.CropBitmap(rendered, new Int32Rect(30, 30, 120, 90));
        Assert(cropped.PixelWidth == 120 && cropped.PixelHeight == 90, "Cropped output dimensions mismatch");

        // Sample pixel at (10, 10) of cropped image -> corresponds to (40, 40) inside red square
        var cropPixels = new byte[120 * 4 * 90];
        cropped.CopyPixels(cropPixels, 120 * 4, 0);
        int cIdx = 10 * (120 * 4) + 10 * 4;
        Assert(cropPixels[cIdx + 2] == 0xEF && cropPixels[cIdx + 1] == 0x44 && cropPixels[cIdx] == 0x44,
            "Secondary crop did not preserve expected pixel colors");
    }

    private static void TestOcrLineFormattingAndRecognition()
    {
        // Pure formatting logic for CJK and English words
        var cjkWords = new[]
        {
            new OcrWordInfo("增", new Rect(0, 0, 16, 20)),
            new OcrWordInfo("加", new Rect(17, 0, 16, 20)),
            new OcrWordInfo("编", new Rect(34, 0, 16, 20)),
            new OcrWordInfo("辑", new Rect(51, 0, 16, 20)),
        };
        string cjkLine = OcrService.FormatOcrLine(cjkWords);
        Assert(cjkLine == "增加编辑", $"Expected '增加编辑', got '{cjkLine}'");

        var mixedWords = new[]
        {
            new OcrWordInfo("支", new Rect(0, 0, 16, 20)),
            new OcrWordInfo("持", new Rect(17, 0, 16, 20)),
            new OcrWordInfo("OCR", new Rect(40, 0, 36, 20)),
            new OcrWordInfo("功", new Rect(82, 0, 16, 20)),
            new OcrWordInfo("能", new Rect(99, 0, 16, 20)),
        };
        string mixedLine = OcrService.FormatOcrLine(mixedWords);
        Assert(mixedLine == "支持 OCR 功能", $"Expected '支持 OCR 功能', got '{mixedLine}'");

        // End-to-end Windows OCR test on a rendered text bitmap
        var ocr = new OcrService();
        var langs = ocr.GetAvailableLanguages();
        Assert(langs.Count >= 1, "GetAvailableLanguages should always include auto option");

        if (langs.Count > 1)
        {
            const int w = 520, h = 140;
            int stride = w * 4;
            var white = new byte[stride * h];
            Array.Fill(white, (byte)0xFF);
            var canvasImg = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, white, stride);
            canvasImg.Freeze();

            var renderSvc = new ImageRenderService();
            var textBitmap = renderSvc.RenderAnnotatedBitmap(canvasImg, new AnnotationItem[]
            {
                new TextAnnotation
                {
                    Position = new Point(28, 42),
                    Text = "Hello Snip 2026",
                    Color = Colors.Black,
                    FontSize = 36.0,
                    IsBold = true,
                    BackdropMode = TextBackdropMode.None
                }
            });

            var result = ocr.RecognizeAsync(textBitmap, OcrService.AutoLanguageTag).GetAwaiter().GetResult();
            Assert(result.Success, $"OCR failed: {result.ErrorMessage}");
            Assert(!string.IsNullOrWhiteSpace(result.Text), "Expected OCR to detect rendered text");
            bool matched = result.Text.Contains("Snip", StringComparison.OrdinalIgnoreCase) ||
                           result.Text.Contains("Hello", StringComparison.OrdinalIgnoreCase) ||
                           result.Text.Contains("2026", StringComparison.OrdinalIgnoreCase);
            Assert(matched, $"Expected OCR text to contain 'Hello'/'Snip'/'2026', got '{result.Text}'");

            // Also verify Chinese OCR if zh-Hans language pack is installed on host
            var zhLang = langs.FirstOrDefault(l => l.LanguageTag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase));
            if (zhLang is not null)
            {
                var zhBitmap = renderSvc.RenderAnnotatedBitmap(canvasImg, new AnnotationItem[]
                {
                    new TextAnnotation
                    {
                        Position = new Point(28, 42),
                        Text = "截图编辑与文字识别",
                        Color = Colors.Black,
                        FontSize = 36.0,
                        IsBold = false,
                        BackdropMode = TextBackdropMode.None
                    }
                });
                var zhResult = ocr.RecognizeAsync(zhBitmap, zhLang.LanguageTag).GetAwaiter().GetResult();
                Assert(zhResult.Success, $"Chinese OCR failed: {zhResult.ErrorMessage}");
                Assert(zhResult.Text.Contains("截图", StringComparison.Ordinal) || zhResult.Text.Contains("编辑", StringComparison.Ordinal) || zhResult.Text.Contains("识别", StringComparison.Ordinal),
                    $"Expected Chinese OCR text, got '{zhResult.Text}'");
            }
        }
    }

    private static void TestSettingsUnknownFieldsIgnored()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"snip_legacy_{Guid.NewGuid():N}.json");
        try
        {
            // Simulate older settings.json containing removed OpenEditorAfterCapture property
            File.WriteAllText(tempFile, "{\"ThemeMode\":\"Light\",\"ShowMagnifier\":true,\"OpenEditorAfterCapture\":true}");
            var service = new SettingsService(tempFile);
            var loaded = service.Load();
            Assert(loaded.ThemeMode == AppThemeMode.Light && loaded.ShowMagnifier, "Valid fields should still deserialize cleanly");
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    private static void TestWpfViewsInitialization()
    {
        if (Application.Current is null)
        {
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        }

        var resUri = new Uri("pack://application:,,,/Snip;component/Theme/M3Controls.xaml", UriKind.Absolute);
        var dict = new ResourceDictionary { Source = resUri };
        Application.Current!.Resources.MergedDictionaries.Add(dict);

        ThemeManager.ApplyTheme(AppThemeMode.Light, ColorSeedPreset.Antigravity);
        Assert(ThemeManager.CurrentAccentColor == ThemeManager.CurrentScheme.Tertiary,
            "Antigravity accent color should resolve to cobalt Tertiary");
        ThemeManager.ApplyTheme(AppThemeMode.Dark, ColorSeedPreset.Antigravity);

        const int w = 120, h = 80;
        int stride = w * 4;
        var pixels = new byte[stride * h];
        Array.Fill(pixels, (byte)0xEE);
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        bmp.Freeze();

        var ocr = new OcrService();
        var clip = new ClipboardService();
        var cap = new ScreenCaptureService();

        var editor = new Snip.Views.ImageEditorWindow(bmp, ocr, clip, cap);
        editor.ShowActivated = false;
        editor.Left = -20000;
        editor.Top = -20000;
        editor.Show();
        editor.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Assert(editor.IsLoaded, "ImageEditorWindow should complete Loaded lifecycle without error");
        editor.Close();

        var desktop = new CapturedDesktop
        {
            FullImage = bmp,
            BgraPixels = pixels,
            Stride = stride,
            VirtualLeft = 0,
            VirtualTop = 0,
            PhysicalWidth = w,
            PhysicalHeight = h
        };
        var overlay = new Snip.Views.CaptureOverlayWindow(desktop, showMagnifier: true, autoDetectWindows: true);
        overlay.Measure(new Size(w, h));
        overlay.Close();

        var toast = new Snip.Views.ToastNotificationWindow("Test", "Sub", bmp, null, () => { }, () => { });
        toast.Measure(new Size(420, 120));
        toast.Close();

        var trayMenu = new Snip.Views.TrayMenuWindow(
            new Win32Interop.POINT { X = 100, Y = 100 },
            "Alt + A",
            () => { },
            () => { },
            () => { },
            () => { });
        trayMenu.Measure(new Size(260, 200));
        trayMenu.Close();

        var settings = new AppSettings();
        var settingsSvc = new SettingsService();
        using var hotkeySvc = new GlobalHotkeyService();
        using var traySvc = new TrayIconService();
        var coordinator = new CaptureCoordinator(cap, clip, () => settings, () => null, ocr);
        var mainWin = new Snip.Views.MainWindow(settings, settingsSvc, hotkeySvc, coordinator, traySvc);
        mainWin.ShowActivated = false;
        mainWin.Left = -20000;
        mainWin.Top = -20000;
        mainWin.Show();
        mainWin.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Assert(mainWin.IsLoaded, "MainWindow should complete Loaded lifecycle without error");
        mainWin.ForceCloseApplication();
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
