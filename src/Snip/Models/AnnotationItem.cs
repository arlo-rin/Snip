using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Snip.Models;

public enum EditorTool
{
    Select,
    Brush,
    Arrow,
    Shape,
    Text,
    Crop
}

public enum AnnotationShapeKind
{
    Square,
    Rectangle,
    Circle,
    Ellipse,
    RoundedRectangle,
    Line,
    Triangle,
    Diamond,
    Pentagon,
    Hexagon,
    Star
}

public enum ShapeFillMode
{
    Outline,
    Translucent,
    Solid
}

public enum TextBackdropMode
{
    Shadow,
    Pill,
    None
}

public abstract class AnnotationItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Color Color { get; set; } = Color.FromRgb(0xEF, 0x44, 0x44);
    public double StrokeThickness { get; set; } = 4.0;

    public abstract AnnotationItem Clone();
    public abstract Rect GetBounds();
    public abstract bool HitTest(Point pt, double tolerance);
    public abstract void Translate(double dx, double dy);
    public virtual bool SupportsResize => false;
    public virtual void ResizeToBounds(Rect newBounds) { }
}

public sealed class BrushAnnotation : AnnotationItem
{
    public List<Point> Points { get; init; } = new();
    public bool IsHighlighter { get; set; }

    public override AnnotationItem Clone() => new BrushAnnotation
    {
        Id = Id,
        Color = Color,
        StrokeThickness = StrokeThickness,
        IsHighlighter = IsHighlighter,
        Points = new List<Point>(Points)
    };

    public override Rect GetBounds()
    {
        if (Points.Count == 0)
            return Rect.Empty;

        double minX = Points[0].X, maxX = Points[0].X;
        double minY = Points[0].Y, maxY = Points[0].Y;
        for (int i = 1; i < Points.Count; i++)
        {
            var p = Points[i];
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
        }

        double pad = Math.Max(4.0, StrokeThickness * 0.5);
        return new Rect(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
    }

    public override bool HitTest(Point pt, double tolerance)
    {
        if (Points.Count == 0) return false;
        double maxDist = tolerance + StrokeThickness * 0.55;
        if (Points.Count == 1)
            return AnnotationGeometryHelper.Distance(pt, Points[0]) <= maxDist;

        for (int i = 0; i < Points.Count - 1; i++)
        {
            if (AnnotationGeometryHelper.DistanceToSegment(pt, Points[i], Points[i + 1]) <= maxDist)
                return true;
        }

        return false;
    }

    public override void Translate(double dx, double dy)
    {
        for (int i = 0; i < Points.Count; i++)
        {
            Points[i] = new Point(Points[i].X + dx, Points[i].Y + dy);
        }
    }
}

public sealed class ShapeAnnotation : AnnotationItem
{
    public AnnotationShapeKind ShapeKind { get; set; } = AnnotationShapeKind.Rectangle;
    public Point StartPoint { get; set; }
    public Point EndPoint { get; set; }
    public ShapeFillMode FillMode { get; set; } = ShapeFillMode.Outline;

    public override bool SupportsResize => true;

    public Rect NormalizedRect => new(
        Math.Min(StartPoint.X, EndPoint.X),
        Math.Min(StartPoint.Y, EndPoint.Y),
        Math.Abs(EndPoint.X - StartPoint.X),
        Math.Abs(EndPoint.Y - StartPoint.Y));

    public override AnnotationItem Clone() => new ShapeAnnotation
    {
        Id = Id,
        Color = Color,
        StrokeThickness = StrokeThickness,
        ShapeKind = ShapeKind,
        StartPoint = StartPoint,
        EndPoint = EndPoint,
        FillMode = FillMode
    };

    public override Rect GetBounds()
    {
        var r = NormalizedRect;
        double pad = StrokeThickness * 0.5;
        return new Rect(r.X - pad, r.Y - pad, Math.Max(1, r.Width) + pad * 2, Math.Max(1, r.Height) + pad * 2);
    }

