using ChartForgeX.Primitives;

namespace ChartForgeX.Effects;

/// <summary>Immutable frosted-glass surface: a blurred copy of what lies behind a tile, a tint and a light inner edge.</summary>
/// <remarks>The tint is a minimum. A renderer raises it where the blurred backdrop would leave the surface's own text
/// below a 4.5:1 contrast ratio, up to a solid surface. Text colours that miss the ratio on the tint itself still miss it.
/// A colour backed by a CSS variable is checked by its fallback channels, so a page that sets the variable keeps the contrast itself.</remarks>
public sealed class VisualGlass {
    /// <summary>Creates a glass surface.</summary>
    /// <param name="sigma">Gaussian blur of the backdrop, 1 to 64 logical pixels.</param>
    /// <param name="tintOpacity">Minimum tint opacity over the blurred backdrop, 0 to 1.</param>
    /// <param name="tint">Optional tint colour; null uses the surface's own fill colour.</param>
    /// <param name="edgeOpacity">Opacity of the white inner edge, 0 to 1.</param>
    public VisualGlass(double sigma, double tintOpacity = .5, ChartColor? tint = null, double edgeOpacity = .16) {
        Sigma = VisualEffectValue.Range(sigma, 64, nameof(sigma));
        if (sigma < 1) throw new System.ArgumentOutOfRangeException(nameof(sigma), sigma, "Glass needs a blur of at least one logical pixel.");
        TintOpacity = VisualEffectValue.Range(tintOpacity, 1, nameof(tintOpacity));
        Tint = tint;
        EdgeOpacity = VisualEffectValue.Range(edgeOpacity, 1, nameof(edgeOpacity));
    }

    /// <summary>Gets the backdrop blur in logical pixels.</summary>
    public double Sigma { get; }
    /// <summary>Gets the minimum tint opacity.</summary>
    public double TintOpacity { get; }
    /// <summary>Gets the explicit tint colour, or null for the surface's own fill colour.</summary>
    public ChartColor? Tint { get; }
    /// <summary>Gets the opacity of the white inner edge.</summary>
    public double EdgeOpacity { get; }
}
