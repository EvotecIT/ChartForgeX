using System;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;

namespace ChartForgeX.Themes;

/// <summary>Immutable effect slots for one theme mode. Every slot is empty by default, which draws the ordinary flat look.</summary>
/// <remarks>One theme restyles every family: charts, diagrams, canvases and stories each read the slots that fit them.</remarks>
public sealed class VisualThemeEffects {
    /// <summary>Creates a set of effect slots; omitted slots stay off.</summary>
    /// <param name="cardElevation">Shadow under a whole card: chart, diagram and table frames and story panels.</param>
    /// <param name="tileElevation">Shadow under a small surface: diagram node cards and canvas tiles.</param>
    /// <param name="glow">Light around solid data lines and highlighted diagram paths.</param>
    /// <param name="textHalo">Outline behind canvas and story text that sits directly on the backdrop.</param>
    /// <param name="glass">Frosted surface for canvas tiles in the Glass style.</param>
    /// <param name="grain">Film grain over a canvas backdrop.</param>
    /// <param name="vignette">Corner darkening over a canvas backdrop.</param>
    public VisualThemeEffects(VisualDropShadow? cardElevation = null, VisualDropShadow? tileElevation = null,
        VisualGlow? glow = null, VisualTextHalo? textHalo = null, VisualGlass? glass = null,
        VisualGrain? grain = null, VisualVignette? vignette = null) {
        CardElevation = Elevation(cardElevation, nameof(cardElevation));
        TileElevation = Elevation(tileElevation, nameof(tileElevation));
        Glow = glow; TextHalo = textHalo; Glass = glass; Grain = grain; Vignette = vignette;
    }

    /// <summary>Gets the empty set: every surface stays flat.</summary>
    public static VisualThemeEffects None { get; } = new();

    /// <summary>Gets the shadow under a whole card.</summary>
    public VisualDropShadow? CardElevation { get; }
    /// <summary>Gets the shadow under a small surface.</summary>
    public VisualDropShadow? TileElevation { get; }
    /// <summary>Gets the light around solid data lines and highlighted diagram paths.</summary>
    public VisualGlow? Glow { get; }
    /// <summary>Gets the outline behind text on a backdrop.</summary>
    public VisualTextHalo? TextHalo { get; }
    /// <summary>Gets the frosted canvas tile surface.</summary>
    public VisualGlass? Glass { get; }
    /// <summary>Gets the backdrop grain.</summary>
    public VisualGrain? Grain { get; }
    /// <summary>Gets the backdrop corner darkening.</summary>
    public VisualVignette? Vignette { get; }

    internal bool IsEmpty => CardElevation == null && TileElevation == null && Glow == null && TextHalo == null
        && Glass == null && Grain == null && Vignette == null;

    /// <summary>Creates the restrained preset for a mode: soft card and tile shadows, and nothing on the data.</summary>
    public static VisualThemeEffects Elevated(ThemeMode mode) => Dark(mode)
        ? new(Shadow(0x020617, 3, 9, .55), Shadow(0x020617, 2, 4, .5))
        : new(Shadow(0x0f172a, 3, 8, .16), Shadow(0x0f172a, 1, 3, .16));

    /// <summary>Creates the luminous preset for a mode: elevation, and glowing lines on dark surfaces.</summary>
    /// <remarks>Light surfaces get no glow. A pale halo on white only blurs the line and lowers its contrast.</remarks>
    public static VisualThemeEffects Luminous(ThemeMode mode) {
        var elevated = Elevated(mode);
        return Dark(mode) ? new(elevated.CardElevation, elevated.TileElevation, new VisualGlow(7, .3),
            vignette: new VisualVignette(.45)) : elevated;
    }

    /// <summary>Creates the glass preset for a mode: frosted canvas tiles, haloed text, fine grain and a quiet vignette.</summary>
    public static VisualThemeEffects Frosted(ThemeMode mode) {
        var elevated = Elevated(mode);
        return Dark(mode)
            ? new(elevated.CardElevation, elevated.TileElevation, null, new VisualTextHalo(2, .55), new VisualGlass(14, .4, edgeOpacity: .2),
                new VisualGrain(.035), new VisualVignette(.4))
            : new(elevated.CardElevation, elevated.TileElevation, null, new VisualTextHalo(2, .75), new VisualGlass(14, .6, edgeOpacity: .6),
                new VisualGrain(.025), new VisualVignette(.12, color: ChartColor.FromRgb(15, 23, 42)));
    }

    private static bool Dark(ThemeMode mode) => mode switch {
        ThemeMode.Dark => true, ThemeMode.Light or ThemeMode.Auto => false,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    private static VisualDropShadow Shadow(int rgb, int offset, double sigma, double opacity) =>
        new(ChartColor.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb), 0, offset, sigma, opacity: opacity);

    private static VisualDropShadow? Elevation(VisualDropShadow? shadow, string name) {
        if (shadow == null) return null;
        if (shadow.RelativeRegion.HasValue) throw new ArgumentException("A theme elevation follows its whole surface and takes no relative region.", name);
        if (shadow.SigmaX != shadow.SigmaY) throw new ArgumentException("A theme elevation uses one blur for both directions.", name);
        if (shadow.SigmaX > 32 || Math.Abs((long)shadow.OffsetX) > 48 || Math.Abs((long)shadow.OffsetY) > 48 || Math.Abs((long)shadow.Spread) > 24)
            throw new ArgumentOutOfRangeException(name, "A theme elevation takes a blur up to 32, offsets up to 48 and a spread up to 24 logical pixels.");
        return shadow;
    }
}
