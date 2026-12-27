using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Composition;

/// <summary>A decorative stroke whose width and colour change along its length: light streaks, horizon lines and fading grids.</summary>
/// <remarks>The stroke is a filled outline with a linear gradient between its first and last point, so SVG and PNG draw the
/// same shape. A stroke that ends where it starts has no such line and takes the end colour. Set the middle width and colour for a streak that fades at both ends.</remarks>
public sealed class VisualCanvasStrokeLayer : VisualCanvasLayer {
    private const int MaximumPoints = 4096;
    private readonly ChartPoint[] _points;

    /// <summary>Initializes a stroke through points in canvas units.</summary>
    /// <param name="points">Two or more distinct points.</param>
    /// <param name="startWidth">Width at the first point.</param>
    /// <param name="endWidth">Width at the last point; zero gives a sharp tip.</param>
    /// <param name="startColor">Colour at the first point.</param>
    /// <param name="endColor">Colour at the last point; a transparent colour fades the stroke out.</param>
    public VisualCanvasStrokeLayer(IEnumerable<ChartPoint> points, double startWidth, double endWidth, ChartColor startColor, ChartColor endColor)
        : this(Capture(points), ValidWidth(startWidth, nameof(startWidth)), ValidWidth(endWidth, nameof(endWidth))) {
        StartColor = startColor; EndColor = endColor;
    }

    private VisualCanvasStrokeLayer(ChartPoint[] points, double startWidth, double endWidth)
        : base(points.Min(point => point.X), points.Min(point => point.Y),
            Math.Max(1, points.Max(point => point.X) - points.Min(point => point.X)), Math.Max(1, points.Max(point => point.Y) - points.Min(point => point.Y))) {
        _points = points.Select(point => new ChartPoint(point.X - X, point.Y - Y)).ToArray();
        StartWidth = startWidth; EndWidth = endWidth;
    }

    /// <summary>Gets the width at the first point.</summary>
    public double StartWidth { get; }
    /// <summary>Gets the width at the last point.</summary>
    public double EndWidth { get; }
    /// <summary>Gets the colour at the first point.</summary>
    public ChartColor StartColor { get; }
    /// <summary>Gets the colour at the last point.</summary>
    public ChartColor EndColor { get; }
    /// <summary>Gets or sets an optional width halfway along the stroke.</summary>
    public double? MiddleWidth { get => _middleWidth; set => _middleWidth = value.HasValue ? ValidWidth(value.Value, nameof(value)) : null; }
    private double? _middleWidth;
    /// <summary>Gets or sets an optional colour halfway along the stroke.</summary>
    public ChartColor? MiddleColor { get; set; }
    /// <summary>Gets or sets whether the points are joined by the shared smooth curve instead of straight segments.</summary>
    public bool Smooth { get; set; }

    internal ChartPoint Start => new(X + _points[0].X, Y + _points[0].Y);
    internal ChartPoint End => new(X + _points[_points.Length - 1].X, Y + _points[_points.Length - 1].Y);

    /// <summary>Whether the stroke ends where it starts, which leaves no direction for the colour to run in.</summary>
    internal bool IsClosed => Distance(Start, End) < .001;

