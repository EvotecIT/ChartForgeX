using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    /// <summary>
    /// The forced-colours rules and patterns of a width set, written once for all of its drawings. Equal colours share a texture
    /// at every width. The rules select compact marks by their shared paint class, or by the paint they still carry.
    /// </summary>
    internal sealed class WidthSetTextures {
        private const string Track = "cfx-track", FilledTrack = "cfx-track-area", Plate = "cfx-plate";
        private readonly TexturePlan _plan = new();
        private readonly List<(CompactSvgNode Node, string? Fill, string? Stroke)> _marks = new();
        private readonly string _scope;

        internal WidthSetTextures(string scope) => _scope = scope;

        /// <summary>The scope attribute's value, or null when nothing in the set follows forced colours.</summary>
        internal string? Scope => _plan.IsActive ? _scope : null;

        /// <summary>Adds one width: the scene, and the drawing made from it before its paints move into classes.</summary>
        internal void Collect(VisualScene scene, VisualSvgOptions options, CompactSvgDrawing drawing, string prefix) {
            CollectTextures(_plan, scene, options, ColorScopeOptions(scene, options), prefix);
            foreach (var fill in _plan.Fills.Where(fill => fill.Key.StartsWith("url(#" + prefix + "-", StringComparison.Ordinal)).ToArray()) {
                _plan.Fills.Remove(fill.Key);
                if (drawing.FinalId(fill.Key.Substring(5, fill.Key.Length - 6)) is { } id) _plan.Fills["url(#" + id + ")"] = fill.Value;
            }
            foreach (var node in drawing.Root.DescendantsAndSelf())
                if (node.IsShape && (node["fill"] != null || node["stroke"] != null)) _marks.Add((node, node["fill"], node["stroke"]));
        }

        /// <summary>The rules, after the paints moved into classes.</summary>
        internal string Rules() {
            if (!_plan.IsActive) return string.Empty;
            var selectors = new Dictionary<(string Attribute, string Paint, bool Lines), SortedSet<string>>();
            foreach (var (node, fill, stroke) in _marks) {
                var track = node.Role?.EndsWith(TrackSuffix, StringComparison.Ordinal) == true;
                var plate = node.Role != null && PlateSuffixes.Any(suffix => node.Role.EndsWith(suffix, StringComparison.Ordinal));
                if (!track && !plate) {
                    Select(node, "fill", fill, false);
                    Select(node, "stroke", stroke, false);
                    if (fill == "none") Select(node, "stroke", stroke, true);
                    continue;
                }
                var name = plate ? Plate : fill == "none" ? Track : Track + " " + FilledTrack;
                node["class"] = node["class"] is { } shared ? shared + " " + name : name;
            }
            return TextureRules(_plan, _scope, TextureName, (attribute, paint, lines) => selectors.TryGetValue((attribute, paint, lines), out var found) ? found : Array.Empty<string>(),
                "." + Track, "." + FilledTrack, _plan.Plates.Count > 0 ? "." + Plate : string.Empty, "text[class],text[fill]");

            void Select(CompactSvgNode node, string attribute, string? paint, bool lines) {
                if (paint is null or "none") return;
                if (!selectors.TryGetValue((attribute, paint, lines), out var found)) selectors.Add((attribute, paint, lines), found = new SortedSet<string>(StringComparer.Ordinal));
                found.Add(node[attribute] == null ? "." + node["class"] : (lines && node["fill"] != null ? "[fill=\"none\"][" : "[") + attribute + "=\"" + paint + "\"]");
            }
        }

        /// <summary>The patterns in a drawing without size, which stays rendered while the container shows another width.</summary>
        internal string? Patterns() {
            var used = UsedTextures(_plan);
            if (used.Count == 0) return null;
            var writer = new SvgMarkupWriter(1024);
            writer.StartElement("svg").Attribute("aria-hidden", "true").Attribute("focusable", "false").Attribute("width", "0").Attribute("height", "0")
                .Attribute("style", "position:absolute").EndStartElement();
            foreach (var ordinal in used) WriteTexture(writer, TextureName(ordinal), ordinal);
            writer.EndElement();
            return writer.Build();
        }

        private string TextureName(int ordinal) => _scope + "-" + ordinal.ToString(CultureInfo.InvariantCulture);
    }
}
