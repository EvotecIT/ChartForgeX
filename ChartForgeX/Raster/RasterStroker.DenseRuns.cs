using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Raster;

internal static partial class RasterStroker {
    /// <summary>
    /// Reduces an open polyline that has many consecutive points inside one device-pixel column to the points that decide its
    /// ink there (see <see cref="DensePolyline.Condense"/>). Shorter and closed polylines return unchanged.
    /// </summary>
    internal static List<ChartPoint> CondenseDenseRuns(List<ChartPoint> points) =>
        points.Count < DensePolyline.MinimumPoints || Same(points[0], points[points.Count - 1]) ? points : DensePolyline.Condense(points, 1);
}
