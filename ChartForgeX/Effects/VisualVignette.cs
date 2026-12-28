using ChartForgeX.Primitives;

namespace ChartForgeX.Effects;

/// <summary>Immutable darkening toward the corners of a backdrop, which keeps the eye on the content.</summary>
public sealed class VisualVignette {
    /// <summary>Creates a vignette.</summary>
    /// <param name="opacity">Opacity in the corners, 0 to 1.</param>
    /// <param name="start">Where the darkening starts, as a fraction of the way from the centre to a corner, 0 to 0.95.</param>
    /// <param name="color">Optional colour; null uses black.</param>
    public VisualVignette(double opacity, double start = .55, ChartColor? color = null) {
        Opacity = VisualEffectValue.Range(opacity, 1, nameof(opacity));
        Start = VisualEffectValue.Range(start, .95, nameof(start));
        Color = color ?? ChartColor.Black;
    }

    /// <summary>Gets the opacity in the corners.</summary>
    public double Opacity { get; }
    /// <summary>Gets where the darkening starts between the centre and a corner.</summary>
    public double Start { get; }
    /// <summary>Gets the vignette colour.</summary>
    public ChartColor Color { get; }
}
