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
/// Forced colours leave one ink. Surfaces take the page colour, guides and borders the quiet one, and marks the ink; every
/// further categorical or status colour in a drawing gets its own texture and dash. The rules select marks by the paint they
/// already carry: a legend key, a line and its wash share one paint and so one texture, and ordinary viewing is unchanged.
/// Ramps and colours of no role keep their paint, because there the colour is the value. No script is involved and equal drawings give equal markup.
/// </summary>
internal static partial class VisualSceneSvgRenderer {
    internal const string TextureScope = "data-cfx-textures";
    private const string TrackSuffix = "-track";
    // The plate behind a caption: painted like a mark it would hide the text it carries.
    private static readonly string[] PlateSuffixes = { "label-surface", "chip-surface", "badge-surface" };
    // Marks that lie over others: their textures are faint and have no background, so the lines and marks behind them stay visible.
    private static readonly string[] OverlaySuffixes = { "area", "interval", "band", "ribbon", "bubble", "difference-positive", "difference-negative", "plot-region-fill" };
    // A group, chip or callout of a diagram takes a faint status colour as its surface. On any other mark that colour is the value.
    private const string DiagramRole = "topology-";
    private const int TexturePatterns = 8;
    // Three spacings of each pattern stay distinguishable; past that a drawing needs its labels.
    private const int MaximumTextures = TexturePatterns * 3;
    // A legend key is a dozen pixels long, so each dash repeats or breaks within that.
    private static readonly string[] TextureDashes = { "none", "8 5", "2 5", "6 4 1 4", "4 4", "11 5", "5 4 1 4 1 4", "1 8" };

