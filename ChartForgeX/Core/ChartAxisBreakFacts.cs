using System;

namespace ChartForgeX.Core;

/// <summary>Names one drawn axis break for an automatic accessible sentence.</summary>
public sealed class ChartAxisBreakFacts {
    /// <summary>Creates the facts of one break, for example to test a formatter.</summary>
    /// <param name="axis">The physical axis that is broken.</param>
    /// <param name="range">The range that is cut out.</param>
    /// <param name="from">The caption of the last value kept before the break.</param>
    /// <param name="to">The caption of the first value kept after the break.</param>
    public ChartAxisBreakFacts(ChartAxisDimension axis, ChartAxisBreak range, string from, string to) {
        Axis = axis; Range = range ?? throw new ArgumentNullException(nameof(range));
        From = from ?? throw new ArgumentNullException(nameof(from)); To = to ?? throw new ArgumentNullException(nameof(to));
    }

    /// <summary>Gets the physical axis that is broken.</summary>
    public ChartAxisDimension Axis { get; }

    /// <summary>Gets the range that is cut out.</summary>
    public ChartAxisBreak Range { get; }

    /// <summary>Gets the caption of the last value kept before the break.</summary>
    public string From { get; }

    /// <summary>Gets the caption of the first value kept after the break.</summary>
    public string To { get; }

    internal string EnglishText => (Axis == ChartAxisDimension.X ? "X" : "Y") + " axis from " + From + " to " + To;
}
