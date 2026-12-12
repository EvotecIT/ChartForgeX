using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// OfficeIMO.JavaScript's document writers and ChartForgeX adapter, shipped with this package so hosts can offer the
/// chart menu's Excel and PDF downloads. To enable them, publish <see cref="Files"/> with
/// <see cref="HtmlInteractiveAssetFiles.WriteTo"/> and reference the scripts in that order. Publishing the adapter
/// also writes the default Archivo PDF fonts and their license beside it.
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
    private static readonly Lazy<HtmlAssetFile> AdapterFile = new(() => new HtmlAssetFile(
        "officeimo-chartforgex-adapter", "js", Read("officeimo-chartforgex-adapter.min.js"),
        new[] { new HtmlBinaryAssetFile("archivo-ofl", "txt", "text/plain", ReadBytes(PdfFontLicenseResource)), PdfFontRegular, PdfFontBold }));
    private static readonly Lazy<string> LicenseText = new(() => Read("LICENSE"));
    private const string FontPrefix = "ChartForgeX.Interactivity.Html.Fonts.";
    private static readonly Lazy<HtmlBinaryAssetFile> RegularFontFile = new(() => new HtmlBinaryAssetFile("archivo-regular", "ttf", "font/ttf", ReadBytes(FontPrefix + "Archivo-Regular.ttf")));
    private static readonly Lazy<HtmlBinaryAssetFile> BoldFontFile = new(() => new HtmlBinaryAssetFile("archivo-bold", "ttf", "font/ttf", ReadBytes(FontPrefix + "Archivo-Bold.ttf")));
    private const string PdfFontLicenseResource = FontPrefix + "OFL-Archivo.txt";
    private static readonly Lazy<string> PdfFontLicenseText = new(() => new UTF8Encoding(false, true).GetString(ReadBytes(PdfFontLicenseResource)));

    private static readonly Lazy<HtmlAssetFile> LoaderFile = new(() =>
        new HtmlAssetFile("cfx-office-loader", "js", HtmlInteractiveAssets.FeatureScript("office-loader")));

    /// <summary>Gets the optional first-export loader. Reference only this script and publish it beside the two writers.</summary>
    public static HtmlAssetFile Loader => LoaderFile.Value;

    /// <summary>Returns the loader and the files it requests. Reference only the loader in the document.</summary>
    public static IReadOnlyList<HtmlAssetFile> OnDemandFiles() => new[] { Loader, Core, ChartForgeXAdapter };

    /// <summary>Gets OfficeIMO's document writers (<c>officeimo.min.js</c>). Load it before <see cref="ChartForgeXAdapter"/>.</summary>
    public static HtmlAssetFile Core => CoreFile.Value;

    /// <summary>Gets the ChartForgeX adapter (<c>officeimo-chartforgex-adapter.min.js</c>), which adds
    /// <c>OfficeIMO.exportChartForgeX</c>. Load <see cref="Core"/> first to provide the compatible modules it needs.</summary>
    public static HtmlAssetFile ChartForgeXAdapter => AdapterFile.Value;

    /// <summary>Gets OfficeIMO's MIT license notice, to keep beside the files wherever they are published.</summary>
    public static string License => LicenseText.Value;

    /// <summary>
    /// Gets the default static Archivo Regular face. The chart fetches it beside the adapter on the first PDF download
    /// and OfficeIMO embeds the glyphs it uses. Set <see cref="HtmlChartInteractionOptions.PdfFontUrl"/> to replace it.
    /// </summary>
    /// <remarks>
    /// A Latin subset (Basic Latin through Latin Extended Additional, punctuation and currency) of the Archivo face the
    /// SVG uses, built as a static instance because OfficeIMO embeds static TrueType fonts only. Licensed under the SIL
    /// Open Font License 1.1 (see <see cref="PdfFontLicense"/>).
    /// </remarks>
    public static HtmlBinaryAssetFile PdfFontRegular => RegularFontFile.Value;

    /// <summary>Gets the default static Archivo Bold face for bold PDF text, such as titles. A replacement family
    /// uses its own <see cref="HtmlChartInteractionOptions.PdfBoldFontUrl"/> or its regular face.</summary>
    public static HtmlBinaryAssetFile PdfFontBold => BoldFontFile.Value;

    /// <summary>Returns the default PDF fonts for hosts that serve the adapter with their own asset publisher.</summary>
    /// <returns><see cref="PdfFontRegular"/> followed by <see cref="PdfFontBold"/>. Serve both beside the adapter script.</returns>
    public static IReadOnlyList<HtmlBinaryAssetFile> PdfFonts() => new[] { PdfFontRegular, PdfFontBold };

    /// <summary>Gets the SIL Open Font License notice for the PDF fonts, to keep beside them wherever they are published.</summary>
    public static string PdfFontLicense => PdfFontLicenseText.Value;

    /// <summary>Returns both scripts in load order. <see cref="HtmlInteractiveAssetFiles.WriteTo"/> also publishes the
    /// adapter's default font files and their license.</summary>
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
