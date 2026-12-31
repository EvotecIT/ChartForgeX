using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>
/// Forced colours leave one ink, so every categorical colour in a drawing gets its own texture and dash. The rules select marks
/// by the paint they already carry: a legend key, a line and its wash share one paint and so one texture, and ordinary
/// viewing is unchanged. No script is involved and equal drawings give equal markup.
/// </summary>
internal static partial class VisualSceneSvgRenderer {
    private const string TextureScope = "data-cfx-textures";
    private const int TexturePatterns = 8;
    // Three spacings of each pattern stay distinguishable; past that a drawing needs its labels.
    private const int MaximumTextures = TexturePatterns * 3;
    private static readonly string[] TextureDashes = { "none", "8 5", "2 5", "12 4 2 4", "5 3", "16 6", "8 3 2 3 2 3", "1 7" };

    private sealed class TexturePlan {
        private readonly Dictionary<int, int> _ordinals = new();
        internal Dictionary<string, int> Fills { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> Washes { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> Strokes { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Decorations { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Surfaces { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Guides { get; } = new(StringComparer.Ordinal);
        internal bool IsActive => _ordinals.Count > 1;
        internal int Ordinal(ChartColor color) {
            var key = color.R << 16 | color.G << 8 | color.B;
            if (!_ordinals.TryGetValue(key, out var ordinal)) _ordinals.Add(key, ordinal = _ordinals.Count);
            return ordinal % MaximumTextures;
        }
    }

    /// <summary>Plans textures for a drawing with two or more categorical colours; null when colour identifies nothing.</summary>
    private static TexturePlan? PlanTextures(VisualScene scene, VisualSvgOptions? options, VisualSvgOptions?[]? colorScopes, string prefix) {
        var plan = new TexturePlan();
        for (var index = 0; index < scene.Nodes.Count; index++) {
            var paintOptions = colorScopes == null ? options : colorScopes[index];
            switch (scene.Nodes[index]) {
                case VisualSceneGradient gradient:
                    Mark(gradient.Shape, paintOptions, fill: false);
                    foreach (var stop in gradient.Stops) {
                        if (stop.Paint?.TrySeriesColor(out var source) != true) continue;
                        plan.Fills["url(#" + GradientId(prefix, index) + ")"] = plan.Ordinal(source);
                        break;
                    }
                    break;
                case VisualSceneMark mark: Mark(mark, paintOptions); break;
                case VisualSceneMarkerRun run: foreach (var part in run.Template) Mark(part, paintOptions); break;
            }
        }
        return plan.IsActive ? plan : null;

        void Mark(VisualSceneMark mark, VisualSvgOptions? paintOptions, bool fill = true) {
            if (fill && mark.Fill is { A: > 0 } area && mark.Paint?.Fill is { } fillPaint) {
                var css = ResolvePaint(area, fillPaint, paintOptions);
                if (fillPaint.TrySeriesColor(out var source)) (area.A * mark.Opacity < 128 ? plan.Washes : plan.Fills)[css] = plan.Ordinal(source);
                else if (fillPaint.HasRole(SvgColorRole.Surface)) plan.Surfaces.Add(css);
            }
            if (mark.Stroke is { A: > 0 } line && mark.StrokeWidth > 0 && mark.Paint?.Stroke is { } strokePaint) {
                var css = ResolvePaint(line, strokePaint, paintOptions);
                if (strokePaint.TrySeriesColor(out var source)) {
                    // Halos and soft shadows would turn into solid bands of ink.
                    if (line.A * mark.Opacity < 96) plan.Decorations.Add(css); else plan.Strokes[css] = plan.Ordinal(source);
                } else if (strokePaint.HasRole(SvgColorRole.Grid) || strokePaint.HasRole(SvgColorRole.Axis)) plan.Guides.Add(css);
            }
        }
    }

    private static void WriteTextures(SvgMarkupWriter writer, TexturePlan plan, string prefix) {
        // Lines take a dash instead of a texture, so a drawing of lines defines no patterns.
        var used = new SortedSet<int>(plan.Fills.Values);
        used.UnionWith(plan.Washes.Values);
        if (used.Count > 0) writer.StartElement("defs").EndStartElement();
        foreach (var ordinal in used) {
            var size = 6 + 4 * (ordinal / TexturePatterns);
            var length = size.ToString(CultureInfo.InvariantCulture);
            writer.StartElement("pattern").Attribute("id", TextureId(prefix, ordinal)).Attribute("width", length).Attribute("height", length)
                .Attribute("patternUnits", "userSpaceOnUse").EndStartElement();
            writer.StartElement("path").Attribute("d", "M0 0H" + length + "V" + length + "H0z").Attribute("fill", "Canvas").EndEmptyElement();
            writer.StartElement("path").Attribute("d", TextureInk(ordinal % TexturePatterns, size)).Attribute("fill", ordinal % TexturePatterns is 0 or 6 ? "CanvasText" : "none")
                .Attribute("stroke", ordinal % TexturePatterns is 0 or 6 ? "none" : "CanvasText").Attribute("stroke-width", "1.5").EndEmptyElement();
            writer.EndElement();
        }
        if (used.Count > 0) writer.EndElement();
        // Nested rules name the drawing once. Every engine with a forced-colours mode reads them.
        var css = new StringBuilder("@media (forced-colors:active){[" + TextureScope + "=\"" + TextureScopeId(prefix) + "\"]{");
        Rule(plan.Surfaces, "fill", "fill:Canvas");
        Rule(plan.Guides, "stroke", "stroke:GrayText");
        Rule(plan.Decorations, "stroke", "stroke:none");
        foreach (var fill in ByTexture(plan.Fills)) Rule(fill, "fill", "fill:url(#" + TextureId(prefix, fill.Key) + ");stroke:CanvasText;stroke-width:1");
        foreach (var fill in ByTexture(plan.Washes)) Rule(fill, "fill", "fill:url(#" + TextureId(prefix, fill.Key) + ")");
        Rule(plan.Strokes.Keys, "stroke", "stroke:CanvasText");
        foreach (var stroke in ByTexture(plan.Strokes, TexturePatterns))
            if (stroke.Key != 0) Rule(stroke, "stroke", "stroke-dasharray:" + TextureDashes[stroke.Key], "[fill=\"none\"]");
        css.Append(":is(text){fill:CanvasText;stroke:Canvas;stroke-width:3px;paint-order:stroke}}}");
        writer.StartElement("style").EndStartElement().Raw(css.ToString()).EndElement();

        static IEnumerable<IGrouping<int, string>> ByTexture(Dictionary<string, int> paints, int modulus = MaximumTextures) =>
            paints.GroupBy(paint => paint.Value % modulus, paint => paint.Key).OrderBy(group => group.Key);

        void Rule(IEnumerable<string> paints, string attribute, string declarations, string filter = "") {
            var first = true;
            foreach (var paint in paints) {
                // A paint is a colour, var() or color-mix(); anything that could end the selector is left alone.
                if (paint.IndexOfAny(new[] { '"', '\\', '<', '&', '\uFDD0' }) >= 0) continue;
                css.Append(first ? "" : ",").Append(filter).Append('[').Append(attribute).Append("=\"").Append(paint).Append("\"]");
                first = false;
            }
            if (!first) css.Append('{').Append(declarations).Append('}');
        }
    }

    /// <summary>Takes the forced-colours textures out of a drawing that has to look the same for every viewer.</summary>
    internal static string WithoutTextures(string svg) => svg.IndexOf(TextureScope, StringComparison.Ordinal) < 0 ? svg
        : Regex.Replace(svg, " " + TextureScope + "=\"[^\"<>]*\"|<style>@media \\(forced-colors:active\\)[^<]*</style>|<defs>(?:<pattern id=\"[^\"<>]*-texture-[0-9]+\"[^<>]*>(?:<path [^<>]*>)*</pattern>)+</defs>",
            string.Empty, RegexOptions.CultureInvariant);

    private static string TextureScopeId(string prefix) => prefix + "-textures";
    private static string TextureId(string prefix, int ordinal) => prefix + "-texture-" + ordinal.ToString(CultureInfo.InvariantCulture);

    /// <summary>The ink of one tile: solid, two diagonals, crosshatch, horizontal and vertical rules, checks and a square grid.</summary>
    private static string TextureInk(int pattern, int size) {
        string s = N(size), h = N(size / 2d);
        return pattern switch {
            0 => "M0 0H" + s + "V" + s + "H0z",
            1 => "M-1 1L1 -1M0 " + s + "L" + s + " 0M" + N(size - 1) + " " + N(size + 1) + "L" + N(size + 1) + " " + N(size - 1),
            2 => "M0 " + h + "H" + s,
            3 => "M0 0L" + s + " " + s + "M0 " + s + "L" + s + " 0",
            4 => "M" + h + " 0V" + s,
            5 => "M-1 " + N(size - 1) + "L1 " + N(size + 1) + "M0 0L" + s + " " + s + "M" + N(size - 1) + " -1L" + N(size + 1) + " 1",
            6 => "M0 0H" + h + "V" + h + "H0zM" + h + " " + h + "H" + s + "V" + s + "H" + h + "z",
            _ => "M0 " + h + "H" + s + "M" + h + " 0V" + s
        };
    }
}
