using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>The tick policy a saved page needs to re-tick a zoomed window the way native layout would.</summary>
internal sealed class ChartAxisTickFacts {
    private ChartAxisTickFacts(ChartAxis axis) {
        Step = axis.TickStep; Values = axis.TickValues; MinorTicks = axis.MinorTickCount;
        MinimumSpacing = axis.MinimumTickSpacing; MaximumSpacing = axis.MaximumTickSpacing;
        // Calendar steps, bands between ticks and break gaps have no browser re-projection, so a saved page declines zoom for them.
        Static = axis.TimeTickStep != null || axis.HasBreaks || axis.Grid?.ShowBands == true;
    }

    /// <summary>Captures an axis's tick policy, or null for automatic ticks without bands or breaks.</summary>
    internal static ChartAxisTickFacts? Capture(ChartAxis axis) => axis.HasTickPolicy || axis.HasBreaks || axis.Grid?.ShowBands == true ? new ChartAxisTickFacts(axis) : null;
    internal double? Step { get; }
    internal IReadOnlyList<double> Values { get; }
    internal int MinorTicks { get; }
    internal double? MinimumSpacing { get; }
    internal double? MaximumSpacing { get; }
    internal bool Static { get; }
}

/// <summary>Resolves an axis's authored tick step, explicit values and minor subdivisions for one visible domain.</summary>
internal static class ChartAxisTickPolicy {
    /// <summary>The most ticks a fixed step may place across one rendered domain.</summary>
    internal const int MaximumStepTicks = 1000;

    /// <summary>Returns authored ticks for a domain, or null when the axis generates its own. Inside keeps every tick
    /// within the domain; otherwise one outer tick on each side lets automatic bounds reach the next authored tick.</summary>
    internal static IReadOnlyList<double>? Generate(ChartAxis axis, double minimum, double maximum, bool inside) {
        if (!axis.HasFixedTicks || !ChartMath.IsFinite(minimum) || !ChartMath.IsFinite(maximum)) return null;
        if (minimum > maximum) (minimum, maximum) = (maximum, minimum);
        if (axis.TickValues.Count > 0) return Values(axis.TickValues, minimum, maximum, inside);
        if (axis.TimeTickStep is { } interval) {
            // Only the kept ranges are walked, so a long cut range costs no ticks.
            var ticks = new List<double>();
            foreach (var (low, high) in axis.HasBreaks ? ChartAxisBreakMap.Segments(axis, minimum, maximum) : new[] { (minimum, maximum) }) {
                var part = ChartTimeScale.GenerateFixed(axis, low, high, interval);
                if (part == null || ticks.Count + part.Count > ChartTimeScale.MaximumTicks)
                    throw new InvalidOperationException("The time tick step produces more ticks than an axis can draw; choose a longer step.");
                ticks.AddRange(part);
            }
            return ticks;
        }
        var step = axis.TickStep!.Value;
        return axis.Scale == ChartScaleKind.Logarithmic ? Logarithmic(axis, minimum, maximum, step, inside) : Linear(minimum, maximum, step, inside);
    }

    /// <summary>Divides every major interval, and the partial intervals at both domain ends, into equal data-unit parts.</summary>
    internal static IReadOnlyList<double> Minor(ChartAxis axis, IReadOnlyList<double> majors, double minimum, double maximum) {
        var count = axis.MinorTickCount;
        if (count == 0 || majors.Count < 2) return Array.Empty<double>();
        if (minimum > maximum) (minimum, maximum) = (maximum, minimum);
        var result = new List<double>();
        if (axis.HasBreaks) {
            // Each kept range subdivides on its own, so no minor tick counts across a break.
            var whole = ChartAxisBreakTicks.Unbroken(axis);
            foreach (var (low, high) in ChartAxisBreakMap.Segments(axis, minimum, maximum))
                result.AddRange(Minor(whole, Neighbours(axis, whole, majors, low, high), low, high));
            return result;
        }
        // Partial end intervals repeat the neighbouring interval in the scale's own transformed space,
        // so a logarithmic decade below the first power subdivides like the decade above it.
        var first = ChartScaleTransform.Forward(majors[0], axis); var second = ChartScaleTransform.Forward(majors[1], axis);
        var last = ChartScaleTransform.Forward(majors[majors.Count - 1], axis); var previous = ChartScaleTransform.Forward(majors[majors.Count - 2], axis);
        Divide(ChartScaleTransform.Inverse(2 * first - second, axis), majors[0]);
        for (var index = 1; index < majors.Count; index++) Divide(majors[index - 1], majors[index]);
        Divide(majors[majors.Count - 1], ChartScaleTransform.Inverse(2 * last - previous, axis));
        return result;

        void Divide(double low, double high) {
            if (!ChartMath.IsFinite(low) || !ChartMath.IsFinite(high) || high <= low) return;
            for (var part = 1; part <= count; part++) {
                var value = low + (high - low) * part / (count + 1);
                if (value >= minimum && value <= maximum) result.Add(value);
            }
        }
    }

