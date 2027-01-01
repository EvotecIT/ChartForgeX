using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

/// <summary>
/// Represents one x position with two comparable values.
/// </summary>
public readonly struct ChartDumbbell {
    /// <summary>Gets whether the position was created from a date, which selects the time scale of an unconfigured axis.</summary>
    internal bool IsDate { get; }

    /// <summary>
    /// Gets the horizontal coordinate.
    /// </summary>
    public readonly double X;

    /// <summary>
    /// Gets the first comparison value.
    /// </summary>
    public readonly double Start;

    /// <summary>
    /// Gets the second comparison value.
    /// </summary>
    public readonly double End;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartDumbbell"/> struct.
    /// </summary>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="start">The first comparison value.</param>
    /// <param name="end">The second comparison value.</param>
    public ChartDumbbell(double x, double start, double end) {
        ChartPrimitiveGuards.Finite(x, nameof(x));
        ChartPrimitiveGuards.Finite(start, nameof(start));
        ChartPrimitiveGuards.Finite(end, nameof(end));
        X = x;
        Start = start;
        End = end;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChartDumbbell"/> struct from a date/time x value.
    /// </summary>
    /// <param name="x">The date/time x value.</param>
    /// <param name="start">The first comparison value.</param>
    /// <param name="end">The second comparison value.</param>
    public ChartDumbbell(DateTime x, double start, double end) : this(ChartDateTime.ToOADate(x), start, end) => IsDate = true;

    /// <summary>Gets optional immutable navigation, accessibility and host metadata.</summary>
    public ChartMarkOptions? MarkOptions { get; }

    /// <summary>Returns a copy with replacement mark metadata, retaining all authored values.</summary>
    /// <param name="options">Immutable metadata, or null to clear it.</param>
    /// <returns>A new observation. The current observation is unchanged.</returns>
    public ChartDumbbell WithMarkOptions(ChartMarkOptions? options) => new(this, options);

    private ChartDumbbell(ChartDumbbell source, ChartMarkOptions? options) {
        this = source;
        MarkOptions = options;
    }

    // A date names the same position as its number, so the origin of X takes no part in equality.
    private (double, double, double, ChartMarkOptions?) Values => (X, Start, End, MarkOptions);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ChartDumbbell other && Values.Equals(other.Values);

    /// <inheritdoc/>
    public override int GetHashCode() => Values.GetHashCode();
}
