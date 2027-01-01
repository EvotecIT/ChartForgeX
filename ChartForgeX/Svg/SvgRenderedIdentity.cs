using System;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Svg;

internal static class SvgRenderedIdentity {
    public static string CreateProvisionalId(string prefix, string idScope, params string[] identityParts) {
        var values = new string[identityParts.Length + 1];
        values[0] = idScope ?? string.Empty;
        Array.Copy(identityParts, 0, values, 1, identityParts.Length);
        return prefix + "-seed-" + StableHash(values);
    }

    public static string Bind(string svg, string provisionalId, string finalPrefix, string idScope, string separator = "-") {
        var finalId = CreateFinalId(svg, finalPrefix, idScope, separator);
        return RebindGeneratedId(svg, provisionalId, finalId);
    }

    public static string CreateFinalId(string svg, string finalPrefix, string idScope, string separator = "-") {
        // Ids hash the markup as it reads without colour variables, so typed paint tokens do not change them.
        var resolved = Themes.SvgPaint.Resolve(svg, null);
        return finalPrefix + separator + CanonicalHash(idScope ?? string.Empty, resolved);
    }

    // StableHash(idScope, markup.Replace("\r\n", "\n")) without building the replaced copy of the markup.
    private static string CanonicalHash(string idScope, string markup) {
        unchecked {
            var hash = 2166136261u;
            Add(ref hash, idScope);
            var lineEnds = 0;
            for (var i = 0; i + 1 < markup.Length; i++) {
                if (markup[i] == '\r' && markup[i + 1] == '\n') lineEnds++;
            }

            AddRaw(ref hash, (markup.Length - lineEnds).ToString(CultureInfo.InvariantCulture));
            AddRaw(ref hash, ":");
            for (var i = 0; i < markup.Length; i++) {
                var ch = markup[i];
                if (ch == '\r' && i + 1 < markup.Length && markup[i + 1] == '\n') continue;
                hash ^= ch;
                hash *= 16777619u;
            }

            AddRaw(ref hash, "|");
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }
    }

    public static string RebindGeneratedId(string svg, string oldId, string newId) {
        var match = svg.IndexOf(oldId, StringComparison.Ordinal);
        if (match < 0) return svg;

        var writer = new StringBuilder(svg.Length);
        var cursor = 0;
        while (match >= 0) {
            writer.Append(svg, cursor, match - cursor);
            writer.Append(IsGeneratedIdReference(svg, match, oldId.Length) ? newId : oldId);
            cursor = match + oldId.Length;
            match = svg.IndexOf(oldId, cursor, StringComparison.Ordinal);
        }

        writer.Append(svg, cursor, svg.Length - cursor);
        return writer.ToString();
    }

    private static bool IsGeneratedIdReference(string svg, int index, int idLength) {
        if (HasPrefix(svg, index, "id=\"") || HasPrefix(svg, index, "url(#") || HasPrefix(svg, index, "href=\"#")
            || HasPrefix(svg, index, SvgForcedColors.Scope + "=\"") || HasPrefix(svg, index, Rendering.VisualSceneSvgRenderer.TextureScope + "=\"")) return true;
        if (HasPrefix(svg, index, "#") && index + idLength < svg.Length && svg[index + idLength] == ' ') return true;
        if (IsMotionKeyframeReference(svg, index, idLength)) return true;

        var attributeStart = svg.LastIndexOf("aria-", index, StringComparison.Ordinal);
        if (attributeStart < 0) return false;
        var valueStart = svg.IndexOf("=\"", attributeStart, StringComparison.Ordinal);
        var valueEnd = valueStart < 0 ? -1 : svg.IndexOf('"', valueStart + 2);
        if (valueStart < 0 || valueStart >= index || valueEnd <= index) return false;
        var name = svg.Substring(attributeStart, valueStart - attributeStart);
        if (name != "aria-labelledby" && name != "aria-describedby") return false;
        // Generated child IDs can share a root prefix. Match that prefix only at
        // the start of an ID token; an already scoped token must not be rebound again.
        return index == valueStart + 2 || char.IsWhiteSpace(svg[index - 1]);
    }

    private static bool IsMotionKeyframeReference(string svg, int index, int idLength) {
        var suffixStart = index + idLength;
        if (suffixStart >= svg.Length || string.CompareOrdinal(svg, suffixStart, "-motion-", 0, 8) != 0) return false;
        return HasPrefix(svg, index, "@keyframes ") || HasPrefix(svg, index, "animation:");
    }

    private static bool HasPrefix(string value, int index, string prefix) {
        var prefixStart = index - prefix.Length;
        return prefixStart >= 0 && string.CompareOrdinal(value, prefixStart, prefix, 0, prefix.Length) == 0;
    }

    private static string StableHash(params string[] values) {
        unchecked {
            var hash = 2166136261u;
            foreach (var value in values) Add(ref hash, value);
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }
    }

    private static void Add(ref uint hash, string value) {
        AddRaw(ref hash, value.Length.ToString(CultureInfo.InvariantCulture));
        AddRaw(ref hash, ":");
        AddRaw(ref hash, value);
        AddRaw(ref hash, "|");
    }

    private static void AddRaw(ref uint hash, string value) {
        foreach (var ch in value) {
            hash ^= ch;
            hash *= 16777619u;
        }
    }
}