    private sealed class TexturePlan {
        private readonly Dictionary<int, int> _ordinals = new();
        internal Dictionary<string, int> Fills { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> Washes { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> Overlays { get; } = new(StringComparer.Ordinal);
        internal Dictionary<string, int> Strokes { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Decorations { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Surfaces { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> SurfaceStrokes { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Guides { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> GuideFills { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> Inks { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> InkFills { get; } = new(StringComparer.Ordinal);
        internal bool HasTrack { get; set; }
        internal SortedSet<string> Plates { get; } = new(StringComparer.Ordinal);
        internal bool IsActive => HasTrack || Plates.Count > 0 || _ordinals.Count + Surfaces.Count + SurfaceStrokes.Count + Guides.Count + GuideFills.Count + Inks.Count + InkFills.Count > 0;
        internal int Ordinal(ChartColor color) {
            var key = color.R << 16 | color.G << 8 | color.B;
            if (!_ordinals.TryGetValue(key, out var ordinal)) _ordinals.Add(key, ordinal = _ordinals.Count);
            return ordinal % MaximumTextures;
        }
    }

    /// <summary>Plans the forced-colours rules of a drawing; null when none of its marks carries a theme, series or status paint.</summary>
    private static TexturePlan? PlanTextures(VisualScene scene, VisualSvgOptions? options, VisualSvgOptions?[]? colorScopes, string prefix) {
        var plan = new TexturePlan();
        CollectTextures(plan, scene, options, colorScopes, prefix);
        return plan.IsActive ? plan : null;
    }

    private static void CollectTextures(TexturePlan plan, VisualScene scene, VisualSvgOptions? options, VisualSvgOptions?[]? colorScopes, string prefix) {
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

        void Mark(VisualSceneMark mark, VisualSvgOptions? paintOptions, bool fill = true) {
            // The unfilled range takes its own rule: painted like a surface it would disappear.
            var track = mark.Role?.EndsWith(TrackSuffix, StringComparison.Ordinal) == true;
            plan.HasTrack |= track;
            var plate = mark.Role == null ? null : Array.Find(PlateSuffixes, suffix => mark.Role.EndsWith(suffix, StringComparison.Ordinal));
            if (plate != null) { plan.Plates.Add(plate); return; }
            if (!track && fill && mark.Fill is { A: > 0 } area && mark.Paint?.Fill is { } fillPaint) {
                var css = ResolvePaint(area, fillPaint, paintOptions);
                var faint = area.A * mark.Opacity < 128;
                var overlay = faint && mark.Role is { } role && Array.Exists(OverlaySuffixes, suffix => role.EndsWith(suffix, StringComparison.Ordinal));
                if (fillPaint.TrySeriesColor(out var source)) (overlay ? plan.Overlays : faint ? plan.Washes : plan.Fills)[css] = plan.Ordinal(source);
                else if (fillPaint.TryStatusColor(out var status)) {
                    if (faint && mark.Role?.StartsWith(DiagramRole, StringComparison.Ordinal) == true) plan.Surfaces.Add(css);
                    else (overlay ? plan.Overlays : plan.Fills)[css] = plan.Ordinal(status);
                }
                else if (fillPaint.HasRole(SvgColorRole.Surface)) plan.Surfaces.Add(css);
                else if (fillPaint.HasRole(SvgColorRole.Grid) || fillPaint.HasRole(SvgColorRole.Axis)) plan.GuideFills.Add(css);
                else if (fillPaint.HasRole(SvgColorRole.Text)) plan.InkFills.Add(css);
            }
            if (!track && mark.Stroke is { A: > 0 } line && mark.StrokeWidth > 0 && mark.Paint?.Stroke is { } strokePaint) {
                var css = ResolvePaint(line, strokePaint, paintOptions);
                if (strokePaint.TrySeriesColor(out var source) || strokePaint.TryStatusColor(out source)) {
                    // Halos and soft shadows would turn into solid bands of ink.
                    if (line.A * mark.Opacity < 96) plan.Decorations.Add(css); else plan.Strokes[css] = plan.Ordinal(source);
                } else if (strokePaint.HasRole(SvgColorRole.Grid) || strokePaint.HasRole(SvgColorRole.Axis)) plan.Guides.Add(css);
                else if (strokePaint.HasRole(SvgColorRole.Surface)) plan.SurfaceStrokes.Add(css);
                else if (strokePaint.HasRole(SvgColorRole.Text)) plan.Inks.Add(css);
            }
        }
    }

    private static void WriteTextures(SvgMarkupWriter writer, TexturePlan plan, string prefix) {
        var used = UsedTextures(plan);
        if (used.Count > 0) writer.StartElement("defs").EndStartElement();
        foreach (var ordinal in used) WriteTexture(writer, TextureId(prefix, ordinal), ordinal);
        if (used.Count > 0) writer.EndElement();
        var rules = TextureRules(plan, TextureScopeId(prefix), ordinal => TextureId(prefix, ordinal),
            (attribute, paint, lines) => new[] { (lines ? "[fill=\"none\"][" : "[") + attribute + "=\"" + paint + "\"]" },
            "[data-cfx-role$=\"" + TrackSuffix + "\"]", "[data-cfx-role$=\"" + TrackSuffix + "\"]:not([fill=\"none\"])",
            string.Join(",", plan.Plates.Select(plate => "[data-cfx-role$=\"" + plate + "\"]")), ":is(text)");
        writer.StartElement("style").EndStartElement().Raw(rules).EndElement();
    }

    // Lines take a dash instead of a texture, so a drawing of lines defines no patterns. The first colour is the plain ink.
    private static SortedSet<int> UsedTextures(TexturePlan plan) {
        var used = new SortedSet<int>(plan.Fills.Values);
        used.UnionWith(plan.Washes.Values);
        used.UnionWith(plan.Overlays.Values.Where(ordinal => ordinal != 0).Select(OverlayTexture));
        used.Remove(0);
        return used;
    }

    private static int OverlayTexture(int ordinal) => MaximumTextures + ordinal;

    private static void WriteTexture(SvgMarkupWriter writer, string id, int ordinal) {
        var overlay = ordinal >= MaximumTextures;
        ordinal %= MaximumTextures;
        var size = 6 + 4 * (ordinal / TexturePatterns);
        var length = size.ToString(CultureInfo.InvariantCulture);
        var solid = ordinal % TexturePatterns is 0 or 6;
        writer.StartElement("pattern").Attribute("id", id).Attribute("width", length).Attribute("height", length)
            .Attribute("patternUnits", "userSpaceOnUse").EndStartElement();
        if (!overlay) writer.StartElement("path").Attribute("d", "M0 0H" + length + "V" + length + "H0z").Attribute("fill", "Canvas").EndEmptyElement();
        writer.StartElement("path").Attribute("d", TextureInk(ordinal % TexturePatterns, size)).Attribute("fill", solid ? "CanvasText" : "none")
            .Attribute("stroke", solid ? "none" : "CanvasText").Attribute("stroke-width", "1.5");
        if (overlay) writer.Attribute("opacity", ".35");
        writer.EndEmptyElement();
        writer.EndElement();
    }

    /// <summary>The forced-colours rules of a plan. Nested rules name the scope once; every engine with a forced-colours mode reads them.</summary>
    /// <param name="plan">The paints and their meaning.</param>
    /// <param name="scope">The value of the scope attribute on the root.</param>
    /// <param name="texture">The ID of a colour's pattern.</param>
    /// <param name="select">The selectors of the marks with a paint in an attribute, or of the lines among them.</param>
    /// <param name="track">Selects unfilled ranges.</param>
    /// <param name="filledTrack">Selects the unfilled ranges that have an area.</param>
    /// <param name="plates">Selects the plates behind captions; empty without any.</param>
    /// <param name="text">Selects every caption, above the rules for paints.</param>
    private static string TextureRules(TexturePlan plan, string scope, Func<int, string> texture, Func<string, string, bool, IEnumerable<string>> select,
        string track, string filledTrack, string plates, string text) {
        var css = new StringBuilder("@media (forced-colors:active){[" + TextureScope + "=\"" + scope + "\"]{");
        Rule(plan.Surfaces, "fill", "fill:Canvas");
        // An outline in the surface colour separates marks; in any other neutral it is a border.
        Rule(plan.SurfaceStrokes.Where(plan.Surfaces.Contains), "stroke", "stroke:Canvas");
        Rule(plan.Guides.Union(plan.SurfaceStrokes.Where(css => !plan.Surfaces.Contains(css))), "stroke", "stroke:GrayText");
        Rule(plan.GuideFills, "fill", "fill:GrayText");
        Rule(plan.Inks, "stroke", "stroke:CanvasText");
        Rule(plan.InkFills, "fill", "fill:CanvasText");
        Rule(plan.Decorations, "stroke", "stroke:none");
        foreach (var fill in ByTexture(plan.Fills)) Rule(fill, "fill", Ink(fill.Key) + ";stroke:CanvasText;stroke-width:1");
        foreach (var fill in ByTexture(plan.Washes)) Rule(fill, "fill", Ink(fill.Key));
        foreach (var fill in ByTexture(plan.Overlays)) Rule(fill, "fill", fill.Key == 0 ? "fill:CanvasText;fill-opacity:.2" : Ink(OverlayTexture(fill.Key)));
        Rule(plan.Strokes.Keys, "stroke", "stroke:CanvasText");
        foreach (var stroke in ByTexture(plan.Strokes, TexturePatterns))
            if (stroke.Key != 0) Rule(stroke, "stroke", "stroke-dasharray:" + TextureDashes[stroke.Key], lines: true);
        if (plan.HasTrack) css.Append(track).Append("{stroke:GrayText}").Append(filledTrack).Append("{fill:Canvas;stroke-width:1}");
        if (plates.Length > 0) css.Append(plates).Append("{fill:Canvas;stroke:GrayText;stroke-width:1}");
        return css.Append(text).Append("{fill:CanvasText;stroke:Canvas;stroke-width:3px;paint-order:stroke}}}").ToString();

        string Ink(int ordinal) => ordinal == 0 ? "fill:CanvasText" : "fill:url(#" + texture(ordinal) + ")";

        static IEnumerable<IGrouping<int, string>> ByTexture(Dictionary<string, int> paints, int modulus = MaximumTextures) =>
            paints.GroupBy(paint => paint.Value % modulus, paint => paint.Key).OrderBy(group => group.Key);

        void Rule(IEnumerable<string> paints, string attribute, string declarations, bool lines = false) {
            // A paint is a colour, var() or color-mix(); anything that could end the selector is left alone.
            var selectors = string.Join(",", paints.Where(paint => paint.IndexOfAny(new[] { '"', '\\', '<', '&', '\uFDD0' }) < 0)
                .SelectMany(paint => select(attribute, paint, lines)).Distinct());
            if (selectors.Length > 0) css.Append(selectors).Append('{').Append(declarations).Append('}');
        }
    }

    /// <summary>Takes the forced-colours textures out of a drawing that has to look the same for every viewer.</summary>
    internal static string WithoutTextures(string svg) => svg.IndexOf(TextureScope, StringComparison.Ordinal) < 0 && svg.IndexOf(SvgForcedColors.Scope, StringComparison.Ordinal) < 0 ? svg
        : Regex.Replace(svg, " (?:" + TextureScope + "|" + SvgForcedColors.Scope + ")=\"[^\"<>]*\"|<style>@media \\(forced-colors:active\\)[^<]*</style>|<defs>(?:<pattern id=\"[^\"<>]*-texture-[0-9]+\"[^<>]*>(?:<path [^<>]*>)*</pattern>)+</defs>",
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
