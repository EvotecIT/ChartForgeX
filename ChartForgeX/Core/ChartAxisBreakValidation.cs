using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

/// <summary>Refuses axis breaks that could not be drawn truthfully, naming the axis, the break and the value concerned.</summary>
internal static class ChartAxisBreakValidation {
    internal static bool HasBreaks(Chart chart) => chart.Options.XAxis.HasBreaks || chart.Options.YAxis.HasBreaks
        || chart.Options.SecondaryXAxis.HasBreaks || chart.Options.SecondaryYAxis.HasBreaks;

    internal static void Validate(Chart chart) {
        if (chart.AdditionalValueAxes.Any(axis => axis.Axis.HasBreaks))
            throw new NotSupportedException("Additional value axes do not support breaks: one gap across the plot would mean a different range on every value axis.");
        if (!HasBreaks(chart)) return;
        var horizontal = ChartCartesianOrientation.IsHorizontal(chart);
        ValidateKinds(chart, horizontal);
        ValidateAxis(chart.Options.XAxis, "X axis"); ValidateAxis(chart.Options.YAxis, "Y axis");
        ValidateAxis(chart.Options.SecondaryXAxis, "secondary X axis"); ValidateAxis(chart.Options.SecondaryYAxis, "secondary Y axis");
        var secondary = chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary);
        if (horizontal && chart.Options.SecondaryYAxis.HasBreaks || !horizontal && chart.Options.SecondaryXAxis.HasBreaks || !secondary && (chart.Options.SecondaryXAxis.HasBreaks || chart.Options.SecondaryYAxis.HasBreaks))
            throw new InvalidOperationException("A secondary axis has breaks, but no series uses that axis. Break the axis the series use.");
        var primaryValue = ChartCartesianOrientation.ValueAxis(chart, ChartAxisSide.Primary); var secondaryValue = ChartCartesianOrientation.ValueAxis(chart, ChartAxisSide.Secondary);
        if ((primaryValue.HasBreaks || secondaryValue.HasBreaks) && (chart.UsesAdditionalValueAxes
            || secondary && chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Primary)))
            throw new NotSupportedException("A value axis can be broken only when every series uses it: one gap across the plot would mean a different range on every value axis.");
        ValidateSeries(chart, horizontal); ValidateReferences(chart, horizontal);
    }

    private static void ValidateKinds(Chart chart, bool horizontal) {
        if (chart.Options.IsSparkline) throw new NotSupportedException("A sparkline has no axis on which to mark a break. Remove the axis breaks or draw a full chart.");
        var category = ChartCartesianOrientation.CategoryAxis(chart);
        foreach (var series in chart.Series) {
            if (!VisualCartesianCompiler.Supports(series.Kind) || series.Kind is ChartSeriesKind.TrendLine or ChartSeriesKind.DifferenceArea || series.HasAdvancedTrendLine)
                throw new NotSupportedException("Axis breaks do not support " + series.Kind + " series ('" + series.Name + "').");
            if (category.HasBreaks && series.Kind is not (ChartSeriesKind.Line or ChartSeriesKind.StepLine or ChartSeriesKind.Area or ChartSeriesKind.StepArea
                or ChartSeriesKind.StackedArea or ChartSeriesKind.Scatter or ChartSeriesKind.Bubble or ChartSeriesKind.ErrorBar or ChartSeriesKind.RangeBand or ChartSeriesKind.RangeArea))
                throw new NotSupportedException("A break on the " + (horizontal ? "Y" : "X") + " axis does not support " + series.Kind + " series ('" + series.Name
                    + "'), whose marks have a width on that axis. Use time spacing or time sessions to close gaps between dates.");
        }
    }

    private static void ValidateAxis(ChartAxis axis, string name) {
        if (!axis.HasBreaks) return;
        if (axis.TimeSessions != null || axis.TimeSpacing != null)
            throw new InvalidOperationException("The " + name + " cannot combine breaks with time sessions or time spacing, which already close gaps in time.");
        foreach (var item in axis.Breaks)
            if (axis.Scale == ChartScaleKind.Logarithmic && (!axis.IsInLogarithmicDomain(item.From) || !axis.IsInLogarithmicDomain(item.To)))
                throw new InvalidOperationException("The break " + Range(axis, item) + " of the " + name + " must belong to the axis's " + axis.LogarithmicDomainName + " logarithmic domain.");
            else if (axis.Scale == ChartScaleKind.Time && item.From < 0)
                throw new InvalidOperationException("Breaks of a time axis require instants on or after 1899-12-30.");
        if (axis.Min is double minimum) Require(axis, name, minimum, "the axis minimum");
        if (axis.Max is double maximum) Require(axis, name, maximum, "the axis maximum");
    }

    private static void ValidateSeries(Chart chart, bool horizontal) {
        var category = ChartCartesianOrientation.CategoryAxis(chart); var categoryName = horizontal ? "Y axis" : "X axis";
        var stacks = ChartStackLayout.Create(chart, ChartBarCoordinateMap.Create(chart));
        for (var index = 0; index < chart.Series.Count; index++) {
            var series = chart.Series[index];
            var side = series.ValueAxis; var value = ChartCartesianOrientation.ValueAxis(chart, side);
            var valueName = (side == ChartAxisSide.Secondary ? "secondary " : string.Empty) + (horizontal ? "X axis" : "Y axis");
            var owner = "series " + (index + 1).ToString(CultureInfo.InvariantCulture) + " ('" + series.Name + "')";
            var stride = series.Kind == ChartSeriesKind.Bubble ? 2 : 1;
            for (var point = 0; point < series.RenderPoints.Count; point += stride) {
                string Point() => "point " + (point + 1).ToString(CultureInfo.InvariantCulture) + " of " + owner;
                if (category.BreakAt(series.RenderPoints[point].X) != null) Require(category, categoryName, series.RenderPoints[point].X, Point());
                if (!value.HasBreaks) continue;
                if (series.Kind != ChartSeriesKind.Waterfall && value.BreakAt(series.RenderPoints[point].Y) != null) Require(value, valueName, series.RenderPoints[point].Y, Point());
                if (!stacks.IsStacked(index)) continue;
                var stack = stacks.Point(index, point);
                if (value.BreakAt(stack.Base) != null) Require(value, valueName, stack.Base, "the start of the stacked " + Point());
                if (value.BreakAt(stack.End) != null) Require(value, valueName, stack.End, "the end of the stacked " + Point());
            }
            if (!value.HasBreaks) continue;
            foreach (var distribution in series.BoxPlotDistributions) {
                Require(value, valueName, distribution.SourceMinimum, "an outlying value of " + owner); Require(value, valueName, distribution.SourceMaximum, "an outlying value of " + owner);
                foreach (var outlier in distribution.OutlierSourceIndices) Require(value, valueName, series.BoxPlotSourceSamples[outlier], "an outlying value of " + owner);
            }
            if (series.Kind == ChartSeriesKind.Waterfall)
                foreach (var step in ChartWaterfallSteps.Create(series)) {
                    Require(value, valueName, step.Start, "a running total of " + owner); Require(value, valueName, step.End, "a running total of " + owner);
                }
            if (value.Scale != ChartScaleKind.Logarithmic && (series.Kind == ChartSeriesKind.Waterfall || ChartSeriesKindTraits.UsesVerticalBaseline(series.Kind) || ChartSeriesKindTraits.UsesHorizontalBaseline(series.Kind)))
                Require(value, valueName, 0, "the zero baseline of " + owner);
        }
    }

    private static void ValidateReferences(Chart chart, bool horizontal) {
        foreach (var annotation in chart.Annotations) {
            if (annotation.HasSourceGeometry) throw new NotSupportedException("Axis breaks do not support annotations drawn between data points.");
            var kind = ChartCartesianOrientation.AnnotationKind(annotation, horizontal);
            var onY = kind is ChartAnnotationKind.HorizontalLine or ChartAnnotationKind.HorizontalBand;
            var secondary = annotation.ValueAxis == ChartAxisSide.Secondary;
            var axis = onY ? secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis : secondary && horizontal ? chart.Options.SecondaryXAxis : chart.Options.XAxis;
            var name = onY ? "Y axis" : "X axis";
            var subject = annotation.Label.Length > 0 ? "the annotation '" + annotation.Label + "'" : "an annotation";
            Require(axis, name, annotation.Value, subject);
            if (annotation.EndValue is double end) Require(axis, name, end, "the end of " + subject);
        }
        foreach (var region in chart.PlotRegions) {
            var subject = "an edge of the plot region '" + region.Label + "'";
            if (region.XMinimum is double left) Require(chart.Options.XAxis, "X axis", left, subject);
            if (region.XMaximum is double right) Require(chart.Options.XAxis, "X axis", right, subject);
            var y = region.YAxis == ChartAxisSide.Secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
            if (region.YMinimum is double bottom) Require(y, "Y axis", bottom, subject);
            if (region.YMaximum is double top) Require(y, "Y axis", top, subject);
        }
        foreach (var (crossing, opposite, name) in new[] { (chart.Options.XAxis, chart.Options.YAxis, "Y axis"), (chart.Options.SecondaryXAxis, chart.Options.YAxis, "Y axis"),
            (chart.Options.YAxis, chart.Options.XAxis, "X axis"), (chart.Options.SecondaryYAxis, chart.Options.XAxis, "X axis") })
            if (crossing.CrossingCoordinate is double value) Require(opposite, name, value, "an axis crossing");
    }

    private static void Require(ChartAxis axis, string name, double value, string subject) {
        if (axis.BreakAt(value) is not { } item) return;
        throw new InvalidOperationException("The " + name + " break " + Range(axis, item) + " cuts out " + subject + " at " + Text(axis, value)
            + ". Move the break so that every drawn value stays on the axis.");
    }

    /// <summary>Lists the breaks that the drawing shows, with the axis they belong to.</summary>
    internal static IReadOnlyList<ChartAxisBreakFacts> Visible(Chart chart) {
        if (!HasBreaks(chart) || chart.Series.Count == 0 || !VisualCartesianCompiler.SupportsXViewport(chart)) return Array.Empty<ChartAxisBreakFacts>();
        var result = new List<ChartAxisBreakFacts>();
        var range = ChartRange.FromChart(chart);
        Add(chart.Options.XAxis, ChartAxisDimension.X, range.MinX, range.MaxX); Add(chart.Options.YAxis, ChartAxisDimension.Y, range.MinY, range.MaxY);
        if (chart.Options.SecondaryXAxis.HasBreaks || chart.Options.SecondaryYAxis.HasBreaks) {
            var secondary = ChartRange.FromSecondaryValueAxis(chart, range);
            Add(chart.Options.SecondaryXAxis, ChartAxisDimension.X, secondary.MinX, secondary.MaxX);
            Add(chart.Options.SecondaryYAxis, ChartAxisDimension.Y, secondary.MinY, secondary.MaxY);
        }
        return result;

        void Add(ChartAxis axis, ChartAxisDimension dimension, double minimum, double maximum) {
            foreach (var item in axis.Breaks) if (item.Within(minimum, maximum)) result.Add(Facts(axis, dimension, item));
        }
    }

    internal static ChartAxisBreakFacts Facts(ChartAxis axis, ChartAxisDimension dimension, ChartAxisBreak item) => new(dimension, item, Text(axis, item.From), Text(axis, item.To));

    private static string Range(ChartAxis axis, ChartAxisBreak item) => "from " + Text(axis, item.From) + " to " + Text(axis, item.To);

    private static string Text(ChartAxis axis, double value) => axis.Scale != ChartScaleKind.Time ? value.ToString("G15", CultureInfo.InvariantCulture)
        : Math.Abs(value - Math.Round(value)) < 1e-9 ? ChartTimeScale.Format(axis, value) : ChartTimeScale.FormatInstant(axis, value);
}