    /// <summary>The closed outline: out along the left side and back along the right.</summary>
    internal List<ChartPoint> Outline() {
        var line = new List<ChartPoint>();
        foreach (var point in Smooth && _points.Length > 2 ? ChartPathBuilder.FromPoints(_points, ChartInterpolation.Smooth).Flatten(6) : _points.ToList())
            if (line.Count == 0 || Distance(line[line.Count - 1], point) > 1e-6) line.Add(point);
        var total = 0d;
        for (var index = 1; index < line.Count; index++) total += Distance(line[index - 1], line[index]);
        if (MiddleWidth.HasValue) InsertMiddle(line, total / 2);
        var left = new List<ChartPoint>(line.Count * 2); var right = new List<ChartPoint>(line.Count);
        var travelled = 0d;
        for (var index = 0; index < line.Count; index++) {
            if (index > 0) travelled += Distance(line[index - 1], line[index]);
            var before = line[Math.Max(0, index - 1)]; var after = line[Math.Min(line.Count - 1, index + 1)];
            var length = Distance(before, after);
            if (length <= 1e-9) { before = line[index == 0 ? 0 : index - 1]; after = line[index == 0 ? 1 : index]; length = Distance(before, after); }
            var half = WidthAt(travelled / total) / 2;
            var normalX = -(after.Y - before.Y) / length * half; var normalY = (after.X - before.X) / length * half;
            left.Add(new ChartPoint(X + line[index].X + normalX, Y + line[index].Y + normalY));
            right.Add(new ChartPoint(X + line[index].X - normalX, Y + line[index].Y - normalY));
        }
        right.Reverse(); left.AddRange(right);
        return left;
    }

    // The width peaks halfway, so the outline needs a vertex there wherever the caller put the points.
    private static void InsertMiddle(List<ChartPoint> line, double middle) {
        var travelled = 0d;
        for (var index = 1; index < line.Count; index++) {
            var length = Distance(line[index - 1], line[index]);
            if (travelled + length < middle) { travelled += length; continue; }
            if (middle - travelled < 1e-6 || travelled + length - middle < 1e-6) return;
            var amount = (middle - travelled) / length;
            line.Insert(index, new ChartPoint(line[index - 1].X + (line[index].X - line[index - 1].X) * amount,
                line[index - 1].Y + (line[index].Y - line[index - 1].Y) * amount));
            return;
        }
    }

    private double WidthAt(double amount) {
        if (!(MiddleWidth is double middle)) return StartWidth + (EndWidth - StartWidth) * amount;
        return amount < .5 ? StartWidth + (middle - StartWidth) * amount * 2 : middle + (EndWidth - middle) * (amount * 2 - 1);
    }

    private static double Distance(ChartPoint first, ChartPoint second) {
        double x = second.X - first.X, y = second.Y - first.Y;
        return Math.Sqrt(x * x + y * y);
    }

    private static double ValidWidth(double value, string name) {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0) throw new ArgumentOutOfRangeException(name, value, "Stroke widths must be finite and not negative.");
        return value;
    }

    private static ChartPoint[] Capture(IEnumerable<ChartPoint> points) {
        var captured = (points ?? throw new ArgumentNullException(nameof(points))).Take(MaximumPoints + 1).ToArray();
        if (captured.Length > MaximumPoints) throw new ArgumentException("A stroke takes at most " + MaximumPoints + " points.", nameof(points));
        foreach (var point in captured) { ValidateFinite(point.X, nameof(points)); ValidateFinite(point.Y, nameof(points)); }
        if (captured.Length < 2 || !captured.Any(point => Distance(point, captured[0]) > 1e-6))
            throw new ArgumentException("A stroke needs at least two distinct points.", nameof(points));
        return captured;
    }
}

public sealed partial class VisualCanvas {
    /// <summary>Adds a decorative stroke that tapers from one width and colour to another.</summary>
    /// <returns>This canvas.</returns>
    public VisualCanvas AddTaperedStroke(IEnumerable<ChartPoint> points, double startWidth, double endWidth, ChartColor startColor, ChartColor endColor, bool smooth = false) =>
        AddLayer(new VisualCanvasStrokeLayer(points, startWidth, endWidth, startColor, endColor) { Smooth = smooth });

    /// <summary>Adds a light streak: a straight stroke that is widest and brightest halfway and fades at both ends.</summary>
    /// <returns>This canvas.</returns>
    public VisualCanvas AddLightStreak(double x1, double y1, double x2, double y2, double width, ChartColor color) =>
        AddLayer(new VisualCanvasStrokeLayer(new[] { new ChartPoint(x1, y1), new ChartPoint(x2, y2) }, 0, 0, color.WithAlpha(0), color.WithAlpha(0)) {
            MiddleWidth = width, MiddleColor = color
        });
}
