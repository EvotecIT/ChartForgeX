using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>
    /// Adds a Pareto chart by normalizing raw category values to percentages and adding a cumulative percentage line.
    /// </summary>
    /// <remarks>The first Pareto of a chart sorts its categories and labels the X axis. When the chart already has series and
    /// X labels, the values join those categories by label instead, so every series describes the category it stands on.</remarks>
    /// <param name="name">The series name.</param>
    /// <param name="items">The labeled values to sort and normalize.</param>
    /// <param name="barColor">An optional bar color.</param>
    /// <param name="cumulativeColor">An optional cumulative line color.</param>
    /// <returns>The current chart.</returns>
    public Chart Pareto(string name, IEnumerable<ChartParetoItem> items, ChartColor? barColor = null, ChartColor? cumulativeColor = null) {
        EnsureCanAddSeries();
        if (items == null) throw new ArgumentNullException(nameof(items));
        var materialized = items.ToArray();
        if (materialized.Length == 0) throw new ArgumentException("Pareto charts must contain at least one item.", nameof(items));

        var total = new ChartPositiveSum(materialized.Select(item => item.Value));
        if (!total.HasPositiveValues) throw new ArgumentException("Pareto charts must contain at least one positive item value.", nameof(items));

        var sorted = materialized
            .Select((item, index) => new ParetoItem(item, index))
            .OrderByDescending(item => item.Item.Value)
            .ThenBy(item => item.Index)
            .ToArray();

        var shared = Series.Count > 0 && Options.XAxis.Labels.Count > 0;
        var positions = shared ? SharedCategories(sorted, nameof(items)) : null;
        if (positions != null) sorted = sorted.OrderBy(item => positions[item.Item.Label]).ToArray();
        else Options.XAxis.Labels.Clear();
        var bars = new List<ChartPoint>(sorted.Length);
        var cumulative = new List<ChartPoint>(sorted.Length);
        var running = 0.0;
        for (var i = 0; i < sorted.Length; i++) {
            var x = positions != null ? positions[sorted[i].Item.Label] : i + 1;
            var percent = total.Fraction(sorted[i].Item.Value) * 100.0;
            running += percent;
            if (i == sorted.Length - 1) running = 100.0;
            if (positions == null) Options.XAxis.Labels.Add(new ChartAxisLabel(x, sorted[i].Item.Label));
            bars.Add(new ChartPoint(x, percent));
            cumulative.Add(new ChartPoint(x, running));
        }

        Add(name, ChartSeriesKind.Bar, bars, barColor);
        Series[Series.Count - 1].ShowDataLabels = false;
        // The first cumulative line takes the warning colour; the next ones take the palette, so each stays its own line.
        ChartColor? lineColor = Options.ResolvedTheme.Warning;
        if (Series.Any(series => series.Kind == ChartSeriesKind.Line && series.Color.Equals(lineColor))) lineColor = null;
        Add("Cumulative " + name, ChartSeriesKind.Line, cumulative, cumulativeColor ?? lineColor);
        return this;
    }

    private Dictionary<string, double> SharedCategories(ParetoItem[] items, string parameterName) {
        var positions = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var label in Options.XAxis.Labels) {
            if (positions.ContainsKey(label.Text)) throw new ArgumentException("The X axis repeats the category '" + label.Text + "', so Pareto items cannot join it by label.", parameterName);
            positions.Add(label.Text, label.Value);
        }
        if (items.Length != positions.Count || items.Select(item => item.Item.Label).Distinct(StringComparer.Ordinal).Count() != items.Length
            || items.Any(item => !positions.ContainsKey(item.Item.Label)))
            throw new ArgumentException("A Pareto added to a labeled chart must name each of its X categories once.", parameterName);
        return positions;
    }

    private readonly struct ParetoItem {
        public readonly ChartParetoItem Item;
        public readonly int Index;

        public ParetoItem(ChartParetoItem item, int index) {
            Item = item;
            Index = index;
        }
    }
}
