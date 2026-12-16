using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ChartForgeX.Svg;

/// <summary>
/// The repeated paints and text styles of a fragment's drawings as classes. A class is named by its declarations, so equal
/// classes mean the same on one page, in separate fragments and in a shared stylesheet.
/// </summary>
internal sealed class CompactSvgPaints {
    private const int MinimumUses = 3;
    // Presentation attributes with the same grammar as the CSS property. Text also moves its inline style.
    private static readonly string[] ShapeProperties = { "fill", "stroke", "stroke-width", "fill-rule" };
    private static readonly string[] TextProperties = { "font-family", "font-size", "font-weight", "font-style", "fill" };
    private readonly Dictionary<string, List<(CompactSvgNode Node, int Attributes)>> _uses = new(StringComparer.Ordinal);
    private readonly List<string> _order = new();

    internal void Collect(CompactSvgNode root) {
        var declarations = new StringBuilder();
        foreach (var node in root.DescendantsAndSelf()) {
            var text = node.Is("text");
            if (!text && node.Name is not ("rect" or "path" or "ellipse" or "line") || node["class"] != null) continue;
            int moved = 0;
            declarations.Clear();
            var properties = text ? TextProperties : ShapeProperties;
            for (int i = 0; i < properties.Length; i++) {
                var name = properties[i];
                if (node[name] is not { } value || !IsPlain(value)) continue;
                moved |= 1 << i;
                // A stroke that isn't drawn has no width.
                if (name == "stroke-width" && node["stroke"] == "none") continue;
                declarations.Append(name).Append(':').Append(value).Append(name is "font-size" or "stroke-width" ? "px;" : ";");
            }
            if (text && node["style"] is { } style && IsPlain(style.Replace(";", string.Empty))) {
                moved |= 1 << properties.Length;
                declarations.Append(style).Append(';');
            }
            if (moved == 0) continue;
            while (declarations.Length > 0 && declarations[declarations.Length - 1] == ';') declarations.Length--;
            var key = declarations.ToString();
            if (!_uses.TryGetValue(key, out var uses)) { _uses.Add(key, uses = new List<(CompactSvgNode, int)>()); _order.Add(key); }
            uses.Add((node, moved));
        }
    }

    /// <summary>Replaces the repeated paints with classes and returns their rules.</summary>
    internal string Apply() {
        var rules = new StringBuilder();
        foreach (var declarations in _order) {
            var uses = _uses[declarations];
            if (uses.Count < MinimumUses) continue;
            var name = ClassName(declarations);
            rules.Append('.').Append(name).Append('{').Append(declarations).Append('}');
            foreach (var (node, attributes) in uses) {
                var properties = node.Is("text") ? TextProperties : ShapeProperties;
                for (int i = 0; i < properties.Length; i++)
                    if ((attributes & (1 << i)) != 0) node[properties[i]] = null;
                if ((attributes & (1 << properties.Length)) != 0) node["style"] = null;
                node["class"] = name;
            }
        }
        return rules.ToString();
    }

    // References to a paint server stay attributes: a stylesheet file would resolve them against itself.
    // Anything that could end a declaration, a rule or the style element stays an attribute too.
    private static readonly char[] Reserved = new[] { ';', '{', '}', '<', '>', '\\', '/', '*', '@', '!', '&' };
    private static bool IsPlain(string value) =>
        value.IndexOf("url(", StringComparison.OrdinalIgnoreCase) < 0 && value.IndexOfAny(Reserved) < 0
        && Balanced(value);

    private static bool Balanced(string value) {
        var depth = 0; var quote = '\0';
        foreach (var c in value) {
            if (c < ' ') return false;
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
            else if (c == '(') depth++;
            else if (c == ')' && --depth < 0) return false;
        }
        return depth == 0 && quote == '\0';
    }

    private static string ClassName(string declarations) {
        const string alphabet = "abcdefghijklmnopqrstuvwxyz234567";
        using var hash = SHA256.Create();
        var bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(declarations));
        var name = new StringBuilder("cfx-p-");
        for (var i = 0; i < 8; i++) name.Append(alphabet[bytes[i] & 31]);
        return name.ToString();
    }
}
