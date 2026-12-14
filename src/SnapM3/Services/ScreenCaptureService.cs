using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapM3.Native;

namespace SnapM3.Services;

public sealed class CapturedDesktop
{
    public required BitmapSource FullImage { get; init; }
    public required byte[] BgraPixels { get; init; }
    public required int Stride { get; init; }
    public required int VirtualLeft { get; init; }
    public required int VirtualTop { get; init; }
    public required int PhysicalWidth { get; init; }
    public required int PhysicalHeight { get; init; }
    public IReadOnlyList<Int32Rect> WindowsInZOrder { get; init; } = Array.Empty<Int32Rect>();

    public Color SamplePixel(int px, int py)
    {
        px = Math.Clamp(px, 0, PhysicalWidth - 1);
        py = Math.Clamp(py, 0, PhysicalHeight - 1);
        int offset = py * Stride + px * 4;
        if (offset + 3 >= BgraPixels.Length)
            return Colors.Black;

        byte b = BgraPixels[offset];
        byte g = BgraPixels[offset + 1];
        byte r = BgraPixels[offset + 2];
        return Color.FromRgb(r, g, b);
    }
}

public static class CaptureGeometry
{
    /// <summary>
    /// Maps two WPF logical coordinates on the overlay canvas into a clamped physical pixel rectangle
    /// inside the captured virtual desktop bitmap. Works seamlessly across single, multi-monitor,
    /// negative virtual origins, and mixed-DPI setups.
    /// </summary>
    public static Int32Rect MapSelectionToPhysicalRect(
        Point logicalStart,
        Point logicalEnd,
        double canvasWidth,
        double canvasHeight,
        int imagePixelWidth,
        int imagePixelHeight)
    {
        if (canvasWidth <= 0 || canvasHeight <= 0 || imagePixelWidth <= 0 || imagePixelHeight <= 0)
            return Int32Rect.Empty;

        double scaleX = imagePixelWidth / canvasWidth;
        double scaleY = imagePixelHeight / canvasHeight;

        double minX = Math.Min(logicalStart.X, logicalEnd.X);
        double minY = Math.Min(logicalStart.Y, logicalEnd.Y);
        double maxX = Math.Max(logicalStart.X, logicalEnd.X);
        double maxY = Math.Max(logicalStart.Y, logicalEnd.Y);

        int x = (int)Math.Round(minX * scaleX);
        int y = (int)Math.Round(minY * scaleY);
        int right = (int)Math.Round(maxX * scaleX);
        int bottom = (int)Math.Round(maxY * scaleY);

        x = Math.Clamp(x, 0, imagePixelWidth);
        y = Math.Clamp(y, 0, imagePixelHeight);
        right = Math.Clamp(right, x, imagePixelWidth);
        bottom = Math.Clamp(bottom, y, imagePixelHeight);

        int width = right - x;
        int height = bottom - y;
        if (width <= 0 || height <= 0)
            return Int32Rect.Empty;

        return new Int32Rect(x, y, width, height);
    }

    /// <summary>
    /// Finds the topmost visible window in Z-order containing the point (or within edgeSnapPixels
    /// of a window's border when not directly covered by another window).
    /// </summary>
    public static Int32Rect FindWindowAtPoint(
        IReadOnlyList<Int32Rect> windowsInZOrder,
        int px,
        int py,
        int edgeSnapPixels = 8)
    {
        if (windowsInZOrder.Count == 0)
            return Int32Rect.Empty;

        // 1. Direct Z-order hit test (topmost window directly under cursor)
        Int32Rect directHit = Int32Rect.Empty;
        for (int i = 0; i < windowsInZOrder.Count; i++)
        {
            var r = windowsInZOrder[i];
            if (px >= r.X && px < r.X + r.Width &&
                py >= r.Y && py < r.Y + r.Height)
            {
                directHit = r;
                break;
            }
        }

        // 2. If cursor is right near an upper window's edge (within edgeSnapPixels),
        //    snap smoothly to that window even before crossing into it (unless directly inside it).
        if (edgeSnapPixels > 0)
        {
            for (int i = 0; i < windowsInZOrder.Count; i++)
            {
                var r = windowsInZOrder[i];
                if (!directHit.IsEmpty && r == directHit)
                    break;

                bool inExpanded =
                    px >= r.X - edgeSnapPixels && px < r.X + r.Width + edgeSnapPixels &&
                    py >= r.Y - edgeSnapPixels && py < r.Y + r.Height + edgeSnapPixels;

                if (inExpanded)
                    return r;
            }
        }

        return directHit;
    }
}

