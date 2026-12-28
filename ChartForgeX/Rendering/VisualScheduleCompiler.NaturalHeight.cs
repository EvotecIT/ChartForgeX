using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    /// <summary>Fits a native range schedule to the same row density and measured common frame used by both exporters.</summary>
    internal static void FitNaturalHeight(Chart chart) {
        var context = VisualExportRequest.ForChart(chart).Context; var items = NaturalItems(chart);
        var rows = chart.Options.Gantt.CompactRows ? PackRangeRows(chart, items) : items.Count(item => !item.Marker);
        var height = context.Layout.Size.Height - RowSpace(chart, context) + Math.Max(rows, ChartRowDensity.MinimumScheduleRows) * ChartRowDensity.MaximumRow;
        chart.Size(chart.Options.Size.Width, Math.Max(1, (int)Math.Ceiling(height)));
    }

    /// <summary>Editing gives every task its own row, so a schedule whose tasks shared rows grows until the rows keep their height.</summary>
    internal static VisualRenderContext WithEditableRowHeight(Chart chart, VisualRenderContext context) {
        if (!context.CaptureScheduleRows || !chart.Options.Gantt.CompactRows) return context;
        var items = NaturalItems(chart); var shared = PackRangeRows(chart, items); var rows = items.Count(item => !item.Marker);
        if (rows <= shared) return context;
        var space = RowSpace(chart, context); var missing = ChartRowDensity.Pitch(space, shared) * rows - space;
        return missing > 0 ? context.WithHeight(Math.Ceiling(context.Layout.Size.Height + missing)) : context;
    }

    private static RangeItem[] NaturalItems(Chart chart) => chart.Series.Select((series, index) => new { Series = series, Index = index })
        .Where(item => item.Series.GanttItems.Count > 0)
        .Select(item => new RangeItem(item.Index, 0, item.Series.GanttItems[0].Start, item.Series.GanttItems[0].End, 0, false, IsMarker(item.Series), true)).ToArray();

    /// <summary>The height left for rows between the header, the time axis and a title or today caption above the plot.</summary>
    private static double RowSpace(Chart chart, VisualRenderContext context) {
        var builder = new VisualSceneBuilder(context.Layout.Size, context.Font);
        var plot = VisualFrameLayout.Build(builder, context, VisualChartCompiler.LegendEntries(VisualChartFamily.Schedule, chart, context.Theme.Resolve(context.ThemeMode)));
        var style = VisualStateSceneTools.TickStyle(chart, context);
        var axis = builder.MeasureText("Ag", style).LineHeight + context.Theme.Spacing;
        if (!string.IsNullOrWhiteSpace(chart.Options.XAxis.Title)) axis += context.Theme.Typography.AxisTitleSize * 1.4 + context.Theme.Spacing;
        var top = chart.Options.Gantt.Today.HasValue || chart.Options.YAxis.Title.Length > 0 ? axis : 0;
        return plot.Height - top - axis;
    }
}
