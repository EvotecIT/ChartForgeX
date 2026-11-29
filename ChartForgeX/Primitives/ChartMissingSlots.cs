using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ChartForgeX.Primitives;

/// <summary>The horizontal positions of missing observations directly before a point, and after the last point of a sequence.</summary>
internal sealed class ChartMissingSlots {
    // An entirely missing sequence has no point to hold its slots. The empty result retains them
    // until the chart consumes that sequence, without adding synthetic points to existing drawings.
    private static readonly ConditionalWeakTable<ChartPoint[], double[]> EmptySequences = new();

    internal static ChartPoint[] EmptySequence(List<double> positions) {
        var result = new ChartPoint[0];
        EmptySequences.Add(result, positions.ToArray());
        return result;
    }

    internal static IReadOnlyList<double> EmptyPositions(IEnumerable<ChartPoint> points) =>
        points is ChartPoint[] { Length: 0 } empty && EmptySequences.TryGetValue(empty, out var positions) ? positions : Array.Empty<double>();

    internal ChartMissingSlots(IEnumerable<double>? before, IEnumerable<double>? after) {
        Before = before?.ToArray() ?? Array.Empty<double>();
        After = after?.ToArray() ?? Array.Empty<double>();
    }

    internal IReadOnlyList<double> Before { get; }
    internal IReadOnlyList<double> After { get; }
}
