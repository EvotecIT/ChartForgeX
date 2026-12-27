using System;
using System.Collections.Generic;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>One silhouette of a soft rounded-rectangle shadow.</summary>
internal readonly struct VisualElevationLayer {
    internal VisualElevationLayer(ChartRect bounds, double radius, ChartColor color) { Bounds = bounds; Radius = radius; Color = color; }
    internal ChartRect Bounds { get; }
    internal double Radius { get; }
    internal ChartColor Color { get; }
}

/// <summary>Draws theme elevation as stacked vector silhouettes, so SVG, PNG and every viewer show the same shadow.</summary>
/// <remarks>Theme elevation can sit under hundreds of diagram nodes. A filter or a baked bitmap for each would exceed the
/// raster effect limits and bloat the SVG, while a rounded rectangle has a cheap closed form.</remarks>
internal static class VisualElevation {
    internal const string Role = "effect-elevation";
    // Enough silhouettes that neighbouring steps are about a pixel apart, without bloating a diagram of many small nodes.
    private static int Count(VisualDropShadow shadow) =>
        shadow.SigmaX > 0 ? Math.Max(8, Math.Min(24, (int)Math.Ceiling(shadow.SigmaX * 2.5))) : 1;

    // The standard normal quantile of an upper tail share (Abramowitz and Stegun 26.2.23).
    private static double Quantile(double share) {
        var t = Math.Sqrt(-2 * Math.Log(Math.Min(share, 1 - share)));
        var value = t - (2.515517 + t * (.802853 + t * .010328)) / (1 + t * (1.432788 + t * (.189269 + t * .001308)));
        return share < .5 ? value : -value;
    }

    // Each layer sits where the Gaussian edge passes through the opacity the layers below it have built up.
    private static double Offset(double step, int count, int index) =>
        count == 1 ? 0 : Quantile((1 - Math.Pow(1 - step, index + .5)) / (1 - Math.Pow(1 - step, count)));

    // Chooses the step in whole alpha levels first, then as many layers as reach the requested opacity with it.
    private static (double Step, int Count) Layers(VisualDropShadow shadow) {
        var opacity = shadow.Opacity * shadow.Color.A / 255d;
        if (opacity <= 0) return (0, 0);
        var count = Count(shadow);
        if (count == 1) return (opacity, 1);
        // A soft shadow stops just short of solid, because no number of translucent layers reaches full opacity.
        opacity = Math.Min(opacity, .99);
        var step = Math.Max(1, Math.Round(255 * (1 - Math.Pow(1 - opacity, 1d / count)))) / 255;
        return (step, Math.Max(1, (int)Math.Round(Math.Log(1 - opacity) / Math.Log(1 - step))));
    }

    /// <summary>The room the widest silhouette needs around its surface.</summary>
    internal static double Reach(VisualDropShadow shadow) {
        var (step, count) = Layers(shadow);
        return count == 0 ? 0 : Math.Max(0, shadow.Spread + Offset(step, count, 0) * shadow.SigmaX) + Math.Max(Math.Abs((double)shadow.OffsetX), Math.Abs((double)shadow.OffsetY));
    }

    /// <summary>Builds the silhouettes from the widest to the narrowest; <paramref name="scale"/> shrinks the whole recipe.</summary>
    internal static IReadOnlyList<VisualElevationLayer> Build(VisualDropShadow? shadow, ChartRect bounds, double radius, double scale = 1) {
        if (shadow == null || scale <= 0 || bounds.Width <= 0 || bounds.Height <= 0) return Array.Empty<VisualElevationLayer>();
        var (step, count) = Layers(shadow);
        var layers = new List<VisualElevationLayer>(count);
        for (var index = 0; index < count; index++) {
            var quantile = Offset(step, count, index);
            var grow = (shadow.Spread + quantile * shadow.SigmaX) * scale;
            var width = bounds.Width + grow * 2; var height = bounds.Height + grow * 2;
            if (width <= 0 || height <= 0) break;
            // The contour of a blurred square corner is a curve of about 1.5 + 0.5 q sigma; a corner that was already round adds to it.
            double round = Math.Max(0, radius + grow), soft = Math.Max(0, 1.5 + .5 * quantile) * shadow.SigmaX * scale;
            var corner = Math.Min(Math.Sqrt(round * round + soft * soft), Math.Min(width, height) / 2);
            layers.Add(new VisualElevationLayer(new ChartRect(bounds.X + shadow.OffsetX * scale - grow,
                bounds.Y + shadow.OffsetY * scale - grow, width, height), corner, shadow.Color.WithAlpha((byte)Math.Round(step * 255))));
        }
        return layers;
    }

    internal static void Paint(VisualSceneBuilder builder, VisualDropShadow? shadow, ChartRect bounds, double radius, double scale = 1) {
        foreach (var layer in Build(shadow, bounds, radius, scale))
            builder.Rect(layer.Bounds, layer.Color, strokeWidth: 0, radius: layer.Radius, role: Role);
    }
}
