using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>
    /// Adds an annotation line at the mean source Y value, following the chart's value-axis orientation.
    /// </summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart MeanLine(string label, IEnumerable<ChartPoint> points, ChartColor? color = null) =>
        MeanLine(label, points, ChartAxisSide.Primary, color);

    /// <summary>Adds an annotation line at the mean source Y value, in the units of the selected value axis.</summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart MeanLine(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, ChartColor? color = null) {
        var values = StatisticalValues(points, nameof(points));
        return AddStatisticalAnnotation(ChartStatistics.Mean(values), null, label, color, 1, valueAxis);
    }

    /// <summary>
    /// Adds an annotation line at the median source Y value, following the chart's value-axis orientation.
    /// </summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the median.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart MedianLine(string label, IEnumerable<ChartPoint> points, ChartColor? color = null) =>
        MedianLine(label, points, ChartAxisSide.Primary, color);

    /// <summary>Adds an annotation line at the median source Y value, in the units of the selected value axis.</summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart MedianLine(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, ChartColor? color = null) {
        var values = StatisticalValues(points, nameof(points));
        return AddStatisticalAnnotation(ChartStatistics.Median(values), null, label, color, 1, valueAxis);
    }

    /// <summary>
    /// Adds a band around the mean source Y value using population standard deviation and the chart's value-axis orientation.
    /// </summary>
    /// <remarks>Equal values have no spread, so they draw a line at the mean.</remarks>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the band.</param>
    /// <param name="deviations">The number of standard deviations above and below the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    public Chart StandardDeviationBand(string label, IEnumerable<ChartPoint> points, double deviations = 1, ChartColor? color = null, double opacity = 0.12) =>
        StandardDeviationBand(label, points, ChartAxisSide.Primary, deviations, color, opacity);

    /// <summary>Adds a band around the mean source Y value, in the units of the selected value axis, using population standard deviation.</summary>
    /// <remarks>Equal values have no spread, so they draw a line at the mean.</remarks>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="deviations">The number of standard deviations above and below the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    public Chart StandardDeviationBand(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, double deviations = 1, ChartColor? color = null, double opacity = 0.12) {
        ChartGuards.Finite(deviations, nameof(deviations));
        if (deviations <= 0) throw new ArgumentOutOfRangeException(nameof(deviations), deviations, "Deviation count must be greater than zero.");
        var values = StatisticalValues(points, nameof(points));
        if (values.Count < 2) throw new ArgumentException("Standard deviation bands require at least two points.", nameof(points));
        var mean = ChartStatistics.Mean(values);
        var distance = ChartStatistics.StandardDeviation(values, mean) * deviations;
        var lower = Math.Max(-double.MaxValue, mean - distance);
        var upper = Math.Min(double.MaxValue, mean + distance);
        // Values without a representable spread have no band to fill, so the mean stands alone.
        return lower < upper ? AddStatisticalAnnotation(lower, upper, label, color, opacity, valueAxis)
            : AddStatisticalAnnotation(mean, null, label, color, 1, valueAxis);
    }

    private Chart AddStatisticalAnnotation(double value, double? endValue, string label, ChartColor? color, double opacity, ChartAxisSide valueAxis) {
        var kind = endValue.HasValue ? ChartAnnotationKind.HorizontalBand : ChartAnnotationKind.HorizontalLine;
        Annotation(new ChartAnnotation(kind, value, endValue, label,
            color ?? (endValue.HasValue ? Options.ResolvedTheme.Axis : Options.ResolvedTheme.Text2), opacity) {
            FollowsSeriesValueAxis = true, ValueAxis = valueAxis, UsesThemeColor = !color.HasValue && !endValue.HasValue
        });
        return this;
    }

    private static List<double> StatisticalValues(IEnumerable<ChartPoint> points, string parameterName) {
        var materialized = ChartGuards.Points(points, parameterName);
        if (materialized.Count == 0) throw new ArgumentException("Statistical overlays require at least one point.", parameterName);
        return materialized.Select(point => point.Y).ToList();
    }
}
