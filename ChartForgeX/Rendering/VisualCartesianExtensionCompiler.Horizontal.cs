using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private static void DrawPreparedHorizontalBars(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot,
        ChartMapper map, ChartStackLayout stacks, int index, VisualThemeColors colors, List<LabelPlacementRequest> labels, List<LabelObstacle> obstacles) {
        var series = chart.Series[index];
        var layout = ResolveHorizontalBarLayout(chart, context, plot, map, stacks, index);
        var height = layout.Height; var offset = layout.Offset;
        var plain = PlainBars.Create(chart, context, builder, stacks, index, colors, height, obstacles, horizontal: true);
        for (var item = 0; item < series.RenderPoints.Count; item++) {
            var point = series.RenderPoints[item]; var stack = stacks.Point(index, item);
            var startX = stack.Base == 0 ? map.XBaseline() : map.X(stack.Base); var endX = map.X(stack.End);
            var y = map.Y(point.X) + offset;
            var direction = MappedBarDirection(ChartCartesianOrientation.ValueAxis(chart, series.ValueAxis), stack.Value, startX, endX, horizontal: true);
            var bounds = VisibleSegmentBounds(chart, new ChartRect(Math.Min(startX, endX), y - height / 2, Math.Abs(endX - startX), height), direction, horizontal: true);
            if (plain?.TryAdd(item, bounds) == true) continue;
            var label = ResolveObservationLabel(chart, context, series, item, colors, format => format("value", point.Y));
            using (ObservationGroup(builder, series, index, item, item, 1, bounds, label, stack, ("category", point.X), ("value", point.Y), ("base", stack.Base)))
                DrawBarSurface(chart, context, builder, series, item, bounds, PointColor(series, index, item, colors), colors, "horizontal-bar", horizontal: true, direction: direction,
                    stackBounds: stack.IsStacked && stack.Total != 0 ? new ChartRect(Math.Min(map.XBaseline(), map.X(stack.Total)),
                        y - height / 2, Math.Abs(map.XBaseline() - map.X(stack.Total)), height) : null);
            obstacles.Add(new LabelObstacle(PointId(index, item), bounds));
            AddHorizontalLabel(chart, context, series, index, item, new ChartPoint(endX, y), bounds, point.Y, direction, label, labels);
        }
        plain?.Flush();
    }

    private static (double Height, double Offset, double Pitch) ResolveHorizontalBarLayout(Chart chart, VisualRenderContext context, ChartRect plot, ChartMapper map, ChartStackLayout stacks, int index) {
        var bars = Enumerable.Range(0, chart.Series.Count).Where(i => chart.Series[i].Kind == ChartSeriesKind.HorizontalBar).ToArray();
        var slot = stacks.Slot(bars, index);
        var layout = ChartCategorySlotLayout.Create(stacks.HorizontalCategories.Select(map.Y),
            plot.Height, context.Theme.Spacing, slot.Count, slot.Position, requireMinimumFootprint: false,
            maximumThickness: chart.Options.Bars.MaxWidth ?? ChartMarkSurface.MaximumThickness(context.Theme.MaximumBarWidth, horizontal: true),
            minimumThickness: Math.Min(.1, chart.Options.Bars.MaxWidth ?? context.Theme.MaximumBarWidth),
            maximumPitch: map.CalendarBandPitch(horizontal: true));
        return (layout.Thickness, layout.Offset, layout.Pitch);
    }

    private static void AddHorizontalLabel(Chart chart, VisualRenderContext context, ChartSeries series, int index, int item, ChartPoint anchor,
        ChartRect bounds, double value, double direction, ResolvedPointLabel label, List<LabelPlacementRequest> labels,
        string? associatedId = null, ChartColor? markFill = null, SvgColorRole? markFillRole = null) {
        if (!(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false)) || label.Text.Length == 0) return;
        var placement = series.DataLabelPlacement ?? chart.Options.DataLabels.Placement;
        if (placement == ChartDataLabelPlacement.Left) anchor = new ChartPoint(bounds.Left, anchor.Y);
        if (placement == ChartDataLabelPlacement.Right) anchor = new ChartPoint(bounds.Right, anchor.Y);
        if (placement == ChartDataLabelPlacement.Above) anchor = new ChartPoint(bounds.Left + bounds.Width / 2, bounds.Top);
        if (placement == ChartDataLabelPlacement.Below) anchor = new ChartPoint(bounds.Left + bounds.Width / 2, bounds.Bottom);
        AddLabel(chart, context, series, index, item, anchor, bounds, label, labels, value, associatedId,
            barDirection: direction, horizontal: true, markFill: markFill, markFillRole: markFillRole);
    }

    private static (ChartAxis Value, ChartAxis Category) HorizontalAxes(Chart chart, AxisLabelCache cache) {
        if (cache.HorizontalValueAxis != null) return (cache.HorizontalValueAxis, cache.HorizontalCategoryAxis!);
        var x = chart.Options.XAxis; var y = chart.Options.YAxis;
        var valueAxis = x.Clone();
        valueAxis.Labels.Clear();
        // Chart-wide numeric formatting is passed as the native axis fallback.
        // Keep it distinct from an authored axis policy so readouts can reuse
        // captured values without eagerly invoking a lazy data-label callback.
        var waterfall = chart.Series.Any(series => series.Kind == ChartSeriesKind.Waterfall);
        var legacyCategories = ChartCartesianOrientation.UsesLegacyCategoryLabels(chart);
        var categoryAxis = y.Clone();
        categoryAxis.Labels.Clear();
        if (y.ValueFormat == null && legacyCategories && !waterfall) categoryAxis.ValueFormat = x.ValueFormat;
        if (!legacyCategories) foreach (var label in x.Labels) valueAxis.Labels.Add(label);
        var categoryLabels = ChartCartesianOrientation.CategoryLabels(chart);
        foreach (var label in categoryLabels) categoryAxis.Labels.Add(label);
        cache.HorizontalValueAxis = valueAxis; cache.HorizontalCategoryAxis = categoryAxis;
        return (valueAxis, categoryAxis);
    }

    private static bool UsesGeneratedHorizontalCategoryTicks(Chart chart, ChartAxis axis) => axis.PreparedTimeDomain != null
        || chart.Series.All(series => ChartCartesianOrientation.IsHorizontalLine(chart, series));

    private static IReadOnlyList<double> HorizontalCategoryTicks(Chart chart, ChartRange range, ChartAxis axis) =>
        axis.PreparedTimeDomain != null || axis.Labels.Any(label => label.Groups.Count > 0) ? ChartTicks.ForAxis(axis, range.MinY, range.MaxY)
        : chart.Series.Where(series => ChartCartesianOrientation.Categories(series).Any())
            .All(series => ChartCartesianOrientation.IsHorizontalLine(chart, series))
            ? ChartTicks.ForAxis(axis, range.MinY, range.MaxY)
            : chart.Series.SelectMany(ChartCartesianOrientation.Categories)
                .Where(value => value >= range.MinY && value <= range.MaxY).Distinct().OrderBy(value => value).ToArray();

    private static ChartRect MeasureHorizontalPlot(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect viewport,
        ChartRange range, ChartRange? secondaryRange, VisualThemeColors colors, AxisLabelCache cache) {
        if (!chart.Options.ShowAxes) return viewport;
        var axes = HorizontalAxes(chart, cache); var spacing = context.Theme.Spacing;
        cache.IncludeValueTicks(axes.Value, range.MinX, range.MaxX);
        var style = chart.Options.TickLabelStyle.Resolve(new TextStyle { Font = context.Font, FontSize = context.Theme.Typography.AxisSize, Color = colors.MutedForeground });
        var categories = UsesGeneratedHorizontalCategoryTicks(chart, axes.Category)
            ? cache.Ticks(axes.Category, range.MinY, range.MaxY) : HorizontalCategoryTicks(chart, range, axes.Category);
        var widest = 0d; var tallest = 0d; var measure = builder.TextMeasurer(style);
        foreach (var category in categories) {
            var text = cache.Format(axes.Category, category, null, categories);
            if (cache.HasAuthoredTicks(axes.Category) && VisualAxisText.Angle(axes.Category.LabelAngle) == 0) {
                var width = Math.Max(0, viewport.Width * .35 / ((cache.CategoryGroups?.Depth ?? 0) + 1) - spacing);
                text = axes.Category.Labels.Count > 0 && axes.Category.Scale != ChartScaleKind.Time
                    ? VisualAxisText.FitWrappedCategory(measure, text, style, width, out _)
                    : string.Join("\n", ChartLabelWrapping.BalancedTwoLine(text, style.EffectiveFontSize,
                        width, (value, _) => measure(value).Width));
            }
            var metrics = VisualAxisText.RotatedMetrics(measure(text), axes.Category.LabelAngle);
            widest = Math.Max(widest, metrics.Width); tallest = Math.Max(tallest, metrics.Height);
        }
        var left = chart.Options.YAxis.Visible ? Math.Min(viewport.Width * .35, widest + spacing) : 0;
        if (chart.Options.YAxis.Visible) {
            cache.HorizontalGroupBandSizes = CategoryGroupBandSizes(builder, cache, style, spacing,
                range.MinY, range.MaxY, viewport.Height, Math.Max(0, viewport.Width * .35 - left));
            left += cache.HorizontalGroupBandSizes.Sum();
        }
        var valueMetrics = chart.Options.XAxis.Visible ? TickMetrics(builder, axes.Value, range.MinX, range.MaxX, style, chart.Options.ValueFormatter, cache) : default;
        var bottom = chart.Options.XAxis.Visible ? valueMetrics.Height + spacing : 0;
        var titleStyle = chart.Options.AxisTitleStyle.Resolve(new TextStyle { Font = context.FontWithWeight(context.Theme.Typography.AxisTitleWeight), FontSize = context.Theme.Typography.AxisTitleSize, Color = colors.MutedForeground });
        var xTitle = XAxisTitle(chart);
        if (chart.Options.XAxis.Visible && xTitle.Length > 0) bottom += builder.MeasureText(xTitle, titleStyle).Height + spacing;
        var yTitle = ChartTimeScale.DecorateTitle(chart.Options.YAxis, chart.Options.YAxis.Title);
        var top = chart.Options.YAxis.Visible && yTitle.Length > 0 ? Math.Min(viewport.Height * .25, builder.MeasureText(yTitle, titleStyle).Height + spacing) : 0;
        bottom = Math.Min(viewport.Height * .45, bottom);
        left = Math.Max(left, Math.Min(valueMetrics.Width / 2, viewport.Width * .35));
        var right = Math.Min(valueMetrics.Width / 2, viewport.Width * .35);
        top = Math.Max(top, Math.Min(chart.Options.YAxis.Visible ? tallest / 2 : 0, viewport.Height * .25));
        if (secondaryRange != null && chart.Options.SecondaryXAxis.Visible) {
            var secondary = chart.Options.SecondaryXAxis;
            cache.IncludeValueTicks(secondary, secondaryRange.MinX, secondaryRange.MaxX);
            var metrics = TickMetrics(builder, secondary, secondaryRange.MinX, secondaryRange.MaxX, style, chart.Options.ValueFormatter, cache);
            top += metrics.Height + spacing;
            if (chart.Options.SecondaryXAxis.Title.Length > 0) top += builder.MeasureText(chart.Options.SecondaryXAxis.Title, titleStyle).Height + spacing;
            top = Math.Min(top, viewport.Height * .4);
            left = Math.Max(left, Math.Min(metrics.Width / 2, viewport.Width * .35));
            right = Math.Max(right, Math.Min(metrics.Width / 2, viewport.Width * .35));
        }
        bottom = Math.Max(bottom, Math.Min(chart.Options.YAxis.Visible ? tallest / 2 : 0, viewport.Height * .45));
        return new ChartRect(viewport.Left + left, viewport.Top + top, Math.Max(0, viewport.Width - left - right), Math.Max(0, viewport.Height - top - bottom));
    }

    private static void DrawHorizontalAxes(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot,
        ChartRange range, ChartMapper map, ChartRange? secondaryRange, ChartMapper? secondaryMap,
        VisualThemeColors colors, ChartRect viewport, AxisLabelCache cache, double categoryLabelRight) {
        var axes = HorizontalAxes(chart, cache);
        cache.IncludeValueTicks(axes.Value, range.MinX, range.MaxX);
        var xTicks = cache.Ticks(axes.Value, range.MinX, range.MaxX);
        var categories = UsesGeneratedHorizontalCategoryTicks(chart, axes.Category)
            ? cache.Ticks(axes.Category, range.MinY, range.MaxY) : HorizontalCategoryTicks(chart, range, axes.Category);
        var spacing = context.Theme.Spacing;
        if (chart.Options.ShowGrid) {
            var grid = chart.Options.ResolvePreparedGridLineStyle(); var width = chart.Options.HasPreparedGridStrokeWidth ? grid.StrokeWidth : context.Theme.GridStrokeWidth;
            var dash = grid.Dash > 0 && grid.Gap > 0 ? new[] { grid.Dash, grid.Gap } : null;
            // Value gridlines are vertical here; the default style carries its value-line opacity across.
            var lines = ChartGridPolicy.Lines(grid, horizontalValues: true);
            var valueOpacity = grid.ShowVerticalLines ? grid.VerticalOpacity : grid.HorizontalOpacity;
            var valueGrid = new CartesianAxisGrid(axes.Value, lines.Vertical, valueOpacity, width, dash, colors);
            var categoryGrid = new CartesianAxisGrid(axes.Category, lines.Horizontal, grid.HorizontalOpacity, width, dash, colors);
            valueGrid.Underlay(builder, xTicks, range.MinX, range.MaxX, map.X, plot, false, "grid-x", false);
            categoryGrid.Underlay(builder, categories, range.MinY, range.MaxY, map.Y, plot, true, "grid-y", false);
            if (valueGrid.Lines) foreach (var tick in xTicks) valueGrid.Line(builder, map.X(tick), plot.Top, map.X(tick), plot.Bottom, "grid-x");
            if (categoryGrid.Lines) foreach (var category in categories) categoryGrid.Line(builder, plot.Left, map.Y(category), plot.Right, map.Y(category), "grid-y");
        }
        if (!chart.Options.ShowAxes) {
            DrawCategoryGroups(chart, context, builder, cache, map.Y, range.MinY, range.MaxY, default, colors);
            return;
        }
        var style = chart.Options.TickLabelStyle.Resolve(new TextStyle { Font = context.Font, FontSize = context.Theme.Typography.AxisSize, Color = colors.MutedForeground });
        if (chart.Options.XAxis.Visible && !chart.Options.XAxis.CrossAt.HasValue) {
            if (chart.Options.XAxis.ShowLine) DrawAxisRule(chart, context, builder, plot, range, map, chart.Options.XAxis, true, plot.Bottom, colors, "axis-x");
            var tickHeight = TickMetrics(builder, axes.Value, range.MinX, range.MaxX, style, chart.Options.ValueFormatter, cache).Height;
            var title = XAxisTitle(chart);
            var available = Math.Max(0, viewport.Bottom - plot.Bottom - spacing);
            var titleHeight = title.Length == 0 ? 0 : builder.MeasureText(title,
                chart.Options.AxisTitleStyle.Resolve(new TextStyle { Font = context.FontWithWeight(context.Theme.Typography.AxisTitleWeight), FontSize = context.Theme.Typography.AxisTitleSize, Color = colors.MutedForeground })).Height + spacing;
            titleHeight = FitAxisTitleReservation(tickHeight, titleHeight, available);
            var bounds = new ChartRect(viewport.Left, plot.Bottom + spacing, viewport.Width, Math.Max(0, Math.Min(tickHeight, available - titleHeight)));
            DrawAxisLabels(builder, chart.Options, axes.Value, xTicks, map.X, true, false, bounds, style, spacing, chart.Options.ValueFormatter, cache, plot.Width);
            if (title.Length > 0) DrawAxisTitle(chart, context, builder, title,
                new ChartRect(plot.Left, bounds.Bottom + spacing, plot.Width, Math.Max(0, viewport.Bottom - bounds.Bottom - spacing)), colors, TextAlignment.Center, "axis-x-title");
        }
        if (chart.Options.YAxis.Visible && !chart.Options.YAxis.CrossAt.HasValue) {
            if (chart.Options.YAxis.ShowLine) DrawAxisRule(chart, context, builder, plot, range, map, chart.Options.YAxis, false, plot.Left, colors, "axis-y");
            var available = Math.Max(0, categoryLabelRight - viewport.Left - spacing);
            // Retain the individual widths that reserved this frame. Redistributing their sum
            // equally can starve an outer parent even when the complete stack already fits.
            var groupSizes = cache.HorizontalGroupBandSizes ?? CategoryGroupBandSizes(builder, cache, style, spacing,
                range.MinY, range.MaxY, plot.Height, available * (cache.CategoryGroups?.Depth ?? 0) / ((cache.CategoryGroups?.Depth ?? 0) + 1));
            var groupWidth = groupSizes.Sum();
            DrawAxisLabels(builder, chart.Options, axes.Category, categories, map.Y, false, false,
                new ChartRect(viewport.Left + groupWidth, viewport.Top, Math.Max(0, available - groupWidth), viewport.Height), style, spacing, null, cache, plot.Height);
            DrawCategoryGroups(chart, context, builder, cache, map.Y, range.MinY, range.MaxY,
                new ChartRect(viewport.Left, plot.Top, groupWidth, plot.Height), colors, groupSizes);
            var yTitle = ChartTimeScale.DecorateTitle(chart.Options.YAxis, chart.Options.YAxis.Title);
            if (yTitle.Length > 0) DrawAxisTitle(chart, context, builder, yTitle,
                new ChartRect(plot.Left, viewport.Top, plot.Width, Math.Max(0, plot.Top - viewport.Top - spacing)), colors, TextAlignment.Left, "axis-y-title");
        } else if (!chart.Options.YAxis.Visible || !chart.Options.YAxis.CrossAt.HasValue)
            DrawCategoryGroups(chart, context, builder, cache, map.Y, range.MinY, range.MaxY, default, colors);
        if (secondaryRange != null && secondaryMap != null) DrawSecondaryHorizontalAxis(chart, context, builder, plot, viewport,
            secondaryRange, secondaryMap, range, map, cache, colors, style, spacing);
    }
}
