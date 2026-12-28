using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>Flattens typed scene geometry at paint resolution, without parsing serialized path data.</summary>
internal static partial class VisualSceneGeometry {
    /// <summary>Whether closed numeric contours enclose any even-odd fill, including self-intersections and holes.</summary>
    /// <remarks>Cancel retraced edges before examining open scan bands; a positive box or signed area alone cannot establish fill.</remarks>
    internal static bool HasEvenOddFillArea(IReadOnlyList<List<ChartPoint>> contours) {
        var edges = FillEdges(contours);
        if (edges.Count < 2) return false;
        var levels = new SortedSet<double>();
        foreach (var edge in edges) { levels.Add(edge.Y1); levels.Add(edge.Y2); }
        var crossings = new List<(double X, double Slope)>();
        var previous = double.NaN;
        foreach (var level in levels) {
            if (!double.IsNaN(previous) && level > previous) {
                var y = previous + (level - previous) / 2;
                crossings.Clear();
                foreach (var edge in edges) {
                    if (edge.Y1 >= level || edge.Y2 <= previous) continue;
                    var slope = (edge.X2 - edge.X1) / (edge.Y2 - edge.Y1);
                    crossings.Add((edge.X1 + (y - edge.Y1) * slope, slope));
                }
                crossings.Sort((left, right) => left.X == right.X ? left.Slope.CompareTo(right.Slope) : left.X.CompareTo(right.X));
                for (var index = 0; index + 1 < crossings.Count; index += 2) {
                    var left = crossings[index]; var right = crossings[index + 1];
                    // Distinct slopes still enclose fill on either side of a crossing at the sampled ordinate.
                    if (left.X != right.X || left.Slope != right.Slope) return true;
                }
            }
            previous = level;
        }
        return false;
    }

    private static HashSet<(double X1, double Y1, double X2, double Y2)> FillEdges(IReadOnlyList<List<ChartPoint>> contours) {
        var edges = new HashSet<(double X1, double Y1, double X2, double Y2)>();
        foreach (var contour in contours) {
            for (var index = 0; index < contour.Count; index++) {
                var first = contour[index]; var second = contour[(index + 1) % contour.Count];
                if (first.Y == second.Y) continue;
                var top = first.Y < second.Y ? first : second; var bottom = first.Y < second.Y ? second : first;
                var edge = (top.X, top.Y, bottom.X, bottom.Y);
                if (!edges.Add(edge)) edges.Remove(edge);
            }
        }
        return edges;
    }

    internal static List<List<ChartPoint>> Flatten(VisualSceneMark shape, double density) {
        if (shape is VisualScenePath path) return VisualSceneGeometry.Flatten(path, density);
        if (shape is VisualSceneSlice slice) return VisualSceneGeometry.Flatten(slice, density);
        if (shape is VisualSceneRectangle partial && partial.HasPartialCorners)
            return VisualSceneGeometry.Flatten(new VisualScenePath(partial.Outline(), true, partial.Fill, partial.Stroke, partial.StrokeWidth, partial.Role, partial.Id), density);
        if (shape is VisualSceneRectangle rect) return new List<List<ChartPoint>> { ChartCurveFlattening.RoundedRectangle(rect.Bounds.X, rect.Bounds.Y, rect.Bounds.Width, rect.Bounds.Height, rect.Radius, rect.Radius, density) };
        if (shape is VisualSceneEllipse ellipse) {
            var points = ChartCurveFlattening.Arc(0, 0, 1, 0, Math.PI * 2, density * Math.Max(ellipse.Rx, ellipse.Ry));
            for (var i = 0; i < points.Count; i++) points[i] = new ChartPoint(ellipse.Cx + points[i].X * ellipse.Rx, ellipse.Cy + points[i].Y * ellipse.Ry);
            if (points.Count > 0) points.Add(points[0]);
            return new List<List<ChartPoint>> { points };
        }
        if (shape is VisualSceneLine line) return new List<List<ChartPoint>> { new() { line.Start, line.End } };
        throw new NotSupportedException("Unsupported numeric scene shape.");
    }

    internal static List<List<ChartPoint>> Flatten(VisualScenePath path, double pixelsPerUnit) {
        var contours = new List<List<ChartPoint>>();
        List<ChartPoint>? current = null;
        var point = default(ChartPoint);
        for (var index = 0; index < path.Commands.Count; index++) {
            var command = path.Commands[index];
            if (command.Kind == ChartPathCommandKind.MoveTo) {
                Finish(current, path.Close);
                var next = index + 1;
                while (next < path.Commands.Count && path.Commands[next].Kind != ChartPathCommandKind.MoveTo) next++;
                // One more point closes the contour. Curves need more room than their command.
                current = new List<ChartPoint>(next - index + (path.Close ? 1 : 0)); contours.Add(current);
                point = new ChartPoint(command.X, command.Y); current.Add(point);
            } else if (current != null && command.Kind == ChartPathCommandKind.LineTo) {
                point = new ChartPoint(command.X, command.Y); current.Add(point);
            } else if (current != null && command.Kind == ChartPathCommandKind.CubicTo) {
                var control1 = new ChartPoint(command.Control1X, command.Control1Y);
                var control2 = new ChartPoint(command.Control2X, command.Control2Y);
                var end = new ChartPoint(command.X, command.Y);
                var count = ChartCurveFlattening.CubicSegments(point, control1, control2, end, pixelsPerUnit);
                for (var i = 1; i <= count; i++) {
                    var t = i / (double)count; var u = 1 - t;
                    current.Add(new ChartPoint(u * u * u * point.X + 3 * u * u * t * control1.X + 3 * u * t * t * control2.X + t * t * t * end.X,
                        u * u * u * point.Y + 3 * u * u * t * control1.Y + 3 * u * t * t * control2.Y + t * t * t * end.Y));
                }
                point = end;
            }
        }
        Finish(current, path.Close);
        return contours;
    }

    internal static List<List<ChartPoint>> Flatten(VisualSceneSlice slice, double pixelsPerUnit) {
        var contours = new List<List<ChartPoint>>();
        if (slice.Outer <= 0 || slice.Sweep <= 0) return contours;
        if (slice.Sweep >= Math.PI * 2 - 0.000001) {
            var outer = ChartCurveFlattening.Arc(slice.Cx, slice.Cy, slice.Outer, slice.Start, Math.PI * 2, pixelsPerUnit);
            Finish(outer, true); contours.Add(outer);
            if (slice.Inner > 0) {
                var inner = ChartCurveFlattening.Arc(slice.Cx, slice.Cy, slice.Inner, slice.Start, -Math.PI * 2, pixelsPerUnit);
                Finish(inner, true); contours.Add(inner);
            }
        } else {
            var ring = ChartCurveFlattening.Arc(slice.Cx, slice.Cy, slice.Outer, slice.Start, slice.Sweep, pixelsPerUnit);
            if (slice.Inner > 0) ring.AddRange(ChartCurveFlattening.Arc(slice.Cx, slice.Cy, slice.Inner, slice.Start + slice.Sweep, -slice.Sweep, pixelsPerUnit));
            else ring.Add(new ChartPoint(slice.Cx, slice.Cy));
            Finish(ring, true); contours.Add(ring);
        }
        return contours;
    }

    private static void Finish(List<ChartPoint>? points, bool close) {
        if (!close || points == null || points.Count == 0) return;
        var first = points[0]; var last = points[points.Count - 1];
        if (first.X != last.X || first.Y != last.Y) points.Add(first);
    }
}
