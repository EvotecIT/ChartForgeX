using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Html;
using ChartForgeX.Topology;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Renders topology charts with the adapter-owned browser interaction runtime.
/// </summary>
public sealed partial class HtmlInteractiveTopologyRenderer {
    /// <summary>Localizes adapter controls independently from native topology facts and descriptions.</summary>
    public HtmlChartLocalization Localization { get; } = new HtmlChartLocalization();

    /// <summary>
    /// Gets or sets how the HTML supplies the drawing's text. Automatic uses the bundled faces of a complete page. Fragments and
    /// other fonts carry a copy in every topology, often about 1 MB each; Browser uses the fonts of the page and its reader and adds none. Region layouts always use the
    /// browser's fonts, and presentation callbacks keep their own SVG. Default: <see cref="HtmlChartTextPresentation.Automatic"/>.
    /// </summary>
    public HtmlChartTextPresentation TextPresentation { get; set; } = HtmlChartTextPresentation.Automatic;

    /// <summary>Gets or sets the WOFF2 file names and SHA-256 hex digests already supplied by the host of complete pages.</summary>
    /// <remarks>Only matching faces are omitted. See <see cref="ChartForgeX.Typography.ChartFontAssets.WebFontHashes"/>.</remarks>
    public IReadOnlyDictionary<string, string>? HostFontHashes { get; set; }

    private readonly TopologyHtmlRenderer _staticRenderer = new();

    /// <summary>Renders a self-contained interactive topology HTML fragment.</summary>
    public string RenderFragment(TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options = Prepare(options ?? chart.DefaultRenderOptions);
        return HtmlStrictStyles.Apply(_staticRenderer.RenderInteractiveFragment(chart, options, includeAssets: true, renderSvg: DefaultSvg(chart, options), htmlText: Localization.ForTopology(chart.Accessibility.Language)) + InteractionScriptTag(options), TopologyHtmlRenderer.Nonce(options));
    }

    // Region charts keep their responsive desktop, mobile and print variants; a supplied renderer would
    // collapse them into one producer-owned SVG. Other layouts write their text as TextPresentation asks.
    private Func<PreparedTopology, string>? DefaultSvg(TopologyChart chart, TopologyRenderOptions options) =>
        chart.LayoutMode == TopologyLayoutMode.Regions ? null
            : prepared => Text(prepared, TextPresentation, TopologyHtmlRenderer.AutoTheme(chart, options) != null);

    /// <summary>Renders interactive topology markup without CSS or JavaScript assets.</summary>
    public string RenderFragmentWithoutAssets(TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options = Prepare(options ?? chart.DefaultRenderOptions);
        return HtmlStrictStyles.Apply(_staticRenderer.RenderInteractiveFragment(chart, options, includeAssets: false, renderSvg: DefaultSvg(chart, options), htmlText: Localization.ForTopology(chart.Accessibility.Language)), TopologyHtmlRenderer.Nonce(options));
    }

    /// <summary>Renders a complete self-contained interactive topology HTML page.</summary>
    public string RenderPage(TopologyChart chart, TopologyRenderOptions? options = null) => RenderPage(chart, options, null);

    /// <summary>
    /// Renders a complete interactive topology HTML page. When <paramref name="externalAssets"/> is set, the interaction
    /// runtime is linked from its base path instead of inlined; write it once per bundle with
    /// <see cref="HtmlInteractiveAssetFiles.TopologyScript"/> using the same options. Page styles stay inline because they
    /// depend on the render options.
    /// </summary>
    /// <param name="chart">The topology to render.</param>
    /// <param name="options">Optional render options.</param>
    /// <param name="externalAssets">Optional shared asset references; null inlines the runtime.</param>
    /// <returns>A complete HTML document.</returns>
    public string RenderPage(TopologyChart chart, TopologyRenderOptions? options, HtmlAssetReferences? externalAssets) {
        return RenderPageCore(chart, options, externalAssets, null);
    }

    /// <summary>Renders a complete interactive page with producer-owned SVG over the adapter's prepared topology.</summary>
    /// <param name="chart">The topology whose metadata, scenarios and HTML controls are rendered.</param>
    /// <param name="renderSvg">Exports trusted SVG from the supplied detached topology, for example a script-free motion presentation.
    /// The callback runs once after interactive scenario and graph-control policies are applied. Retain the supplied geometry,
    /// topology metadata and SVG identity scope so browser controls target the same entities.</param>
    /// <param name="options">Optional topology and HTML render options; caller-owned options are not modified.</param>
    /// <param name="externalAssets">Optional shared interaction runtime references; null inlines the runtime.</param>
    /// <returns>A complete HTML document whose viewport uses the prepared presentation's logical width.</returns>
    public string RenderPresentationPage(TopologyChart chart, Func<PreparedTopology, string> renderSvg,
        TopologyRenderOptions? options = null, HtmlAssetReferences? externalAssets = null) {
        if (renderSvg == null) throw new ArgumentNullException(nameof(renderSvg));
        return RenderPageCore(chart, options, externalAssets, renderSvg);
    }

    /// <summary>Renders a self-contained interactive fragment with producer-owned SVG over the adapter's prepared topology.</summary>
    /// <param name="chart">The topology whose metadata, scenarios and HTML controls are rendered.</param>
    /// <param name="renderSvg">Exports trusted SVG from the supplied detached topology. Preserve its geometry, topology metadata
    /// and identity scope; the callback runs once after interactive scenario and graph-control policies are applied.</param>
    /// <param name="options">Optional topology and HTML render options; caller-owned options are not modified.</param>
    /// <returns>Interactive markup with inline CSS and JavaScript assets.</returns>
    public string RenderPresentationFragment(TopologyChart chart, Func<PreparedTopology, string> renderSvg,
        TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (renderSvg == null) throw new ArgumentNullException(nameof(renderSvg));
        options = Prepare(options ?? chart.DefaultRenderOptions);
        return HtmlStrictStyles.Apply(_staticRenderer.RenderInteractiveFragment(chart, options, includeAssets: true, renderSvg: renderSvg, htmlText: Localization.ForTopology(chart.Accessibility.Language)) + InteractionScriptTag(options), TopologyHtmlRenderer.Nonce(options));
    }

