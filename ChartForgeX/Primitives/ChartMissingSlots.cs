using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Primitives;

/// <summary>The horizontal positions of missing observations directly before a point, and after the last point of a sequence.</summary>
internal sealed class ChartMissingSlots : IEquatable<ChartMissingSlots> {
    internal ChartMissingSlots(IEnumerable<double>? before, IEnumerable<double>? after) {
        Before = before?.ToArray() ?? Array.Empty<double>();
        After = after?.ToArray() ?? Array.Empty<double>();
    }

    internal IReadOnlyList<double> Before { get; }
    internal IReadOnlyList<double> After { get; }

    // Points compare by value.
    public bool Equals(ChartMissingSlots? other) => other != null && Before.SequenceEqual(other.Before) && After.SequenceEqual(other.After);
    public override bool Equals(object? obj) => Equals(obj as ChartMissingSlots);
    public override int GetHashCode() => unchecked(Before.Count * 397 ^ After.Count);
}
