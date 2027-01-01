using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Svg;

/// <summary>
/// One static drawing without what only scripts read. It paints the same, keeps every link, tooltip and accessible name,
/// and drops interaction metadata, groups that draw nothing, repeated texts and identifiers nothing refers to.
/// </summary>
internal sealed class CompactSvgDrawing {
    private static readonly string[] Definitions = { "clipPath", "linearGradient", "radialGradient", "pattern", "filter", "mask" };
    // What a group may hand to its only child without changing the paint: the child takes them in the same order.
    private static readonly HashSet<string> Transferable = new(StringComparer.Ordinal) {
        "clip-path", "opacity", "transform", "role", "aria-label", "pointer-events", "style"
    };
    private readonly string _prefix;
    private readonly bool _explorable;
    private readonly bool _standalone;
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private Dictionary<string, string> _aliases = new(StringComparer.Ordinal);
    private Dictionary<string, string> _ids = new(StringComparer.Ordinal);

    private CompactSvgDrawing(CompactSvgNode root, string prefix, bool standalone = false) {
        Root = root; _prefix = prefix; _standalone = standalone;
        _explorable = root["role"] == "graphics-document";
    }

    internal CompactSvgNode Root { get; }
    /// <summary>The fonts and palettes of the drawing, for the fragment to write once.</summary>
    internal IReadOnlyList<string> StyleSheets { get; private set; } = Array.Empty<string>();

    /// <summary>The ID a definition of the original drawing has now, or null when nothing refers to it.</summary>
    internal string? FinalId(string id) => _ids.TryGetValue(_aliases.TryGetValue(id, out var canonical) ? canonical : id, out var name) ? name : null;

    internal static CompactSvgDrawing Create(string svg, string prefix) {
        var drawing = new CompactSvgDrawing(CompactSvgNode.Read(SvgMarkupParser.Parse(svg).Root), prefix);
        drawing.Run();
        return drawing;
    }

    /// <summary>The drawing as one standalone SVG, with its fonts in place and its paints as attributes.</summary>
    internal static string CreateStandalone(string svg, string prefix, bool visualBlock = false) {
        var drawing = new CompactSvgDrawing(CompactSvgNode.Read(SvgMarkupParser.Parse(svg).Root), prefix, standalone: true);
        var scope = visualBlock ? drawing.Root["id"] : null;
        drawing.Compact();
        // The block renderer scopes its stroke and text rules to the original root.
        if (scope != null) {
            drawing.Root["id"] = prefix;
            foreach (var style in drawing.Root.DescendantsAndSelf().Where(node => node.Is("style"))) {
                for (var index = 0; index < style.Children.Count; index++)
                    if (style.Children[index] is string css) style.Children[index] = css.Replace("#" + scope + " ", "#" + prefix + " ");
            }
        }
        CompactSvgLines.Merge(drawing.Root);
        CompactSvgInheritance.Apply(drawing.Root);
        return Markup(drawing.Root);
    }

    private void Run() {
        StyleSheets = Root.Elements().Where(IsSharedStyle).Select(node => node.Text).ToArray();
        Root.Children.RemoveAll(child => child is CompactSvgNode node && IsSharedStyle(node));
        Compact();
    }

    private void Compact() {
        ShareDefinitions();
        var references = References();
        foreach (var node in Root.DescendantsAndSelf()) {
            if (node["id"] is { } id && !references.Contains(id)) node["id"] = null;
            if (node != Root && Name(node) is { } name && HasInk(node)) _names.Add(name);
            if (node["transform"] is { } transform && transform.StartsWith("rotate(0 ", StringComparison.Ordinal) && transform.IndexOf(')') == transform.Length - 1) node["transform"] = null;
            if (node.Is("rect") && node["rx"] == "0" && node["ry"] == null) node["rx"] = null;
            if (node["clipPathUnits"] == "userSpaceOnUse") node["clipPathUnits"] = null;
            if (node.Is("text") && node["xml:space"] == "preserve" && CollapsesUnchanged(node.Text)) node["xml:space"] = null;
        }
        ShortenPaths(Root, UserUnitsArePixels(Root), Root.DescendantsAndSelf().Any(node => node.Is("style") && Dashes(node.Text)));
        DropRedundantPatternClips();
        for (var i = 0; i < Root.Children.Count; i++) if (Root.Children[i] is CompactSvgNode child) Simplify(child);
        Splice(Root);
        ShareClips(Root);
        DropUnreferencedDefinitions();
        ShortenIds();
    }