    public override bool HitTest(Point pt, double tolerance)
    {
        double tol = tolerance + StrokeThickness * 0.55;
        if (ShapeKind == AnnotationShapeKind.Line)
        {
            return AnnotationGeometryHelper.DistanceToSegment(pt, StartPoint, EndPoint) <= tol;
        }

        var rect = NormalizedRect;
        if (rect.Width < 1 && rect.Height < 1)
            return AnnotationGeometryHelper.Distance(pt, StartPoint) <= tol;

        if (ShapeKind is AnnotationShapeKind.Circle or AnnotationShapeKind.Ellipse)
        {
            double rx = Math.Max(1.0, rect.Width / 2.0);
            double ry = Math.Max(1.0, rect.Height / 2.0);
            double cx = rect.X + rx;
            double cy = rect.Y + ry;
            double nx = (pt.X - cx) / rx;
            double ny = (pt.Y - cy) / ry;
            double normDist = Math.Sqrt(nx * nx + ny * ny);

            if (FillMode != ShapeFillMode.Outline)
                return normDist <= 1.0 + tol / Math.Min(rx, ry);

            double avgR = (rx + ry) * 0.5;
            return Math.Abs(normDist - 1.0) * avgR <= tol;
        }

        if (ShapeKind is AnnotationShapeKind.Triangle or AnnotationShapeKind.Diamond or
            AnnotationShapeKind.Pentagon or AnnotationShapeKind.Hexagon or AnnotationShapeKind.Star)
        {
            var pts = AnnotationGeometryHelper.BuildPolygonPoints(ShapeKind, rect);
            if (FillMode != ShapeFillMode.Outline && AnnotationGeometryHelper.IsPointInPolygon(pt, pts))
                return true;

            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                if (AnnotationGeometryHelper.DistanceToSegment(pt, a, b) <= tol)
                    return true;
            }

            return false;
        }

        // Rectangle / Square / RoundedRectangle
        if (FillMode != ShapeFillMode.Outline)
        {
            var inflated = Rect.Inflate(rect, tol, tol);
            return inflated.Contains(pt);
        }

        var outer = Rect.Inflate(rect, tol, tol);
        var inner = rect.Width > tol * 2 && rect.Height > tol * 2
            ? Rect.Inflate(rect, -tol, -tol)
            : Rect.Empty;

        return outer.Contains(pt) && (inner.IsEmpty || !inner.Contains(pt));
    }

    public override void Translate(double dx, double dy)
    {
        StartPoint = new Point(StartPoint.X + dx, StartPoint.Y + dy);
        EndPoint = new Point(EndPoint.X + dx, EndPoint.Y + dy);
    }

    public override void ResizeToBounds(Rect newBounds)
    {
        if (ShapeKind == AnnotationShapeKind.Line)
        {
            // Map endpoints proportionally inside new bounds preserving quadrant orientation
            bool leftToRight = EndPoint.X >= StartPoint.X;
            bool topToBottom = EndPoint.Y >= StartPoint.Y;
            StartPoint = new Point(
                leftToRight ? newBounds.Left : newBounds.Right,
                topToBottom ? newBounds.Top : newBounds.Bottom);
            EndPoint = new Point(
                leftToRight ? newBounds.Right : newBounds.Left,
                topToBottom ? newBounds.Bottom : newBounds.Top);
            return;
        }

        if (ShapeKind is AnnotationShapeKind.Square or AnnotationShapeKind.Circle)
        {
            double side = Math.Max(4.0, Math.Max(newBounds.Width, newBounds.Height));
            StartPoint = new Point(newBounds.Left, newBounds.Top);
            EndPoint = new Point(newBounds.Left + side, newBounds.Top + side);
            return;
        }

        StartPoint = new Point(newBounds.Left, newBounds.Top);
        EndPoint = new Point(newBounds.Right, newBounds.Bottom);
    }
}

public sealed class ArrowAnnotation : AnnotationItem
{
    public Point StartPoint { get; set; }
    public Point EndPoint { get; set; }

    public override bool SupportsResize => true;

    public override AnnotationItem Clone() => new ArrowAnnotation
    {
        Id = Id,
        Color = Color,
        StrokeThickness = StrokeThickness,
        StartPoint = StartPoint,
        EndPoint = EndPoint
    };

    public override Rect GetBounds()
    {
        var (_, head) = AnnotationGeometryHelper.ComputeArrowGeometry(StartPoint, EndPoint, StrokeThickness);
        double minX = Math.Min(StartPoint.X, EndPoint.X);
        double minY = Math.Min(StartPoint.Y, EndPoint.Y);
        double maxX = Math.Max(StartPoint.X, EndPoint.X);
        double maxY = Math.Max(StartPoint.Y, EndPoint.Y);
        for (int i = 0; i < head.Length; i++)
        {
            minX = Math.Min(minX, head[i].X);
            minY = Math.Min(minY, head[i].Y);
            maxX = Math.Max(maxX, head[i].X);
            maxY = Math.Max(maxY, head[i].Y);
        }

        double pad = Math.Max(8.0, StrokeThickness * 1.8);
        return new Rect(minX - pad, minY - pad, (maxX - minX) + pad * 2, (maxY - minY) + pad * 2);
    }

