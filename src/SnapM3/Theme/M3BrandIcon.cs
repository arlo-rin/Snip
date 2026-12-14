using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SnapM3.Native;

namespace SnapM3.Theme;

public static class M3BrandIcon
{
    public static Icon CreateDynamicTrayIcon(M3ColorScheme scheme)
    {
        bool darkTaskbar = ThemeManager.IsSystemTaskbarDarkMode();
        Color lineColor = darkTaskbar
            ? Color.FromArgb(255, 242, 244, 248)
            : Color.FromArgb(255, 43, 48, 56);

        using var bmp = RenderBitmap(32, lineColor);
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            Win32Interop.DestroyIcon(hIcon);
        }
    }

    public static Bitmap RenderBitmap(int size, Color lineColor)
    {
        return RenderBitmapCore(size, lineColor, outlineColor: null);
    }

    public static Bitmap RenderOutlinedBitmap(int size, Color coreColor, Color outlineColor)
    {
        return RenderBitmapCore(size, coreColor, outlineColor);
    }

    private static Bitmap RenderBitmapCore(int size, Color lineColor, Color? outlineColor)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.Clear(Color.Transparent);

        float scale = size / 24f;
        float stroke = size switch
        {
            <= 16 => 1.75f,
            <= 24 => 2.25f,
            <= 32 => 2.75f,
            _ => 1.85f * scale
        };

        // Calibrated on 24x24 grid so 6 and 18 land cleanly on integer pixels at 16/24/32/48/64
        float xLow = 6f * scale;
        float xHigh = 18f * scale;
        float yLow = 6f * scale;
        float yHigh = 18f * scale;

        float marginMin = 2.4f * scale;
        float marginMax = 21.6f * scale;
        float r = 1.9f * scale;
        float extraGap = outlineColor.HasValue ? 0.7f * scale : 0f;
        float gap = (size <= 20 ? 3.5f * scale : 3.2f * scale) + extraGap;

        if (outlineColor is Color oc)
        {
            float outlineStroke = stroke + Math.Max(1.0f, 1.1f * scale);
            using var outlinePen = CreateRoundPen(oc, outlineStroke);
            DrawCropGeometry(g, outlinePen, xLow, xHigh, yLow, yHigh, marginMin, marginMax, r, gap);
        }

        using var pen = CreateRoundPen(lineColor, stroke);
        DrawCropGeometry(g, pen, xLow, xHigh, yLow, yHigh, marginMin, marginMax, r, gap);

        return bmp;
    }

    private static Pen CreateRoundPen(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
    };

    private static void DrawCropGeometry(
        Graphics g, Pen pen,
        float xLow, float xHigh, float yLow, float yHigh,
        float marginMin, float marginMax, float r, float gap)
    {
        // 1. Top overhang tail
        g.DrawLine(pen, xLow, marginMin, xLow, yLow);

        // 2. Left overhang tail
        g.DrawLine(pen, marginMin, yLow, xLow, yLow);

        // 3. Continuous primary L-bar
        using (var primaryL = new GraphicsPath())
        {
            primaryL.AddLine(xLow, yLow, xLow, yHigh - r);
            primaryL.AddArc(xLow, yHigh - r * 2f, r * 2f, r * 2f, 180, -90);
            primaryL.AddLine(xLow + r, yHigh, marginMax, yHigh);
            g.DrawPath(pen, primaryL);
        }

        // 4. Secondary L-bar with clean gaps
        using (var secondaryL = new GraphicsPath())
        {
            secondaryL.AddLine(xLow + gap, yLow, xHigh - r, yLow);
            secondaryL.AddArc(xHigh - r * 2f, yLow, r * 2f, r * 2f, 270, 90);
            secondaryL.AddLine(xHigh, yLow + r, xHigh, yHigh - gap);
            g.DrawPath(pen, secondaryL);
        }

        // 5. Bottom overhang tail
        g.DrawLine(pen, xHigh, yHigh, xHigh, marginMax);
    }
}
