using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChartForgeX.Typography;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Lets a complete page use one copy of each bundled face for its own text and for every drawing in it.</summary>
/// <remarks>Fragments and host-managed sections keep their own captured bytes, because their host page may not register the faces.</remarks>
internal static class HtmlPageFonts {
    private const string RootPrefix = "<template data-cfx-font-root=\"";
    private const string RecordEnd = "</template>";
    private const string MonospaceFamily = "JetBrains Mono";
    // A shared font record, a drawing's font attribute, a CSS declaration or a control's font variable. Label text that only mentions the font doesn't match.
    // A quote opens a family name only at the start of a CSS value; anywhere else it ends the HTML attribute.
    private static readonly Regex MonospaceUse = new Regex("(?:font-family|-font)(?:=\"[^\"<>]*|:(?:[^\"<>{}]|(?<=[:,(\\s])\"[^\"<>{}]*\")*(?:(?<=[:,(\\s])\")?)" + MonospaceFamily,
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Replaces captured copies of the bundled faces with references to the faces the page registers.</summary>
    internal static string Share(string html) {
        if (html.IndexOf(RootPrefix, StringComparison.Ordinal) < 0) return html;
        foreach (var (family, font) in ChartFontAssets.PageFaces()) {
            var identity = RootPrefix + font.CapturedByteIdentity + "\" data-cfx-font-byte-length=\""
                + font.CapturedByteLength.ToString(CultureInfo.InvariantCulture) + "\"";
            html = Share(html, identity + ">", identity + " data-cfx-font-family=\"" + family + "\">" + RecordEnd);
        }
        return html;
    }

    /// <summary>Gets the faces the page's drawings and its own style need and the host doesn't already supply.</summary>
    internal static string StyleSheet(string content, string style, IReadOnlyDictionary<string, string>? hostFontHashes) =>
        ChartFontAssets.StyleSheetForPage(hostFontHashes, UsesMonospace(content) || NamesMonospace(style));

    /// <summary>Whether page content uses the monospace face, through captured records or browser text.</summary>
    internal static bool UsesMonospace(string content) => MonospaceUse.IsMatch(content);

    /// <summary>Whether a font stack or page style names the monospace face.</summary>
    internal static bool NamesMonospace(string style) => style.IndexOf(MonospaceFamily, StringComparison.OrdinalIgnoreCase) >= 0;

    private static string Share(string html, string start, string reference) {
        var offset = html.IndexOf(start, StringComparison.Ordinal);
        if (offset < 0) return html;
        var shared = new StringBuilder();
        var cursor = 0;
        for (; offset >= 0; offset = html.IndexOf(start, cursor, StringComparison.Ordinal)) {
            shared.Append(html, cursor, offset - cursor).Append(reference);
            cursor = html.IndexOf(RecordEnd, offset, StringComparison.Ordinal) + RecordEnd.Length;
        }
        return shared.Append(html, cursor, html.Length - cursor).ToString();
    }
}
