using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Adds a horizontal threshold line on the selected value axis.</summary>
    /// <param name="value">The value in the selected axis' units.</param>
    /// <param name="valueAxis">The Y axis that positions the line. Secondary requires a series on the secondary axis.</param>
    /// <param name="label">The annotation label.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    public Chart HorizontalLine(double value, ChartAxisSide valueAxis, string label = "", ChartColor? color = null) {
        ChartGuards.Finite(value, nameof(value));
        return Annotation(new ChartAnnotation(ChartAnnotationKind.HorizontalLine, value, null, label, color ?? Options.ResolvedTheme.Text2, 1) {
            UsesThemeColor = !color.HasValue, ValueAxis = valueAxis
        });
    }

    /// <summary>Adds a horizontal threshold band, such as a warning or critical range, on the selected value axis.</summary>
    /// <param name="start">The first band value in the selected axis' units.</param>
    /// <param name="end">The second band value in the selected axis' units.</param>
    /// <param name="valueAxis">The Y axis that positions the band. Secondary requires a series on the secondary axis.</param>
    /// <param name="label">The annotation label.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    public Chart HorizontalBand(double start, double end, ChartAxisSide valueAxis, string label = "", ChartColor? color = null, double opacity = .14) {
        ChartGuards.Finite(start, nameof(start));
        ChartGuards.Finite(end, nameof(end));
        ChartGuards.UnitInterval(opacity, nameof(opacity));
        return Annotation(new ChartAnnotation(ChartAnnotationKind.HorizontalBand, start, end, label, color ?? Options.ResolvedTheme.Axis, opacity) {
            ValueAxis = valueAxis
        });
    }

    /// <summary>Adds a vertical event marker, such as a deployment or reboot, at a date/time on the X axis.</summary>
    /// <param name="at">The event instant. Local and unspecified values are normalized like <see cref="ChartPoint(DateTime, double)"/>.</param>
    /// <param name="label">The annotation label.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <returns>The current chart.</returns>
    /// <remarks>Classic Gantt charts and timelines draw the authored clock time instead, like their tasks and items.</remarks>
    public Chart VerticalLine(DateTime at, string label = "", ChartColor? color = null) {
        VerticalLine(ChartDateTime.ToOADate(at), label, color);
        _annotations[_annotations.Count - 1].ScheduleValue = at.ToOADate();
        return this;
    }

    /// <summary>Adds a vertical event range, such as an outage or maintenance window, between two date/time values on the X axis.</summary>
    /// <param name="start">The range start. Local and unspecified values are normalized like <see cref="ChartPoint(DateTime, double)"/>.</param>
    /// <param name="end">The range end.</param>
    /// <param name="label">The annotation label.</param>
    /// <param name="color">An optional annotation color.</param>
    /// <param name="opacity">The band opacity.</param>
    /// <returns>The current chart.</returns>
    /// <remarks>Classic Gantt charts and timelines draw the authored clock time instead, like their tasks and items.</remarks>
    public Chart VerticalBand(DateTime start, DateTime end, string label = "", ChartColor? color = null, double opacity = .14) {
        VerticalBand(ChartDateTime.ToOADate(start), ChartDateTime.ToOADate(end), label, color, opacity);
        var annotation = _annotations[_annotations.Count - 1];
        annotation.ScheduleValue = start.ToOADate(); annotation.ScheduleEndValue = end.ToOADate();
        return this;
    }
}
