using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    /// <summary>Fits a native range schedule to the same row density and measured common frame used by both exporters.</summary>
    internal static void FitNaturalHeight(Chart chart) {
        var context = VisualExportRequest.ForChart(chart).Context;
        var builder = new VisualSceneBuilder(context.Layout.Size, context.Font);
        var plot = VisualFrameLayout.Build(builder, context, VisualChartCompiler.LegendEntries(VisualChartFamily.Schedule, chart, context.Theme.Resolve(context.ThemeMode)));
        var items = chart.Series.Select((series, index) => new { Series = series, Index = index }).Where(item => item.Series.GanttItems.Count > 0)
            .Select(item => new RangeItem(item.Index, 0, item.Series.GanttItems[0].Start, item.Series.GanttItems[0].End, 0, false, IsMarker(item.Series), true)).ToArray();
        var rows = chart.Options.Gantt.CompactRows ? PackRangeRows(chart, items) : items.Count(item => !item.Marker);
        var frame = context.Layout.Size.Height - plot.Height;
        var style = VisualStateSceneTools.TickStyle(chart, context);
        var axis = builder.MeasureText("Ag", style).LineHeight + context.Theme.Spacing;
        if (!string.IsNullOrWhiteSpace(chart.Options.XAxis.Title)) axis += context.Theme.Typography.AxisTitleSize * 1.4 + context.Theme.Spacing;
        var top = chart.Options.Gantt.Today.HasValue || chart.Options.YAxis.Title.Length > 0 ? axis : 0;
        var height = frame + top + Math.Max(rows, ChartRowDensity.MinimumScheduleRows) * ChartRowDensity.MaximumRow + axis;
        chart.Size(chart.Options.Size.Width, Math.Max(1, (int)Math.Ceiling(height)));
    }
}
