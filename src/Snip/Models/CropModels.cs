using System;
using System.Windows;

namespace Snip.Models;

public enum CropHandle
{
    None,
    Move,
    TopLeft,
    Top,
    TopRight,
    Left,
    Right,
    BottomLeft,
    Bottom,
    BottomRight
}

public enum CropAspectPreset
{
    Free,
    Square1x1,
    Ratio4x3,
    Ratio16x9
}

public static class CropRegionHelper
{
    public const double MinCropSize = 8.0;

    public static double? GetAspectRatio(CropAspectPreset preset) => preset switch
    {
        CropAspectPreset.Square1x1 => 1.0,
        CropAspectPreset.Ratio4x3 => 4.0 / 3.0,
        CropAspectPreset.Ratio16x9 => 16.0 / 9.0,
        _ => null
    };

    public static Rect EnforceAspectRatio(
        Rect current,
        double imageWidth,
        double imageHeight,
        double? aspectRatio,
        double minSize = MinCropSize)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
            return Rect.Empty;

        Rect clamped = ClampRectToBounds(current, imageWidth, imageHeight, minSize);
        if (!aspectRatio.HasValue || aspectRatio.Value <= 0)
            return clamped;

        double ratio = aspectRatio.Value;
        double cx = clamped.X + clamped.Width * 0.5;
        double cy = clamped.Y + clamped.Height * 0.5;

        double w = clamped.Width;
        double h = w / ratio;
        if (h > clamped.Height)
        {
            h = clamped.Height;
            w = h * ratio;
        }

        if (w < minSize)
        {
            w = Math.Min(imageWidth, minSize);
            h = w / ratio;
        }
        if (h < minSize)
        {
            h = Math.Min(imageHeight, minSize);
            w = h * ratio;
        }

        if (w > imageWidth)
        {
            w = imageWidth;
            h = w / ratio;
        }
        if (h > imageHeight)
        {
            h = imageHeight;
            w = h * ratio;
        }

