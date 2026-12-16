using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snip.Models;

namespace Snip.Services;

public static class AnnotationRenderer
{
    public const double TextPadX = 10.0;
    public const double TextPadY = 5.0;

    private static readonly Typeface RegularTypeface = new(
        new FontFamily("Microsoft YaHei UI, Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);

    private static readonly Typeface BoldTypeface = new(
        new FontFamily("Microsoft YaHei UI, Segoe UI Variable Text, Segoe UI"),
        FontStyles.Normal,
        FontWeights.SemiBold,
        FontStretches.Normal);

    public static void DrawAll(DrawingContext dc, IReadOnlyList<AnnotationItem> annotations)
    {
        for (int i = 0; i < annotations.Count; i++)
        {
            Draw(dc, annotations[i]);
        }
    }

    public static void Draw(DrawingContext dc, AnnotationItem item)
    {
        switch (item)
        {
            case BrushAnnotation brushItem:
                DrawBrush(dc, brushItem);
                break;
            case ShapeAnnotation shapeItem:
                DrawShape(dc, shapeItem);
                break;
            case ArrowAnnotation arrowItem:
                DrawArrow(dc, arrowItem);
                break;
            case TextAnnotation textItem:
                DrawText(dc, textItem);
                break;
        }
    }

    private static void DrawBrush(DrawingContext dc, BrushAnnotation item)
    {
        if (item.Points.Count == 0)
            return;

        Color drawColor = item.IsHighlighter
            ? Color.FromArgb(115, item.Color.R, item.Color.G, item.Color.B)
            : item.Color;

        var brush = CreateFrozenBrush(drawColor);
        double thickness = item.IsHighlighter ? Math.Max(10.0, item.StrokeThickness * 2.4) : item.StrokeThickness;

        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        var geo = AnnotationGeometryHelper.BuildSmoothBrushGeometry(item.Points);
        dc.DrawGeometry(null, pen, geo);
    }

    private static void DrawShape(DrawingContext dc, ShapeAnnotation item)
    {
        var strokeBrush = CreateFrozenBrush(item.Color);
        var pen = new Pen(strokeBrush, item.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        if (item.ShapeKind == AnnotationShapeKind.Line)
        {
            dc.DrawLine(pen, item.StartPoint, item.EndPoint);
            return;
        }

        var rect = item.NormalizedRect;
        if (rect.Width < 0.5 && rect.Height < 0.5)
            return;

        Brush? fillBrush = item.FillMode switch
        {
            ShapeFillMode.Solid => strokeBrush,
            ShapeFillMode.Translucent => CreateFrozenBrush(Color.FromArgb(64, item.Color.R, item.Color.G, item.Color.B)),
            _ => null
        };

        Pen? drawPen = item.FillMode == ShapeFillMode.Solid ? null : pen;

        switch (item.ShapeKind)
        {
            case AnnotationShapeKind.Rectangle:
            case AnnotationShapeKind.Square:
                dc.DrawRectangle(fillBrush, drawPen, rect);
                break;

            case AnnotationShapeKind.RoundedRectangle:
            {
                double radius = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.16, 4.0, 28.0);
                dc.DrawRoundedRectangle(fillBrush, drawPen, rect, radius, radius);
                break;
            }

            case AnnotationShapeKind.Circle:
            case AnnotationShapeKind.Ellipse:
            {
                double rx = rect.Width * 0.5;
                double ry = rect.Height * 0.5;
                var center = new Point(rect.X + rx, rect.Y + ry);
                dc.DrawEllipse(fillBrush, drawPen, center, rx, ry);
                break;
            }

            case AnnotationShapeKind.Triangle:
            case AnnotationShapeKind.Diamond:
            case AnnotationShapeKind.Pentagon:
            case AnnotationShapeKind.Hexagon:
            case AnnotationShapeKind.Star:
            {
                var pts = AnnotationGeometryHelper.BuildPolygonPoints(item.ShapeKind, rect);
                if (pts.Count < 3) return;

                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(pts[0], isFilled: fillBrush is not null, isClosed: true);
                    for (int i = 1; i < pts.Count; i++)
                    {
                        ctx.LineTo(pts[i], isStroked: true, isSmoothJoin: true);
                    }
                }
                geo.Freeze();
                dc.DrawGeometry(fillBrush, drawPen, geo);
                break;
            }
        }
    }

    private static void DrawArrow(DrawingContext dc, ArrowAnnotation item)
    {
        if (AnnotationGeometryHelper.Distance(item.StartPoint, item.EndPoint) < 1.5)
            return;

        var brush = CreateFrozenBrush(item.Color);
        var pen = new Pen(brush, item.StrokeThickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Flat,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();

        var (shaftEnd, headPts) = AnnotationGeometryHelper.ComputeArrowGeometry(
            item.StartPoint, item.EndPoint, item.StrokeThickness);

        dc.DrawLine(pen, item.StartPoint, shaftEnd);

        var headGeo = new StreamGeometry();
        using (var ctx = headGeo.Open())
        {
            ctx.BeginFigure(headPts[0], isFilled: true, isClosed: true);
            for (int i = 1; i < headPts.Length; i++)
            {
                ctx.LineTo(headPts[i], isStroked: false, isSmoothJoin: true);
            }
        }
        headGeo.Freeze();
        dc.DrawGeometry(brush, null, headGeo);
    }

    private static void DrawText(DrawingContext dc, TextAnnotation item)
    {
        if (string.IsNullOrWhiteSpace(item.Text))
            return;

        var typeface = item.IsBold ? BoldTypeface : RegularTypeface;
        var textBrush = CreateFrozenBrush(item.Color);

        var formatted = new FormattedText(
            item.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            item.FontSize,
            textBrush,
            1.0);

        var textOrigin = item.BackdropMode == TextBackdropMode.Pill
            ? new Point(item.Position.X + TextPadX, item.Position.Y + TextPadY)
            : item.Position;

        if (item.BackdropMode == TextBackdropMode.Pill)
        {
            var pillRect = new Rect(
                item.Position.X,
                item.Position.Y,
                formatted.WidthIncludingTrailingWhitespace + TextPadX * 2,
                formatted.Height + TextPadY * 2);

            bool isLightText = IsLightColor(item.Color);
            var bgBrush = CreateFrozenBrush(isLightText
                ? Color.FromArgb(215, 24, 24, 27)
                : Color.FromArgb(236, 255, 255, 255));
            var borderBrush = CreateFrozenBrush(isLightText
                ? Color.FromArgb(90, 255, 255, 255)
                : Color.FromArgb(110, item.Color.R, item.Color.G, item.Color.B));

            var borderPen = new Pen(borderBrush, 1.25);
            borderPen.Freeze();

            double radius = Math.Clamp(item.FontSize * 0.38, 6.0, 14.0);
            dc.DrawRoundedRectangle(bgBrush, borderPen, pillRect, radius, radius);
        }
        else if (item.BackdropMode == TextBackdropMode.Shadow)
        {
            bool isLightText = IsLightColor(item.Color);
            var shadowBrush = CreateFrozenBrush(isLightText
                ? Color.FromArgb(185, 0, 0, 0)
                : Color.FromArgb(190, 255, 255, 255));

            var shadowText = new FormattedText(
                item.Text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                item.FontSize,
                shadowBrush,
                1.0);

            dc.DrawText(shadowText, new Point(textOrigin.X + 1.2, textOrigin.Y + 1.2));
        }

        dc.DrawText(formatted, textOrigin);
    }

    public static Rect MeasureTextBounds(TextAnnotation item)
    {
        if (string.IsNullOrEmpty(item.Text))
            return Rect.Empty;

        var typeface = item.IsBold ? BoldTypeface : RegularTypeface;
        var formatted = new FormattedText(
            item.Text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            item.FontSize,
            Brushes.Black,
            1.0);

        double w = Math.Max(8.0, formatted.WidthIncludingTrailingWhitespace);
        double h = Math.Max(item.FontSize, formatted.Height);

        if (item.BackdropMode == TextBackdropMode.Pill)
        {
            return new Rect(item.Position.X, item.Position.Y, w + TextPadX * 2, h + TextPadY * 2);
        }

        return new Rect(item.Position.X, item.Position.Y, w, h);
    }

    public static bool IsLightColor(Color c)
    {
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        return lum > 0.62;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }
}

public sealed class ImageRenderService
{
    public BitmapSource NormalizeTo96DpiBgr32(BitmapSource source)
    {
        if (source.Format == PixelFormats.Bgr32 &&
            Math.Abs(source.DpiX - 96.0) < 0.01 &&
            Math.Abs(source.DpiY - 96.0) < 0.01)
        {
            if (!source.IsFrozen)
                source.Freeze();
            return source;
        }

        BitmapSource formatted = source.Format == PixelFormats.Bgr32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);

        int w = formatted.PixelWidth;
        int h = formatted.PixelHeight;
        int stride = w * 4;
        var pixels = new byte[stride * h];
        formatted.CopyPixels(pixels, stride, 0);

        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    public BitmapSource CropBitmap(BitmapSource source, Int32Rect cropRect)
    {
        var normalized = NormalizeTo96DpiBgr32(source);

        int x = Math.Clamp(cropRect.X, 0, normalized.PixelWidth - 1);
        int y = Math.Clamp(cropRect.Y, 0, normalized.PixelHeight - 1);
        int w = Math.Clamp(cropRect.Width, 1, normalized.PixelWidth - x);
        int h = Math.Clamp(cropRect.Height, 1, normalized.PixelHeight - y);

        var cropped = new CroppedBitmap(normalized, new Int32Rect(x, y, w, h));
        int stride = w * 4;
        var buffer = new byte[stride * h];
        cropped.CopyPixels(buffer, stride, 0);

        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, buffer, stride);
        result.Freeze();
        return result;
    }

    public BitmapSource RenderAnnotatedBitmap(BitmapSource baseImage, IReadOnlyList<AnnotationItem> annotations)
    {
        var normalized = NormalizeTo96DpiBgr32(baseImage);
        if (annotations.Count == 0)
            return normalized;

        int w = normalized.PixelWidth;
        int h = normalized.PixelHeight;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            dc.DrawImage(normalized, new Rect(0, 0, w, h));
            AnnotationRenderer.DrawAll(dc, annotations);
            dc.Pop();
        }

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);

        // Flatten to opaque Bgr32 for universal clipboard & PNG compatibility
        var bgr = new FormatConvertedBitmap(rtb, PixelFormats.Bgr32, null, 0);
        int stride = w * 4;
        var pixels = new byte[stride * h];
        bgr.CopyPixels(pixels, stride, 0);

        var frozen = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        frozen.Freeze();
        return frozen;
    }
}
