using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Themes;

/// <summary>What one palette slot looks like besides its colour: a texture, a marker shape and a dash.</summary>
/// <remarks>A theme with styles stays readable in greyscale and gives its charts a look of their own. See <see cref="VisualTheme.SeriesStyles"/>.</remarks>
/// <example><code>new VisualSeriesStyle(ChartFillPattern.DiagonalForward, ChartMarkerShape.Diamond, new[] { 6d, 3d })</code></example>
public sealed class VisualSeriesStyle : IEquatable<VisualSeriesStyle> {
    private readonly double[]? _dash;

    /// <summary>Creates a series style.</summary>
    /// <param name="fillPattern">The texture over bars, areas and slices.</param>
    /// <param name="marker">The marker shape, or null to keep the shape of the series kind.</param>
    /// <param name="dash">Alternating dash and gap lengths for lines and area edges; null keeps the pattern of the kind.</param>
    public VisualSeriesStyle(ChartFillPattern fillPattern = ChartFillPattern.None, ChartMarkerShape? marker = null, IReadOnlyList<double>? dash = null) {
        if (!Enum.IsDefined(typeof(ChartFillPattern), fillPattern)) throw new ArgumentOutOfRangeException(nameof(fillPattern), fillPattern, "Unknown fill pattern.");
        if (marker.HasValue && !Enum.IsDefined(typeof(ChartMarkerShape), marker.Value)) throw new ArgumentOutOfRangeException(nameof(marker), marker, "Unknown marker shape.");
        FillPattern = fillPattern;
        Marker = marker;
        _dash = dash == null ? null : new ChartStrokeStyle(dash: dash).Dash!.ToArray();
    }

    /// <summary>Gets the texture over bars, areas and slices.</summary>
    public ChartFillPattern FillPattern { get; }

    /// <summary>Gets the marker shape, or null when the series kind decides.</summary>
    public ChartMarkerShape? Marker { get; }

    /// <summary>Gets alternating dash and gap lengths, or null when the series kind decides.</summary>
    public IReadOnlyList<double>? Dash => _dash == null ? null : Array.AsReadOnly(_dash);

    /// <inheritdoc/>
    public bool Equals(VisualSeriesStyle? other) => other != null && FillPattern == other.FillPattern && Marker == other.Marker
        && (_dash == null ? other._dash == null : other._dash != null && _dash.SequenceEqual(other._dash));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as VisualSeriesStyle);

    /// <inheritdoc/>
    public override int GetHashCode() => ((int)FillPattern * 397 ^ (Marker.HasValue ? (int)Marker.Value + 1 : 0)) * 397 ^ (_dash?.Length ?? -1);
}
