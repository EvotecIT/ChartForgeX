using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>The palette slot of every part-to-whole category and which of them is the authored Other, resolved in one pass.</summary>
internal sealed class ChartCategoryPalette {
    private readonly int[] _ordinals;
    private readonly bool[] _other;

    internal ChartCategoryPalette(ChartSeries series) {
        var points = series.RenderPoints;
        _other = new bool[points.Count];
        var labels = series.Owner?.Options.XAxis.Labels;
        if (labels is { Count: > 0 }) {
            var index = new ChartAxisLabelIndex(labels);
            for (var point = 0; point < _other.Length; point++) _other[point] = ChartSeriesColours.IsOther(index.Find(points[point].X));
        }
        // Filtered Pie/Donut models keep source category palette identity while sparse overrides follow the visible native ordinal.
        // Other takes no hue, so the ranked categories keep contiguous palette slots without it.
        _ordinals = series.CategoryPaletteOrdinals ?? Ranks(points, _other);
    }

    internal bool IsOther(int point) => point < _other.Length && _other[point];

    internal int Ordinal(int point) => point < _ordinals.Length ? _ordinals[point] : point;

    /// <summary>Ranks points from the largest value, equal values in source order. An excluded point takes no rank from the others.</summary>
    internal static int[] Ranks(IReadOnlyList<ChartPoint> points, IReadOnlyList<bool>? excluded = null) {
        var ranks = new int[points.Count];
        var rank = 0;
        // OrderByDescending is stable, so equal values stay in source order.
        foreach (var point in Enumerable.Range(0, points.Count).OrderByDescending(index => points[index].Y)) {
            ranks[point] = rank;
            if (excluded?[point] != true) rank++;
        }
        return ranks;
    }
}
