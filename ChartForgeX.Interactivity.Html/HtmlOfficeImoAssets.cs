using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// OfficeIMO.JavaScript's document writers and ChartForgeX adapter, shipped with this package so hosts can offer the
/// chart menu's Excel and PDF downloads offline. Nothing loads them by default: a host that wants the downloads
/// writes <see cref="Files"/> beside its pages and references them with script elements, in that order.
/// </summary>
/// <remarks>
/// The files are unmodified OfficeIMO bundles under the MIT license (see <see cref="License"/>). Their names carry a
/// content hash, and <see cref="HtmlAssetFile.Integrity"/> gives the <c>sha384</c> value for an <c>integrity</c>
/// attribute or a hash-based policy. Neither file evaluates strings as code or writes inline styles, so pages served
/// with <c>script-src 'self'; style-src 'self'</c> can load them.
/// </remarks>
public static class HtmlOfficeImoAssets {
    private const string ResourcePrefix = "ChartForgeX.Interactivity.Html.ThirdParty.OfficeIMO.";
    private static readonly Lazy<HtmlAssetFile> CoreFile = new(() => new HtmlAssetFile("officeimo", "js", Read("officeimo.min.js")));
    private static readonly Lazy<HtmlAssetFile> AdapterFile = new(() => new HtmlAssetFile("officeimo-chartforgex-adapter", "js", Read("officeimo-chartforgex-adapter.min.js")));
    private static readonly Lazy<string> LicenseText = new(() => Read("LICENSE"));
    private const string FontPrefix = "ChartForgeX.Interactivity.Html.Fonts.";
    private static readonly Lazy<HtmlBinaryAssetFile> RegularFontFile = new(() => new HtmlBinaryAssetFile("archivo-regular", "ttf", "font/ttf", ReadBytes(FontPrefix + "Archivo-Regular.ttf")));
    private static readonly Lazy<HtmlBinaryAssetFile> BoldFontFile = new(() => new HtmlBinaryAssetFile("archivo-bold", "ttf", "font/ttf", ReadBytes(FontPrefix + "Archivo-Bold.ttf")));
    private static readonly Lazy<string> PdfFontLicenseText = new(() => new UTF8Encoding(false, true).GetString(ReadBytes(FontPrefix + "OFL-Archivo.txt")));

    /// <summary>Gets OfficeIMO's document writers (<c>officeimo.min.js</c>). Load it before <see cref="ChartForgeXAdapter"/>.</summary>
    public static HtmlAssetFile Core => CoreFile.Value;

    /// <summary>Gets the ChartForgeX adapter (<c>officeimo-chartforgex-adapter.min.js</c>), which adds
    /// <c>OfficeIMO.exportChartForgeX</c>. Load <see cref="Core"/> first to provide the compatible modules it needs.</summary>
    public static HtmlAssetFile ChartForgeXAdapter => AdapterFile.Value;

    /// <summary>Gets OfficeIMO's MIT license notice, to keep beside the files wherever they are published.</summary>
    public static string License => LicenseText.Value;

    /// <summary>
    /// Gets the static Archivo Regular face for PDF text outside Windows-1252, such as Polish, Czech or Romanian labels.
    /// It is opt-in: serve it on the page's origin and point the chart at it with
    /// <see cref="HtmlChartInteractionOptions.PdfFontUrl"/> (or a <c>data-cfx-pdf-font</c> attribute on the chart or any
    /// ancestor). The chart fetches it once, on the first PDF download, and OfficeIMO embeds only the glyphs it uses.
    /// </summary>
    /// <remarks>
    /// A Latin subset (Basic Latin through Latin Extended Additional, punctuation and currency) of the Archivo face the
    /// SVG uses, built as a static instance because OfficeIMO embeds static TrueType fonts only. Licensed under the SIL
    /// Open Font License 1.1 (see <see cref="PdfFontLicense"/>).
    /// </remarks>
    public static HtmlBinaryAssetFile PdfFontRegular => RegularFontFile.Value;

    /// <summary>Gets the static Archivo Bold face that PDF exports use for bold chart text, such as titles. Serve it beside
    /// <see cref="PdfFontRegular"/> and set <see cref="HtmlChartInteractionOptions.PdfBoldFontUrl"/>
    /// (<c>data-cfx-pdf-font-bold</c>). Without it, bold text uses the regular face.</summary>
    public static HtmlBinaryAssetFile PdfFontBold => BoldFontFile.Value;

    /// <summary>Returns both PDF fonts: <see cref="PdfFontRegular"/> followed by <see cref="PdfFontBold"/>.</summary>
    /// <returns>The font files to serve beside the page.</returns>
    public static IReadOnlyList<HtmlBinaryAssetFile> PdfFonts() => new[] { PdfFontRegular, PdfFontBold };

    /// <summary>Gets the SIL Open Font License notice for the PDF fonts, to keep beside them wherever they are published.</summary>
    public static string PdfFontLicense => PdfFontLicenseText.Value;

    /// <summary>Returns both files in load order, for <see cref="HtmlInteractiveAssetFiles.WriteTo"/>.</summary>
    /// <returns><see cref="Core"/> followed by <see cref="ChartForgeXAdapter"/>.</returns>
    public static IReadOnlyList<HtmlAssetFile> Files() => new[] { Core, ChartForgeXAdapter };

    private static byte[] ReadBytes(string resource) {
        using var stream = typeof(HtmlOfficeImoAssets).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("Embedded PDF font asset was not found: " + resource);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string Read(string name) {
        using var stream = typeof(HtmlOfficeImoAssets).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException("Embedded OfficeIMO asset was not found: " + name);
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        return reader.ReadToEnd();
    }
}
