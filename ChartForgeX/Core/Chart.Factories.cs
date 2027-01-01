using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    private ChartSeriesKind? _declaredKind;

    /// <summary>Creates a titled chart and configures it. Use it for combinations and for families whose data is not a list of points.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    /// <example><code>Chart.Create("Sales and target", c => c.Bar("Sales", sales).Line("Target", target))</code></example>
    public static Chart Create(string title, Action<Chart>? configure = null) => Declare(null, title, configure);

    /// <summary>Creates a line chart. Each <c>Series</c> call adds a line.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    /// <example><code>Chart.Line("CPU load", c => c.Series("web-01", points).Legend(l => l.Visible()))</code></example>
    public static Chart Line(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Line, title, configure);

    /// <summary>Creates a stepped line chart. Each <c>Series</c> call adds a stepped line.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart StepLine(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.StepLine, title, configure);

    /// <summary>Creates an area chart. Each <c>Series</c> call adds a filled area.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Area(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Area, title, configure);

    /// <summary>Creates a stacked area chart. Each <c>Series</c> call adds a layer.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart StackedArea(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.StackedArea, title, configure);

    /// <summary>Creates a column chart. Each <c>Series</c> call adds a set of vertical bars.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Bar(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Bar, title, configure);

    /// <summary>Creates a horizontal bar chart. Each <c>Series</c> call adds a set of bars.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart HorizontalBar(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.HorizontalBar, title, configure);

    /// <summary>Creates a lollipop chart. Each <c>Series</c> call adds a set of stems.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Lollipop(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Lollipop, title, configure);

    /// <summary>Creates a scatter chart. Each <c>Series</c> call adds a set of points.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Scatter(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Scatter, title, configure);

    /// <summary>Creates a pie chart from one <c>Series</c> call.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Pie(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Pie, title, configure);

    /// <summary>Creates a donut chart from one <c>Series</c> call.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Donut(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Donut, title, configure);

    /// <summary>Creates a radar chart. Each <c>Series</c> call adds an outline.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Radar(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Radar, title, configure);

    /// <summary>Creates a funnel chart from one <c>Series</c> call.</summary>
    /// <param name="title">The chart title.</param>
    /// <param name="configure">Adds the series and sets the options.</param>
    /// <returns>The new chart.</returns>
    public static Chart Funnel(string title, Action<Chart>? configure = null) => Declare(ChartSeriesKind.Funnel, title, configure);

    /// <summary>Creates a grid of charts that share one frame, theme and heading.</summary>
    /// <param name="title">The grid title.</param>
    /// <param name="configure">Adds the charts and sets the columns and options.</param>
    /// <returns>The new grid.</returns>
    /// <example><code>Chart.Grid("Servers", g => g.Columns(2).Add(cpu).Add(memory))</code></example>
    public static ChartGrid Grid(string title, Action<ChartGrid>? configure = null) {
        var grid = new ChartGrid { Title = title ?? throw new ArgumentNullException(nameof(title)) };
        configure?.Invoke(grid);
        return grid;
    }

    internal Chart SetSeries(string name, IEnumerable<ChartPoint> points, ChartColor? color = null) {
        if (_declaredKind == null) throw new InvalidOperationException("This chart declares no series kind. Start it with a factory such as Chart.Line, or add the series with its own method such as Bar or Line.");
        return Add(name, _declaredKind.Value, points, color);
    }

    private static Chart Declare(ChartSeriesKind? kind, string title, Action<Chart>? configure) {
        var chart = new Chart { _declaredKind = kind, Title = title ?? throw new ArgumentNullException(nameof(title)) };
        configure?.Invoke(chart);
        return chart;
    }
}
