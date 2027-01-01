using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public static partial class ChartFluent {
    /// <summary>Adds a series of the kind the chart was created with, so <c>Chart.Line("CPU", c => c.Series("web-01", points))</c> adds a line.</summary>
    /// <param name="chart">The chart to add to.</param>
    /// <param name="name">The series name, shown in the legend.</param>
    /// <param name="points">The observations.</param>
    /// <param name="color">The series colour, or null for the next palette colour.</param>
    /// <returns>The current chart.</returns>
    /// <exception cref="System.InvalidOperationException">The chart has no fixed kind. Add the series with its own method, such as <c>Bar</c> or <c>Line</c>.</exception>
    public static Chart Series(this Chart chart, string name, IEnumerable<ChartPoint> points, ChartColor? color = null)
        => (chart ?? throw new System.ArgumentNullException(nameof(chart))).SetSeries(name, points, color);
}
