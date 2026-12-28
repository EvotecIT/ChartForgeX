using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>Chooses ticks for an axis with breaks: one step for every kept range, and no tick inside a cut range.</summary>
internal static class ChartAxisBreakTicks {
    /// <summary>Generates ticks inside a visible domain with the axis's own policy.</summary>
    internal static IReadOnlyList<double> Generate(ChartAxis axis, double minimum, double maximum) {
        if (minimum > maximum) (minimum, maximum) = (maximum, minimum);
        if (axis.Scale == ChartScaleKind.Linear && axis.TickValues.Count == 0)
            return Stepped(axis, minimum, maximum, Step(axis, minimum, maximum, axis.TickCount));
        return Kept(axis, PowerSteps(axis, minimum, maximum, true) ?? ChartTicks.GenerateInside(Unbroken(axis), minimum, maximum));
    }

    /// <summary>Generates the authored ticks of a domain including the next one outside each end.</summary>
    internal static IReadOnlyList<double> GenerateOuter(ChartAxis axis, double minimum, double maximum) =>
        axis.Scale == ChartScaleKind.Linear && axis.TickValues.Count == 0 ? Snap(axis, ref minimum, ref maximum, Step(axis, minimum, maximum, axis.TickCount))
            : Kept(axis, PowerSteps(axis, minimum, maximum, false) ?? ChartTicks.Generate(Unbroken(axis), minimum, maximum));

    /// <summary>Places a fixed logarithmic step in the kept ranges only, so a cut range costs no ticks.</summary>
    private static IReadOnlyList<double>? PowerSteps(ChartAxis axis, double minimum, double maximum, bool inside) {
        if (axis.Scale != ChartScaleKind.Logarithmic || axis.TickStep == null || axis.TickValues.Count > 0) return null;
        var whole = Unbroken(axis);
        return ChartAxisBreakMap.Segments(axis, minimum, maximum).SelectMany(range => ChartAxisTickPolicy.Generate(whole, range.Minimum, range.Maximum, inside)!)
            .Distinct().OrderBy(tick => tick).ToArray();
    }

    /// <summary>Returns the fixed step, or the nice step that places about the requested number of ticks across the kept ranges.</summary>
    internal static double Step(ChartAxis axis, double minimum, double maximum, int count) {
        if (axis.TickStep is double authored) return authored;
        var span = ChartAxisBreakMap.KeptSpan(axis, minimum, maximum);
        if (!(span > 0) || !ChartMath.IsFinite(span)) return 0;
        var step = ChartNiceNumbers.Step(span / Math.Max(1, count - 1));
        return axis.IntegerTicks && step < 10 ? ChartNiceNumbers.Step(Math.Max(1, Math.Ceiling(step))) : step;
    }

    /// <summary>Moves the automatic ends of a linear value axis to whole steps and returns the ticks of that domain.</summary>
    internal static IReadOnlyList<double> Snap(ChartAxis axis, ref double minimum, ref double maximum, double step) {
        if (!(step > 0) || !ChartMath.IsFinite(step)) return Stepped(axis, minimum, maximum, step);
        var dataMinimum = minimum; var dataMaximum = maximum;
        if (!axis.Min.HasValue) minimum = ChartAxisTickPolicy.Clean(Math.Floor(minimum / step + 1e-6) * step, step);
        if (!axis.Max.HasValue) maximum = ChartAxisTickPolicy.Clean(Math.Ceiling(maximum / step - 1e-6) * step, step);
        ChartAxisBreakMap.KeepEnds(axis, ref minimum, ref maximum, dataMinimum, dataMaximum);
        return Stepped(axis, minimum, maximum, step);
    }

    /// <summary>Places whole multiples of a step in every kept range.</summary>
    internal static IReadOnlyList<double> Stepped(ChartAxis axis, double minimum, double maximum, double step) {
        var ticks = new List<double>();
        if (step > 0 && ChartMath.IsFinite(step))
            foreach (var (low, high) in ChartAxisBreakMap.Segments(axis, minimum, maximum))
                foreach (var tick in ChartAxisTickPolicy.Linear(low, high, step, inside: true))
                    ticks.Add(Math.Max(low, Math.Min(high, tick)));
        // Without a break in the domain one tick alone gives no scale, as on an ordinary axis.
        var sparse = ticks.Count == 0 || ticks.Count == 1 && minimum < maximum && !axis.Breaks.Any(item => item.Within(minimum, maximum));
        return sparse ? new[] { minimum, maximum } : Thin(axis, ticks);
    }

    /// <summary>Drops ticks inside breaks and thins the pairs that a break brings together.</summary>
    internal static IReadOnlyList<double> Kept(ChartAxis axis, IReadOnlyList<double> ticks) =>
        ChartTicks.PreserveFormatting(ticks, Thin(axis, ticks.Where(tick => axis.BreakAt(tick) == null).ToList()));

    /// <summary>
    /// Leaves one of two ticks that face each other across a break when they are closer than the ticks beside them.
    /// The range with more ticks gives one up, the lower one when both have the same; a kept range always retains its only tick.
    /// </summary>
    private static List<double> Thin(ChartAxis axis, List<double> ticks) {
        if (axis.TickValues.Count > 0) return ticks;
        double Distance(int index) => ChartScaleTransform.Forward(ticks[index], axis) - ChartScaleTransform.Forward(ticks[index - 1], axis);
        bool Across(int index) => axis.Breaks.Any(item => ticks[index - 1] <= item.From && ticks[index] >= item.To);
        var pitch = 0d;
        for (var index = 1; index < ticks.Count; index++) if (!Across(index)) pitch = Math.Max(pitch, Distance(index));
        if (pitch <= 0) return ticks;
        for (var index = 1; index < ticks.Count; index++) {
            if (!Across(index) || Distance(index) >= pitch * .75) continue;
            var below = 1; while (index - below > 0 && !Across(index - below)) below++;
            var above = 1; while (index + above < ticks.Count && !Across(index + above)) above++;
            if (Math.Max(below, above) < 2) continue;
            ticks.RemoveAt(above > below ? index : index - 1);
            index--;
        }
        return ticks;
    }

    /// <summary>Copies an axis without its breaks, for generators that work on one continuous range.</summary>
    internal static ChartAxis Unbroken(ChartAxis axis) => axis.Clone().RemoveBreaks();
}
