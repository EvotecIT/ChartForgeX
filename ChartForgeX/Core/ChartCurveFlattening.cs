using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

/// <summary>
/// Chooses how many straight segments a curve needs so its polygon stays within a fraction of
/// a device pixel of the true curve, subject to a bounded segment count, and builds common outlines.
/// </summary>
internal static class ChartCurveFlattening {
    /// <summary>Target distance, in device pixels, between a flattened curve and the curve itself.</summary>
    internal const double Tolerance = 0.05;
    private const int MaximumSegments = 2048;

    /// <summary>Bounds a length-based subdivision plan before converting large or overflowed device lengths to an integer.</summary>
    internal static int LengthSegments(double length, double maximumSegmentLength) {
        var segments = Math.Ceiling(length / maximumSegmentLength);
        if (!(segments > 1)) return 1;
        return segments >= MaximumSegments ? MaximumSegments : (int)segments;
    }

    /// <summary>Segments for a circular arc of <paramref name="radius"/> device pixels sweeping <paramref name="sweep"/> radians.</summary>
    internal static int ArcSegments(double radius, double sweep) {
        sweep = Math.Abs(sweep);
        if (!(radius > 0) || !(sweep > 0) || double.IsInfinity(radius) || double.IsInfinity(sweep)) return 1;
        var step = radius <= Tolerance ? Math.PI / 2 : 2 * Math.Acos(1 - Tolerance / radius);
        step = Math.Max(Math.PI / 720, Math.Min(Math.PI / 4, step));
        return (int)Math.Max(1, Math.Min(MaximumSegments, Math.Ceiling(sweep / step - 0.000001)));
    }

    /// <summary>Segments for a quadratic Bézier whose control points are given in units of <paramref name="pixelsPerUnit"/>.</summary>
    internal static int QuadraticSegments(ChartPoint start, ChartPoint control, ChartPoint end, double pixelsPerUnit) {
        var deviation = Length(start.X - 2 * control.X + end.X, start.Y - 2 * control.Y + end.Y) * pixelsPerUnit;
        return SegmentsForDeviation(deviation / 4);
    }

    /// <summary>Segments for a cubic Bézier whose control points are given in units of <paramref name="pixelsPerUnit"/>.</summary>
    internal static int CubicSegments(ChartPoint start, ChartPoint control1, ChartPoint control2, ChartPoint end, double pixelsPerUnit) {
        var first = Length(start.X - 2 * control1.X + control2.X, start.Y - 2 * control1.Y + control2.Y);
        var second = Length(control1.X - 2 * control2.X + end.X, control1.Y - 2 * control2.Y + end.Y);
        return SegmentsForDeviation(Math.Max(first, second) * pixelsPerUnit * 0.75);
    }

    /// <summary>The vertices of <see cref="Ellipse"/>, evenly spread from the right.</summary>
    internal static int EllipseSegments(double rx, double ry, double pixelsPerUnit) =>
        Math.Max(8, ArcSegments(Math.Max(rx, ry) * pixelsPerUnit, Math.PI * 2));

    /// <summary>An ellipse outline as an open ring (the first point is not repeated).</summary>
    internal static List<ChartPoint> Ellipse(double cx, double cy, double rx, double ry, double pixelsPerUnit) {
        var segments = EllipseSegments(rx, ry, pixelsPerUnit);
        var points = new List<ChartPoint>(segments);
        for (var i = 0; i < segments; i++) {
            var angle = Math.PI * 2 * i / segments;
            points.Add(new ChartPoint(cx + Math.Cos(angle) * rx, cy + Math.Sin(angle) * ry));
        }

        return points;
    }

    /// <summary>A circular arc as a polyline from <paramref name="startAngle"/> through <paramref name="sweep"/> radians.</summary>
    internal static List<ChartPoint> Arc(double cx, double cy, double radius, double startAngle, double sweep, double pixelsPerUnit) {
        var points = new List<ChartPoint>();
        AppendArc(points, cx, cy, radius, radius, startAngle, startAngle + sweep, pixelsPerUnit);
        return points;
    }

    /// <summary>A rounded rectangle outline as an open ring; zero radii give the four corners.</summary>
    internal static List<ChartPoint> RoundedRectangle(double x, double y, double width, double height, double rx, double ry, double pixelsPerUnit) {
        rx = Math.Max(0, Math.Min(rx, width / 2));
        ry = Math.Max(0, Math.Min(ry, height / 2));
        if (rx <= 0 || ry <= 0) {
            return new List<ChartPoint> { new ChartPoint(x, y), new ChartPoint(x + width, y), new ChartPoint(x + width, y + height), new ChartPoint(x, y + height) };
        }

        var points = new List<ChartPoint>();
        AppendArc(points, x + width - rx, y + ry, rx, ry, -Math.PI / 2, 0, pixelsPerUnit);
        AppendArc(points, x + width - rx, y + height - ry, rx, ry, 0, Math.PI / 2, pixelsPerUnit);
        AppendArc(points, x + rx, y + height - ry, rx, ry, Math.PI / 2, Math.PI, pixelsPerUnit);
        AppendArc(points, x + rx, y + ry, rx, ry, Math.PI, Math.PI * 1.5, pixelsPerUnit);
        return points;
    }

    /// <summary>An open rectangle ring beginning on the top edge after its top-left corner, as SVG rectangle strokes do.</summary>
    internal static List<ChartPoint> RoundedRectangleFromTopEdge(double x, double y, double width, double height, double rx, double ry, double pixelsPerUnit) {
        var points = RoundedRectangle(x, y, width, height, rx, ry, pixelsPerUnit);
        if (rx > 0 && ry > 0) {
            var first = points[points.Count - 1];
            points.RemoveAt(points.Count - 1);
            points.Insert(0, first);
        }
        return points;
    }

    private static void AppendArc(List<ChartPoint> points, double cx, double cy, double rx, double ry, double start, double end, double pixelsPerUnit) {
        var segments = ArcSegments(Math.Max(rx, ry) * pixelsPerUnit, end - start);
        for (var i = 0; i <= segments; i++) {
            var angle = start + (end - start) * i / segments;
            points.Add(new ChartPoint(cx + Math.Cos(angle) * rx, cy + Math.Sin(angle) * ry));
        }
    }

    private static int SegmentsForDeviation(double deviation) {
        if (!(deviation > 0)) return 1;
        return (int)Math.Max(1, Math.Min(MaximumSegments, Math.Ceiling(Math.Sqrt(deviation / Tolerance))));
    }

    private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);
}