    // Definitions move to one place, and equal ones are written once. They are in user space, so the place doesn't matter.
    private void ShareDefinitions() {
        var shared = new Dictionary<string, string>(StringComparer.Ordinal);
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        var definitions = new List<object>();
        foreach (var node in Root.DescendantsAndSelf().ToArray()) {
            for (var i = node.Children.Count - 1; i >= 0; i--) {
                if (node.Children[i] is not CompactSvgNode child || !child.Is("defs")) continue;
                node.Children.RemoveAt(i);
                var insert = definitions.Count;
                foreach (var definition in child.Elements()) {
                    if (definition["id"] is { } id && Definitions.Contains(definition.Name)) {
                        definition["id"] = null;
                        var key = Markup(definition);
                        if (shared.TryGetValue(key, out var canonical)) { aliases[id] = canonical; continue; }
                        shared.Add(key, id);
                        definition["id"] = id;
                    }
                    definitions.Insert(insert++, definition);
                }
            }
        }
        if (definitions.Count > 0) {
            var position = Root.Children.FindIndex(child => child is CompactSvgNode node && !(node.Is("title") || node.Is("desc") || node.Is("style")));
            Root.Children.Insert(position < 0 ? Root.Children.Count : position, CompactSvgNode.Definitions(definitions));
        }
        _aliases = aliases;
        if (aliases.Count > 0) Rewrite(id => aliases.TryGetValue(id, out var canonical) ? canonical : id);
    }

    // Path data in user units that are CSS pixels is rounded to hundredths. Under a scale, in a tile or in a reused symbol, or
    // with an arc, it keeps every digit and loses only optional separators. A dashed stroke keeps every digit: a rounded or
    // straightened line has another length, which moves every later dash.
    private void ShortenPaths(CompactSvgNode node, bool round, bool dashed) {
        if (node != Root && node.Name is "pattern" or "marker" or "symbol" or "mask" or "svg"
            || node["transform"] is { } transform && !IsRigid(transform) || node["clipPathUnits"] == "objectBoundingBox") round = false;
        dashed |= node["stroke-dasharray"] is { } dashes && dashes != "none" || Dashes(node["style"]);
        if (node["d"] is { } data) node["d"] = (round && !dashed ? CompactSvgPathData.Shorten(data, node["marker-mid"] == null, Thinnable(node)) : null) ?? CompactPathData(data);
        foreach (var child in node.Elements()) ShortenPaths(child, round, dashed);
    }

    private static bool Dashes(string? css) => css != null && css.IndexOf("dasharray", StringComparison.OrdinalIgnoreCase) >= 0;

    // A plain line at least a pixel wide: no fill, dashes or markers, which a thinned run would change.
    private static bool Thinnable(CompactSvgNode path) =>
        path.Is("path") && path["fill"] == "none" && path["stroke"] is { } stroke && stroke != "none"
        && double.TryParse(path["stroke-width"], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && width >= 1
        && path["stroke-dasharray"] == null && path["marker-start"] == null && path["marker-mid"] == null && path["marker-end"] == null
        && path["stroke-linejoin"] is null or "round";

    // Translation and rotation keep a hundredth of a unit a hundredth of a pixel.
    private static bool IsRigid(string transform) =>
        transform.IndexOf("scale", StringComparison.Ordinal) < 0 && transform.IndexOf("matrix", StringComparison.Ordinal) < 0
        && transform.IndexOf("skew", StringComparison.Ordinal) < 0;

    // A drawing whose view box is drawn at its own size or smaller.
    private static bool UserUnitsArePixels(CompactSvgNode svg) {
        if (svg["viewBox"] is not { } box) return true;
        var parts = box.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 4
            && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var boxWidth)
            && double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var boxHeight)
            && double.TryParse(svg["width"], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && width <= boxWidth * 1.0001
            && double.TryParse(svg["height"], NumberStyles.Float, CultureInfo.InvariantCulture, out var height) && height <= boxHeight * 1.0001;
    }

    // A pattern tile fills exactly the outline that clips it; clipping once more would thin its edges.
    private void DropRedundantPatternClips() {
        var outlines = Root.DescendantsAndSelf().Where(node => node.Is("clipPath") && node["id"] != null)
            .ToDictionary(node => node["id"]!, node => node.OnlyContent, StringComparer.Ordinal);
        foreach (var group in Root.DescendantsAndSelf()) {
            if (!group.Is("g") || UrlReference(group["clip-path"]) is not { } clip || !outlines.TryGetValue(clip, out var outline)
                || outline == null || !outline.Is("path") || outline["d"] == null
                || group.OnlyContent is not { } path || !path.Is("path") || path["d"] != outline["d"] || UrlReference(path["fill"]) == null || path["stroke"] != "none") continue;
            // Matching path data can enclose different areas when rings have the same winding.
            if (_standalone && (path["fill-rule"] ?? "nonzero") != (outline["clip-rule"] ?? "nonzero")) continue;
            group["clip-path"] = null;
        }
    }

