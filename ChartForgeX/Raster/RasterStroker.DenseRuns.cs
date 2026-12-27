using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal static partial class RasterStroker {
    // Shorter polylines cost little to outline and keep every authored point.
    internal const int DenseRunMinimumPoints = 4096;
    // A shorter run would keep nearly all of its points anyway.
    private const int DenseRunLength = 5;

    /// <summary>
    /// Reduces an open polyline that has many consecutive points inside one device-pixel column to the points that
    /// decide its ink there: where the run enters and leaves the column, and its highest and lowest points. Extremes are never lost,
    /// and no ink moves by as much as one device pixel. Shorter and closed polylines return unchanged.
    /// </summary>
    internal static List<ChartPoint> CondenseDenseRuns(List<ChartPoint> points) {
        if (points.Count < DenseRunMinimumPoints || Same(points[0], points[points.Count - 1])) return points;
        var result = new List<ChartPoint>(points.Count / 2);
        for (var start = 0; start < points.Count;) {
            var column = Math.Floor(points[start].X);
            int lowest = start, highest = start, end = start + 1;
            for (; end < points.Count && Math.Floor(points[end].X) == column; end++) {
                // An unusable point ends the run; the outline drops it later.
                if (double.IsNaN(points[end].Y) || double.IsInfinity(points[end].Y)) break;
                if (points[end].Y < points[lowest].Y) lowest = end;
                if (points[end].Y > points[highest].Y) highest = end;
            }

            var last = end - 1;
            if (end - start <= DenseRunLength) {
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
