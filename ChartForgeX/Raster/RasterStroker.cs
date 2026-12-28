using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

/// <summary>
/// Turns polylines into stroke outlines. An outline is a set of closed pieces (segment bodies,
/// joins, and caps) that all wind the same way, so their non-zero union is the stroke: one fill
/// paints it with the coverage of any other shape and no pixel is blended twice.
/// </summary>
internal static partial class RasterStroker {
    private const double Epsilon = 0.000000001;

    /// <summary>
    /// Appends the outline of one polyline. A polyline whose last point repeats its first is closed
    /// and gets a join there instead of caps. <paramref name="pixelsPerUnit"/> sizes round joins and caps.
    /// </summary>
    internal static void AppendOutline(IReadOnlyList<ChartPoint> points, double width, RasterLineCap cap, RasterLineJoin join, double miterLimit, double pixelsPerUnit, RasterContours output) {
        if (points == null || !(width > 0) || double.IsInfinity(width)) return;
        var path = Distinct(points);
        if (path.Count == 0) return;
        var half = width / 2.0;
        var closed = path.Count >= 3 && Same(path[0], path[path.Count - 1]);
        if (closed) path.RemoveAt(path.Count - 1);
        if (path.Count == 1) {
            if (cap == RasterLineCap.Round) foreach (var point in ChartCurveFlattening.Ellipse(path[0].X, path[0].Y, half, half, pixelsPerUnit)) output.Add(point.X, point.Y);
            else if (cap == RasterLineCap.Square) {
                output.Add(path[0].X - half, path[0].Y - half);
                output.Add(path[0].X + half, path[0].Y - half);
                output.Add(path[0].X + half, path[0].Y + half);
                output.Add(path[0].X - half, path[0].Y + half);
            }
            FinishPiece(output);
            return;
        }

        if (double.IsNaN(miterLimit) || double.IsInfinity(miterLimit) || miterLimit < 1) miterLimit = 4;
        var count = path.Count;
        var segments = closed ? count : count - 1;
        var directions = new ChartPoint[segments];
        for (var i = 0; i < segments; i++) {
            var a = path[i];
            var b = path[(i + 1) % count];
            var length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            var direction = new ChartPoint((b.X - a.X) / length, (b.Y - a.Y) / length);
            directions[i] = direction;
            var nx = -direction.Y * half;
            var ny = direction.X * half;
            output.Add(a.X + nx, a.Y + ny);
            output.Add(b.X + nx, b.Y + ny);
            output.Add(b.X - nx, b.Y - ny);
            output.Add(a.X - nx, a.Y - ny);
            FinishPiece(output);
        }

        if (closed) {
            for (var i = 0; i < count; i++) AddJoin(output, path[i], directions[(i - 1 + segments) % segments], directions[i], half, join, miterLimit, pixelsPerUnit);
            return;
        }

        for (var i = 1; i < count - 1; i++) AddJoin(output, path[i], directions[i - 1], directions[i], half, join, miterLimit, pixelsPerUnit);
        AddCap(output, path[0], new ChartPoint(-directions[0].X, -directions[0].Y), half, cap, pixelsPerUnit);
        AddCap(output, path[count - 1], directions[segments - 1], half, cap, pixelsPerUnit);
    }

