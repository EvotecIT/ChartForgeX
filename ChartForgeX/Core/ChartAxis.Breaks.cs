using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class ChartAxis {
    /// <summary>The most breaks one axis accepts.</summary>
    public const int MaximumBreaks = 20;

    // Replaced as a whole, so clones may share it.
    private ChartAxisBreak[] _breaks = Array.Empty<ChartAxisBreak>();

    /// <summary>Gets the ranges cut out of this axis, in ascending order. Empty draws the complete axis.</summary>
    /// <remarks>Supported by Cartesian line, step, area, scatter, bubble, error-bar, range, financial, bar, lollipop, dumbbell and slope
    /// charts on linear, logarithmic, symmetric logarithmic and time scales. Each break inside the visible domain is drawn as a zigzag gap
    /// across the plot and named in the automatic accessible description. An observation, zero baseline, stack boundary, reference value
    /// or axis bound inside a break is refused during preparation instead of being moved.</remarks>
    public IReadOnlyList<ChartAxisBreak> Breaks => Array.AsReadOnly(_breaks);

    internal bool HasBreaks => _breaks.Length > 0;

    /// <summary>The breaks with the gap width of the current layout. Set only on the private presentation view.</summary>
    internal ChartAxisBreakMap? PreparedBreaks { get; set; }

    internal ChartAxis AddBreak(ChartAxisBreak item) {
        if (item == null) throw new ArgumentNullException(nameof(item));
        if (_breaks.Length >= MaximumBreaks) throw new InvalidOperationException("An axis accepts at most 20 breaks.");
        foreach (var existing in _breaks)
            if (item.From <= existing.To && item.To >= existing.From)
                throw new ArgumentException("Axis breaks must not overlap or touch; use one break for the combined range.", nameof(item));
        _breaks = _breaks.Concat(new[] { item }).OrderBy(value => value.From).ToArray();
        PreparedBreaks = null;
        return this;
    }

    internal ChartAxis RemoveBreaks() { _breaks = Array.Empty<ChartAxisBreak>(); PreparedBreaks = null; return this; }

    /// <summary>Takes the break list and resolved gap of another axis for a detached projection of the same coordinates.</summary>
    internal ChartAxis CopyBreaks(ChartAxis source) { _breaks = source._breaks; PreparedBreaks = source.PreparedBreaks; return this; }

    /// <summary>Returns the break that cuts a value, or null when the value is drawn.</summary>
    internal ChartAxisBreak? BreakAt(double value) {
        foreach (var item in _breaks) if (item.Cuts(value)) return item;
        return null;
    }
}
