using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ChartForgeX.Tests;

/// <summary>
/// Rewrites a static drawing into the form a responsive layout reads, by parsing it. The renderer writes that form directly;
/// this slower and independent pass says what it has to write.
/// </summary>
internal static class ReferenceCompactSvg {
    private static readonly XName Role = "data-cfx-role";
    private static readonly HashSet<XName> RedundantCellAttributes = new() {
        "id", "aria-label", "role", "data-cfx-source-id", "data-cfx-meta-state", "data-cfx-state-label",
        "data-cfx-series-key", "data-cfx-series-scope", "data-cfx-point", "data-cfx-source-point",
        "data-cfx-series", "data-cfx-value", "data-cfx-x", "data-cfx-y"
    };

    // Find optional work in one traversal. Rewrites need stable nodes, so defer moves until traversal finishes.
    internal static XElement Compact(string svg, int printWidth) {
        var root = XElement.Parse(svg, LoadOptions.PreserveWhitespace);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        var cells = new List<XElement>();
        var hasLinks = false;
        var hasPatterns = false;
        var hasClips = false;
        foreach (var element in root.DescendantsAndSelf()) {
            if (element.Attribute("id") is { } id && id.Value.StartsWith("cfx-", StringComparison.Ordinal)) {
                var match = GeneratedNamespace.Match(id.Value);
                if (match.Success) aliases[id.Value] = CompactHex(match.Groups[1].Value) + id.Value.Substring(match.Length);
            }
            if (element == root) continue;
            switch (element.Name.LocalName) {
                case "a": hasLinks |= element.Attribute("href") != null; break;
                case "pattern": hasPatterns = true; break;
                case "clipPath": hasClips = true; break;
            }
            if ((string?)element.Attribute(Role) == "heatmap-cell") cells.Add(element);
        }
        RewriteReferences(root, aliases, true);
        // The forced-colours rules name the drawing's namespace in their scope and in the textures they paint with.
        if (root.Attribute("data-cfx-textures") is { } textures) {
            var scope = GeneratedNamespace.Match(textures.Value);
            if (scope.Success) {
                var shortened = CompactHex(scope.Groups[1].Value);
                foreach (var style in root.Elements().Where(element => element.Name.LocalName == "style")) style.Value = style.Value.Replace(scope.Value, shortened);
                textures.Value = textures.Value.Replace(scope.Value, shortened);
            }
        }
        root.SetAttributeValue("style", "display:block;width:100%;max-width:" + printWidth.ToString(CultureInfo.InvariantCulture) + "px;height:auto");
        foreach (var cell in cells) PromoteCellLink(cell);
        // An image role makes its descendants presentational; linked marks must remain exposed as links.
        if (hasLinks && (string?)root.Attribute("role") == "img") root.SetAttributeValue("role", "group");
        if (hasPatterns) DeduplicatePatterns(root);
        if (hasClips) RemoveUnneededClips(root);
        return root;
    }

    private static void PromoteCellLink(XElement cell) {
        using var children = cell.Elements().GetEnumerator();
        if (!children.MoveNext()) return;
        var link = children.Current;
        if (link.Name.LocalName != "a" || (string?)link.Attribute(Role) != "heatmap-cell-link" || children.MoveNext()) return;

        // The link's title supplies both its accessible name and its native hover tooltip.
        link.SetAttributeValue("tabindex", null);
        foreach (var attribute in cell.Attributes())
            if (!RedundantCellAttributes.Contains(attribute.Name)) link.SetAttributeValue(attribute.Name, attribute.Value);
        foreach (var shape in link.Descendants())
            if (shape.Name.LocalName == "rect" && (string?)shape.Attribute(Role) == "heatmap-cell-shape" && (string?)shape.Attribute("stroke") == "none")
                shape.Attribute("stroke-width")?.Remove();

        // Adding a parented XElement clones the entire subtree. Move the original with its title and paint intact.
        link.Remove();
        cell.ReplaceWith(link);
    }

