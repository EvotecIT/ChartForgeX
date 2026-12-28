using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChartForgeX.Typography;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Lets a complete page use one copy of each bundled face for its own text and for every drawing in it.</summary>
/// <remarks>Fragments and host-managed sections keep their own captured bytes, because their host page may not register the faces.</remarks>
internal static class HtmlPageFonts {
    private const string RootPrefix = "<template data-cfx-font-root=\"";
    private const string RecordEnd = "</template>";
    private const string MonospaceFamily = "JetBrains Mono";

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
        ChartFontAssets.StyleSheetForPage(hostFontHashes, UsesMonospace(content) || UsesMonospace(style));

    /// <summary>Whether a style or drawing uses the monospace face. A drawing's shared records name its faces, so a label may mention one.</summary>
    internal static bool UsesMonospace(string content) => content.IndexOf(RootPrefix, StringComparison.Ordinal) >= 0
        ? content.IndexOf(" data-cfx-font-family=\"" + MonospaceFamily + "\">", StringComparison.Ordinal) >= 0
        : content.IndexOf(MonospaceFamily, StringComparison.OrdinalIgnoreCase) >= 0;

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
