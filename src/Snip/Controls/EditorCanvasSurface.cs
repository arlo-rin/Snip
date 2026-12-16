using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Snip.Models;
using Snip.Services;

namespace Snip.Controls;

public sealed class EditorCanvasSurface : FrameworkElement
{
    public IReadOnlyList<AnnotationItem> Annotations { get; set; } = Array.Empty<AnnotationItem>();
    public AnnotationItem? ActiveDraft { get; set; }
    public AnnotationItem? SelectedAnnotation { get; set; }
    public double Zoom { get; set; } = 1.0;

    public bool IsCropping { get; set; }
    public Rect CropRect { get; set; } = Rect.Empty;

    public bool ShowOcrHighlights { get; set; }
    public IReadOnlyList<OcrLineInfo> OcrLines { get; set; } = Array.Empty<OcrLineInfo>();
    public int HoveredOcrIndex { get; set; } = -1;

    public Color AccentColor { get; set; } = Color.FromRgb(0x25, 0x60, 0xA3);

    public void Refresh() => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth > 0 ? ActualWidth : Width;
        double h = ActualHeight > 0 ? ActualHeight : Height;
        if (w <= 0 || h <= 0 || double.IsNaN(w) || double.IsNaN(h))
            return;

        double invZoom = 1.0 / Math.Clamp(Zoom, 0.1, 10.0);

        // 1. Render vector annotations clipped inside image bounds
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
        AnnotationRenderer.DrawAll(dc, Annotations);
        if (ActiveDraft is not null)
        {
            AnnotationRenderer.Draw(dc, ActiveDraft);
        }
        dc.Pop();

        // 2. Render OCR recognized text box highlights
        if (ShowOcrHighlights && OcrLines.Count > 0)
        {
            var baseFill = new SolidColorBrush(Color.FromArgb(32, AccentColor.R, AccentColor.G, AccentColor.B));
            var hoverFill = new SolidColorBrush(Color.FromArgb(72, AccentColor.R, AccentColor.G, AccentColor.B));
            var borderBrush = new SolidColorBrush(Color.FromArgb(180, AccentColor.R, AccentColor.G, AccentColor.B));
            baseFill.Freeze();
            hoverFill.Freeze();
            borderBrush.Freeze();

            var pen = new Pen(borderBrush, Math.Max(1.0, 1.25 * invZoom));
            pen.Freeze();

            for (int i = 0; i < OcrLines.Count; i++)
            {
                var r = OcrLines[i].Bounds;
                if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;
                dc.DrawRoundedRectangle(
                    i == HoveredOcrIndex ? hoverFill : baseFill,
                    pen,
                    r,
                    3.0 * invZoom,
                    3.0 * invZoom);
            }
        }

        // 3. Render selection box & handles
        if (!IsCropping && SelectedAnnotation is not null)
        {
            DrawSelectionOverlay(dc, SelectedAnnotation, invZoom);
        }

