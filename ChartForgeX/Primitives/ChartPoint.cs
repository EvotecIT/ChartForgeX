using System;
using ChartForgeX.Core;

namespace ChartForgeX.Primitives;

/// <summary>
/// Represents one data point in chart coordinate space.
/// </summary>
public readonly struct ChartPoint {
    /// <summary>
    /// Gets the horizontal coordinate.
    /// </summary>
    public readonly double X;

    /// <summary>
    /// Gets the vertical coordinate.
    /// </summary>
    public readonly double Y;

    // A long series copies its points several times on the way to a drawing, and nearly all of them are two coordinates.
    // Whatever else a point says is one reference, which copies share.
    private readonly Facts? _facts;

    /// <summary>Gets whether a new disconnected line or area segment starts at this point.</summary>
    public bool BreakBefore => _facts != null && _facts.BreakBefore;

    /// <summary>Gets whether X was created from a date, which selects the time scale of an unconfigured axis.</summary>
    internal bool IsDate => _facts != null && _facts.IsDate;

    internal ChartPoint AsDate(bool isDate) => isDate == IsDate ? this : new(this, Facts.Create(BreakBefore, ColorValue, MarkOptions, MissingSlots, isDate));

    /// <summary>Gets the independent numeric color measurement, or null when no measurement is supplied.</summary>
    public double? ColorValue => _facts?.ColorValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartPoint"/> struct.
    /// </summary>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    public ChartPoint(double x, double y) : this(x, y, false) { }

    /// <summary>Creates a finite point and optionally starts a disconnected line or area segment.</summary>
    public ChartPoint(double x, double y, bool breakBefore) : this(x, y, breakBefore, null) { }

    private ChartPoint(double x, double y, bool breakBefore, double? colorValue) {
        ChartPrimitiveGuards.Finite(x, nameof(x));
        ChartPrimitiveGuards.Finite(y, nameof(y));
        if (colorValue.HasValue) ChartPrimitiveGuards.Finite(colorValue.Value, nameof(colorValue));
        X = x;
        Y = y;
        _facts = Facts.Create(breakBefore, colorValue, null, null);
    }

    private ChartPoint(ChartPoint source, Facts? facts) {
        X = source.X;
        Y = source.Y;
        _facts = facts;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartPoint"/> struct from a date/time x value. The x value is stored as
    /// a UTC instant: <see cref="DateTimeKind.Local"/> values are converted to UTC and <see cref="DateTimeKind.Unspecified"/>
    /// values are treated as UTC. An axis without a scale of its own uses the time scale when all of its points are created from dates.
    /// </summary>
    /// <param name="x">The date/time x value.</param>
    /// <param name="y">The vertical coordinate.</param>
    public ChartPoint(DateTime x, double y) : this(x, y, false) { }

    /// <summary>Creates a date/time point (stored as a UTC instant, see <see cref="ChartPoint(DateTime, double)"/>) and optionally starts a disconnected line or area segment.</summary>
    public ChartPoint(DateTime x, double y, bool breakBefore) : this(ChartDateTime.ToOADate(x), y) =>
        _facts = Facts.Create(breakBefore, null, null, null, true);

    /// <summary>
    /// Creates a chart point from a date/time x value.
    /// </summary>
    /// <param name="x">The date/time x value.</param>
    /// <param name="y">The vertical coordinate.</param>
    /// <returns>A chart point using the date/time as the x value.</returns>
    public static ChartPoint FromDateTime(DateTime x, double y) => new(x, y);

    /// <summary>Returns an independent point with the same coordinates and segment boundary and a replacement color measurement.</summary>
    /// <param name="value">The finite numeric color measurement, or null to clear it.</param>
    /// <returns>A new point. The current point is unchanged.</returns>
    public ChartPoint WithColorValue(double? value) {
        if (value.HasValue) ChartPrimitiveGuards.Finite(value.Value, "colorValue");
        return new ChartPoint(this, Facts.Create(BreakBefore, value, MarkOptions, MissingSlots, IsDate));
    }

    /// <summary>Gets optional immutable navigation, accessibility and host metadata.</summary>
    public ChartMarkOptions? MarkOptions => _facts?.MarkOptions;

    /// <summary>Returns a copy with replacement mark metadata, retaining all authored values.</summary>
    /// <param name="options">Immutable metadata, or null to clear it.</param>
    /// <returns>A new observation. The current observation is unchanged.</returns>
    public ChartPoint WithMarkOptions(ChartMarkOptions? options) => new(this, Facts.Create(BreakBefore, ColorValue, options, MissingSlots, IsDate));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ChartPoint other && X.Equals(other.X) && Y.Equals(other.Y)
        && BreakBefore == other.BreakBefore && ColorValue.Equals(other.ColorValue) && ReferenceEquals(MarkOptions, other.MarkOptions);

    /// <inheritdoc/>
    public override int GetHashCode() => unchecked(((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397 ^ BreakBefore.GetHashCode())
        * 397 ^ ColorValue.GetHashCode()) * 397 ^ (MarkOptions?.GetHashCode() ?? 0));

    // Missing observations are not points. Their positions stay with the neighbouring point, so data tables can list them.
    internal ChartMissingSlots? MissingSlots => _facts?.MissingSlots;

    internal ChartPoint WithMissingSlots(ChartMissingSlots? slots) => new(this, Facts.Create(BreakBefore, ColorValue, MarkOptions, slots, IsDate));

    /// <summary>What a point says besides its coordinates.</summary>
    private sealed class Facts {
        private static readonly Facts OnlyBreak = new(true, null, null, null, false);
        private static readonly Facts OnlyDate = new(false, null, null, null, true);
        private static readonly Facts DateBreak = new(true, null, null, null, true);

        private Facts(bool breakBefore, double? colorValue, ChartMarkOptions? markOptions, ChartMissingSlots? missingSlots, bool isDate) {
            BreakBefore = breakBefore;
            ColorValue = colorValue;
            MarkOptions = markOptions;
            MissingSlots = missingSlots;
            IsDate = isDate;
        }

        internal bool BreakBefore { get; }
        internal bool IsDate { get; }
        internal double? ColorValue { get; }
        internal ChartMarkOptions? MarkOptions { get; }
        internal ChartMissingSlots? MissingSlots { get; }

        /// <summary>Null for a point without facts, and shared instances for a point that only comes from a date or starts a segment.</summary>
        internal static Facts? Create(bool breakBefore, double? colorValue, ChartMarkOptions? markOptions, ChartMissingSlots? missingSlots, bool isDate = false) =>
            colorValue.HasValue || markOptions != null || missingSlots != null ? new Facts(breakBefore, colorValue, markOptions, missingSlots, isDate)
                : isDate ? breakBefore ? DateBreak : OnlyDate : breakBefore ? OnlyBreak : null;
    }
}
