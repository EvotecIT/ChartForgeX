using ChartForgeX.Primitives;

namespace ChartForgeX.Effects;

/// <summary>Immutable outline behind text that sits directly on imagery, so it stays readable over any backdrop.</summary>
public sealed class VisualTextHalo {
    /// <summary>Creates a text halo.</summary>
    /// <param name="width">How far the halo reaches past each glyph edge, 0 to 12 logical pixels.</param>
    /// <param name="opacity">Halo opacity, 0 to 1.</param>
    /// <param name="color">Optional halo colour; null uses the theme background.</param>
    public VisualTextHalo(double width, double opacity = .7, ChartColor? color = null) {
        Width = VisualEffectValue.Range(width, 12, nameof(width));
        Opacity = VisualEffectValue.Range(opacity, 1, nameof(opacity));
        Color = color;
    }

    /// <summary>Gets the reach past each glyph edge in logical pixels.</summary>
    public double Width { get; }
    /// <summary>Gets the halo opacity.</summary>
    public double Opacity { get; }
    /// <summary>Gets the explicit halo colour, or null for the theme background.</summary>
    public ChartColor? Color { get; }
}