        double x = Math.Clamp(cx - w * 0.5, 0, Math.Max(0, imageWidth - w));
        double y = Math.Clamp(cy - h * 0.5, 0, Math.Max(0, imageHeight - h));
        return new Rect(x, y, w, h);
    }

    public static Rect MoveCropRect(Rect startRect, Vector delta, double imageWidth, double imageHeight)
    {
        double x = Math.Clamp(startRect.X + delta.X, 0, Math.Max(0, imageWidth - startRect.Width));
        double y = Math.Clamp(startRect.Y + delta.Y, 0, Math.Max(0, imageHeight - startRect.Height));
        return new Rect(x, y, startRect.Width, startRect.Height);
    }

    public static Rect ResizeCropRect(
        Rect startRect,
        CropHandle handle,
        Vector delta,
        double imageWidth,
        double imageHeight,
        double? aspectRatio,
        double minSize = MinCropSize)
    {
        if (handle == CropHandle.Move)
            return MoveCropRect(startRect, delta, imageWidth, imageHeight);
        if (handle == CropHandle.None)
            return startRect;

        double effMinW = Math.Min(minSize, imageWidth);
        double effMinH = Math.Min(minSize, imageHeight);

        double left = startRect.Left;
        double top = startRect.Top;
        double right = startRect.Right;
        double bottom = startRect.Bottom;

        switch (handle)
        {
            case CropHandle.TopLeft:
                left = Math.Clamp(left + delta.X, 0, right - effMinW);
                top = Math.Clamp(top + delta.Y, 0, bottom - effMinH);
                break;
            case CropHandle.Top:
                top = Math.Clamp(top + delta.Y, 0, bottom - effMinH);
                break;
            case CropHandle.TopRight:
                right = Math.Clamp(right + delta.X, left + effMinW, imageWidth);
                top = Math.Clamp(top + delta.Y, 0, bottom - effMinH);
                break;
            case CropHandle.Left:
                left = Math.Clamp(left + delta.X, 0, right - effMinW);
                break;
            case CropHandle.Right:
                right = Math.Clamp(right + delta.X, left + effMinW, imageWidth);
                break;
            case CropHandle.BottomLeft:
                left = Math.Clamp(left + delta.X, 0, right - effMinW);
                bottom = Math.Clamp(bottom + delta.Y, top + effMinH, imageHeight);
                break;
            case CropHandle.Bottom:
                bottom = Math.Clamp(bottom + delta.Y, top + effMinH, imageHeight);
                break;
            case CropHandle.BottomRight:
                right = Math.Clamp(right + delta.X, left + effMinW, imageWidth);
                bottom = Math.Clamp(bottom + delta.Y, top + effMinH, imageHeight);
                break;
        }

        if (!aspectRatio.HasValue || aspectRatio.Value <= 0)
        {
            return new Rect(left, top, Math.Max(effMinW, right - left), Math.Max(effMinH, bottom - top));
        }

        double ratio = aspectRatio.Value;
        double w = right - left;
        double h = bottom - top;

        // Adjust dependent dimension while anchoring opposite edge/corner
        bool adjustHeightFromWidth = handle is CropHandle.Left or CropHandle.Right ||
            (handle is CropHandle.TopLeft or CropHandle.TopRight or CropHandle.BottomLeft or CropHandle.BottomRight &&
             Math.Abs(delta.X) >= Math.Abs(delta.Y) * ratio);

        if (adjustHeightFromWidth)
        {
            h = w / ratio;
            if (handle is CropHandle.TopLeft or CropHandle.TopRight)
            {
                if (bottom - h < 0)
                {
                    h = bottom;
                    w = h * ratio;
                }
                top = bottom - h;
                if (handle == CropHandle.TopLeft) left = right - w;
                else right = left + w;
            }
            else if (handle is CropHandle.BottomLeft or CropHandle.BottomRight)
            {
                if (top + h > imageHeight)
                {
                    h = imageHeight - top;
                    w = h * ratio;
                }
                bottom = top + h;
                if (handle == CropHandle.BottomLeft) left = right - w;
                else right = left + w;
            }
            else
            {
                double cy = (top + bottom) * 0.5;
                if (h > imageHeight)
                {
                    h = imageHeight;
                    w = h * ratio;
                }
                top = Math.Clamp(cy - h * 0.5, 0, Math.Max(0, imageHeight - h));
                bottom = top + h;
                if (handle == CropHandle.Left) left = right - w;
                else right = left + w;
            }
        }
        else
        {
            w = h * ratio;
            if (handle is CropHandle.TopLeft or CropHandle.BottomLeft)
            {
                if (right - w < 0)
                {
                    w = right;
                    h = w / ratio;
                }
                left = right - w;
                if (handle == CropHandle.TopLeft) top = bottom - h;
                else bottom = top + h;
            }
            else if (handle is CropHandle.TopRight or CropHandle.BottomRight)
            {
                if (left + w > imageWidth)
                {
                    w = imageWidth - left;
                    h = w / ratio;
                }
                right = left + w;
                if (handle == CropHandle.TopRight) top = bottom - h;
                else bottom = top + h;
            }
            else
            {
                double cx = (left + right) * 0.5;
                if (w > imageWidth)
                {
                    w = imageWidth;
                    h = w / ratio;
                }
                left = Math.Clamp(cx - w * 0.5, 0, Math.Max(0, imageWidth - w));
                right = left + w;
                if (handle == CropHandle.Top) top = bottom - h;
                else bottom = top + h;
            }
        }

        return ClampRectToBounds(new Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top)),
            imageWidth, imageHeight, 1.0);
    }

    public static Rect ClampRectToBounds(Rect rect, double imageWidth, double imageHeight, double minSize = MinCropSize)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
            return Rect.Empty;

        double effMinW = Math.Min(minSize, imageWidth);
        double effMinH = Math.Min(minSize, imageHeight);

        double w = Math.Clamp(rect.Width, effMinW, imageWidth);
        double h = Math.Clamp(rect.Height, effMinH, imageHeight);
        double x = Math.Clamp(rect.X, 0, Math.Max(0, imageWidth - w));
        double y = Math.Clamp(rect.Y, 0, Math.Max(0, imageHeight - h));
        return new Rect(x, y, w, h);
    }

    public static Int32Rect ToPixelInt32Rect(Rect rect, int imageWidth, int imageHeight)
    {
        int x = Math.Clamp((int)Math.Round(rect.X), 0, Math.Max(0, imageWidth - 1));
        int y = Math.Clamp((int)Math.Round(rect.Y), 0, Math.Max(0, imageHeight - 1));
        int w = Math.Clamp((int)Math.Round(rect.Width), 1, Math.Max(1, imageWidth - x));
        int h = Math.Clamp((int)Math.Round(rect.Height), 1, Math.Max(1, imageHeight - y));
        return new Int32Rect(x, y, w, h);
    }
}