    /// <summary>Returns the major ticks that divide one kept range. A range with fewer than two borrows the next ones of the same step from beyond its ends.</summary>
    private static IReadOnlyList<double> Neighbours(ChartAxis axis, ChartAxis whole, IReadOnlyList<double> majors, double low, double high) {
        var own = majors.Where(tick => tick >= low && tick <= high).ToArray();
        if (own.Length > 1 || axis.Scale == ChartScaleKind.Time) return own;
        if (whole.HasFixedTicks) return Generate(whole, low, high, inside: false) ?? own;
        if (axis.PreparedValueTickStep is double step && axis.Scale == ChartScaleKind.Linear) return Linear(low, high, step, inside: false);
        if (own.Length == 0) return own;
        // Automatic ticks use one step on every kept range, so the closest pair elsewhere gives it.
        var positions = majors.Select(tick => ChartScaleTransform.Forward(tick, whole)).ToArray(); var distance = double.PositiveInfinity;
        for (var index = 1; index < majors.Count; index++)
            if (!axis.Breaks.Any(item => majors[index - 1] <= item.From && majors[index] >= item.To)) distance = Math.Min(distance, positions[index] - positions[index - 1]);
        if (!ChartMath.IsFinite(distance)) return own;
        var center = ChartScaleTransform.Forward(own[0], whole);
        return new[] { ChartScaleTransform.Inverse(center - distance, whole), own[0], ChartScaleTransform.Inverse(center + distance, whole) };
    }

    private static IReadOnlyList<double> Values(IReadOnlyList<double> values, double minimum, double maximum, bool inside) {
        var result = new List<double>(values.Count);
        for (var index = 0; index < values.Count; index++) {
            var value = values[index];
            var within = value >= minimum && value <= maximum;
            var outer = !inside && (value < minimum && (index + 1 == values.Count || values[index + 1] >= minimum)
                || value > maximum && (index == 0 || values[index - 1] <= maximum));
            if (within || outer) result.Add(value);
        }
        return result;
    }

    internal static IReadOnlyList<double> Linear(double minimum, double maximum, double step, bool inside) {
        var tolerance = 1e-9;
        var first = inside ? Math.Ceiling(minimum / step - tolerance) : Math.Floor(minimum / step + tolerance);
        var last = inside ? Math.Floor(maximum / step + tolerance) : Math.Ceiling(maximum / step - tolerance);
        Budget(last - first + 1);
        var ticks = new List<double>();
        // Counting the ticks ends the walk where the multiples themselves are too large to grow by one.
        for (var offset = 0; offset <= last - first; offset++) {
            var index = first + offset;
            // Multiples of a decimal step accumulate binary error; round to the step's own precision.
            var tick = index == 0 ? 0 : Clean(index * step, step);
            if (ticks.Count == 0 || tick > ticks[ticks.Count - 1]) ticks.Add(tick);
        }
        return ticks;
    }

    private static IReadOnlyList<double> Logarithmic(ChartAxis axis, double minimum, double maximum, double step, bool inside) {
        if (!axis.IsInLogarithmicDomain(minimum) || !axis.IsInLogarithmicDomain(maximum))
            throw new InvalidOperationException("Logarithmic axes require " + axis.LogarithmicDomainName + " data and bounds.");
        var negative = axis.LogarithmicDomain == ChartLogarithmicDomain.Negative;
        var low = negative ? -maximum : minimum; var high = negative ? -minimum : maximum;
        var exponents = Linear(ChartScaleTransform.Logarithm(low, axis), ChartScaleTransform.Logarithm(high, axis), Math.Round(step), inside);
        var ticks = new List<double>(exponents.Count);
        foreach (var exponent in exponents) {
            var value = Math.Pow(axis.LogarithmBase, exponent);
            if (ChartMath.IsFinite(value) && value > 0) ticks.Add(negative ? -value : value);
        }
        if (negative) ticks.Reverse();
        return ticks;
    }

    private static void Budget(double count) {
        if (!(count <= MaximumStepTicks))
            throw new InvalidOperationException("The tick step places " + (ChartMath.IsFinite(count) ? count.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "too many")
                + " ticks across the axis; the limit is " + MaximumStepTicks + ". Choose a larger step.");
    }

    /// <summary>Drops floating-point noise from a tick while keeping every digit an authored value carries.</summary>
    internal static double Clean(double value, double step) {
        if (value == 0 || !ChartMath.IsFinite(value)) return value;
        var scale = (int)Math.Floor(Math.Log10(Math.Max(Math.Abs(value), step)));
        if (scale >= 0) return Math.Round(value, Math.Max(0, 15 - scale));
        // Below one the decimals follow the scale: fifteen fixed decimals would turn a tick of 1e-18 into zero.
        var digits = Math.Min(15, 15 - scale + (int)Math.Floor(Math.Log10(Math.Abs(value))));
        return digits <= 0 ? 0 : double.Parse(value.ToString("E" + (digits - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }
}
