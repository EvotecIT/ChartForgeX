using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>
    /// Adds an annotation line at the mean source Y value, following the chart's value-axis orientation.
    /// </summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddMeanLine(string label, IEnumerable<ChartPoint> points, ChartColor? color = null) =>
        AddMeanLine(label, points, ChartAxisSide.Primary, color);

    /// <summary>Adds an annotation line at the mean source Y value, in the units of the selected value axis.</summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddMeanLine(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, ChartColor? color = null) {
        var values = StatisticalValues(points, nameof(points));
        return AddStatisticalAnnotation(Mean(values), null, label, color, 1, valueAxis);
    }

    /// <summary>
    /// Adds an annotation line at the median source Y value, following the chart's value-axis orientation.
    /// </summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the median.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddMedianLine(string label, IEnumerable<ChartPoint> points, ChartColor? color = null) =>
        AddMedianLine(label, points, ChartAxisSide.Primary, color);

    /// <summary>Adds an annotation line at the median source Y value, in the units of the selected value axis.</summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddMedianLine(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, ChartColor? color = null) {
        var values = StatisticalValues(points, nameof(points));
        values.Sort();
        var middle = values.Count / 2;
        var median = values.Count % 2 == 0 ? Mean(values.GetRange(middle - 1, 2)) : values[middle];
        return AddStatisticalAnnotation(median, null, label, color, 1, valueAxis);
    }

    /// <summary>
    /// Adds a band around the mean source Y value using population standard deviation and the chart's value-axis orientation.
    /// </summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the band.</param>
    /// <param name="deviations">The number of standard deviations above and below the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    public Chart AddStandardDeviationBand(string label, IEnumerable<ChartPoint> points, double deviations = 1, ChartColor? color = null, double opacity = 0.12) =>
        AddStandardDeviationBand(label, points, ChartAxisSide.Primary, deviations, color, opacity);

    /// <summary>Adds a band around the mean source Y value, in the units of the selected value axis, using population standard deviation.</summary>
    /// <param name="label">The annotation label.</param>
    /// <param name="points">The source points used to compute the statistic.</param>
    /// <param name="valueAxis">The Y axis whose units the points use. Secondary requires a series on the secondary axis.</param>
    /// <param name="deviations">The number of standard deviations above and below the mean.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    public Chart AddStandardDeviationBand(string label, IEnumerable<ChartPoint> points, ChartAxisSide valueAxis, double deviations = 1, ChartColor? color = null, double opacity = 0.12) {
        ChartGuards.Finite(deviations, nameof(deviations));
        if (deviations <= 0) throw new ArgumentOutOfRangeException(nameof(deviations), deviations, "Deviation count must be greater than zero.");
        var values = StatisticalValues(points, nameof(points));
        if (values.Count < 2) throw new ArgumentException("Standard deviation bands require at least two points.", nameof(points));
        var scale = ChartMath.ComputationScale(values);
        var mean = values.Average(value => value / scale);
        var variance = values.Sum(value => (value / scale - mean) * (value / scale - mean)) / values.Count;
        var distance = Math.Sqrt(variance) * deviations * scale;
        mean *= scale;
        return AddStatisticalAnnotation(mean - distance, mean + distance, label, color, opacity, valueAxis);
    }

    private Chart AddStatisticalAnnotation(double value, double? endValue, string label, ChartColor? color, double opacity, ChartAxisSide valueAxis) {
        var kind = endValue.HasValue ? ChartAnnotationKind.HorizontalBand : ChartAnnotationKind.HorizontalLine;
        AddAnnotation(new ChartAnnotation(kind, value, endValue, label,
            color ?? (endValue.HasValue ? Options.ResolvedTheme.Axis : Options.ResolvedTheme.Text2), opacity) {
            FollowsSeriesValueAxis = true, ValueAxis = valueAxis, UsesThemeColor = !color.HasValue && !endValue.HasValue
        });
        return this;
    }

    private static double Mean(List<double> values) {
        var scale = ChartMath.ComputationScale(values);
        return values.Average(value => value / scale) * scale;
    }

    private static List<double> StatisticalValues(IEnumerable<ChartPoint> points, string parameterName) {
        var materialized = ChartGuards.Points(points, parameterName);
        if (materialized.Count == 0) throw new ArgumentException("Statistical overlays require at least one point.", parameterName);
        return materialized.Select(point => point.Y).ToList();
    }
}
