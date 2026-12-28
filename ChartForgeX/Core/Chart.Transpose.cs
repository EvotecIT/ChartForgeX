using System;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Exchanges the X and Y axes of the complete chart: a vertical chart becomes horizontal, and a horizontal one vertical.</summary>
    /// <remarks>
    /// Call it after adding the series. Bar, HorizontalBar, Line, StepLine, Waterfall, RangeBar, BoxPlot, Lollipop, Dumbbell and Slope series
    /// support both directions. Their data does not change: source X stays the category and source Y the value. Axis settings, titles,
    /// reference lines and bands and plot regions move with their axis, so a break or a reversal stays on the values it was written for.
    /// Named categories of a horizontal chart read from the top. A second call restores the first direction.
    /// </remarks>
    /// <returns>The current chart.</returns>
    /// <exception cref="InvalidOperationException">The chart has no series, or mixes vertical and horizontal series.</exception>
    /// <exception cref="NotSupportedException">A series or a setting has only one direction. The message names it and the chart stays unchanged.</exception>
    public Chart Transpose() {
        var horizontal = ValidateTranspose();
        // Bar charts written as horizontal can carry their category names on the X axis, beside the value scale.
        if (horizontal && ChartCartesianOrientation.UsesLegacyCategoryLabels(this) && Options.YAxis.Labels.Count == 0 && Options.XAxis.Labels.Count > 0) {
            Options.YAxis.Labels.AddRange(Options.XAxis.Labels);
            Options.XAxis.Labels.Clear();
        }
        // Names and formats written for the values must not turn into the categories' own.
        if (!horizontal) foreach (var axis in new[] { Options.YAxis, Options.SecondaryYAxis }) axis.OwnsValueLabels = axis.Labels.Count > 0 || axis.ValueFormat != null;
        TransposeGrid(horizontal);
        foreach (var series in Series)
            if (series.Kind == ChartSeriesKind.Bar) series.Kind = ChartSeriesKind.HorizontalBar;
            else if (series.Kind == ChartSeriesKind.HorizontalBar) series.Kind = ChartSeriesKind.Bar;
        var orientation = horizontal ? ChartOrientation.Vertical : ChartOrientation.Horizontal;
        Options.Lines.Orientation = orientation; Options.Waterfall.Orientation = orientation; Options.RangeBar.Orientation = orientation; Options.BoxPlot.Orientation = orientation;
        Options.LollipopOrientation = orientation; Options.DumbbellOrientation = orientation; Options.SlopeOrientation = orientation;
        (Options.XAxis, Options.YAxis) = (Options.YAxis, Options.XAxis);
        (Options.SecondaryXAxis, Options.SecondaryYAxis) = (Options.SecondaryYAxis, Options.SecondaryXAxis);
        // Statistical references follow the value axis by themselves.
        for (var index = 0; index < _annotations.Count; index++)
            if (!_annotations[index].FollowsSeriesValueAxis) _annotations[index] = _annotations[index].Transposed();
        for (var index = 0; index < PlotRegions.Count; index++) PlotRegions[index] = PlotRegions[index].Transposed();
        return this;
    }

    private bool ValidateTranspose() {
        if (Series.Count == 0) throw new InvalidOperationException("Transpose needs the chart's series. Add them first.");
        var horizontal = ChartCartesianOrientation.IsHorizontal(this);
        foreach (var series in Series) {
            if (series.Kind is not (ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar or ChartSeriesKind.Line or ChartSeriesKind.StepLine or ChartSeriesKind.Waterfall
                or ChartSeriesKind.RangeBar or ChartSeriesKind.BoxPlot or ChartSeriesKind.Lollipop or ChartSeriesKind.Dumbbell or ChartSeriesKind.Slope))
                throw new NotSupportedException("Transpose does not support " + series.Kind + " series ('" + series.Name + "'), which have one direction.");
            if (series.HistogramEncoding.HasValue) throw new NotSupportedException("Transpose does not support histogram bars ('" + series.Name + "'), whose bins lie on the X axis.");
            if (series.TimeBucketInterval != null) throw new NotSupportedException("Transpose does not support time buckets ('" + series.Name + "'), which lie on a time X axis.");
            if (ChartCartesianOrientation.IsHorizontal(this, series) != horizontal)
                throw new InvalidOperationException("Transpose needs every series in one direction, but the chart mixes vertical and horizontal series.");
        }
        if (Options.IsSparkline) throw new NotSupportedException("Transpose does not support sparklines.");
        if (UsesAdditionalValueAxes || AdditionalValueAxes.Count > 0) throw new NotSupportedException("Transpose does not support additional value axes, which stand beside a vertical plot.");
        if (new[] { Options.XAxis, Options.YAxis, Options.SecondaryXAxis, Options.SecondaryYAxis }.Any(axis => axis.TimeSessions != null || axis.TimeSpacing != null))
            throw new NotSupportedException("Transpose does not support time sessions or time spacing, which belong to a horizontal time axis.");
        if (ChartCartesianOrientation.CategoryAxis(this).Scale is ChartScaleKind.Logarithmic or ChartScaleKind.SymmetricLogarithmic)
            throw new NotSupportedException("Transpose does not support a logarithmic category axis: horizontal charts place their categories on a linear or time axis.");
        if (Options.XAxisLabelHighlights.Count > 0 || Options.XAxisFocusGuideAnnotations.Count > 0)
            throw new NotSupportedException("Transpose does not support highlighted X-axis labels or focus guides.");
        if (_annotations.Any(annotation => annotation.HasSourceGeometry)) throw new NotSupportedException("Transpose does not support annotations drawn between data points.");
        if (_annotations.Any(annotation => annotation.ValueAxis == ChartAxisSide.Secondary) || PlotRegions.Any(region => region.YAxis == ChartAxisSide.Secondary))
            throw new NotSupportedException("Transpose does not support reference lines, bands or plot regions on the secondary Y axis.");
        return horizontal;
    }

    // The default grid follows the value axis in both directions. An authored combination moves with its axes.
    private void TransposeGrid(bool horizontal) {
        var style = Options.GridLineStyle;
        if (style.ShowHorizontalLines && !style.ShowVerticalLines) return;
        if (!style.ShowHorizontalLines && !style.ShowVerticalLines) {
            // Only an axis's own setting draws lines here. The value axis keeps the horizontal opacity in both directions, so the categories keep theirs.
            var category = horizontal ? Options.YAxis : Options.XAxis;
            if (category.Grid is { ShowLines: true, Opacity: null } own) {
                var kept = own.Clone(); kept.Opacity = horizontal ? style.HorizontalOpacity : style.VerticalOpacity; category.Grid = kept;
            }
            return;
        }
        var grid = style.Clone();
        (grid.HorizontalOpacity, grid.VerticalOpacity) = (style.VerticalOpacity, style.HorizontalOpacity);
        if (!horizontal && !style.ShowHorizontalLines && style.ShowVerticalLines) {
            // Category lines alone would read as the default style of a horizontal chart, so their axis asks for them itself.
            grid.ShowVerticalLines = false; Options.ReplaceGridLineStyle(grid);
            var lines = Options.XAxis.Grid?.Clone() ?? new ChartAxisGridStyle();
            lines.ShowLines ??= true; Options.XAxis.Grid = lines;
            return;
        }
        (grid.ShowHorizontalLines, grid.ShowVerticalLines) = (style.ShowVerticalLines, style.ShowHorizontalLines);
        Options.ReplaceGridLineStyle(grid);
    }
}