    private void Simplify(CompactSvgNode node) {
        if (node.Is("defs") || node.Is("style") || node.Is("title") || node.Is("desc") || node.Is("text")) return;
        foreach (var child in node.Elements().ToArray()) Simplify(child);
        Splice(node);
        NameOnce(node);
        if (node.Is("g")) { HoistClip(node); while (MergeIntoOnlyChild(node)) { } }
    }

    // Removes children that draw nothing and opens groups that carry nothing.
    private void Splice(CompactSvgNode node) {
        for (var i = 0; i < node.Children.Count; i++) {
            if (node.Children[i] is not CompactSvgNode child || !child.Is("g")) continue;
            if (!child.HasContent) {
                // A mark without ink still carries its name, unless a drawn mark has the same one.
                if (child["id"] != null || Name(child) is { } name && (_explorable || !_names.Contains(name))) continue;
                node.Children.RemoveAt(i--);
            } else if (child.Attributes.Count == 0 && (child.Title == null || child.TitleText == node.TitleText)) {
                var content = child.Children.Where(item => item is not CompactSvgNode title || !title.Is("title")).ToArray();
                node.Children.RemoveAt(i);
                node.Children.InsertRange(i, content);
                i += content.Length - 1;
            }
        }
    }

    // A tooltip that says the same as the label also names the mark, so the text is written once.
    private static void NameOnce(CompactSvgNode node) {
        if (node["aria-label"] is not { } label) return;
        var named = node;
        while (named.Title == null) {
            if (named.OnlyContent is not { } only || !(only.Is("g") || only.Is("a") || only.IsShape) || named != node && only["aria-label"] != null) return;
            named = only;
        }
        if (named.TitleText != label) return;
        node["aria-label"] = null;
        if (named == node) return;
        // A link names itself; another mark takes its tooltip up to the element that carries its role.
        if (named.Is("a")) { node["role"] = null; return; }
        var title = named.Title!;
        named.Children.Remove(title);
        node.Children.Insert(0, title);
    }

    private bool MergeIntoOnlyChild(CompactSvgNode group) {
        if (group.OnlyContent is not { } child || child["id"] != null || group["id"] != null) return false;
        if (!child.Is("g") && !child.IsShape) return false;
        if (group.Title != null && child.Title != null && group.TitleText != child.TitleText) return false;
        foreach (var attribute in group.Attributes)
            if (!Transferable.Contains(attribute.Key) || child[attribute.Key] != null) return false;
        if (child["filter"] != null || child["mask"] != null || child["transform"] != null && (group["clip-path"] != null || group["transform"] != null)) return false;
        if (group["role"] != null && child["aria-label"] != null || child["role"] != null && group["aria-label"] != null) return false;
        group.Absorb(child);
        return group.Is("g");
    }

    // When everything in a group is clipped alike, the group clips.
    private static void HoistClip(CompactSvgNode group) {
        if (group["clip-path"] != null || group["transform"] != null || group["filter"] != null || group["mask"] != null) return;
        string? clip = null; var count = 0;
        foreach (var child in group.Elements()) {
            if (child.Is("title")) continue;
            if (child["clip-path"] is not { } own || clip != null && own != clip || child["transform"] != null || HasLink(child)) return;
            clip = own; count++;
        }
        if (count < 2) return;
        foreach (var child in group.Elements()) if (!child.Is("title")) child["clip-path"] = null;
        group["clip-path"] = clip;
    }

    // Neighbours with the same clip share one clipped group. Links stay outside, so their focus ring isn't clipped.
    private static void ShareClips(CompactSvgNode node) {
        foreach (var child in node.Elements()) ShareClips(child);
        for (var i = 0; i < node.Children.Count; i++) {
            if (Clip(node.Children[i]) is not { } clip) continue;
            var end = i + 1;
            while (end < node.Children.Count && Clip(node.Children[end]) == clip) end++;
            if (end - i < 2) continue;
            var group = CompactSvgNode.Group("clip-path", clip);
            for (var item = i; item < end; item++) {
                var member = (CompactSvgNode)node.Children[item];
                member["clip-path"] = null;
                if (member.Is("g") && member.Attributes.Count == 0 && member.Title == null) group.Children.AddRange(member.Children);
                else group.Children.Add(member);
            }
            node.Children.RemoveRange(i, end - i);
            node.Children.Insert(i, group);
        }
        static string? Clip(object item) => item is CompactSvgNode node && node["transform"] == null && node["id"] == null && !HasLink(node) ? node["clip-path"] : null;
    }

