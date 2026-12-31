using ChartForgeX.Data;
using ChartForgeX.Primitives;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System;

namespace ChartForgeX.Core;

/// <summary>Hand-written fluent methods of <see cref="Chart"/> that do more than set one property.</summary>
public static partial class ChartFluent {
    /// <summary>Adds a cartesian series by mapping typed source rows to x/y values.</summary>
    public static global::ChartForgeX.Core.Chart Series<T>(this global::ChartForgeX.Core.Chart chart, string name, global::ChartForgeX.Core.ChartSeriesKind kind, global::System.Collections.Generic.IEnumerable<T> rows, global::System.Func<T, double> x, global::System.Func<T, double> y, global::ChartForgeX.Primitives.ChartColor? color = null)
        => (chart ?? throw new System.ArgumentNullException(nameof(chart))).SetSeries<T>(name, kind, rows, x, y, color);

    /// <summary>Attaches a configured series, preserving its stable identity and data ownership.</summary>
    /// <remarks>A series can belong to only one chart at a time. IDs must be unique within the chart.</remarks>
    public static global::ChartForgeX.Core.Chart Series(this global::ChartForgeX.Core.Chart chart, global::ChartForgeX.Core.ChartSeries series)
        => (chart ?? throw new System.ArgumentNullException(nameof(chart))).SetSeries(series);
}
