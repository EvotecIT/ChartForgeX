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

    /// <summary>Gets whether a new disconnected line or area segment starts at this point.</summary>
    public bool BreakBefore { get; }

    /// <summary>Gets the independent numeric color measurement, or null when no measurement is supplied.</summary>
    public double? ColorValue { get; }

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
        BreakBefore = breakBefore;
        ColorValue = colorValue;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartPoint"/> struct from a date/time x value. The x value is stored as
    /// a UTC instant: <see cref="DateTimeKind.Local"/> values are converted to UTC and <see cref="DateTimeKind.Unspecified"/>
    /// values are treated as UTC.
    /// </summary>
    /// <param name="x">The date/time x value.</param>
    /// <param name="y">The vertical coordinate.</param>
    public ChartPoint(DateTime x, double y) : this(ChartDateTime.ToOADate(x), y) { }

    /// <summary>Creates a date/time point (stored as a UTC instant, see <see cref="ChartPoint(DateTime, double)"/>) and optionally starts a disconnected line or area segment.</summary>
    public ChartPoint(DateTime x, double y, bool breakBefore) : this(ChartDateTime.ToOADate(x), y, breakBefore) { }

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
    public ChartPoint WithColorValue(double? value) => new ChartPoint(X, Y, BreakBefore, value).WithMarkOptions(MarkOptions).WithMissingSlots(MissingSlots);

    /// <summary>Gets optional immutable navigation, accessibility and host metadata.</summary>
    public ChartMarkOptions? MarkOptions { get; }

    /// <summary>Returns a copy with replacement mark metadata, retaining all authored values.</summary>
    /// <param name="options">Immutable metadata, or null to clear it.</param>
    /// <returns>A new observation. The current observation is unchanged.</returns>
    public ChartPoint WithMarkOptions(ChartMarkOptions? options) => new(this, options);

    private ChartPoint(ChartPoint source, ChartMarkOptions? options) {
        this = source;
        MarkOptions = options;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ChartPoint other && X.Equals(other.X) && Y.Equals(other.Y)
        && BreakBefore == other.BreakBefore && ColorValue.Equals(other.ColorValue) && ReferenceEquals(MarkOptions, other.MarkOptions);

    /// <inheritdoc/>
    public override int GetHashCode() => unchecked(((((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397 ^ BreakBefore.GetHashCode())
        * 397 ^ ColorValue.GetHashCode()) * 397 ^ (MarkOptions?.GetHashCode() ?? 0));

    // Missing observations are not points. Their positions stay with the neighbouring point, so data tables can list them.
    internal ChartMissingSlots? MissingSlots { get; }

    internal ChartPoint WithMissingSlots(ChartMissingSlots? slots) => new(this, slots);

    private ChartPoint(ChartPoint source, ChartMissingSlots? slots) {
        this = source;
        MissingSlots = slots;
    }
}
