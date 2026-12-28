using System;
using System.Collections.Generic;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// The breaks of one axis in its scale's own evenly spaced coordinates. Each cut range closes to the same small gap, so the
/// complete mapping stays increasing and every reader of <see cref="ChartScaleTransform"/> has the same positions and inverse.
/// </summary>
internal sealed class ChartAxisBreakMap {
    /// <summary>The drawn width of one gap, in drawing units.</summary>
    internal const double GapLength = 12;
    /// <summary>The largest share of an axis its gaps may take together.</summary>
    private const double MaximumGapShare = .4;
    private readonly ChartAxisBreak[] _breaks;
    private readonly double[] _from;
    private readonly double[] _to;
    private readonly double _minimum;

    private ChartAxisBreakMap(ChartAxis axis, IReadOnlyList<ChartAxisBreak> breaks, double gap, double minimum = double.NegativeInfinity) {
        Gap = gap; _minimum = minimum;
        _breaks = new ChartAxisBreak[breaks.Count]; _from = new double[breaks.Count]; _to = new double[breaks.Count];
        for (var index = 0; index < breaks.Count; index++) {
            _breaks[index] = breaks[index];
            _from[index] = ChartScaleTransform.Scale(breaks[index].From, axis); _to[index] = ChartScaleTransform.Scale(breaks[index].To, axis);
        }
    }

    /// <summary>Gets the width of one closed break in scale coordinates.</summary>
    internal double Gap { get; }

    /// <summary>Gets whether no break changes this domain.</summary>
    internal bool IsEmpty => _breaks.Length == 0;

    /// <summary>Lists each break with its ends in scale coordinates, for a browser that repeats the mapping.</summary>
    internal IEnumerable<(ChartAxisBreak Range, double Start, double End)> Ranges() {
        for (var index = 0; index < _breaks.Length; index++) yield return (_breaks[index], _from[index], _to[index]);
    }

    /// <summary>Returns the map of the current layout. An axis outside a layout closes its breaks completely.</summary>
    internal static ChartAxisBreakMap For(ChartAxis axis) => axis.PreparedBreaks ?? new ChartAxisBreakMap(axis, axis.Breaks, 0);

    /// <summary>Gives every visible break its drawn width for one domain and axis length.</summary>
    internal static void Prepare(ChartAxis axis, double minimum, double maximum, double length) {
        if (!axis.HasBreaks) return;
        // A break outside the domain moves nothing and could only cost precision. A window keeps the breaks of its full
        // domain, so that moving it past one crosses a closed gap.
        var breaks = new List<ChartAxisBreak>(); var visible = 0;
        foreach (var item in axis.PreparedViewportWindow == null ? axis.Breaks : axis.PreparedBreaks?._breaks ?? axis.Breaks) {
            var within = item.Within(minimum, maximum);
            if (within) visible++;
            if (within || axis.PreparedViewportWindow != null) breaks.Add(item);
        }
        var closed = new ChartAxisBreakMap(axis, breaks, 0, minimum);
        var kept = closed.Close(ChartScaleTransform.Scale(maximum, axis)) - closed.Close(ChartScaleTransform.Scale(minimum, axis));
        if (visible == 0 || !(length > 0) || !(kept > 0) || !ChartMath.IsFinite(kept)) { axis.PreparedBreaks = closed; return; }
        var pixels = Math.Min(GapLength, length * MaximumGapShare / visible);
        axis.PreparedBreaks = new ChartAxisBreakMap(axis, breaks, kept * (pixels / (length - visible * pixels)), minimum);
    }

    /// <summary>
    /// Stops a domain at the edge of a break beyond which there is nothing to show, so padding never crosses a break and an axis
    /// never starts or ends in a cut range.
    /// </summary>
    internal static void KeepEnds(ChartAxis axis, ref double minimum, ref double maximum, double dataMinimum, double dataMaximum) {
        foreach (var item in axis.Breaks) {
            if (item.From <= minimum && item.To >= maximum)
                throw new ArgumentOutOfRangeException(nameof(minimum), "The visible axis range lies inside the axis break from " + item.From.ToString("G15", System.Globalization.CultureInfo.InvariantCulture)
                    + " to " + item.To.ToString("G15", System.Globalization.CultureInfo.InvariantCulture) + " and has nothing to draw.");
            if (item.To <= dataMinimum && item.To > minimum) minimum = item.To;
            if (item.From >= dataMaximum && item.From < maximum) maximum = item.From;
        }
        KeepEnds(axis, ref minimum, ref maximum);
    }

    /// <summary>Moves a domain end that fell inside a break to the kept side.</summary>
    internal static void KeepEnds(ChartAxis axis, ref double minimum, ref double maximum) {
        if (axis.BreakAt(minimum) is { } first && first.To < maximum) minimum = first.To;
        if (axis.BreakAt(maximum) is { } last && last.From > minimum) maximum = last.From;
    }

    /// <summary>Lists the kept ranges of a visible domain in ascending order.</summary>
    internal static IReadOnlyList<(double Minimum, double Maximum)> Segments(ChartAxis axis, double minimum, double maximum) {
        var result = new List<(double, double)>();
        var start = minimum;
        foreach (var item in axis.Breaks) {
            if (item.To <= minimum) continue;
            if (item.From >= maximum) break;
            if (item.From >= start) result.Add((start, item.From));
            start = item.To;
        }
        if (start <= maximum) result.Add((start, maximum));
        return result;
    }

    /// <summary>Sums the kept ranges of a visible domain in source units.</summary>
    internal static double KeptSpan(ChartAxis axis, double minimum, double maximum) {
        if (!axis.HasBreaks) return maximum - minimum;
        var span = 0d;
        foreach (var (low, high) in Segments(axis, minimum, maximum)) span += high - low;
        return span;
    }

    /// <summary>Closes the breaks below a scale coordinate.</summary>
    internal double Close(double value) {
        var removed = 0d;
        for (var index = 0; index < _from.Length; index++) {
            if (value <= _from[index]) break;
            if (value < _to[index]) return _from[index] - removed + (value - _from[index]) / (_to[index] - _from[index]) * Gap;
            removed += _to[index] - _from[index] - Gap;
        }
        return value - removed;
    }

    /// <summary>Returns the source value of a closed coordinate; the ends of a break come back exactly.</summary>
    internal double Source(double value, ChartAxis axis) {
        var removed = 0d;
        for (var index = 0; index < _from.Length; index++) {
            var start = _from[index] - removed;
            if (value < start) break;
            // Without a width both ends share one coordinate; a domain that starts after the break reads its own end.
            if (Gap == 0 && value == start && _breaks[index].To <= _minimum) return _breaks[index].To;
            if (value <= start + Gap) return value - start <= Gap / 2 ? _breaks[index].From : _breaks[index].To;
            removed += _to[index] - _from[index] - Gap;
        }
        return ChartScaleTransform.Unscale(value + removed, axis);
    }
}
