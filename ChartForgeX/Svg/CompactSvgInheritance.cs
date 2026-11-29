using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Svg;

/// <summary>
/// Writes the paint and text style that most marks of a group share once, on the group. Marks that differ keep their own, so
/// a drawing needs no stylesheet. The root stays untouched, because pages style their <c>svg</c> elements.
/// </summary>
internal static class CompactSvgInheritance {
    private const string TextStyle = "white-space:pre";
    // A width and a fill rule are read with the paint they belong to, so they come before it.
    private static readonly string[] Properties = { "stroke-width", "fill-rule", "fill", "stroke", "font-family", "font-size", "font-weight", "font-style", "style" };

    internal static void Apply(CompactSvgNode root) {
        foreach (var node in root.DescendantsAndSelf()) if (node["stroke"] == "none") node["stroke-width"] = null;
        var ink = Content(root);
        foreach (var property in Properties) foreach (var group in ink) Hoist(group, property);
    }

    // What the drawing paints, in one group below its title, description, styles and definitions.
    private static CompactSvgNode[] Content(CompactSvgNode root) {
        var content = root.Children.Where(child => child is CompactSvgNode node && !(node.Name is "title" or "desc" or "style" or "defs" or "metadata")).ToList();
        if (content.Count == 0) return Array.Empty<CompactSvgNode>();
        if (content.Count == 1) return new[] { (CompactSvgNode)content[0] };
        var position = root.Children.IndexOf(content[0]);
        // Text between the elements of a root is layout white space; anything else keeps the drawing as it is.
        if (root.Children.Any(child => child is string) || root.Children.Skip(position).Any(child => !content.Contains(child))) return content.Cast<CompactSvgNode>().ToArray();
        var group = CompactSvgNode.Group(content);
        root.Children.RemoveRange(position, root.Children.Count - position);
        root.Children.Add(group);
        return new[] { group };
    }

    private static void Hoist(CompactSvgNode node, string property) {
        if (!IsContainer(node) || node["class"] != null) return;
        foreach (var child in node.Elements()) Hoist(child, property);
        if (!node.Is("g") || node[property] != null || property == "style" && node["style"] != null) return;
        var carriers = new List<(CompactSvgNode Node, bool Own)>(); var unstroked = false;
        if (!Collect(node, property, own: true, carriers, ref unstroked)) return;
        foreach (var candidate in carriers.Where(carrier => carrier.Own).GroupBy(carrier => carrier.Node[property]!, StringComparer.Ordinal).OrderByDescending(group => group.Count())) {
            if (candidate.Count() < 2) return;
            // Custom properties resolve on the element that declares the paint. An inline host can
            // supply a value on a descendant, for example on a focused link without an authored class.
            if (candidate.Key.IndexOf("var(", StringComparison.Ordinal) >= 0) continue;
            if (unstroked && candidate.Key != "none" || property == "style" && !carriers.All(carrier => Declares(carrier.Node["style"]!, candidate.Key))) continue;
            foreach (var carrier in candidate) carrier.Node[property] = null;
            node[property] = candidate.Key;
            return;
        }
    }

    // False when something below takes the property from outside, so a value on the group would change it.
    private static bool Collect(CompactSvgNode node, string property, bool own, List<(CompactSvgNode, bool)> carriers, ref bool unstroked) {
        foreach (var child in node.Elements()) {
            // Authored classes can set local custom properties or override presentation attributes.
            if (child["class"] != null) return false;
            if (child[property] is { } value && (property != "style" || value.StartsWith(TextStyle, StringComparison.Ordinal))) {
                if (value.IndexOf("inherit", StringComparison.Ordinal) >= 0) return false;
                carriers.Add((child, own));
            } else if (IsContainer(child)) {
                // Pages style the type of their links, so text in a link keeps its own.
                if (!Collect(child, property, own && !(child.Is("a") && IsText(property)), carriers, ref unstroked)) return false;
            } else if (property == "stroke" && child.Name is ("text" or "use")) {
                unstroked = true;
            } else if (Reads(child, property)) return false;
        }
        return true;
    }

    private static bool Reads(CompactSvgNode node, string property) => node.Name switch {
        "title" or "desc" or "image" or "style" or "metadata" => false,
        "text" => property is "fill" || IsText(property),
        "rect" or "line" or "ellipse" or "circle" => property is "fill" or "stroke" || property == "stroke-width" && HasStroke(node),
        "path" => property is "fill" or "stroke" || property == "stroke-width" && HasStroke(node) || property == "fill-rule" && node["fill"] != "none",
        "use" => property is "fill" or "fill-rule" || IsText(property),
        _ => true
    };

    private static bool HasStroke(CompactSvgNode node) => node["stroke"] != "none";

    private static bool IsText(string property) => property is "font-family" or "font-size" or "font-weight" or "font-style" or "style";

    private static bool IsContainer(CompactSvgNode node) => node.Name is "g" or "a";

    private static bool Declares(string style, string shared) =>
        shared.Split(';').All(declaration => style.Split(';').Any(own => Name(own) == Name(declaration)));

    private static string Name(string declaration) => declaration.Split(':')[0];
}
