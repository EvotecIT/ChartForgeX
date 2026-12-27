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
        var radius = 0d; var candidates = 0;
        double Radius(ChartSeries series, int point) => VisualMarkerScene.Radius(series, context, series.ResolvePointMarkers(point));
        foreach (var series in chart.Series) {
            if (series.Kind != ChartSeriesKind.Scatter) continue;
            candidates += series.RenderPoints.Count;
        }
        if (candidates < ChartMarkSurface.CrowdedMarkerMinimum) return false;
        foreach (var series in chart.Series) {
            if (series.Kind != ChartSeriesKind.Scatter) continue;
            for (var point = 0; point < series.RenderPoints.Count; point++) if (ShowMarker(chart, series, point)) radius = Math.Max(radius, Radius(series, point));
        }
        if (radius <= 0) return false;
        var cell = 2 * (radius + ChartMarkSurface.MarkerRing);
        var cells = new Dictionary<long, int>();
        long markers = 0, shared = 0;
        for (var index = 0; index < chart.Series.Count; index++) {
            var series = chart.Series[index];
            if (series.Kind != ChartSeriesKind.Scatter) continue;
            var seriesMap = AdditionalAxis(axisLabels, series)?.Map ?? (series.ValueAxis == ChartAxisSide.Secondary ? secondaryMap! : map);
            var horizontal = ChartCartesianOrientation.IsHorizontalLine(chart, series);
            for (var point = 0; point < series.RenderPoints.Count; point++) {
                if (!ShowMarker(chart, series, point) || Radius(series, point) <= 0) continue;
                var source = series.RenderPoints[point];
                var x = seriesMap.X(horizontal ? source.Y : source.X);
                var y = seriesMap.Y(horizontal ? source.X : stacks.Point(index, point).End);
                if (!(x >= plot.Left && x <= plot.Right && y >= plot.Top && y <= plot.Bottom)) continue;
                var key = ((long)((x - plot.Left) / cell) << 32) | (uint)((y - plot.Top) / cell);
                cells.TryGetValue(key, out var count);
                cells[key] = count + 1;
                // Raising a cell from n to n + 1 markers raises its share of the squared sum by 2n + 1.
                shared += 2L * count + 1; markers++;
            }
        }
        return markers >= ChartMarkSurface.CrowdedMarkerMinimum && shared >= ChartMarkSurface.CrowdedMarkersPerCell * markers;
    }
}
