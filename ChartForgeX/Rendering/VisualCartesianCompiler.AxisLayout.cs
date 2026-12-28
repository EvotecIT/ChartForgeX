using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    // Both ordinary preparation and an explicit X window use this one axis/layout owner.
    // The full pass resolves automatic marker padding; a window reuses its numeric Y bounds.
    private sealed class CartesianAxisLayout {
        internal ChartRect Plot { get; }
        internal ChartRect LabelBounds { get; }
        internal AxisLabelCache AxisLabels { get; }
        internal bool Horizontal { get; }
        internal IReadOnlyDictionary<double, string>? CategoryCaptions { get; }
        internal IReadOnlyList<HorizontalStackTotal> HorizontalTotals { get; }
        internal IReadOnlyList<VerticalStackCaption>? VerticalTotals { get; }
        internal CategoryGroupSource? CategoryGroups => AxisLabels.CategoryGroups;

        internal CartesianAxisLayout(ChartRect plot, ChartRect labelBounds, AxisLabelCache axisLabels, bool horizontal,
            IReadOnlyDictionary<double, string>? categoryCaptions, IReadOnlyList<HorizontalStackTotal> horizontalTotals,
            IReadOnlyList<VerticalStackCaption>? verticalTotals) {
            Plot = plot; LabelBounds = labelBounds; AxisLabels = axisLabels; Horizontal = horizontal;
            CategoryCaptions = categoryCaptions; HorizontalTotals = horizontalTotals; VerticalTotals = verticalTotals;
        }
    }

    private static CartesianAxisLayout? ResolveAxisLayout(Chart chart, VisualRenderContext context, VisualSceneBuilder builder,
        ChartRect plot, ChartRect viewport, bool measureAxes, ChartRange range, ChartRange? secondaryRange,
        ChartStackLayout stacks, ChartBarCoordinateMap coordinates, ChartBubbleSizeScale? bubbleScale, VisualThemeColors colors,
        ChartAxisValueFormatter.Cache? categoryLabels, CartesianLabels labels, CategoryGroupSource? categoryGroups, bool expandMarkers,
        IReadOnlyList<AdditionalAxisState>? additional = null) {
        PrepareAxisBreaks(chart, null, plot, range, secondaryRange, ChartCartesianOrientation.IsHorizontal(chart), range.Copy(), secondaryRange?.Copy());
        var dataRange = range.Copy();
        var secondaryDataRange = secondaryRange?.Copy();
        categoryLabels ??= new ChartAxisValueFormatter.Cache();
        var axisLabels = new AxisLabelCache(categoryLabels) { CategoryGroups = categoryGroups, Additional = additional ?? Array.Empty<AdditionalAxisState>() };
        var horizontal = ChartCartesianOrientation.IsHorizontal(chart);
        CollectCountAxes(chart, axisLabels, horizontal);
        CollectSnapAxes(chart, axisLabels, horizontal);
        // A source viewport keeps the full pass's clean domain: its ticks must still land on those ends.
        axisLabels.FreezeDomains = !expandMarkers;
        if (!horizontal) {
            axisLabels.IncludeValueTicks(chart.Options.YAxis, range.MinY, range.MaxY);
            if (secondaryRange != null) axisLabels.IncludeValueTicks(chart.Options.SecondaryYAxis, secondaryRange.MinY, secondaryRange.MaxY);
            IncludeAdditionalValueTicks(axisLabels);
        }
        IReadOnlyDictionary<double, string>? categoryCaptions = null;
        if (chart.Series.Count == 1 && chart.Series[0].Kind == ChartSeriesKind.Waterfall) {
            categoryCaptions = ChartWaterfallCategoryLabels.Resolve(chart, categoryLabels);
        } else if (chart.Series.Any(series => series.Kind is ChartSeriesKind.RangeBar or ChartSeriesKind.BoxPlot)) {
            categoryCaptions = ChartCartesianCategoryLabels.Resolve(chart,
                chart.Series.Where(series => series.Kind is ChartSeriesKind.RangeBar or ChartSeriesKind.BoxPlot).SelectMany(series => series.RenderPoints.Select(point => point.X)), categoryLabels);
        }
        if (categoryCaptions != null) {
            var categoryAxis = horizontal ? HorizontalAxes(chart, axisLabels).Category : chart.Options.XAxis;
            // Implicit interval captions must not replace an opted-in discrete time domain's missing calendar units.
            // Explicit axis labels and grouped catalogs retain their existing authored-tick authority.
            if (categoryAxis.PreparedTimeDomain == null && (horizontal || chart.Series.All(series => series.Kind is ChartSeriesKind.RangeBar or ChartSeriesKind.BoxPlot or ChartSeriesKind.Waterfall)))
                axisLabels.SetTicks(categoryAxis, categoryCaptions.Keys.OrderBy(value => value).ToArray());
            foreach (var category in categoryCaptions) axisLabels.Set(categoryAxis, category.Key, category.Value);
        }
        if (categoryGroups != null) {
            var categoryAxis = horizontal ? HorizontalAxes(chart, axisLabels).Category : chart.Options.XAxis;
            axisLabels.SetTicks(categoryAxis, categoryGroups.Plan.Catalog.Select(label => label.Value).ToArray());
            foreach (var category in categoryGroups.Plan.Catalog) axisLabels.Set(categoryAxis, category.Value, category.Text);
        }
        RefreshCategoryDisplay(chart, context, builder, viewport, viewport, range, colors, axisLabels);
        if (measureAxes) plot = horizontal ? MeasureHorizontalPlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels)
            : MeasurePlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels);
        if (expandMarkers && ExpandMarkerRanges(chart, context, plot, range, secondaryRange, stacks, bubbleScale)) {
            if (!horizontal) {
                axisLabels.IncludeValueTicks(chart.Options.YAxis, range.MinY, range.MaxY);
                if (secondaryRange != null) axisLabels.IncludeValueTicks(chart.Options.SecondaryYAxis, secondaryRange.MinY, secondaryRange.MaxY);
            }
            RefreshCategoryDisplay(chart, context, builder, plot, viewport, range, colors, axisLabels);
            if (measureAxes) plot = horizontal ? MeasureHorizontalPlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels)
                : MeasurePlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels);
        }
        if (plot.Width <= 0 || plot.Height <= 0) {
            builder.AddDiagnostic(new VisualDiagnostic("cartesian.insufficient-space", "No plotting area remains after measuring the frame and axes."));
            return null;
        }
        var labelBounds = plot;
        var horizontalTotals = horizontal && chart.Options.Bars.ShowTotals && stacks.HasBarStacks
            ? ResolveHorizontalTotals(chart, context, builder, colors, stacks) : Array.Empty<HorizontalStackTotal>();
        var verticalTotals = !horizontal && chart.Options.Bars.ShowTotals && stacks.HasBarStacks
            ? ResolveVerticalTotals(chart, context, builder, colors, stacks) : null;
        // A coarser step can introduce wider captions than the original tick set.
        // Keep the same callback cache and only enlarge measured gutters while the
        // selected scale, mark padding and caption frame settle together.
        const int maximumAxisPasses = 8;
        for (var pass = 0; pass <= maximumAxisPasses; pass++) {
            plot = labelBounds;
            if (horizontalTotals.Count > 0) plot = ReserveHorizontalTotalGutters(chart, plot, horizontalTotals, context.Theme.Spacing);
            if (verticalTotals != null && verticalTotals.Count > 0) plot = ReserveVerticalTotalGutters(chart, plot, verticalTotals, context.Theme.Spacing);
            if (!horizontal) plot = ReserveVerticalBarLabelGutters(chart, context, builder, plot, range, secondaryRange, stacks, coordinates, colors, labels);
            // Always refit from source bounds, never from the prior pass's padding.
            if (expandMarkers) {
                range.SetXBounds(dataRange.MinX, dataRange.MaxX);
                range.SetYBounds(dataRange.MinY, dataRange.MaxY);
                if (secondaryRange != null && secondaryDataRange != null) {
                    secondaryRange.SetXBounds(secondaryDataRange.MinX, secondaryDataRange.MaxX);
                    secondaryRange.SetYBounds(secondaryDataRange.MinY, secondaryDataRange.MaxY);
                }
                ResetAdditionalRanges(axisLabels);
                ExpandMarkerRanges(chart, context, plot, range, secondaryRange, stacks, bubbleScale);
                if (!horizontal) {
                    axisLabels.IncludeValueTicks(chart.Options.YAxis, range.MinY, range.MaxY);
                    if (secondaryRange != null) axisLabels.IncludeValueTicks(chart.Options.SecondaryYAxis, secondaryRange.MinY, secondaryRange.MaxY);
                    IncludeAdditionalValueTicks(axisLabels);
                }
            }
            RefreshCategoryDisplay(chart, context, builder, plot, viewport, range, colors, axisLabels);
            PrepareAxisBreaks(chart, axisLabels, plot, range, secondaryRange, horizontal, dataRange, secondaryDataRange);
            FitCartesianTicks(chart, context, builder, plot, range, secondaryRange, colors, axisLabels, horizontal);
            // The full pass settles the clean value domain; a source viewport reuses it rather than re-snapping a window.
            if (expandMarkers) SnapValueDomains(chart, range, secondaryRange, axisLabels, horizontal);
            PrepareAxisBreaks(chart, axisLabels, plot, range, secondaryRange, horizontal, dataRange, secondaryDataRange);
            if (!measureAxes || pass == maximumAxisPasses) break;
            var measured = horizontal ? MeasureHorizontalPlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels)
                : MeasurePlot(chart, context, builder, viewport, range, secondaryRange, colors, axisLabels);
            var nextBounds = InsetAxisFrame(labelBounds, measured);
            if (SameAxisFrame(labelBounds, nextBounds)) break;
            // Pathological formatter-dependent ranges still have a bounded layout:
            // the last pass uses the existing maximum axis allocation, so any newly
            // selected caption within that budget already has a complete gutter.
            if (pass == maximumAxisPasses - 1) {
                nextBounds = InsetAxisFrame(nextBounds, new ChartRect(viewport.Left + viewport.Width * .35,
                    viewport.Top + viewport.Height * .25, viewport.Width * .3, viewport.Height * .3));
            }
            labelBounds = nextBounds;
        }
        return new CartesianAxisLayout(plot, labelBounds, axisLabels, horizontal, categoryCaptions, horizontalTotals, verticalTotals);
    }

    private static ChartRect InsetAxisFrame(ChartRect current, ChartRect measured) {
        var left = Math.Max(current.Left, measured.Left); var top = Math.Max(current.Top, measured.Top);
        return new ChartRect(left, top, Math.Max(0, Math.Min(current.Right, measured.Right) - left),
            Math.Max(0, Math.Min(current.Bottom, measured.Bottom) - top));
    }

    private static bool SameAxisFrame(ChartRect left, ChartRect right) => Math.Abs(left.Left - right.Left) < .0001
        && Math.Abs(left.Top - right.Top) < .0001 && Math.Abs(left.Right - right.Right) < .0001 && Math.Abs(left.Bottom - right.Bottom) < .0001;

    internal static bool SupportsXViewport(Chart chart) => chart.Series.Count > 0 && !chart.Options.IsSparkline
        && chart.Series.All(series => !ChartSeriesKindTraits.IsExclusive(series.Kind) || series.Kind == ChartSeriesKind.Waterfall);

    internal static bool SupportsYViewport(Chart chart) => SupportsXViewport(chart);

    internal static void ValidateViewport(Chart chart, ChartCartesianViewport viewport) {
        ValidateXViewport(chart);
        var horizontal = ChartCartesianOrientation.IsHorizontal(chart);
        if (viewport.SecondaryX != null && (!horizontal || !chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary)))
            throw new NotSupportedException("A secondary X viewport requires a horizontal series using the secondary value axis.");
        if (viewport.SecondaryY != null && (horizontal || !chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary)))
            throw new NotSupportedException("A secondary Y viewport requires a vertical series using the secondary value axis.");
    }

    internal static void ValidateXViewport(Chart chart) {
        if (!SupportsXViewport(chart)) throw new NotSupportedException("A Cartesian viewport requires supported non-sparkline Cartesian series.");
        // Additional value axes capture no axis projection, so windows and prepared X zoom decline them like saved pages do.
        if (chart.UsesAdditionalValueAxes) throw new NotSupportedException("A Cartesian viewport does not support additional value axes.");
        if (!chart.Series.Any(series => series.HasSourceData)) throw new InvalidOperationException("A Cartesian viewport requires source observations.");
    }
}