    public override bool HitTest(Point pt, double tolerance)
    {
        double tol = tolerance + Math.Max(StrokeThickness * 0.8, 6.0);
        if (AnnotationGeometryHelper.DistanceToSegment(pt, StartPoint, EndPoint) <= tol)
            return true;

        var (_, head) = AnnotationGeometryHelper.ComputeArrowGeometry(StartPoint, EndPoint, StrokeThickness);
        if (AnnotationGeometryHelper.IsPointInPolygon(pt, head))
            return true;

        for (int i = 0; i < head.Length; i++)
        {
            if (AnnotationGeometryHelper.DistanceToSegment(pt, head[i], head[(i + 1) % head.Length]) <= tol)
                return true;
        }

        return false;
    }

    public override void Translate(double dx, double dy)
    {
        StartPoint = new Point(StartPoint.X + dx, StartPoint.Y + dy);
        EndPoint = new Point(EndPoint.X + dx, EndPoint.Y + dy);
    }

    public override void ResizeToBounds(Rect newBounds)
    {
        bool leftToRight = EndPoint.X >= StartPoint.X;
        bool topToBottom = EndPoint.Y >= StartPoint.Y;
        StartPoint = new Point(
            leftToRight ? newBounds.Left : newBounds.Right,
            topToBottom ? newBounds.Top : newBounds.Bottom);
        EndPoint = new Point(
            leftToRight ? newBounds.Right : newBounds.Left,
            topToBottom ? newBounds.Bottom : newBounds.Top);
    }
}

public sealed class TextAnnotation : AnnotationItem
{
    public Point Position { get; set; }
    public string Text { get; set; } = string.Empty;
    public double FontSize { get; set; } = 22.0;
    public bool IsBold { get; set; } = true;
    public TextBackdropMode BackdropMode { get; set; } = TextBackdropMode.Pill;

    public override AnnotationItem Clone() => new TextAnnotation
    {
        Id = Id,
        Color = Color,
        StrokeThickness = StrokeThickness,
        Position = Position,
        Text = Text,
        FontSize = FontSize,
        IsBold = IsBold,
        BackdropMode = BackdropMode
    };

    public override Rect GetBounds() => Services.AnnotationRenderer.MeasureTextBounds(this);

    public override bool HitTest(Point pt, double tolerance)
    {
        var bounds = GetBounds();
        return !bounds.IsEmpty && Rect.Inflate(bounds, tolerance, tolerance).Contains(pt);
    }

    public override void Translate(double dx, double dy)
    {
        Position = new Point(Position.X + dx, Position.Y + dy);
    }
}

public static class AnnotationGeometryHelper
{
    public static bool IsSquareOrCircleLocked(AnnotationShapeKind kind) =>
        kind is AnnotationShapeKind.Square or AnnotationShapeKind.Circle;

    public static (Point Start, Point End) NormalizeShapeDrag(
        Point dragStart,
        Point dragCurrent,
        bool forceEqualAspect)
    {
        if (!forceEqualAspect)
            return (dragStart, dragCurrent);

        double dx = dragCurrent.X - dragStart.X;
        double dy = dragCurrent.Y - dragStart.Y;
        double side = Math.Max(Math.Abs(dx), Math.Abs(dy));

        double sx = dx >= 0 ? 1.0 : -1.0;
        double sy = dy >= 0 ? 1.0 : -1.0;
        return (dragStart, new Point(dragStart.X + sx * side, dragStart.Y + sy * side));
    }

    public static Point SnapAngle45(Point start, Point current)
    {
        double dx = current.X - start.X;
        double dy = current.Y - start.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.001) return current;