    /// <summary>Renders producer-owned topology SVG and interactive controls without CSS or JavaScript assets.</summary>
    /// <param name="chart">The topology whose metadata, scenarios and HTML controls are rendered.</param>
    /// <param name="renderSvg">Exports trusted SVG from the supplied detached topology. Preserve its geometry, topology metadata
    /// and identity scope; the callback runs once after interactive scenario and graph-control policies are applied.</param>
    /// <param name="options">Optional topology and HTML render options; caller-owned options are not modified.</param>
    /// <returns>Interactive markup that expects the embedding host to register topology HTML assets.</returns>
    public string RenderPresentationFragmentWithoutAssets(TopologyChart chart, Func<PreparedTopology, string> renderSvg,
        TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (renderSvg == null) throw new ArgumentNullException(nameof(renderSvg));
        options = Prepare(options ?? chart.DefaultRenderOptions);
        return HtmlStrictStyles.Apply(_staticRenderer.RenderInteractiveFragment(chart, options, includeAssets: false, renderSvg: renderSvg, htmlText: Localization.ForTopology(chart.Accessibility.Language)), TopologyHtmlRenderer.Nonce(options));
    }

    private string RenderPageCore(TopologyChart chart, TopologyRenderOptions? options, HtmlAssetReferences? externalAssets,
        Func<PreparedTopology, string>? renderSvg) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options = Prepare(options ?? chart.DefaultRenderOptions);
        var content = HtmlPageFonts.Share(_staticRenderer.RenderInteractiveFragment(chart, options, includeAssets: false, assetSource: "document",
            renderSvg: renderSvg ?? DefaultSvg(chart, options), htmlText: Localization.ForTopology(chart.Accessibility.Language)));
        // Controls take the theme's font. Only the scenario panel shows monospace text of its own, for steps with a payload.
        var monospace = HtmlPageFonts.UsesMonospace(content) || HtmlPageFonts.NamesMonospace(chart.ResolvedTheme.FontFamily)
            || chart.Scenarios.Any(scenario => scenario.Steps.Any(step => !string.IsNullOrEmpty(step.Payload)));
        var (page, pageStyle) = TopologyHtmlRenderer.PageTheme(chart, options, ChartForgeX.Typography.ChartFontAssets.StyleSheetForPage(HostFontHashes, monospace));
        var title = string.IsNullOrWhiteSpace(chart.Title) ? chart.Labels.UntitledTopology : chart.Title!;
        var writer = new HtmlMarkupWriter();
        writer.Doctype().Line()
            .StartElement("html").Attribute("lang", Localization.ResolveLanguage(chart.Accessibility.Language)).Attribute("dir", Localization.DirectionAttribute).EndStartElement().Line()
            .StartElement("head").EndStartElement().Line();
        HtmlChartRenderer.WriteDocumentHead(writer, title, pageStyle);
        writer.EndElement().Line()
            .StartElement("body").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, page?.Id)
            .Attribute(ChartForgeX.Themes.AutoThemeStyle.Attribute, page == null ? null : ChartForgeX.Themes.AutoThemeStyle.AttributeValue).EndStartElement().Line()
            .RawTrusted(content).Line()
            .RawTrusted(externalAssets == null ? InteractionScriptTag(options) : string.Empty);
        if (externalAssets != null) HtmlInteractiveAssetFiles.WriteScript(writer, externalAssets, HtmlInteractiveAssetFiles.TopologyScript(options), TopologyHtmlRenderer.Nonce(options));
        writer.Line()
            .EndElement().Line()
            .EndElement().Line();
        return HtmlStrictStyles.Apply(writer.Build(), TopologyHtmlRenderer.Nonce(options));
    }

    /// <summary>Builds the raw JavaScript runtime for host-level asset registration.</summary>
    public static string Script(TopologyRenderOptions? options = null) {
        options ??= new TopologyRenderOptions();
        var cssPrefix = TopologyHtmlRenderer.GetCssClassPrefix(options);
        return HtmlTopologyAssets.InteractionScript
            .Replace(".cfx-topology-wrapper", "." + cssPrefix + "-wrapper")
            .Replace(".cfx-topology-viewport", "." + cssPrefix + "-viewport")
            .Replace(".cfx-topology-controls", "." + cssPrefix + "-controls")
            .Replace(".cfx-topology-scenarios", "." + cssPrefix + "-scenarios")
            .Replace(".cfx-topology-scenario-panel", "." + cssPrefix + "-scenario-panel")
            .Replace(".cfx-topology-selection-panel", "." + cssPrefix + "-selection-panel")
            .Replace(".cfx-topology-force-controls", "." + cssPrefix + "-force-controls")
            .Replace("cfx-topology-html-", cssPrefix + "-html-");
    }

    internal static TopologyRenderOptions Prepare(TopologyRenderOptions? options) {
        return (options ?? new TopologyRenderOptions()).ForInteractiveHtmlRendering();
    }

    private static string InteractionScriptTag(TopologyRenderOptions options) {
        var nonce = TopologyHtmlRenderer.Nonce(options);
        return (nonce == null ? "<script>\n" : "<script nonce=\"" + System.Net.WebUtility.HtmlEncode(nonce) + "\">\n") + Script(options) + "\n</script>";
    }
}
