using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

/// <summary>
/// Closed contours in one run of coordinates. The outline of a long stroke has two small pieces for each of its points, and as lists of
/// their own they would weigh many times what they say. A cleared set keeps its arrays for the next contours.
/// </summary>
internal sealed class RasterContours {
    private RasterPoint[] _points = Array.Empty<RasterPoint>();
    private int[] _ends = Array.Empty<int>();
    // The first point of the contour that is still open.
    private int _open;

    /// <summary>Gets how many contours are finished.</summary>
    internal int Count { get; private set; }

    /// <summary>Gets how many points the finished contours have together.</summary>
    internal int PointCount => _open;

    /// <summary>Gets how many points the open contour has.</summary>
    internal int OpenCount { get; private set; }

    /// <summary>The coordinates of every contour, one after another.</summary>
    internal RasterPoint[] Points => _points;

    internal int Start(int contour) => contour == 0 ? 0 : _ends[contour - 1];

    internal int End(int contour) => _ends[contour];

    internal void Clear() => Count = _open = OpenCount = 0;

    /// <summary>Adds a point to the open contour. Its coordinates have to be finite, as those of a <see cref="ChartPoint"/>.</summary>
    internal void Add(double x, double y) {
        ChartPrimitiveGuards.Finite(x, nameof(x));
        ChartPrimitiveGuards.Finite(y, nameof(y));
        var index = _open + OpenCount;
        if (index == _points.Length) Array.Resize(ref _points, Math.Max(64, index * 2));
        _points[index] = new RasterPoint(x, y);
        OpenCount++;
    }

    /// <summary>Makes room for a contour whose size is known.</summary>
    internal void Reserve(int points) {
        var needed = _open + OpenCount + points;
        if (needed > _points.Length) Array.Resize(ref _points, Math.Max(needed, _points.Length * 2));
    }

    /// <summary>Finishes the open contour.</summary>
    internal void Finish() {
        if (Count == _ends.Length) Array.Resize(ref _ends, Math.Max(16, Count * 2));
        _open += OpenCount;
        OpenCount = 0;
        _ends[Count++] = _open;
    }

    /// <summary>Drops the open contour.</summary>
    internal void Discard() => OpenCount = 0;

    /// <summary>Reverses the open contour.</summary>
    internal void Reverse() => Array.Reverse(_points, _open, OpenCount);

    /// <summary>Adds a finished contour, scaled.</summary>
    internal void Append(IReadOnlyList<ChartPoint> contour, double scale = 1, double offsetX = 0) {
        Reserve(contour.Count);
        for (var i = 0; i < contour.Count; i++) Add((contour[i].X + offsetX) * scale, contour[i].Y * scale);
        Finish();
    }

    /// <summary>The contours as lists of their own.</summary>
    internal List<List<ChartPoint>> ToLists() {
        var lists = new List<List<ChartPoint>>(Count);
        for (var contour = 0; contour < Count; contour++) {
            var points = new List<ChartPoint>(End(contour) - Start(contour));
            for (var i = Start(contour); i < End(contour); i++) points.Add(new ChartPoint(_points[i].X, _points[i].Y));
            lists.Add(points);
        }

        return lists;
    }
}

/// <summary>A position in device pixels.</summary>
internal readonly struct RasterPoint {
    internal RasterPoint(double x, double y) {
        X = x;
        Y = y;
    }

    internal readonly double X;
    internal readonly double Y;
}
