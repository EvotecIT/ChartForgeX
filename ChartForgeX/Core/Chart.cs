using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using PowerForge.Fluent;

namespace ChartForgeX.Core;

/// <summary>
/// Represents a renderer-independent chart definition.
/// </summary>
[Fluent]
public sealed partial class Chart {
    private string _title = string.Empty;
    private string _subtitle = string.Empty;
    private string _xAxisTitle = string.Empty;
    private string _yAxisTitle = string.Empty;
    private string _secondaryYAxisTitle = string.Empty;

    /// <summary>
    /// Gets or sets the chart title.
    /// </summary>
    public string Title {
        get => _title;
        set => _title = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the chart subtitle.
    /// </summary>
    public string Subtitle {
        get => _subtitle;
        set => _subtitle = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets the chart options.
    /// </summary>
    [FluentInline]
    public ChartOptions Options { get; private set; } = new();

    /// <summary>
    /// Creates a new chart.
    /// </summary>
    /// <returns>A new chart instance.</returns>
    public static Chart Create() => new();

    /// <summary>
    /// Sets the rendered chart size.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <returns>The current chart.</returns>
    public Chart Size(int width, int height) {
        Options.Size = new ChartSize(width, height);
        return this;
    }

    /// <summary>
    /// Sets the chart padding around the plot area.
    /// </summary>
    /// <param name="left">The left padding in pixels.</param>
    /// <param name="top">The top padding in pixels.</param>
    /// <param name="right">The right padding in pixels.</param>
    /// <param name="bottom">The bottom padding in pixels.</param>
    /// <returns>The current chart.</returns>
    public Chart Padding(double left, double top, double right, double bottom) {
        Options.Padding = new ChartPadding(left, top, right, bottom);
        return this;
    }

    /// <summary>
    /// Sets the CSS font-family used by vector and HTML renderers.
    /// </summary>
    /// <param name="fontFamily">The CSS font-family stack.</param>
    /// <returns>The current chart.</returns>
    public Chart FontFamily(string fontFamily) { Options.Theme = Options.Theme.WithFontFamily(fontFamily); return this; }

    /// <summary>
    /// Sets the optional Gantt current-date marker.
    /// </summary>
    /// <param name="today">The current date marker. Pass null to hide the marker.</param>
    /// <returns>The current chart.</returns>
    public Chart GanttToday(DateTime? today) { Options.Gantt.Today = today?.ToOADate(); return this; }

    /// <summary>
    /// Configures the chart as a compact sparkline for inline dashboard and table use.
    /// </summary>
    /// <param name="enabled">True to render as a sparkline; otherwise false.</param>
    /// <returns>The current chart.</returns>
    public Chart Sparkline(bool enabled = true) {
        Options.IsSparkline = enabled;
        Options.ShowHeader = !enabled;
        Options.Legend.Visible = !enabled;
        Options.ShowGrid = !enabled;
        Options.ShowAxes = !enabled;
        Options.XAxis.Visible = !enabled;
        Options.YAxis.Visible = !enabled;
        Options.ShowAxisLines = !enabled;
        Options.ShowCard = !enabled;
        Options.ShowPlotBackground = !enabled;
        if (enabled) Options.Padding = new ChartPadding(8, 8, 8, 8);
        return this;
    }

    /// <summary>
    /// Sets x-axis labels for one-based x values.
    /// </summary>
    /// <param name="labels">The labels to place at x values 1 through N.</param>
    /// <returns>The current chart.</returns>
    public Chart XLabels(params string[] labels) {
        if (labels == null) throw new ArgumentNullException(nameof(labels));
        var materialized = new ChartAxisLabel[labels.Length];
        for (var i = 0; i < labels.Length; i++) materialized[i] = new ChartAxisLabel(i + 1, labels[i] ?? throw new ArgumentNullException(nameof(labels)));
        return XLabels(materialized);
    }

    /// <summary>
    /// Sets explicit x-axis labels.
    /// </summary>
    /// <param name="labels">The labels to render at numeric x values.</param>
    /// <returns>The current chart.</returns>
    public Chart XLabels(IEnumerable<ChartAxisLabel> labels) {
        if (labels == null) throw new ArgumentNullException(nameof(labels));
        var materialized = labels.ToArray();
        foreach (var label in materialized) {
            ChartGuards.Finite(label.Value, nameof(labels));
            if (label.Text == null) throw new ArgumentException("Axis label text must not be null.", nameof(labels));
        }

        Options.XAxis.Labels.Clear();
        Options.XAxis.Labels.AddRange(materialized);
        return this;
    }

    /// <summary>
    /// Sets x-axis labels from date/time values. Positions follow the instant rule of <see cref="ChartPoint(DateTime, double)"/>
    /// (Local converted to UTC), so they line up with date/time points; for classic timeline and Gantt charts built from
    /// Local dates, pass Unspecified dates or use <see cref="XLabels(IEnumerable{ChartAxisLabel})"/> with <c>ToOADate()</c> values.
    /// </summary>
    /// <param name="dates">The date/time values to label.</param>
    /// <param name="format">The date/time format string used for labels.</param>
    /// <returns>The current chart.</returns>
    public Chart XDateLabels(IEnumerable<DateTime> dates, string format = "MMM d") {
        if (dates == null) throw new ArgumentNullException(nameof(dates));
        if (format == null) throw new ArgumentNullException(nameof(format));
        return XLabels(dates.Select(date => new ChartAxisLabel(date, date.ToString(format, CultureInfo.InvariantCulture))));
    }

    /// <summary>
    /// Adds a line series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddLine(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Line, points, color);

    /// <summary>
    /// Adds a smoothed line series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddSmoothLine(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Line, points, color, true);

    /// <summary>
    /// Adds a stepped line series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddStepLine(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.StepLine, points, color);

    /// <summary>
    /// Adds an area series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddArea(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Area, points, color);

    /// <summary>
    /// Adds a stepped area series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddStepArea(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.StepArea, points, color);

    /// <summary>
    /// Adds a smoothed area series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddSmoothArea(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Area, points, color, true);

    /// <summary>
    /// Adds an area series stacked on top of earlier stacked area series at matching x values.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddStackedArea(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.StackedArea, points, color);

    /// <summary>
    /// Adds a smoothed area series stacked on top of earlier stacked area series at matching x values.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddSmoothStackedArea(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.StackedArea, points, color, true);

    /// <summary>
    /// Adds a scatter series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddScatter(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Scatter, points, color);

    /// <summary>
    /// Adds a bar series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddBar(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Bar, points, color);

    /// <summary>
    /// Adds a lollipop series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The series data points.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddLollipop(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Lollipop, points, color);

    /// <summary>
    /// Adds a horizontal bar series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The category/value points. The x values identify categories and the y values set bar length.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddHorizontalBar(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.HorizontalBar, points, color);

    /// <summary>
    /// Adds a single-value gauge series.
    /// </summary>
    /// <param name="name">The gauge label.</param>
    /// <param name="value">The gauge value.</param>
    /// <param name="min">The minimum gauge value.</param>
    /// <param name="max">The maximum gauge value.</param>
    /// <param name="color">An optional gauge accent color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddGauge(string name, double value, double min = 0, double max = 100, ChartColor? color = null) {
        AppendSeries(ChartSeries.CreateGauge(name, new ChartGaugeValue(value, min, max), color));
        return this;
    }

    /// <summary>
    /// Adds a bullet series showing a value, target marker, and qualitative range bands.
    /// </summary>
    /// <param name="name">The bullet row label.</param>
    /// <param name="value">The measured value.</param>
    /// <param name="target">The target marker value.</param>
    /// <param name="min">The minimum scale value.</param>
    /// <param name="max">The maximum scale value.</param>
    /// <param name="rangeEnds">Optional qualitative range end values. Values are clamped to the scale.</param>
    /// <param name="color">An optional value accent color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddBullet(string name, double value, double target, double min = 0, double max = 100, IEnumerable<double>? rangeEnds = null, ChartColor? color = null) {
        AppendSeries(ChartSeries.CreateBullet(name, new ChartBulletValue(value, target, min, max, rangeEnds), color));
        return this;
    }

