using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// Finds the explicit label of a value as <see cref="ChartAxisValueFormatter.FindExplicitLabel"/> does, without reading every
/// label for every value: the first exact label, else the first within the same tolerance.
/// </summary>
internal sealed class ChartAxisLabelIndex {
    private readonly Dictionary<double, ChartAxisLabel> _exact = new();
    private readonly (double Value, int Order, ChartAxisLabel Label)[] _sorted;

    internal ChartAxisLabelIndex(IReadOnlyList<ChartAxisLabel> labels) {
        foreach (var label in labels) if (!_exact.ContainsKey(label.Value)) _exact.Add(label.Value, label);
        _sorted = labels.Select((label, order) => (label.Value, order, label)).OrderBy(label => label.Value).ToArray();
    }

    /// <summary>Gets the index of a list of labels, which prepared labels share between every lookup.</summary>
    internal static ChartAxisLabelIndex For(IReadOnlyList<ChartAxisLabel> labels) =>
        labels is ChartPreparedAxisLabels prepared ? prepared.Index : new ChartAxisLabelIndex(labels);

    internal string? Find(double value) => FindMapping(value, false)?.Text;

    internal ChartAxisLabel? FindMapping(double value, bool rejectAmbiguous) {
        if (_exact.TryGetValue(value, out var exact)) return exact;
        // One step beyond the tolerance, so the comparison below decides alone.
        var lowest = value - 2 * ChartAxisValueFormatter.LabelTolerance;
        int low = 0, high = _sorted.Length;
        while (low < high) {
            var middle = (low + high) / 2;
            if (_sorted[middle].Value < lowest) low = middle + 1; else high = middle;
        }
        var first = int.MaxValue;
        ChartAxisLabel? found = null;
        for (; low < _sorted.Length && _sorted[low].Value - value < ChartAxisValueFormatter.LabelTolerance; low++) {
            if (!(Math.Abs(_sorted[low].Value - value) < ChartAxisValueFormatter.LabelTolerance)) continue;
            if (rejectAmbiguous && found.HasValue) ChartAxisValueFormatter.RequireSameMeaning(found.Value, _sorted[low].Label);
            if (_sorted[low].Order >= first) continue;
            first = _sorted[low].Order;
            found = _sorted[low].Label;
        }
        return found;
    }
}

/// <summary>The labels of an axis copied for one drawing. They no longer change once they are read, so lookups share one index.</summary>
internal sealed class ChartPreparedAxisLabels : List<ChartAxisLabel> {
    private ChartAxisLabelIndex? _index;
    internal ChartPreparedAxisLabels(IEnumerable<ChartAxisLabel> labels) : base(labels) { }
    internal ChartAxisLabelIndex Index => _index ??= new ChartAxisLabelIndex(this);
}