    private static void AddJoin(RasterContours output, ChartPoint vertex, ChartPoint incoming, ChartPoint outgoing, double half, RasterLineJoin join, double miterLimit, double pixelsPerUnit) {
        var cross = incoming.X * outgoing.Y - incoming.Y * outgoing.X;
        var dot = incoming.X * outgoing.X + incoming.Y * outgoing.Y;
        if (Math.Abs(cross) <= Epsilon) {
            // Straight on needs nothing; a full reversal only has an outside when the join is round.
            if (dot < 0 && join == RasterLineJoin.Round) AddCap(output, vertex, incoming, half, RasterLineCap.Round, pixelsPerUnit);
            return;
        }

        var side = cross > 0 ? -1.0 : 1.0;
        var inX = -incoming.Y * side;
        var inY = incoming.X * side;
        var outX = -outgoing.Y * side;
        var outY = outgoing.X * side;
        output.Add(vertex.X, vertex.Y);
        output.Add(vertex.X + inX * half, vertex.Y + inY * half);
        if (join == RasterLineJoin.Round) {
            var start = Math.Atan2(inY, inX);
            var sweep = Math.Atan2(outY, outX) - start;
            if (sweep > Math.PI) sweep -= Math.PI * 2;
            else if (sweep < -Math.PI) sweep += Math.PI * 2;
            var steps = ChartCurveFlattening.ArcSegments(half * pixelsPerUnit, sweep);
            for (var i = 1; i < steps; i++) {
                var angle = start + sweep * i / steps;
                output.Add(vertex.X + Math.Cos(angle) * half, vertex.Y + Math.Sin(angle) * half);
            }
        }
        if (join == RasterLineJoin.Miter) {
            var cosHalf = Math.Sqrt(Math.Max(0, (1 + dot) / 2));
            if (cosHalf > Epsilon && 1 / cosHalf <= miterLimit) {
                var mx = inX + outX;
                var my = inY + outY;
                var length = Math.Sqrt(mx * mx + my * my);
                output.Add(vertex.X + mx / length * half / cosHalf, vertex.Y + my / length * half / cosHalf);
            }
        }

        output.Add(vertex.X + outX * half, vertex.Y + outY * half);
        FinishPiece(output);
    }

    /// <summary>Adds the cap at an end point; <paramref name="outward"/> is the unit direction pointing away from the line.</summary>
    private static void AddCap(RasterContours output, ChartPoint end, ChartPoint outward, double half, RasterLineCap cap, double pixelsPerUnit) {
        if (cap == RasterLineCap.Butt) return;
        var nx = -outward.Y * half;
        var ny = outward.X * half;
        if (cap == RasterLineCap.Square) {
            var ox = outward.X * half;
            var oy = outward.Y * half;
            output.Add(end.X + nx, end.Y + ny);
            output.Add(end.X + nx + ox, end.Y + ny + oy);
            output.Add(end.X - nx + ox, end.Y - ny + oy);
            output.Add(end.X - nx, end.Y - ny);
            FinishPiece(output);
            return;
        }

        // The normal turned a quarter turn backwards is the outward direction, so the half disc sweeps that way.
        var start = Math.Atan2(ny, nx);
        var steps = Math.Max(2, ChartCurveFlattening.ArcSegments(half * pixelsPerUnit, Math.PI));
        for (var i = 0; i <= steps; i++) {
            var angle = start - Math.PI * i / steps;
            output.Add(end.X + Math.Cos(angle) * half, end.Y + Math.Sin(angle) * half);
        }

        FinishPiece(output);
    }

    /// <summary>Finishes the piece whose points were just added, or drops it when it has no area.</summary>
    private static void FinishPiece(RasterContours output) {
        var points = output.Points;
        var start = output.PointCount;
        var end = start + output.OpenCount;
        var area = 0.0;
        for (int i = start, j = end - 1; i < end; j = i++) area += points[j].X * points[i].Y - points[i].X * points[j].Y;
        if (end - start < 3 || double.IsNaN(area) || Math.Abs(area) <= Epsilon * Epsilon) { output.Discard(); return; }
        if (area < 0) output.Reverse();
        output.Finish();
    }

    private static List<ChartPoint> Distinct(IReadOnlyList<ChartPoint> points) {
        var result = new List<ChartPoint>(points.Count);
        foreach (var point in points) {
            if (double.IsNaN(point.X) || double.IsNaN(point.Y) || double.IsInfinity(point.X) || double.IsInfinity(point.Y)) continue;
            if (result.Count == 0 || !Same(result[result.Count - 1], point)) result.Add(point);
        }

        // Keep the closing point of a ring even though it equals the first: it marks the ring as closed.
        return result;
    }

    private static bool Same(ChartPoint a, ChartPoint b) => Distance(a, b) <= 0.000001;

    private static double Distance(ChartPoint a, ChartPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
