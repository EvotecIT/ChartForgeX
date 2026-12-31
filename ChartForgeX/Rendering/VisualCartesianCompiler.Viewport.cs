using System;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private static bool ViewportObservationVisible(ChartAxisWindow? x, ChartAxisWindow? y, double sourceX, double minimumY, double maximumY, ChartMapper map) =>
        map.OverlapsSourceWindow(x, sourceX, sourceX, horizontalAxis: true)
        && map.OverlapsSourceWindow(y, minimumY, maximumY, horizontalAxis: false);

    private static bool ViewportLogicalYVisible(ChartAxisWindow? y, ChartRect plot, double first, double second) =>
        y == null || Math.Max(first, second) >= plot.Top && Math.Min(first, second) <= plot.Bottom;
}
