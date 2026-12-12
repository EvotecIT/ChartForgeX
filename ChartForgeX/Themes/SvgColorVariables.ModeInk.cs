using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Themes;

public sealed partial class SvgColorVariables {
    /// <summary>Ink that is white on the light colours and black on the dark ones; <see cref="AutoThemeStyle"/> defines it.</summary>
    internal const string LightWhiteInk = "--cfx-auto-ink-light-white";
    /// <summary>Ink that is black on the light colours and white on the dark ones; <see cref="AutoThemeStyle"/> defines it.</summary>
    internal const string LightBlackInk = "--cfx-auto-ink-light-black";
    private Dictionary<string, ChartColor>? _lightColors;
    private Dictionary<string, ChartColor>? _darkColors;

    /// <summary>
    /// Keeps each property's colour in both modes, for output that switches between them in the page. Text on a filled mark
    /// then takes the readable ink of each mode instead of the ink chosen for the light colours.
    /// </summary>
    internal SvgColorVariables WithDarkColors(IReadOnlyDictionary<string, ChartColor> dark) {
        _lightColors = new Dictionary<string, ChartColor>(StringComparer.Ordinal);
        _darkColors = new Dictionary<string, ChartColor>(StringComparer.Ordinal);
        foreach (var variable in _variables) {
            if (_lightColors.ContainsKey(variable.Name)) continue;
            _lightColors.Add(variable.Name, variable.Color);
            _darkColors.Add(variable.Name, dark.TryGetValue(variable.Name, out var color) ? color : variable.Color);
        }
        return this;
    }

    internal bool SwitchesMode => _darkColors != null;

    /// <summary>Writes the ink of a derived-ink <paramref name="descriptor"/>, readable on its fill in both modes.</summary>
    /// <returns>False when the fill cannot be evaluated, so the caller writes the ink it chose.</returns>
    private bool TryModeInk(string descriptor, out string paint) {
        paint = string.Empty;
        if (_lightColors == null || _darkColors == null || !TryReadableInk(descriptor, _lightColors, out var light, out var lightFill)
            || !TryReadableInk(descriptor, _darkColors, out var dark, out var darkFill)) return false;
        if (light.Equals(dark)) { paint = light.ToCss(); return true; }
        // Preferred text that is readable in both modes keeps its own property.
        var parts = descriptor.Split('|');
        if (parts[0] == "A" && parts[1].Length > 1 && parts[1][0] == 'O' && _lightColors.TryGetValue(parts[1].Substring(1), out var preferred)
            && _darkColors.TryGetValue(parts[1].Substring(1), out var preferredDark) && SameRgb(light, preferred) && SameRgb(dark, preferredDark)) {
            paint = "var(" + parts[1].Substring(1) + ", " + light.ToCss() + ")";
            return true;
        }
        if (parts[0] == "A" && parts[1] == "Q" && parts[3] == "1" && _lightColors.TryGetValue(parts[2], out preferred)
            && _darkColors.TryGetValue(parts[2], out preferredDark) && light.Equals(preferred) && dark.Equals(preferredDark)) {
            paint = "var(" + parts[2] + ", " + light.ToCss() + ")";
            return true;
        }
        // A fill that keeps its colour, such as a header band, takes one ink, also where each mode prefers another shade of it.
        if (ChartColorMath.ContrastRatio(light, darkFill) >= 4.5) { paint = light.ToCss(); return true; }
        // Otherwise each mode writes black or white, whichever reads better on its own fill.
        var lightInk = ChartColorMath.AccessibleTextOnBackground(lightFill);
        if (lightInk.Equals(ChartColorMath.AccessibleTextOnBackground(darkFill))) { paint = lightInk.ToCss(); return true; }
        paint = lightInk.Equals(ChartColor.White) ? "var(" + LightWhiteInk + ", #FFFFFF)" : "var(" + LightBlackInk + ", #000000)";
        return true;
    }

    private static bool SameRgb(ChartColor first, ChartColor second) => first.R == second.R && first.G == second.G && first.B == second.B;

    private static bool TryReadableInk(string descriptor, IReadOnlyDictionary<string, ChartColor> variables, out ChartColor ink, out ChartColor fill) {
        var name = DerivedInkName(descriptor);
        if (TryAdaptiveInk(name, variables, out ink, out fill)) return true;
        if (!TryDerivedFill(name, variables, out fill)) return false;
        ink = ChartColorMath.AccessibleTextOnBackground(fill);
        return true;
    }
}