public sealed class ScreenCaptureService
{
    public CapturedDesktop CaptureVirtualDesktop(bool includeCursor)
    {
        int vx = Win32Interop.GetSystemMetrics(Win32Interop.SM_XVIRTUALSCREEN);
        int vy = Win32Interop.GetSystemMetrics(Win32Interop.SM_YVIRTUALSCREEN);
        int vw = Win32Interop.GetSystemMetrics(Win32Interop.SM_CXVIRTUALSCREEN);
        int vh = Win32Interop.GetSystemMetrics(Win32Interop.SM_CYVIRTUALSCREEN);

        if (vw <= 0 || vh <= 0)
            throw new InvalidOperationException("无法获取屏幕尺寸。");

        IntPtr screenDc = IntPtr.Zero;
        IntPtr memDc = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldObj = IntPtr.Zero;

        try
        {
            screenDc = Win32Interop.GetDC(IntPtr.Zero);
            memDc = Win32Interop.CreateCompatibleDC(screenDc);
            hBitmap = Win32Interop.CreateCompatibleBitmap(screenDc, vw, vh);
            oldObj = Win32Interop.SelectObject(memDc, hBitmap);

            bool ok = Win32Interop.BitBlt(
                memDc, 0, 0, vw, vh,
                screenDc, vx, vy,
                Win32Interop.SRCCOPY | Win32Interop.CAPTUREBLT);

            if (!ok)
                throw new InvalidOperationException("屏幕画面捕获失败 (BitBlt)。");

            if (includeCursor)
            {
                DrawCursorIntoDc(memDc, vx, vy);
            }

            // Detach bitmap before converting to WPF BitmapSource
            Win32Interop.SelectObject(memDc, oldObj);
            oldObj = IntPtr.Zero;

            var rawBitmap = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            // Normalize to Bgr32 / Bgra32 with opaque alpha for fast sampling & universal compatibility
            var formatted = new FormatConvertedBitmap(rawBitmap, PixelFormats.Bgr32, null, 0);
            int stride = vw * 4;
            var pixels = new byte[stride * vh];
            formatted.CopyPixels(pixels, stride, 0);

            var frozenImage = BitmapSource.Create(
                vw, vh, 96, 96,
                PixelFormats.Bgr32, null,
                pixels, stride);
            frozenImage.Freeze();

            var windows = EnumerateVisibleWindows(vx, vy, vw, vh);

            return new CapturedDesktop
            {
                FullImage = frozenImage,
                BgraPixels = pixels,
                Stride = stride,
                VirtualLeft = vx,
                VirtualTop = vy,
                PhysicalWidth = vw,
                PhysicalHeight = vh,
                WindowsInZOrder = windows
            };
        }
        finally
        {
            if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero)
                Win32Interop.SelectObject(memDc, oldObj);
            if (hBitmap != IntPtr.Zero)
                Win32Interop.DeleteObject(hBitmap);
            if (memDc != IntPtr.Zero)
                Win32Interop.DeleteDC(memDc);
            if (screenDc != IntPtr.Zero)
                Win32Interop.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public BitmapSource CropRegion(CapturedDesktop desktop, Int32Rect physicalRect)
    {
        int x = Math.Clamp(physicalRect.X, 0, desktop.PhysicalWidth - 1);
        int y = Math.Clamp(physicalRect.Y, 0, desktop.PhysicalHeight - 1);
        int w = Math.Clamp(physicalRect.Width, 1, desktop.PhysicalWidth - x);
        int h = Math.Clamp(physicalRect.Height, 1, desktop.PhysicalHeight - y);

        var cropped = new CroppedBitmap(desktop.FullImage, new Int32Rect(x, y, w, h));
        int stride = w * 4;
        var buffer = new byte[stride * h];
        cropped.CopyPixels(buffer, stride, 0);

        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, buffer, stride);
        result.Freeze();
        return result;
    }

