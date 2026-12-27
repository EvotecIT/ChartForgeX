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
    private readonly Dictionary<double, string> _exact = new();
    private readonly (double Value, int Order, string Text)[] _sorted;

    internal ChartAxisLabelIndex(IReadOnlyList<ChartAxisLabel> labels) {
        foreach (var label in labels) if (!_exact.ContainsKey(label.Value)) _exact.Add(label.Value, label.Text);
        _sorted = labels.Select((label, order) => (label.Value, order, label.Text)).OrderBy(label => label.Value).ToArray();
    }

    internal string? Find(double value) {
        if (_exact.TryGetValue(value, out var text)) return text;
        // One step beyond the tolerance, so the comparison below decides alone.
        var lowest = value - 2 * ChartAxisValueFormatter.LabelTolerance;
        int low = 0, high = _sorted.Length;
        while (low < high) {
            var middle = (low + high) / 2;
            if (_sorted[middle].Value < lowest) low = middle + 1; else high = middle;
        }
        var first = int.MaxValue;
        for (; low < _sorted.Length && _sorted[low].Value - value < ChartAxisValueFormatter.LabelTolerance; low++) {
            if (!(Math.Abs(_sorted[low].Value - value) < ChartAxisValueFormatter.LabelTolerance) || _sorted[low].Order >= first) continue;
            first = _sorted[low].Order;
            text = _sorted[low].Text;
        }
        return text;
    }
}