        // 4. Render secondary crop scrim, rule-of-thirds & 8 handles
        if (IsCropping && !CropRect.IsEmpty && CropRect.Width >= 1 && CropRect.Height >= 1)
        {
            DrawCropOverlay(dc, w, h, CropRect, invZoom);
        }
    }

    private void DrawSelectionOverlay(DrawingContext dc, AnnotationItem item, double invZoom)
    {
        var accentBrush = new SolidColorBrush(AccentColor);
        var whiteBrush = Brushes.White;
        accentBrush.Freeze();

        var whitePen = new Pen(whiteBrush, 2.5 * invZoom);
        var accentPen = new Pen(accentBrush, 1.5 * invZoom)
        {
            DashStyle = new DashStyle(new[] { 4.0, 3.0 }, 0)
        };
        var handlePen = new Pen(accentBrush, 1.75 * invZoom);
        whitePen.Freeze();
        accentPen.Freeze();
        handlePen.Freeze();

        if (item is ArrowAnnotation arrow)
        {
            dc.DrawLine(whitePen, arrow.StartPoint, arrow.EndPoint);
            dc.DrawLine(accentPen, arrow.StartPoint, arrow.EndPoint);
            DrawCircularHandle(dc, arrow.StartPoint, 5.5 * invZoom, whiteBrush, handlePen);
            DrawCircularHandle(dc, arrow.EndPoint, 5.5 * invZoom, accentBrush, new Pen(whiteBrush, 1.75 * invZoom));
            return;
        }

        if (item is ShapeAnnotation { ShapeKind: AnnotationShapeKind.Line } line)
        {
            dc.DrawLine(whitePen, line.StartPoint, line.EndPoint);
            dc.DrawLine(accentPen, line.StartPoint, line.EndPoint);
            DrawCircularHandle(dc, line.StartPoint, 5.5 * invZoom, whiteBrush, handlePen);
            DrawCircularHandle(dc, line.EndPoint, 5.5 * invZoom, whiteBrush, handlePen);
            return;
        }

        var bounds = item.GetBounds();
        if (bounds.IsEmpty) return;

        var expanded = Rect.Inflate(bounds, 3.0 * invZoom, 3.0 * invZoom);
        dc.DrawRectangle(null, whitePen, expanded);
        dc.DrawRectangle(null, accentPen, expanded);

        if (item.SupportsResize)
        {
            double handleHalf = 4.2 * invZoom;
            foreach (var pt in Get8HandleCenters(expanded))
            {
                var hr = new Rect(pt.X - handleHalf, pt.Y - handleHalf, handleHalf * 2, handleHalf * 2);
                dc.DrawRoundedRectangle(whiteBrush, handlePen, hr, 2.0 * invZoom, 2.0 * invZoom);
            }
        }
    }

    private void DrawCropOverlay(DrawingContext dc, double canvasW, double canvasH, Rect crop, double invZoom)
    {
        var fullGeo = new RectangleGeometry(new Rect(0, 0, canvasW, canvasH));
        var cropGeo = new RectangleGeometry(crop);
        var scrimGeo = new CombinedGeometry(GeometryCombineMode.Exclude, fullGeo, cropGeo);
        scrimGeo.Freeze();

        var scrimBrush = new SolidColorBrush(Color.FromArgb(146, 0, 0, 0));
        scrimBrush.Freeze();
        dc.DrawGeometry(scrimBrush, null, scrimGeo);

        // Rule of thirds lines inside crop rect
        var gridBrush = new SolidColorBrush(Color.FromArgb(115, 255, 255, 255));
        gridBrush.Freeze();
        var gridPen = new Pen(gridBrush, 1.0 * invZoom);
        gridPen.Freeze();

        double thirdW = crop.Width / 3.0;
        double thirdH = crop.Height / 3.0;
        if (crop.Width > 36 * invZoom && crop.Height > 36 * invZoom)
        {
            dc.DrawLine(gridPen, new Point(crop.Left + thirdW, crop.Top), new Point(crop.Left + thirdW, crop.Bottom));
            dc.DrawLine(gridPen, new Point(crop.Left + thirdW * 2, crop.Top), new Point(crop.Left + thirdW * 2, crop.Bottom));
            dc.DrawLine(gridPen, new Point(crop.Left, crop.Top + thirdH), new Point(crop.Right, crop.Top + thirdH));
            dc.DrawLine(gridPen, new Point(crop.Left, crop.Top + thirdH * 2), new Point(crop.Right, crop.Top + thirdH * 2));
        }

        // Dual-contrast crop border
        var accentBrush = new SolidColorBrush(AccentColor);
        accentBrush.Freeze();
        var outerPen = new Pen(Brushes.White, 2.0 * invZoom);
        var innerPen = new Pen(accentBrush, 1.25 * invZoom);
        outerPen.Freeze();
        innerPen.Freeze();

        dc.DrawRectangle(null, outerPen, crop);
        dc.DrawRectangle(null, innerPen, crop);

        // 8 crisp M3 handles (4 corners + 4 edge pills)
        var handlePen = new Pen(accentBrush, 1.75 * invZoom);
        handlePen.Freeze();

        double cornerSize = 9.0 * invZoom;
        double halfCorner = cornerSize * 0.5;
        var corners = new[]
        {
            new Point(crop.Left, crop.Top),
            new Point(crop.Right, crop.Top),
            new Point(crop.Left, crop.Bottom),
            new Point(crop.Right, crop.Bottom)
        };
        foreach (var c in corners)
        {
            var r = new Rect(c.X - halfCorner, c.Y - halfCorner, cornerSize, cornerSize);
            dc.DrawRoundedRectangle(Brushes.White, handlePen, r, 2.5 * invZoom, 2.5 * invZoom);
        }

        double edgeLong = 14.0 * invZoom;
        double edgeShort = 5.0 * invZoom;
        // Top & Bottom center handles
        dc.DrawRoundedRectangle(Brushes.White, handlePen,
            new Rect(crop.Left + crop.Width * 0.5 - edgeLong * 0.5, crop.Top - edgeShort * 0.5, edgeLong, edgeShort),
            2.5 * invZoom, 2.5 * invZoom);
        dc.DrawRoundedRectangle(Brushes.White, handlePen,
            new Rect(crop.Left + crop.Width * 0.5 - edgeLong * 0.5, crop.Bottom - edgeShort * 0.5, edgeLong, edgeShort),
            2.5 * invZoom, 2.5 * invZoom);
        // Left & Right center handles
        dc.DrawRoundedRectangle(Brushes.White, handlePen,
            new Rect(crop.Left - edgeShort * 0.5, crop.Top + crop.Height * 0.5 - edgeLong * 0.5, edgeShort, edgeLong),
            2.5 * invZoom, 2.5 * invZoom);
        dc.DrawRoundedRectangle(Brushes.White, handlePen,
            new Rect(crop.Right - edgeShort * 0.5, crop.Top + crop.Height * 0.5 - edgeLong * 0.5, edgeShort, edgeLong),
            2.5 * invZoom, 2.5 * invZoom);
    }

    private static void DrawCircularHandle(DrawingContext dc, Point center, double radius, Brush fill, Pen stroke)
    {
        stroke.Freeze();
        dc.DrawEllipse(fill, stroke, center, radius, radius);
    }

    public static Point[] Get8HandleCenters(Rect r) =>
    [
        new Point(r.Left, r.Top),
        new Point(r.Left + r.Width * 0.5, r.Top),
        new Point(r.Right, r.Top),
        new Point(r.Left, r.Top + r.Height * 0.5),
        new Point(r.Right, r.Top + r.Height * 0.5),
        new Point(r.Left, r.Bottom),
        new Point(r.Left + r.Width * 0.5, r.Bottom),
        new Point(r.Right, r.Bottom)
    ];

    public static CropHandle HitTestCropHandle(Rect crop, Point pt, double zoom)
    {
        if (crop.IsEmpty) return CropHandle.None;
        double hitRadius = 11.0 / Math.Clamp(zoom, 0.1, 10.0);

        var handles = new (CropHandle Handle, Point Center)[]
        {
            (CropHandle.TopLeft, new Point(crop.Left, crop.Top)),
            (CropHandle.TopRight, new Point(crop.Right, crop.Top)),
            (CropHandle.BottomLeft, new Point(crop.Left, crop.Bottom)),
            (CropHandle.BottomRight, new Point(crop.Right, crop.Bottom)),
            (CropHandle.Top, new Point(crop.Left + crop.Width * 0.5, crop.Top)),
            (CropHandle.Bottom, new Point(crop.Left + crop.Width * 0.5, crop.Bottom)),
            (CropHandle.Left, new Point(crop.Left, crop.Top + crop.Height * 0.5)),
            (CropHandle.Right, new Point(crop.Right, crop.Top + crop.Height * 0.5))
        };

        foreach (var (handle, center) in handles)
        {
            if (Math.Abs(pt.X - center.X) <= hitRadius && Math.Abs(pt.Y - center.Y) <= hitRadius)
                return handle;
        }

        // Edge band hit-testing for effortless dragging along edges
        if (Math.Abs(pt.Y - crop.Top) <= hitRadius * 0.7 && pt.X >= crop.Left && pt.X <= crop.Right)
            return CropHandle.Top;
        if (Math.Abs(pt.Y - crop.Bottom) <= hitRadius * 0.7 && pt.X >= crop.Left && pt.X <= crop.Right)
            return CropHandle.Bottom;
        if (Math.Abs(pt.X - crop.Left) <= hitRadius * 0.7 && pt.Y >= crop.Top && pt.Y <= crop.Bottom)
            return CropHandle.Left;
        if (Math.Abs(pt.X - crop.Right) <= hitRadius * 0.7 && pt.Y >= crop.Top && pt.Y <= crop.Bottom)
            return CropHandle.Right;

        if (crop.Contains(pt))
            return CropHandle.Move;

        return CropHandle.None;
    }

    public static CropHandle HitTestSelectionHandle(Rect bounds, Point pt, double zoom)
    {
        if (bounds.IsEmpty) return CropHandle.None;
        double invZoom = 1.0 / Math.Clamp(zoom, 0.1, 10.0);
        var expanded = Rect.Inflate(bounds, 3.0 * invZoom, 3.0 * invZoom);
        double hitRadius = 9.0 * invZoom;

        var handles = new (CropHandle Handle, Point Center)[]
        {
            (CropHandle.TopLeft, new Point(expanded.Left, expanded.Top)),
            (CropHandle.Top, new Point(expanded.Left + expanded.Width * 0.5, expanded.Top)),
            (CropHandle.TopRight, new Point(expanded.Right, expanded.Top)),
            (CropHandle.Left, new Point(expanded.Left, expanded.Top + expanded.Height * 0.5)),
            (CropHandle.Right, new Point(expanded.Right, expanded.Top + expanded.Height * 0.5)),
            (CropHandle.BottomLeft, new Point(expanded.Left, expanded.Bottom)),
            (CropHandle.Bottom, new Point(expanded.Left + expanded.Width * 0.5, expanded.Bottom)),
            (CropHandle.BottomRight, new Point(expanded.Right, expanded.Bottom))
        };

        foreach (var (handle, center) in handles)
        {
            if (Math.Abs(pt.X - center.X) <= hitRadius && Math.Abs(pt.Y - center.Y) <= hitRadius)
                return handle;
        }

        return CropHandle.None;
    }
}