    private static readonly Regex GeneratedNamespace = new(@"^cfx-scope-([0-9a-f]{24})[0-9a-f]{40}(?=-)", RegexOptions.CultureInvariant);
    private static readonly Regex UrlReference = new(@"url\(#([^)]*)\)", RegexOptions.CultureInvariant);
    private static string CompactHex(string hex) {
        var bytes = new byte[12];
        for (var i = 0; i < bytes.Length; i++) bytes[i] = byte.Parse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return "cfx-" + Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_');
    }
    private static void RewriteReferences(XElement root, Dictionary<string, string> aliases, bool renameIds) {
        if (aliases.Count == 0) return;
        foreach (var attribute in root.DescendantsAndSelf().Attributes()) {
            var value = attribute.Value;
            if (renameIds && attribute.Name.LocalName == "id" && aliases.TryGetValue(value, out var id)) value = id;
            else if (attribute.Name.LocalName == "href" && value.StartsWith("#", StringComparison.Ordinal) && aliases.TryGetValue(value.Substring(1), out var target)) value = "#" + target;
            else if (attribute.Name.LocalName == "aria-labelledby" || attribute.Name.LocalName == "aria-describedby")
                value = string.Join(" ", value.Split(' ').Select(token => aliases.TryGetValue(token, out var mapped) ? mapped : token));
            else if ((attribute.Name.LocalName == "fill" || attribute.Name.LocalName == "stroke" || attribute.Name.LocalName == "clip-path" || attribute.Name.LocalName == "mask" || attribute.Name.LocalName == "filter" || attribute.Name.LocalName == "style") && value.IndexOf("url(#", StringComparison.Ordinal) >= 0)
                value = UrlReference.Replace(value, match => aliases.TryGetValue(match.Groups[1].Value, out var mapped) ? "url(#" + mapped + ")" : match.Value);
            if (value != attribute.Value) attribute.Value = value;
        }
    }
    private static void DeduplicatePatterns(XElement root) {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pattern in root.Descendants().Where(e => e.Name.LocalName == "pattern").ToArray()) {
            var id = (string?)pattern.Attribute("id");
            if (id == null || pattern.Descendants().Any(e => e.Attribute("id") != null)) continue;
            var copy = new XElement(pattern); copy.Attribute("id")?.Remove();
            var key = copy.ToString(SaveOptions.DisableFormatting);
            if (!seen.TryGetValue(key, out var existing)) { seen.Add(key, id); continue; }
            aliases.Add(id, existing);
            var parent = pattern.Parent; pattern.Remove();
            if (parent != null && parent.Name.LocalName == "defs" && !parent.HasElements) parent.Remove();
        }
        RewriteReferences(root, aliases, false);
    }
    private static void RemoveUnneededClips(XElement root) {
        // One scan finds the clips and their candidate users; the rewrites below do not add or remove candidates.
        var clips = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var patternGroups = new List<XElement>();
        var clippedGroups = new List<XElement>();
        foreach (var element in root.Descendants()) {
            if (element.Attribute("clip-path") != null) {
                if (element.Attribute("data-cfx-pattern-kind") != null) patternGroups.Add(element);
                if (element.Name.LocalName == "g") clippedGroups.Add(element);
            }
            if (element.Name.LocalName == "clipPath" && element.Attribute("id") is { } clipId) clips.Add(clipId.Value, element);
        }
        foreach (var group in patternGroups) {
            var reference = (string)group.Attribute("clip-path")!;
            if (!reference.StartsWith("url(#", StringComparison.Ordinal) || !reference.EndsWith(")", StringComparison.Ordinal)
                || !clips.TryGetValue(reference.Substring(5, reference.Length - 6), out var clip)) continue;
            var shapes = group.Elements().Where(e => e.Name.LocalName != "defs").ToArray();
            var outline = clip.Elements().SingleOrDefault();
            if ((string?)clip.Attribute("clipPathUnits") == "userSpaceOnUse" && shapes.Length == 1 && shapes[0].Name.LocalName == "path"
                && (string?)shapes[0].Attribute("stroke") == "none" && outline?.Name.LocalName == "path"
                && outline.Attributes().All(attribute => attribute.Name.LocalName is "d" or "clip-rule")
                && (string?)outline.Attribute("d") == (string?)shapes[0].Attribute("d")) {
                var id = ((string)clip.Attribute("id")!).Replace("-clip-", "-p");
                outline.SetAttributeValue("id", id);
                shapes[0].ReplaceWith(new XElement(root.Name.Namespace + "use", new XAttribute("href", "#" + id), shapes[0].Attributes().Where(attribute => attribute.Name.LocalName != "d")));
                group.Attribute("data-cfx-pattern-kind")!.Remove();
                group.Attribute("data-cfx-pattern-spacing")?.Remove();
            }
        }
        foreach (var group in clippedGroups) {
            if (group.Parent == null || group.FirstAttribute != group.LastAttribute) continue;
            var clipRef = (string)group.Attribute("clip-path")!;
            if (!clipRef.StartsWith("url(#", StringComparison.Ordinal) || !clipRef.EndsWith(")", StringComparison.Ordinal)) continue;
            if (!clips.TryGetValue(clipRef.Substring(5, clipRef.Length - 6), out var clip)) continue;
            if (clip.Elements().Count() != 1 || group.Elements().Count() != 1) continue;
            var bounds = clip.Elements().First(); var rect = group.Elements().First();
            if ((string?)clip.Attribute("clipPathUnits") != "userSpaceOnUse" || bounds.Name.LocalName != "rect" || rect.Name.LocalName != "rect" || (string?)rect.Attribute("stroke") != "none") continue;
            if (Contains(bounds, rect)) {
                rect.Remove();
                group.ReplaceWith(rect);
            }
        }
        // Pattern tiles replace their clipped line scopes; retire the now-unreferenced outlines as well.
        var references = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in root.DescendantsAndSelf().Attributes()) {
            if (attribute.Value.IndexOf("url(#", StringComparison.Ordinal) >= 0)
                foreach (Match match in UrlReference.Matches(attribute.Value)) if (match.Groups[1].Length > 0) references.Add(match.Groups[1].Value);
            if (attribute.Name.LocalName == "href" && attribute.Value.StartsWith("#", StringComparison.Ordinal)) references.Add(attribute.Value.Substring(1));
        }
        foreach (var clip in clips.Where(pair => !references.Contains(pair.Key)).Select(pair => pair.Value)) {
            var parent = clip.Parent; clip.Remove();
            if (parent != null && parent.Name.LocalName == "defs" && !parent.HasElements) parent.Remove();
        }
        // userSpaceOnUse is SVG's default; every retained reference keeps the same coordinate system.
        foreach (var clip in clips.Values)
            if ((string?)clip.Attribute("clipPathUnits") == "userSpaceOnUse") clip.Attribute("clipPathUnits")!.Remove();
    }
    private static bool Contains(XElement outer, XElement inner) {
        double Number(XElement e, string name) => double.TryParse((string?)e.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;
        var x = Number(outer, "x"); var y = Number(outer, "y"); var w = Number(outer, "width"); var h = Number(outer, "height");
        var ix = Number(inner, "x"); var iy = Number(inner, "y"); var iw = Number(inner, "width"); var ih = Number(inner, "height");
        return ix >= x + 1 && iy >= y + 1 && ix + iw <= x + w - 1 && iy + ih <= y + h - 1;
    }
}
