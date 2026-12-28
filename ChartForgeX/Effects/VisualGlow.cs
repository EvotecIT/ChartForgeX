using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Effects;

/// <summary>Immutable soft light around a data line or a highlighted path, drawn as nested vector strokes.</summary>
/// <remarks>The strokes render the same in SVG and PNG and in viewers without filter support. Dashed lines keep their
/// plain look, because a wide stroke would close the gaps that carry the meaning.</remarks>
public sealed class VisualGlow {
    /// <summary>Creates a glow.</summary>
    /// <param name="radius">How far the light reaches past the line edge, 0 to 32 logical pixels.</param>
    /// <param name="opacity">Opacity next to the line, 0 to 1. It fades to nothing at <paramref name="radius"/>.</param>
    /// <param name="color">Optional light colour; null uses the line's own colour.</param>
    public VisualGlow(double radius, double opacity, ChartColor? color = null) {
        Radius = VisualEffectValue.Range(radius, 32, nameof(radius));
        Opacity = VisualEffectValue.Range(opacity, 1, nameof(opacity));
        Color = color;
    }

    /// <summary>Gets the reach past the line edge in logical pixels.</summary>
    public double Radius { get; }
    /// <summary>Gets the opacity next to the line.</summary>
    public double Opacity { get; }
    /// <summary>Gets the explicit light colour, or null for the line's own colour.</summary>
    public ChartColor? Color { get; }
}

internal static class VisualEffectValue {
    internal static double Range(double value, double maximum, string name) {
        if (double.IsNaN(value) || value < 0 || value > maximum)
            throw new ArgumentOutOfRangeException(name, value, "The effect value must be between 0 and " + maximum + ".");
        return value;
    }
}
