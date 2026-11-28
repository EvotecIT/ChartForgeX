using System;
using ChartForgeX.Rendering;

namespace ChartForgeX.SvgRaster;

internal static partial class SvgRasterColor {
    /// <summary>Reads whitespace-separated CSS RGB, HSL and HWB, including optional slash alpha.</summary>
    private static bool TryParseModern(string value, out ChartColorMath.PreciseColor color) {
        color = default;
        var opening = value.IndexOf('(');
        if (opening <= 0 || value[value.Length - 1] != ')') return false;
        var function = value.Substring(0, opening).ToLowerInvariant();
        var isRgb = function is "rgb" or "rgba";
        if (!isRgb && function is not ("hsl" or "hsla" or "hwb")) return false;

        var arguments = value.Substring(opening + 1, value.Length - opening - 2);
        if (arguments.IndexOf(',') >= 0) return false;
        var slash = arguments.IndexOf('/');
        var alpha = 1d;
        if (slash >= 0) {
            var alphaText = arguments.Substring(slash + 1).Trim();
            if (!TryReadModernComponent(alphaText, 1, out alpha)) return false;
            // Native RGB has historically accepted a byte as numeric alpha.
            if (isRgb && alpha > 1 && !alphaText.EndsWith("%", StringComparison.Ordinal)) alpha /= 255;
            arguments = arguments.Substring(0, slash);
        }
        var channels = SplitFunctionArguments(arguments);
        if (channels.Count != 3) return false;
        if (isRgb) {
            if (!TryReadModernComponent(channels[0], 255, out var red) ||
                !TryReadModernComponent(channels[1], 255, out var green) ||
                !TryReadModernComponent(channels[2], 255, out var blue)) return false;
            color = ChartColorMath.PreciseColor.FromRgb(red, green, blue, alpha);
            return true;
        }

        var hue = 0d;
        if ((!IsMissingComponent(channels[0]) && !Hue(channels[0], out hue)) ||
            !TryReadModernComponent(channels[1], 100, out var second) ||
            !TryReadModernComponent(channels[2], 100, out var third)) return false;
        if (function == "hwb") {
            color = ChartColorMath.PreciseColor.FromNormalizedHwb(hue, second / 100, third / 100, alpha);
            return true;
        }

        // Percentage saturation is bounded at 100%; numeric saturation can extend the chroma.
        var saturation = Math.Max(0, second / 100);
        if (channels[1].EndsWith("%", StringComparison.Ordinal)) saturation = Math.Min(1, saturation);
        var lightness = Math.Max(0, Math.Min(1, third / 100));
        color = ChartColorMath.PreciseColor.FromNormalizedHsl(hue, saturation, lightness, alpha);
        return true;
    }

    private static bool TryReadModernComponent(string text, double percentageScale, out double value) {
        value = 0;
        if (IsMissingComponent(text)) return true;
        var percent = text.EndsWith("%", StringComparison.Ordinal);
        if (!Finite(percent ? text.Substring(0, text.Length - 1) : text, out value)) return false;
        if (percent && percentageScale != 100) value = value / 100 * percentageScale;
        return true;
    }

    private static bool IsMissingComponent(string text) => text.Equals("none", StringComparison.OrdinalIgnoreCase);
}
