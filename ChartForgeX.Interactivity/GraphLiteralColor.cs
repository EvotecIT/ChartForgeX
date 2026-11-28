using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ChartForgeX.Interactivity;

/// <summary>Recognizes the literal CSS colour forms supported by graph migration.</summary>
internal static class GraphLiteralColor {
    // CSS Color 4 named colours, with transparent and currentcolor.
    private static readonly HashSet<string> Names = new("""
        aliceblue antiquewhite aqua aquamarine azure beige bisque black blanchedalmond blue blueviolet brown burlywood
        cadetblue chartreuse chocolate coral cornflowerblue cornsilk crimson cyan darkblue darkcyan darkgoldenrod darkgray
        darkgreen darkgrey darkkhaki darkmagenta darkolivegreen darkorange darkorchid darkred darksalmon darkseagreen
        darkslateblue darkslategray darkslategrey darkturquoise darkviolet deeppink deepskyblue dimgray dimgrey dodgerblue
        firebrick floralwhite forestgreen fuchsia gainsboro ghostwhite gold goldenrod gray green greenyellow grey honeydew
        hotpink indianred indigo ivory khaki lavender lavenderblush lawngreen lemonchiffon lightblue lightcoral lightcyan
        lightgoldenrodyellow lightgray lightgreen lightgrey lightpink lightsalmon lightseagreen lightskyblue lightslategray
        lightslategrey lightsteelblue lightyellow lime limegreen linen magenta maroon mediumaquamarine mediumblue mediumorchid
        mediumpurple mediumseagreen mediumslateblue mediumspringgreen mediumturquoise mediumvioletred midnightblue mintcream
        mistyrose moccasin navajowhite navy oldlace olive olivedrab orange orangered orchid palegoldenrod palegreen paleturquoise
        palevioletred papayawhip peachpuff peru pink plum powderblue purple rebeccapurple red rosybrown royalblue saddlebrown
        salmon sandybrown seagreen seashell sienna silver skyblue slateblue slategray slategrey snow springgreen steelblue
        tan teal thistle tomato turquoise violet wheat white whitesmoke yellow yellowgreen transparent currentcolor
        """.Split(new[] { ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

    private static readonly Regex CssNumber = new(@"\A[+-]?(?:[0-9]+|[0-9]*\.[0-9]+)(?:[eE][+-]?[0-9]+)?\z", RegexOptions.CultureInvariant);

    internal static string? Parse(string text) {
        var color = text.Trim().Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace('\f', ' ');
        if (color.Length == 0 || color.Length > 80) return null;
        if (color[0] == '#') return color.Length is 4 or 5 or 7 or 9 && color.Skip(1).All(Uri.IsHexDigit) ? color : null;
        if (Names.Contains(color)) return color;
        return ParseColorFunction(color);
    }

    private static string? ParseColorFunction(string color) {
        var opening = color.IndexOf('(');
        if (opening < 0 || color[color.Length - 1] != ')') return null;
        var function = color.Substring(0, opening).ToLowerInvariant();
        if (function is not ("rgb" or "rgba" or "hsl" or "hsla" or "hwb")) return null;
        var arguments = color.Substring(opening + 1, color.Length - opening - 2);
        var commas = arguments.IndexOf(',') >= 0;
        if (function == "hwb" && commas) return null;
        var isRgb = function is "rgb" or "rgba";
        var slash = arguments.IndexOf('/');
        var alphaToClamp = -1;
        if (slash >= 0) {
            if (commas || !TryReadAlpha(arguments.Substring(slash + 1).Trim(' '), out var exceedsUnit)) return null;
            if (isRgb && exceedsUnit) alphaToClamp = opening + 1 + slash;
            arguments = arguments.Substring(0, slash);
        }
        var components = commas ? arguments.Split(',') : arguments.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (components.Length != 3 && !(commas && components.Length == 4)) return null;
        var hasHue = !isRgb;
        var rgbPercent = components[0].Trim(' ').EndsWith("%", StringComparison.Ordinal);
        for (var i = 0; i < components.Length; i++) {
            var component = components[i].Trim(' ');
            if (!commas && IsMissing(component)) continue;
            var percent = component.EndsWith("%", StringComparison.Ordinal);
            if (hasHue && commas && (i is 1 or 2) && !percent) return null;
            if (hasHue && i == 0 && percent) return null;
            if (!hasHue && commas && i < 3 && percent != rgbPercent) return null;
            if (percent) component = component.Substring(0, component.Length - 1);
            else if (hasHue && i == 0) component = StripAngleUnit(component);
            if (!TryReadNumber(component, out var number)) return null;
            if (isRgb && commas && i == 3 && !percent && number > 1) alphaToClamp = color.LastIndexOf(',');
        }
        // Browser CSS clamps numeric alpha to one. Native RGB also accepts byte alpha.
        return alphaToClamp < 0 ? color : color.Substring(0, alphaToClamp + 1) + " 1)";
    }

    private static bool TryReadAlpha(string component, out bool exceedsUnit) {
        exceedsUnit = false;
        if (IsMissing(component)) return true;
        var percent = component.EndsWith("%", StringComparison.Ordinal);
        if (!TryReadNumber(percent ? component.Substring(0, component.Length - 1) : component, out var number)) return false;
        exceedsUnit = !percent && number > 1;
        return true;
    }

    private static bool IsMissing(string component) => component.Equals("none", StringComparison.OrdinalIgnoreCase);

    private static bool TryReadNumber(string component, out double number) {
        number = 0;
        return CssNumber.IsMatch(component) &&
            double.TryParse(component, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            !double.IsNaN(number) && !double.IsInfinity(number);
    }

    private static string StripAngleUnit(string component) {
        foreach (var unit in new[] { "grad", "deg", "rad", "turn" }) {
            if (component.EndsWith(unit, StringComparison.OrdinalIgnoreCase)) return component.Substring(0, component.Length - unit.Length);
        }
        return component;
    }
}