    private void DropUnreferencedDefinitions() {
        while (true) {
            var references = References(); var removed = 0;
            foreach (var defs in Root.Elements().Where(node => node.Is("defs")))
                removed += defs.Children.RemoveAll(child => child is CompactSvgNode node && Definitions.Contains(node.Name) && (node["id"] == null || !references.Contains(node["id"]!)));
            if (removed == 0) break;
        }
        Root.Children.RemoveAll(child => child is CompactSvgNode node && node.Is("defs") && node.Children.Count == 0);
    }

    private void ShortenIds() {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var node in Root.DescendantsAndSelf()) {
            if (node["id"] is not { } id) continue;
            names[id] = node.Is("title") ? _prefix + "-title" : node.Is("desc") ? _prefix + "-description" : _prefix + "-" + names.Count.ToString(CultureInfo.InvariantCulture);
            node["id"] = names[id];
        }
        _ids = names;
        Rewrite(id => names.TryGetValue(id, out var name) ? name : id);
    }

    private HashSet<string> References() {
        var references = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in Root.DescendantsAndSelf())
            foreach (var attribute in node.Attributes) ForReferences(node, attribute.Key, attribute.Value, id => { references.Add(id); return id; });
        return references;
    }

    private void Rewrite(Func<string, string> map) {
        foreach (var node in Root.DescendantsAndSelf())
            foreach (var attribute in node.Attributes.ToArray()) {
                var value = ForReferences(node, attribute.Key, attribute.Value, map);
                if (value != attribute.Value) node[attribute.Key] = value;
            }
    }

    // Only the SVG resource attributes and ARIA ID lists contain generated references.
    // Railroad rule links are local. Other anchor destinations and labels belong to the caller.
    private static string ForReferences(CompactSvgNode node, string name, string value, Func<string, string> map) {
        if (name is "aria-labelledby" or "aria-describedby") return string.Join(" ", value.Split(' ').Select(map));
        if (name is "href" or "xlink:href")
            return (!node.Is("a") || node.LocalReference) && value.Length > 1 && value[0] == '#' ? "#" + map(value.Substring(1)) : value;
        if (name is "fill" or "stroke" or "clip-path" or "filter" or "mask" && UrlReference(value) is { } id) {
            var replacement = map(id);
            if (replacement != id) return "url(#" + replacement + ")";
        }
        return value;
    }

    private static string? UrlReference(string? value) =>
        value != null && value.StartsWith("url(#", StringComparison.Ordinal) && value.EndsWith(")", StringComparison.Ordinal) ? value.Substring(5, value.Length - 6) : null;

    private static string? Name(CompactSvgNode node) => node["aria-label"] ?? node.TitleText;

    private static bool HasInk(CompactSvgNode node) => node.DescendantsAndSelf().Any(item => item.Name is not ("g" or "title" or "desc"));

    // The rules name families and palettes, never elements of one drawing.
    private static bool IsSharedStyle(CompactSvgNode node) => node.Is("style") && node.Text.IndexOf('<') < 0;

    private static bool HasLink(CompactSvgNode node) => node.DescendantsAndSelf().Any(item => item.Is("a"));

    private static string Markup(CompactSvgNode node) {
        var writer = new SvgMarkupWriter(256);
        node.Write(writer);
        return writer.Build();
    }

    private static bool CollapsesUnchanged(string text) {
        if (text.Length == 0 || text[0] == ' ' || text[text.Length - 1] == ' ') return text.Length == 0;
        for (var i = 0; i < text.Length; i++) if (text[i] < ' ' || text[i] == ' ' && text[i + 1] == ' ') return false;
        return true;
    }

    // "M 1 2 L 3 4 L 5 6" to "M1 2L3 4 5 6": the same commands without the optional spaces and repeated letters.
    internal static string CompactPathData(string data) {
        var result = new System.Text.StringBuilder(data.Length);
        var command = '\0'; var first = true;
        foreach (var token in data.Split(' ')) {
            if (token.Length == 0) continue;
            if (token.Length == 1 && (token[0] >= 'A' && token[0] <= 'Z' || token[0] >= 'a' && token[0] <= 'z')) {
                // A repeated moveto would become a lineto.
                if (token[0] == command && (command == 'L' || command == 'C')) continue;
                command = token[0]; first = true; result.Append(command);
                continue;
            }
            if (!first) result.Append(' ');
            result.Append(token); first = false;
        }
        return result.ToString();
    }
}
