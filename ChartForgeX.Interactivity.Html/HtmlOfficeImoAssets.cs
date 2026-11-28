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

    /// <summary>Gets OfficeIMO's document writers (<c>officeimo.min.js</c>). Load it before <see cref="ChartForgeXAdapter"/>.</summary>
    public static HtmlAssetFile Core => CoreFile.Value;

    /// <summary>Gets the ChartForgeX adapter (<c>officeimo-chartforgex-adapter.min.js</c>), which adds
    /// <c>OfficeIMO.exportChartForgeX</c>. Load <see cref="Core"/> first to provide the compatible modules it needs.</summary>
    public static HtmlAssetFile ChartForgeXAdapter => AdapterFile.Value;

    /// <summary>Gets OfficeIMO's MIT license notice, to keep beside the files wherever they are published.</summary>
    public static string License => LicenseText.Value;

    /// <summary>Returns both files in load order, for <see cref="HtmlInteractiveAssetFiles.WriteTo"/>.</summary>
    /// <returns><see cref="Core"/> followed by <see cref="ChartForgeXAdapter"/>.</returns>
    public static IReadOnlyList<HtmlAssetFile> Files() => new[] { Core, ChartForgeXAdapter };

    private static string Read(string name) {
        using var stream = typeof(HtmlOfficeImoAssets).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException("Embedded OfficeIMO asset was not found: " + name);
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        return reader.ReadToEnd();
    }
}
