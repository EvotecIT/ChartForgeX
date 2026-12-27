using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    /// <summary>
    /// Decides once per drawing whether scatter markers sit too close together for surface rings. All scatter series share
    /// the decision, because the ring of one series also covers the markers of the others. A ring separates neighbouring markers,
    /// but in a crowd each one erases the observations drawn before it.
    /// </summary>
    private static bool ScatterIsCrowded(Chart chart, VisualRenderContext context, ChartRect plot, ChartMapper map,
        ChartMapper? secondaryMap, ChartStackLayout stacks, AxisLabelCache axisLabels) {
        var candidates = 0;
        foreach (var series in chart.Series) if (series.Kind == ChartSeriesKind.Scatter) candidates += series.RenderPoints.Count;
        if (candidates < ChartMarkSurface.CrowdedMarkerMinimum) return false;
        // Only markers seen in the plot count, and the largest of them sets the cell size.
        var seen = new List<ChartPoint>(candidates); var largest = 0d;
        for (var index = 0; index < chart.Series.Count; index++) {
            var series = chart.Series[index];
            if (series.Kind != ChartSeriesKind.Scatter) continue;
            var seriesMap = AdditionalAxis(axisLabels, series)?.Map ?? (series.ValueAxis == ChartAxisSide.Secondary ? secondaryMap! : map);
            var horizontal = ChartCartesianOrientation.IsHorizontalLine(chart, series);
            for (var point = 0; point < series.RenderPoints.Count; point++) {
                if (!ShowMarker(chart, series, point)) continue;
                var radius = VisualMarkerScene.Radius(series, context, series.ResolvePointMarkers(point));
                if (radius <= 0) continue;
                var source = series.RenderPoints[point];
                var x = seriesMap.X(horizontal ? source.Y : source.X);
                var y = seriesMap.Y(horizontal ? source.X : stacks.Point(index, point).End);
                if (!(x >= plot.Left && x <= plot.Right && y >= plot.Top && y <= plot.Bottom)) continue;
                seen.Add(new ChartPoint(x, y));
                largest = Math.Max(largest, radius);
            }
        }
        if (seen.Count < ChartMarkSurface.CrowdedMarkerMinimum) return false;
        var cell = 2 * (largest + ChartMarkSurface.MarkerRing);
        var cells = new Dictionary<long, int>();
        long shared = 0;
        foreach (var marker in seen) {
            var key = ((long)((marker.X - plot.Left) / cell) << 32) | (uint)((marker.Y - plot.Top) / cell);
            cells.TryGetValue(key, out var count);
            cells[key] = count + 1;
            // Raising a cell from n to n + 1 markers raises its share of the squared sum by 2n + 1.
            shared += 2L * count + 1;
        }
        return shared >= ChartMarkSurface.CrowdedMarkersPerCell * seen.Count;
    }
}
