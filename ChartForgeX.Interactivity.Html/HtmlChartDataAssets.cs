using System;
using System.Collections.Generic;
using System.Net;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// The scripts for chart width sets and charts drawn from data (<see cref="ChartForgeX.Html.HtmlWidthSetOptions"/>): the reader, which only
/// adds <c>CfxEnhance.data</c>, and the hover runtime, which adds <c>CfxEnhance.mount</c>. Both are fixed texts; nothing is written per chart.
/// </summary>
/// <remarks>
/// A page that only builds tables loads <see cref="ReaderScriptFile"/>. A page with hover values loads <see cref="Files"/>. The enhance
/// runtime (<see cref="HtmlEnhanceAssets"/>) isn't needed, and all of them can be on one page in any order. See <c>docs/enhance.md</c>.
/// </remarks>
public static class HtmlChartDataAssets {
    private static readonly Lazy<string> Reader = new(() => HtmlEnhanceAssets.Read("cfx-chart-data.js"));
    private static readonly Lazy<string> Hover = new(() => HtmlEnhanceAssets.Join(new[] { "cfx-shared.js", "cfx-chart-hover.js" }));
    private static readonly Lazy<string> Style = new(() => HtmlEnhanceAssets.Join(new[] { "cfx-states.css", "cfx-chart-hover.css" }));
    private static readonly Lazy<HtmlAssetFile> ReaderAsset = new(() => new HtmlAssetFile("cfx-chart-data", "js", ReaderScript));
    private static readonly Lazy<HtmlAssetFile> HoverAsset = new(() => new HtmlAssetFile("cfx-chart-hover", "js", HoverScript));
    private static readonly Lazy<HtmlAssetFile> StyleAsset = new(() => new HtmlAssetFile("cfx-chart-hover", "css", HoverStyleSheet));

    /// <summary>Gets the reader script, which adds <c>CfxEnhance.data(element)</c>.</summary>
    public static string ReaderScript => Reader.Value;

    /// <summary>Gets the hover script, which adds <c>CfxEnhance.mount(scope)</c> and <c>CfxEnhance.unmount(scope)</c>. It also needs the reader.</summary>
    public static string HoverScript => Hover.Value;

    /// <summary>Gets the hover stylesheet. The reader needs none.</summary>
    public static string HoverStyleSheet => Style.Value;

    /// <summary>Gets the reader script as a content-addressed shared file.</summary>
    public static HtmlAssetFile ReaderScriptFile => ReaderAsset.Value;

    /// <summary>Gets the hover script as a content-addressed shared file.</summary>
    public static HtmlAssetFile HoverScriptFile => HoverAsset.Value;

    /// <summary>Gets the hover stylesheet as a content-addressed shared file.</summary>
    public static HtmlAssetFile HoverStyleSheetFile => StyleAsset.Value;

    /// <summary>Returns the files a bundle writes with <see cref="HtmlInteractiveAssetFiles.WriteTo"/>, in load order.</summary>
    /// <param name="hover">Whether the pages also show hover values.</param>
    /// <returns>The reader, or the stylesheet, the reader and the hover script.</returns>
    public static IReadOnlyList<HtmlAssetFile> Files(bool hover = true) =>
        hover ? new[] { HoverStyleSheetFile, ReaderScriptFile, HoverScriptFile } : new[] { ReaderScriptFile };

    /// <summary>Returns the inline elements. Emit them once per document.</summary>
    /// <param name="nonce">An optional CSP nonce for every element.</param>
    /// <param name="hover">Whether the page also shows hover values.</param>
    /// <returns>HTML markup.</returns>
    public static string InlineMarkup(string? nonce = null, bool hover = true) {
        var attribute = HtmlEnhanceAssets.NonceAttribute(nonce);
        string Script(string text) => "<script" + attribute + ">" + text.Replace("</", "<\\/") + "</script>\n";
        return hover ? "<style" + attribute + ">" + HoverStyleSheet + "</style>\n" + Script(ReaderScript) + Script(HoverScript) : Script(ReaderScript);
    }

    /// <summary>Returns the elements that reference the shared files.</summary>
    /// <param name="assets">Where the bundle's asset files are served from.</param>
    /// <param name="nonce">An optional CSP nonce for the script elements.</param>
    /// <param name="hover">Whether the page also shows hover values.</param>
    /// <returns>HTML markup.</returns>
    public static string ReferenceMarkup(HtmlAssetReferences assets, string? nonce = null, bool hover = true) {
        if (assets == null) throw new ArgumentNullException(nameof(assets));
        string Integrity(HtmlAssetFile file) => assets.IncludeIntegrity ? " integrity=\"" + file.Integrity + "\" crossorigin=\"anonymous\"" : string.Empty;
        var markup = string.Empty;
        foreach (var file in Files(hover)) {
            var href = WebUtility.HtmlEncode(assets.Href(file));
            markup += file.ContentType == "text/css" ? "<link rel=\"stylesheet\" href=\"" + href + "\"" + Integrity(file) + ">\n"
                : "<script defer src=\"" + href + "\"" + Integrity(file) + HtmlEnhanceAssets.NonceAttribute(nonce) + "></script>\n";
        }
        return markup;
    }
}
