using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Svg;

/// <summary>
/// Gives a finished drawing of labelled blocks or tiles its forced-colours rules. Surfaces take the page colour, borders and
/// empty ranges the quiet one, and every other mark the ink. Rules select shapes by the paint they already carry.
/// </summary>
internal static class SvgForcedColors {
    internal const string Scope = "data-cfx-forced";
    // A neutral this close to the surface is a tint or a hairline, not a mark.
    private const double QuietContrast = 1.6;
    private static readonly Regex Shape = new("<(?:rect|path|circle|ellipse|line|polyline|polygon)\\s[^>]*>", RegexOptions.CultureInvariant);
    private static readonly Regex Paint = new("\\s(fill|stroke)=\"([^\"]+)\"", RegexOptions.CultureInvariant);

    /// <summary>Adds the rules after the drawing's description, scoped to its root.</summary>
    /// <param name="svg">The finished markup.</param>
    /// <param name="id">An identity unique to the drawing.</param>
    /// <param name="surfaces">The opaque colours the drawing paints its page, card and plot with; the first one is what lies behind the marks.</param>
    /// <param name="guides">The colours of borders and rules.</param>
    internal static string Apply(string svg, string id, IReadOnlyList<ChartColor> surfaces, IReadOnlyList<ChartColor> guides) {
        var root = svg.IndexOf('>');
        if (root < 0) return svg;
        var rules = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (Match shape in Shape.Matches(svg))
            foreach (Match paint in Paint.Matches(shape.Value)) {
                var value = paint.Groups[2].Value;
                if (Declaration(paint.Groups[1].Value, value) is not { } declaration || value.IndexOfAny(new[] { '\\', '<', '&' }) >= 0) continue;
                if (!rules.TryGetValue(declaration, out var selectors)) rules.Add(declaration, selectors = new SortedSet<string>(StringComparer.Ordinal));
                selectors.Add("[" + paint.Groups[1].Value + "=\"" + value + "\"]");
            }
        var css = new StringBuilder("<style>@media (forced-colors:active){[").Append(Scope).Append("=\"").Append(id).Append("\"]{");
        foreach (var rule in rules) css.Append(string.Join(",", rule.Value)).Append('{').Append(rule.Key).Append('}');
        css.Append(":is(text){fill:CanvasText;stroke:Canvas;stroke-width:3px;paint-order:stroke}}}</style>");
        // An accessible name has to stay the first child of the drawing.
        const string descriptionEnd = "</desc>";
        var described = svg.IndexOf(descriptionEnd, root, StringComparison.Ordinal);
        var firstShape = Shape.Match(svg);
        var insertion = described >= 0 && (!firstShape.Success || described < firstShape.Index) ? described + descriptionEnd.Length : root + 1;
        return svg.Substring(0, root) + " " + Scope + "=\"" + id + "\"" + svg.Substring(root, insertion - root) + css + svg.Substring(insertion);

        string? Declaration(string attribute, string value) {
            if (value is "none" or "transparent" or "currentColor" or "inherit" or "Canvas" or "CanvasText") return null;
            if (value.StartsWith("url(", StringComparison.Ordinal)) return attribute == "fill" ? "fill:Canvas;stroke:CanvasText" : "stroke:CanvasText";
            var literal = value.StartsWith("var(", StringComparison.Ordinal) && value.IndexOf(',') is > 0 and var comma
                ? value.Substring(comma + 1, value.Length - comma - 2).Trim() : value;
            if (!ChartForgeX.SvgRaster.SvgRasterColor.TryParse(literal, out var color)) return attribute + ":CanvasText";
            if (color.A == 0) return null;
            if (surfaces.Any(surface => Same(surface, color))) return attribute + ":Canvas";
            var quiet = color.A < 128 || guides.Any(guide => Same(guide, color))
                || surfaces.Count > 0 && ChartColorMath.ContrastRatio(color, surfaces[0]) < QuietContrast;
            if (!quiet) return attribute + ":CanvasText";
            return attribute == "fill" ? "fill:Canvas;stroke:GrayText" : "stroke:GrayText";
        }
    }

    private static bool Same(ChartColor first, ChartColor second) => first.R == second.R && first.G == second.G && first.B == second.B;
}
