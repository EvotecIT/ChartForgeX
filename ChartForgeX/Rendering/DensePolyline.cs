using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>Drops the points of a long polyline that cannot change what is seen, for output that is only drawn.</summary>
internal static class DensePolyline {
    /// <summary>Shorter series and polylines keep every point in every output.</summary>
    internal const int MinimumPoints = 4096;
    // A shorter run would keep nearly all of its points anyway.
    private const int KeptRun = 5;

    /// <summary>
    /// Reduces each run of consecutive points inside one column to the points that decide its ink: where the run enters
    /// and leaves the column, and its lowest and highest points. Everything between two columns stays exact, extremes are never lost, and no
    /// ink moves by as much as one column. Disconnected segments stay apart.
    /// </summary>
    /// <param name="points">The points in drawing order.</param>
    /// <param name="column">The column width in the units of the points.</param>
    /// <param name="horizontal">Whether the series runs down the Y axis, so columns are rows.</param>
    internal static List<ChartPoint> Condense(IReadOnlyList<ChartPoint> points, double column, bool horizontal = false) {
        double Column(ChartPoint point) => Math.Floor((horizontal ? point.Y : point.X) / column);
        double Value(ChartPoint point) => horizontal ? point.X : point.Y;
        var result = new List<ChartPoint>(points.Count / 2);
        for (var start = 0; start < points.Count;) {
            var current = Column(points[start]);
            int lowest = start, highest = start, end = start + 1;
            for (; end < points.Count && !points[end].BreakBefore && Column(points[end]) == current; end++) {
                if (Value(points[end]) < Value(points[lowest])) lowest = end;
                if (Value(points[end]) > Value(points[highest])) highest = end;
            }

            var last = end - 1;
            if (end - start <= KeptRun) {
                for (var index = start; index < end; index++) result.Add(points[index]);
            } else {
                var earlier = Math.Min(lowest, highest);
                var later = Math.Max(lowest, highest);
                result.Add(points[start]);
                if (earlier > start && earlier < last) result.Add(points[earlier]);
                if (later > earlier && later > start && later < last) result.Add(points[later]);
                result.Add(points[last]);
            }

            start = end;
        }

        return result;
    }
}
