using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal readonly struct ChartLineVisualLayer {
    public ChartLineVisualLayer(string roleSuffix, ChartColor color, double strokeWidth, double opacity, bool ownColor = false) {
        RoleSuffix = roleSuffix ?? throw new ArgumentNullException(nameof(roleSuffix));
        Color = color;
        StrokeWidth = strokeWidth;
        Opacity = opacity;
        HasOwnColor = ownColor || roleSuffix == HighlightSuffix;
    }

    public string RoleSuffix { get; }
    public ChartColor Color { get; }
    public double StrokeWidth { get; }
    public double Opacity { get; }
    public bool IsForeground => RoleSuffix.Length == 0;

    /// <summary>Gets whether the layer has a colour of its own, such as the white sheen, and never takes the line's token property.</summary>
    public bool HasOwnColor { get; }

    public const string GlowSuffix = "-effect-glow";

    public const string HighlightSuffix = "-highlight";
    // A wide faint glow can round to no paint at all, which takes neither a path nor room.
    public bool IsVisible => StrokeWidth > 0 && Opacity > 0 && (IsForeground || (RoleSuffix == GlowSuffix ? ColorWithOpacity().A : Color.A) > 0);

    public ChartColor ColorWithOpacity() {
        if (Color.A == 0 || Opacity >= 1) return Color;
        var alpha = Math.Min(Color.A, Math.Max(0, (int)Math.Round(Color.A * Opacity)));
        return ChartColor.FromRgba(Color.R, Color.G, Color.B, (byte)alpha);
    }
}

internal static class ChartLineVisualLayers {
    public static IReadOnlyList<ChartLineVisualLayer> Build(ChartColor color, double strokeWidth, ChartLineVisualStyle style, double defaultUnits = 1, VisualGlow? glow = null) {
        if (style == null) throw new ArgumentNullException(nameof(style));
        if (double.IsNaN(defaultUnits) || double.IsInfinity(defaultUnits) || defaultUnits <= 0) throw new ArgumentOutOfRangeException(nameof(defaultUnits));
        // A prepared default-unit basis replays the same logical layer arithmetic before one projection.
        // Unit1 keeps every incumbent operation and primitive order unchanged.
        var foregroundWidth = strokeWidth;
        if (defaultUnits != 1) strokeWidth /= defaultUnits;
        var layers = new List<ChartLineVisualLayer>(4);
        AddGlow(layers, glow, color, strokeWidth, defaultUnits);
        if (style.AmbientHaloOpacity > 0 && style.AmbientHaloStrokeExtra > 0) {
            layers.Add(new ChartLineVisualLayer("-ambient-halo", color, (strokeWidth + style.AmbientHaloStrokeExtra) * defaultUnits, style.AmbientHaloOpacity));
        }

        if (style.HaloOpacity > 0 && style.HaloStrokeExtra > 0) {
            layers.Add(new ChartLineVisualLayer("-halo", color, (strokeWidth + style.HaloStrokeExtra) * defaultUnits, style.HaloOpacity));
        }

        layers.Add(new ChartLineVisualLayer(string.Empty, color, foregroundWidth, 1));
        var highlightOpacity = HighlightOpacity(color, style);
        if (highlightOpacity > 0) {
            layers.Add(new ChartLineVisualLayer(ChartLineVisualLayer.HighlightSuffix, ChartColor.White, Math.Max(1.0, strokeWidth * style.HighlightStrokeRatio) * defaultUnits, highlightOpacity));
        }

        return layers;
    }

    // Equal steps whose edges crowd toward the line, so the light falls off fast and then trails away.
    private static void AddGlow(List<ChartLineVisualLayer> layers, VisualGlow? glow, ChartColor color, double strokeWidth, double defaultUnits) {
        if (glow == null || color.A == 0 || glow.Radius <= 0 || glow.Opacity <= 0) return;
        const int count = 7;
        // The light is never stronger than the line that gives it.
        var light = glow.Color is ChartColor own ? ChartColorMath.WithOpacity(own, color.A / 255d) : color;
        var step = glow.Opacity >= 1 ? 1 : 1 - Math.Pow(1 - glow.Opacity, 1d / count);
        for (var index = count; index >= 1; index--) {
            var reach = glow.Radius * Math.Pow(index / (double)count, 1.6);
            layers.Add(new ChartLineVisualLayer(ChartLineVisualLayer.GlowSuffix, light, (strokeWidth + reach * 2) * defaultUnits, step, glow.Color.HasValue));
        }
    }

    public static double HighlightOpacity(ChartColor color, ChartLineVisualStyle style) =>
        color.A == 0 ? 0 : style.HighlightOpacity * (color.A / 255.0);
}