        double angle = Math.Atan2(dy, dx);
        double snapped = Math.Round(angle / (Math.PI / 4.0)) * (Math.PI / 4.0);
        return new Point(
            start.X + Math.Cos(snapped) * length,
            start.Y + Math.Sin(snapped) * length);
    }

    public static IReadOnlyList<Point> BuildPolygonPoints(AnnotationShapeKind kind, Rect bounds)
    {
        double l = bounds.Left;
        double t = bounds.Top;
        double r = bounds.Right;
        double b = bounds.Bottom;
        double w = bounds.Width;
        double h = bounds.Height;
        double cx = l + w * 0.5;
        double cy = t + h * 0.5;

        switch (kind)
        {
            case AnnotationShapeKind.Triangle:
                return new[]
                {
                    new Point(cx, t),
                    new Point(r, b),
                    new Point(l, b)
                };

            case AnnotationShapeKind.Diamond:
                return new[]
                {
                    new Point(cx, t),
                    new Point(r, cy),
                    new Point(cx, b),
                    new Point(l, cy)
                };

            case AnnotationShapeKind.Pentagon:
                return BuildRegularPolygon(cx, cy, w * 0.5, h * 0.5, 5, -Math.PI / 2.0);

            case AnnotationShapeKind.Hexagon:
                return BuildRegularPolygon(cx, cy, w * 0.5, h * 0.5, 6, -Math.PI / 2.0);

            case AnnotationShapeKind.Star:
            {
                var pts = new Point[10];
                double rx = w * 0.5;
                double ry = h * 0.5;
                double innerRx = rx * 0.40;
                double innerRy = ry * 0.40;
                for (int i = 0; i < 10; i++)
                {
                    double angle = -Math.PI / 2.0 + i * (Math.PI / 5.0);
                    bool outer = (i % 2) == 0;
                    pts[i] = new Point(
                        cx + Math.Cos(angle) * (outer ? rx : innerRx),
                        cy + Math.Sin(angle) * (outer ? ry : innerRy));
                }
                return pts;
            }

            default:
                return Array.Empty<Point>();
        }
    }

    private static Point[] BuildRegularPolygon(double cx, double cy, double rx, double ry, int sides, double startAngle)
    {
        var pts = new Point[sides];
        for (int i = 0; i < sides; i++)
        {
            double angle = startAngle + i * (2.0 * Math.PI / sides);
            pts[i] = new Point(cx + Math.Cos(angle) * rx, cy + Math.Sin(angle) * ry);
        }
        return pts;
    }

    public static (Point ShaftEnd, Point[] ArrowHeadPolygon) ComputeArrowGeometry(
        Point start,
        Point end,
        double strokeThickness)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1.0)
        {
            return (end, new[] { end, end, end });
        }

        double ux = dx / len;
        double uy = dy / len;
        double px = -uy;
        double py = ux;

        // Same notched head as before, only a little larger so the tip still points
        // on a long stroke without taking over the line.
        double maxHead = Math.Min(Math.Max(14.0, len * 0.55), 36.0);
        double minHead = Math.Min(12.0, maxHead);
        double headLength = Math.Clamp(
            Math.Max(strokeThickness * 4.2, Math.Max(18.0, len * 0.16)),
            minHead,
            maxHead);
        double halfWidth = headLength * 0.46;
        double notchLength = headLength * 0.78;

        var leftWing = new Point(
            end.X - ux * headLength + px * halfWidth,
            end.Y - uy * headLength + py * halfWidth);
        var rightWing = new Point(
            end.X - ux * headLength - px * halfWidth,
            end.Y - uy * headLength - py * halfWidth);
        var notch = new Point(
            end.X - ux * notchLength,
            end.Y - uy * notchLength);

        var shaftEnd = new Point(
            end.X - ux * (headLength * 0.72),
            end.Y - uy * (headLength * 0.72));

        return (shaftEnd, new[] { end, leftWing, notch, rightWing });
    }

    public static StreamGeometry BuildSmoothBrushGeometry(IReadOnlyList<Point> points)
    {
        var geo = new StreamGeometry();
        if (points.Count == 0)
        {
            geo.Freeze();
            return geo;
        }

        using var ctx = geo.Open();
        ctx.BeginFigure(points[0], isFilled: false, isClosed: false);

        if (points.Count == 1)
        {
            ctx.LineTo(new Point(points[0].X + 0.1, points[0].Y + 0.1), isStroked: true, isSmoothJoin: true);
        }
        else if (points.Count == 2)
        {
            ctx.LineTo(points[1], isStroked: true, isSmoothJoin: true);
        }
        else
        {
            for (int i = 1; i < points.Count - 1; i++)
            {
                var mid = new Point(
                    (points[i].X + points[i + 1].X) * 0.5,
                    (points[i].Y + points[i + 1].Y) * 0.5);
                ctx.QuadraticBezierTo(points[i], mid, isStroked: true, isSmoothJoin: true);
            }
            ctx.LineTo(points[^1], isStroked: true, isSmoothJoin: true);
        }

        geo.Freeze();
        return geo;
    }

    public static double Distance(Point a, Point b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public static double DistanceToSegment(Point p, Point a, Point b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6)
            return Distance(p, a);

        double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0.0, 1.0);
        var proj = new Point(a.X + t * dx, a.Y + t * dy);
        return Distance(p, proj);
    }

    public static bool IsPointInPolygon(Point pt, IReadOnlyList<Point> poly)
    {
        if (poly.Count < 3) return false;
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            if (((poly[i].Y > pt.Y) != (poly[j].Y > pt.Y)) &&
                (pt.X < (poly[j].X - poly[i].X) * (pt.Y - poly[i].Y) / (poly[j].Y - poly[i].Y + 1e-9) + poly[i].X))
            {
                inside = !inside;
            }
        }
        return inside;
    }
}