    public void SaveAsPng(BitmapSource image, string filePath)
    {
        string? directory = System.IO.Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
            System.IO.Directory.CreateDirectory(directory);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var fs = System.IO.File.Create(filePath);
        encoder.Save(fs);
    }

    private static void DrawCursorIntoDc(IntPtr memDc, int virtualLeft, int virtualTop)
    {
        var cursorInfo = new Win32Interop.CURSORINFO
        {
            cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Win32Interop.CURSORINFO>()
        };

        if (!Win32Interop.GetCursorInfo(ref cursorInfo) ||
            (cursorInfo.flags & Win32Interop.CURSOR_SHOWING) == 0 ||
            cursorInfo.hCursor == IntPtr.Zero)
        {
            return;
        }

        int drawX = cursorInfo.ptScreenPos.X - virtualLeft;
        int drawY = cursorInfo.ptScreenPos.Y - virtualTop;

        if (Win32Interop.GetIconInfo(cursorInfo.hCursor, out var iconInfo))
        {
            drawX -= iconInfo.xHotspot;
            drawY -= iconInfo.yHotspot;
            if (iconInfo.hbmMask != IntPtr.Zero) Win32Interop.DeleteObject(iconInfo.hbmMask);
            if (iconInfo.hbmColor != IntPtr.Zero) Win32Interop.DeleteObject(iconInfo.hbmColor);
        }

        Win32Interop.DrawIconEx(
            memDc, drawX, drawY, cursorInfo.hCursor,
            0, 0, 0, IntPtr.Zero, Win32Interop.DI_NORMAL);
    }

    private static IReadOnlyList<Int32Rect> EnumerateVisibleWindows(
        int virtualLeft,
        int virtualTop,
        int virtualWidth,
        int virtualHeight)
    {
        var results = new List<Int32Rect>();
        var className = new StringBuilder(128);

        Win32Interop.EnumWindows((hwnd, _) =>
        {
            if (!Win32Interop.IsWindowVisible(hwnd) || Win32Interop.IsIconic(hwnd))
                return true;

            if (Win32Interop.IsWindowCloaked(hwnd))
                return true;

            int exStyle = Win32Interop.GetWindowLong(hwnd, Win32Interop.GWL_EXSTYLE);
            if ((exStyle & Win32Interop.WS_EX_TRANSPARENT) != 0)
                return true;

            if ((exStyle & Win32Interop.WS_EX_LAYERED) != 0 &&
                Win32Interop.GetLayeredWindowAttributes(hwnd, out uint _, out byte alpha, out uint flags) &&
                (flags & Win32Interop.LWA_ALPHA) != 0 &&
                alpha == 0)
            {
                return true;
            }

            className.Clear();
            if (Win32Interop.GetClassName(hwnd, className, className.Capacity) > 0)
            {
                string cls = className.ToString();
                if (cls is "Progman" or "WorkerW" or "EdgeUiInputTopWndClass" or
                    "Shell_DismissActivationWindow" or "Windows.Internal.Shell.TabProxyWindow" or
                    "DummyDWMListenerWindow" or "ForegroundStaging")
                {
                    return true;
                }
            }

            if (!Win32Interop.TryGetExtendedFrameBounds(hwnd, out var rawRect))
                return true;

            int x = Math.Clamp(rawRect.Left - virtualLeft, 0, virtualWidth);
            int y = Math.Clamp(rawRect.Top - virtualTop, 0, virtualHeight);
            int right = Math.Clamp(rawRect.Right - virtualLeft, x, virtualWidth);
            int bottom = Math.Clamp(rawRect.Bottom - virtualTop, y, virtualHeight);
            int w = right - x;
            int h = bottom - y;

            // Ignore tiny helper windows
            if (w < 24 || h < 24)
                return true;

            // Ignore invisible full-desktop shells
            if (w == virtualWidth && h == virtualHeight &&
                (exStyle & Win32Interop.WS_EX_TOOLWINDOW) != 0)
            {
                return true;
            }

            results.Add(new Int32Rect(x, y, w, h));
            return true;
        }, IntPtr.Zero);

        return results;
    }
}