    /// <summary>
    /// Adds a radar series for comparing values across radial categories.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The category/value points. The x values identify radial categories and the y values set distance from center.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddRadar(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Radar, points, color);

    /// <summary>
    /// Adds a polar line series using angle/radius coordinates.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The ordered polar points. X values are angles in radians and Y values are non-negative radii.</param>
    /// <param name="color">An optional series color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddPolar(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Polar, points, color);

    /// <summary>
    /// Adds a funnel series for descending stage or conversion values.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The stage/value points. The x values identify stages and the y values set segment width.</param>
    /// <param name="color">An optional base color. When null, the theme palette colors the segments.</param>
    /// <returns>The current chart.</returns>
    public Chart AddFunnel(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) => Add(name, ChartSeriesKind.Funnel, points, color);

    /// <summary>
    /// Adds a timeline range item with date/time bounds.
    /// </summary>
    /// <param name="name">The timeline item label.</param>
    /// <param name="start">The range start date/time.</param>
    /// <param name="end">The range end date/time.</param>
    /// <param name="color">An optional item color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddTimelineItem(string name, DateTime start, DateTime end, ChartColor? color = null) {
        AddTimelineItem(name, start.ToOADate(), end.ToOADate(), color);
        Options.XAxis.UseTimeScaleByDefault();
        return this;
    }

    /// <summary>
    /// Adds a timeline item with numeric bounds.
    /// </summary>
    /// <param name="name">The timeline item label.</param>
    /// <param name="start">The range start value.</param>
    /// <param name="end">The range end value.</param>
    /// <param name="color">An optional item color.</param>
    /// <returns>The current chart.</returns>
    public Chart AddTimelineItem(string name, double start, double end, ChartColor? color = null) {
        ChartGuards.Finite(start, nameof(start));
        ChartGuards.Finite(end, nameof(end));
        if (end < start) throw new ArgumentOutOfRangeException(nameof(end), end, "Timeline end must be greater than or equal to start.");
        AppendSeries(new ChartSeries(name, ChartSeriesKind.Timeline, new[] { new ChartPoint(start, end) }) { Color = color });
        return this;
    }

    /// <summary>
    /// Adds a pie series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The slice values. The x values are used for optional slice labels.</param>
    /// <returns>The current chart.</returns>
    public Chart AddPie(string name, IEnumerable<ChartPoint> points) => Add(name, ChartSeriesKind.Pie, points, null);

    /// <summary>
    /// Adds a donut series.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="points">The slice values. The x values are used for optional slice labels.</param>
    /// <returns>The current chart.</returns>
    public Chart AddDonut(string name, IEnumerable<ChartPoint> points) => Add(name, ChartSeriesKind.Donut, points, null);

    private Chart Add(string name, ChartSeriesKind kind, IEnumerable<ChartPoint> points, ChartColor? color, bool smooth = false, ChartSeriesId? id = null) {
        var series = id.HasValue ? new ChartSeries(id.Value, name, kind, points) : new ChartSeries(name, kind, points);
        // Only a requested curve is authored; otherwise the kind's default (or the theme's curve for the kind) applies.
        series.Color = color;
        if (smooth) series.Smooth = true;
        AppendSeries(series);
        return this;
    }

    private void AppendSeries(ChartSeries series) {
        AddSeries(series);
    }
}
