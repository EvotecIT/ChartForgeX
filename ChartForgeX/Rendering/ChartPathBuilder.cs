using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static class ChartPathBuilder {
    /// <summary>Appends signed circular cubic segments, bounded to a quarter turn by default for native path parity.</summary>
    internal static void AddCircularArc(List<ChartPathCommand> commands, double cx, double cy, double radius, double start, double sweep, double maximumSweep = Math.PI / 2) {
        if (sweep == 0) return;
        var segments = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / maximumSweep));
        var step = sweep / segments;
        var tangent = 4d / 3 * Math.Tan(step / 4);
        for (var index = 0; index < segments; index++) {
            var from = start + index * step; var to = from + step;
            var x1 = cx + Math.Cos(from) * radius; var y1 = cy + Math.Sin(from) * radius;
            var x2 = cx + Math.Cos(to) * radius; var y2 = cy + Math.Sin(to) * radius;
            commands.Add(ChartPathCommand.CubicTo(x1 - Math.Sin(from) * radius * tangent, y1 + Math.Cos(from) * radius * tangent,
                x2 + Math.Sin(to) * radius * tangent, y2 - Math.Cos(to) * radius * tangent, x2, y2));
        }
    }

    public static ChartPath FromPoints(IReadOnlyList<ChartPoint> points, ChartInterpolation interpolation = ChartInterpolation.Linear, ChartStepPosition stepPosition = ChartStepPosition.End, bool preserveXIntervals = false) =>
        FromPoints(points, interpolation, stepPosition, preserveXIntervals, null);

    /// <summary>Builds the path of points nobody changes afterwards, so straight lines read them instead of copying them.</summary>
    internal static ChartPath FromFixedPoints(IReadOnlyList<ChartPoint> points, ChartInterpolation interpolation = ChartInterpolation.Linear,
        ChartStepPosition stepPosition = ChartStepPosition.End, (double Minimum, double Maximum)? treadRange = null) =>
        interpolation == ChartInterpolation.Linear && PolylineCommands.Create(points) is { } lines ? new ChartPath(lines)
            : FromPoints(points, interpolation, stepPosition, false, treadRange);

    /// <summary>
    /// Builds a series path. With <paramref name="treadRange"/>, a step series closes the outer tread its transitions do not draw
    /// (the first value for Start steps, the last for End steps): half its neighbouring interval, kept inside the range.
    /// </summary>
    internal static ChartPath FromPoints(IReadOnlyList<ChartPoint> points, ChartInterpolation interpolation, ChartStepPosition stepPosition,
        bool preserveXIntervals, (double Minimum, double Maximum)? treadRange) {
        if (points == null) throw new ArgumentNullException(nameof(points));
        // A straight line and a curve take a command for each point, and a step between two points two or three.
        var commands = new List<ChartPathCommand>(interpolation != ChartInterpolation.Step ? points.Count
            : points.Count * (stepPosition == ChartStepPosition.Middle ? 3 : 2));
        if (points.Count == 0) return new ChartPath(commands);

        var segments = ChartPointSegments.Split(points).ToList();
        var treads = treadRange.HasValue && interpolation == ChartInterpolation.Step;
        for (var segmentIndex = 0; segmentIndex < segments.Count; segmentIndex++) {
            var segment = segments[segmentIndex];
            var opening = treads && stepPosition == ChartStepPosition.Start && segmentIndex == 0 && segment.Count > 1
                ? Tread(segment[0].X, segment[1].X, treadRange!.Value) : (double?)null;
            commands.Add(ChartPathCommand.MoveTo(opening ?? segment[0].X, segment[0].Y));
            if (opening.HasValue) commands.Add(ChartPathCommand.LineTo(segment[0].X, segment[0].Y));
            if (segment.Count == 1) {
                // A round-capped zero-length segment keeps an isolated observation visible.
                commands.Add(ChartPathCommand.LineTo(segment[0].X, segment[0].Y));
            } else if (interpolation == ChartInterpolation.Step) {
                AddStepSegments(commands, segment, stepPosition);
                var last = segment[segment.Count - 1];
                if (treads && stepPosition == ChartStepPosition.End && segmentIndex == segments.Count - 1
                    && Tread(last.X, segment[segment.Count - 2].X, treadRange!.Value) is double closing)
                    commands.Add(ChartPathCommand.LineTo(closing, last.Y));
            }
            else if (interpolation == ChartInterpolation.Smooth && segment.Count >= 3) AddSmoothSegments(commands, segment, preserveXIntervals);
            else AddStraightSegments(commands, segment);
        }

        return new ChartPath(commands);
    }

    private static void AddStraightSegments(List<ChartPathCommand> commands, IReadOnlyList<ChartPoint> points) {
        for (var i = 1; i < points.Count; i++) commands.Add(ChartPathCommand.LineTo(points[i].X, points[i].Y));
    }

    /// <summary>Builds a cyclic cubic curve through finite points, including the final segment back to the first observation.</summary>
    internal static ChartPath ClosedCurve(IReadOnlyList<ChartPoint> points, double tension) {
        if (points == null) throw new ArgumentNullException(nameof(points));
        ChartGuards.UnitInterval(tension, nameof(tension));
        if (tension == 0 || points.Count < 3) return FromPoints(points);
        var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(points[0].X, points[0].Y) };
        for (var index = 0; index < points.Count; index++) {
            var previous = points[(index + points.Count - 1) % points.Count];
            var current = points[index]; var next = points[(index + 1) % points.Count];
            var after = points[(index + 2) % points.Count];
            commands.Add(ChartPathCommand.CubicTo(
                current.X + (next.X - previous.X) * tension, current.Y + (next.Y - previous.Y) * tension,
                next.X - (after.X - current.X) * tension, next.Y - (after.Y - current.Y) * tension, next.X, next.Y));
        }
        return new ChartPath(commands);
    }

    /// <summary>Builds an open cubic curve without borrowing tangents across missing observations.</summary>
    internal static ChartPath OpenCurve(IReadOnlyList<ChartPoint> points, double tension) {
        ChartGuards.UnitInterval(tension, nameof(tension));
        if (tension == 0 || points.Count < 3) return FromPoints(points);
        var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(points[0].X, points[0].Y) };
        for (var index = 0; index + 1 < points.Count; index++) {
            var previous = points[Math.Max(0, index - 1)]; var current = points[index];
            var next = points[index + 1]; var after = points[Math.Min(points.Count - 1, index + 2)];
            commands.Add(ChartPathCommand.CubicTo(current.X + (next.X - previous.X) * tension, current.Y + (next.Y - previous.Y) * tension,
                next.X - (after.X - current.X) * tension, next.Y - (after.Y - current.Y) * tension, next.X, next.Y));
        }
        return new ChartPath(commands);
    }

    private static void AddStepSegments(List<ChartPathCommand> commands, IReadOnlyList<ChartPoint> points, ChartStepPosition position) {
        for (var i = 1; i < points.Count; i++) {
            var transition = StepTransitionX(points[i - 1].X, points[i].X, position);
            if (position != ChartStepPosition.Start) commands.Add(ChartPathCommand.LineTo(transition, points[i - 1].Y));
            if (position != ChartStepPosition.End) commands.Add(ChartPathCommand.LineTo(transition, points[i].Y));
            commands.Add(ChartPathCommand.LineTo(points[i].X, points[i].Y));
        }
    }

    /// <summary>The end of an outer tread from <paramref name="x"/> away from its neighbour, or null when the range leaves no visible run.</summary>
    private static double? Tread(double x, double neighbour, (double Minimum, double Maximum) range) {
        // An observation outside the range (a scrolled window) is clipped anyway; its tread cannot turn back into view.
        if (x < range.Minimum || x > range.Maximum) return null;
        var end = Math.Max(range.Minimum, Math.Min(range.Maximum, x + (x - neighbour) / 2));
        return Math.Abs(end - x) >= .5 ? end : null;
    }

    /// <summary>Places a step between mapped neighbors; the midpoint avoids overflowing their sum or difference.</summary>
    internal static double StepTransitionX(double previousX, double nextX, ChartStepPosition position) =>
        position == ChartStepPosition.Start ? previousX
            : position == ChartStepPosition.Middle ? previousX / 2 + nextX / 2 : nextX;

    private static void AddSmoothSegments(List<ChartPathCommand> commands, IReadOnlyList<ChartPoint> points, bool preserveXIntervals) {
        for (var i = 0; i < points.Count - 1; i++) {
            var p0 = points[Math.Max(0, i - 1)];
            var p1 = points[i];
            var p2 = points[i + 1];
            var p3 = points[Math.Min(points.Count - 1, i + 2)];
            commands.Add(ChartPathCommand.CubicTo(
                preserveXIntervals ? p1.X * (2d / 3) + p2.X / 3 : p1.X + (p2.X - p0.X) / 6,
                p1.Y + (p2.Y - p0.Y) / 6,
                preserveXIntervals ? p1.X / 3 + p2.X * (2d / 3) : p2.X - (p3.X - p1.X) / 6,
                p2.Y - (p3.Y - p1.Y) / 6,
                p2.X,
                p2.Y));
        }
    }
    internal static ChartPath RoundedRectangle(ChartRect bounds, double radius) {
        radius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
        if (radius <= 0) return new ChartPath(new[] { ChartPathCommand.MoveTo(bounds.Left, bounds.Top), ChartPathCommand.LineTo(bounds.Right, bounds.Top), ChartPathCommand.LineTo(bounds.Right, bounds.Bottom), ChartPathCommand.LineTo(bounds.Left, bounds.Bottom) });
        const double k = .5522847498307936;
        var r = radius; var c = r * k;
        var x = bounds.Left; var y = bounds.Top; var right = bounds.Right; var bottom = bounds.Bottom;
        return new ChartPath(new[] {
            ChartPathCommand.MoveTo(x + r, y), ChartPathCommand.LineTo(right - r, y),
            ChartPathCommand.CubicTo(right - r + c, y, right, y + r - c, right, y + r), ChartPathCommand.LineTo(right, bottom - r),
            ChartPathCommand.CubicTo(right, bottom - r + c, right - r + c, bottom, right - r, bottom), ChartPathCommand.LineTo(x + r, bottom),
            ChartPathCommand.CubicTo(x + r - c, bottom, x, bottom - r + c, x, bottom - r), ChartPathCommand.LineTo(x, y + r),
            ChartPathCommand.CubicTo(x, y + r - c, x + r - c, y, x + r, y)
        });
    }

    /// <summary>A rectangle with an independent radius per corner (top-left, top-right, bottom-right, bottom-left).</summary>
    internal static ChartPath RoundedRectangle(ChartRect bounds, double topLeft, double topRight, double bottomRight, double bottomLeft) {
        var limit = Math.Min(bounds.Width, bounds.Height) / 2;
        double Clamp(double value) => Math.Max(0, Math.Min(value, limit));
        topLeft = Clamp(topLeft); topRight = Clamp(topRight); bottomRight = Clamp(bottomRight); bottomLeft = Clamp(bottomLeft);
        if (topLeft == 0 && topRight == 0 && bottomRight == 0 && bottomLeft == 0) return RoundedRectangle(bounds, 0);
        if (topLeft == topRight && topRight == bottomRight && bottomRight == bottomLeft) return RoundedRectangle(bounds, topLeft);
        const double k = .5522847498307936;
        var x = bounds.Left; var y = bounds.Top; var right = bounds.Right; var bottom = bounds.Bottom;
        var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(x + topLeft, y), ChartPathCommand.LineTo(right - topRight, y) };
        if (topRight > 0) commands.Add(ChartPathCommand.CubicTo(right - topRight + topRight * k, y, right, y + topRight - topRight * k, right, y + topRight));
        commands.Add(ChartPathCommand.LineTo(right, bottom - bottomRight));
        if (bottomRight > 0) commands.Add(ChartPathCommand.CubicTo(right, bottom - bottomRight + bottomRight * k, right - bottomRight + bottomRight * k, bottom, right - bottomRight, bottom));
        commands.Add(ChartPathCommand.LineTo(x + bottomLeft, bottom));
        if (bottomLeft > 0) commands.Add(ChartPathCommand.CubicTo(x + bottomLeft - bottomLeft * k, bottom, x, bottom - bottomLeft + bottomLeft * k, x, bottom - bottomLeft));
        commands.Add(ChartPathCommand.LineTo(x, y + topLeft));
        if (topLeft > 0) commands.Add(ChartPathCommand.CubicTo(x, y + topLeft - topLeft * k, x + topLeft - topLeft * k, y, x + topLeft, y));
        return new ChartPath(commands);
    }

    internal static ChartPath Ellipse(double x, double y, double rx, double ry) {
        const double k = .5522847498307936;
        return new ChartPath(new[] {
            ChartPathCommand.MoveTo(x + rx, y), ChartPathCommand.CubicTo(x + rx, y + ry * k, x + rx * k, y + ry, x, y + ry),
            ChartPathCommand.CubicTo(x - rx * k, y + ry, x - rx, y + ry * k, x - rx, y),
            ChartPathCommand.CubicTo(x - rx, y - ry * k, x - rx * k, y - ry, x, y - ry),
            ChartPathCommand.CubicTo(x + rx * k, y - ry, x + rx, y - ry * k, x + rx, y)
        });
    }

}
