using System;
using System.Collections.Generic;
using ChartForgeX.Themes;
using System.Globalization;
using System.Linq;
using ChartForgeX.Html;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

/// <summary>
/// Renders topology charts into simple HTML wrappers with inline SVG.
/// </summary>
public sealed partial class TopologyHtmlRenderer {
    private const string DefaultCssClassPrefix = "cfx-topology";

    /// <summary>
    /// Renders an embeddable HTML fragment.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="options">Optional render options.</param>
    /// <returns>An HTML fragment.</returns>
    public string RenderFragment(TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options ??= chart.DefaultRenderOptions;
        EnsureStatic(options);
        return HtmlStrictStyles.Apply(RenderFragmentCore(chart, options, includeAssets: true, assetSource: "inline"), Nonce(options));
    }

    /// <summary>
    /// Renders an embeddable HTML fragment without renderer-owned stylesheet or script assets.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="options">Optional render options.</param>
    /// <returns>An HTML fragment that expects the caller to register topology HTML assets.</returns>
    public string RenderFragmentWithoutAssets(TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options ??= chart.DefaultRenderOptions;
        EnsureStatic(options);
        return HtmlStrictStyles.Apply(RenderFragmentCore(chart, options, includeAssets: false, assetSource: "host"), Nonce(options));
    }

    internal string RenderInteractiveFragment(TopologyChart chart, TopologyRenderOptions options, bool includeAssets,
        string? assetSource = null, Func<PreparedTopology, string>? renderSvg = null, TopologyHtmlText? htmlText = null) {
        return RenderFragmentCore(chart, options, includeAssets, assetSource ?? (includeAssets ? "inline" : "host"), renderSvg: renderSvg, htmlText: htmlText);
    }

    private string RenderFragmentCore(TopologyChart chart, TopologyRenderOptions? options, bool includeAssets, string assetSource,
        string? preparedSvg = null, double? preparedWidth = null, Func<PreparedTopology, string>? renderSvg = null, TopologyHtmlText? htmlText = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var resolvedOptions = chart.ResolveRenderOptions(options);
        var narrow = resolvedOptions.Html.NarrowLayoutDirection;
        if (narrow is { } direction && direction != AuthoredDirection(chart, resolvedOptions) && chart.LayoutMode != TopologyLayoutMode.Regions && preparedSvg == null) {
            return RenderAdaptiveFragment(chart, options, direction, includeAssets, assetSource, renderSvg, htmlText);
        }
        return RenderSingleFragment(chart, options, includeAssets, assetSource, preparedSvg, preparedWidth, renderSvg, htmlText);
    }

    // Two drawings of one chart: the authored direction and the narrow one. The stylesheet shows the narrow drawing only in
    // containers up to 640 pixels wide; each keeps its own controls and id scope, so both bind and neither clashes. The narrow
    // drawing names its scenario state in the address with the authored drawing's key, so a link from either restores on both.
    private string RenderAdaptiveFragment(TopologyChart chart, TopologyRenderOptions? options, TopologyLayoutDirection direction, bool includeAssets,
        string assetSource, Func<PreparedTopology, string>? renderSvg, TopologyHtmlText? htmlText) {
        var resolved = chart.ResolveRenderOptions(options);
        var wide = resolved.CloneForRendering();
        wide.Html.NarrowLayoutDirection = null;
        var tall = resolved.CloneForRendering();
        tall.Html.NarrowLayoutDirection = null;
        tall.IdScope = (resolved.IdScope ?? chart.Id ?? "topology") + "-narrow";
        string wideMarkup = RenderSingleFragment(chart, wide, includeAssets, assetSource, null, null, renderSvg, htmlText);
        // The narrow drawing comes from a detached copy, so the caller's chart never changes and concurrent renders of it
        // always see the authored direction and viewport.
        var copy = TopologyLayoutEngine.Clone(chart);
        var authored = AuthoredDirection(chart, resolved);
        copy.LayoutDirection = direction;
        // A horizontal flow turned vertical needs the viewport turned with it.
        if (Horizontal(authored) != Horizontal(direction)) copy.Viewport = new TopologyViewport(chart.Viewport.Height, chart.Viewport.Width, chart.Viewport.Padding);
        if (!Horizontal(direction) && chart.LayoutMode == TopologyLayoutMode.Layered) {
            // A phone shows the vertical drawing at about its own width, so it is laid out at that width and grows downward
            // to fit its content. Fitting a wider drawing into the phone would shrink every label with it.
            // Ranks have to wrap for that, whatever the authored drawing does with a wide page.
            copy.Viewport = new TopologyViewport(NarrowDrawingWidth(chart, resolved), copy.Viewport.Height, copy.Viewport.Padding);
            copy.RankPlacement = TopologyRankPlacement.Wrapped;
            tall.FitContentToViewport = false;
        }
        // A hierarchy view's own direction would otherwise be applied over the narrow one.
        if (tall.HierarchyView is { } view) tall.HierarchyView = new TopologyHierarchyView(view.CollapsedNodeIds, view.NodeOrder, direction);
        var scenarioUrlKey = PlacementKey(wide, PlacementId(chart, wide));
        string tallMarkup = RenderSingleFragment(copy, tall, includeAssets: false, assetSource, null, null, renderSvg, htmlText, scenarioUrlKey);
        var prefix = CssClassPrefix(resolved);
        return "<div class=\"" + prefix + "-adaptive\">"
            + "<div data-cfx-layout-variant=\"wide\">" + wideMarkup + "</div>"
            + "<div data-cfx-layout-variant=\"narrow\">" + tallMarkup + "</div></div>";
    }

    // Laid out at this width, the vertical drawing keeps its text at nearly its own size on the narrowest common phones.
    internal const double NarrowDrawingTargetWidth = 360;

    // The narrow width, widened for the widest card the drawing shows (after its view and display mode) so a card never
    // has to shrink to fit, and never wider than the authored drawing.
    internal static double NarrowDrawingWidth(TopologyChart authored, TopologyRenderOptions options) {
        var probe = options.CloneForRendering();
        var shown = TopologyLayoutEngine.Prepare(authored, probe.View, probe);
        var widest = shown.Nodes.Where(node => EffectiveNodeDisplayMode(node, probe) != TopologyNodeDisplayMode.Hidden)
            .Select(node => node.Width).DefaultIfEmpty(0).Max() + Math.Max(24, authored.Viewport.Padding) * 2;
        return Math.Min(authored.Viewport.Width, Math.Max(NarrowDrawingTargetWidth, widest));
    }

    // The direction the authored drawing is laid out in: a hierarchy view's own direction wins over the chart's.
    private static TopologyLayoutDirection AuthoredDirection(TopologyChart chart, TopologyRenderOptions options) =>
        options.HierarchyView?.LayoutDirection ?? chart.LayoutDirection;

    private static bool Horizontal(TopologyLayoutDirection direction) =>
        direction == TopologyLayoutDirection.LeftToRight || direction == TopologyLayoutDirection.RightToLeft;

    private string RenderSingleFragment(TopologyChart chart, TopologyRenderOptions? options, bool includeAssets, string assetSource,
        string? preparedSvg, double? preparedWidth, Func<PreparedTopology, string>? renderSvg, TopologyHtmlText? htmlText,
        string? scenarioUrlKey = null) {
        var messages = htmlText ?? new TopologyHtmlText();
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options = chart.ResolveRenderOptions(options).CloneForRendering();
        // Auto follows the viewer: the clone paints with the scoped Auto properties; a host's own colour variables win.
        var auto = AutoTheme(chart, options);
        // Self-contained fragments and pages carry the scoped stylesheet; asset-free host fragments leave it to AutoThemeStyleSheet.
        var writeAutoStyle = includeAssets || assetSource == "document";
        if (auto != null) {
            options.SvgColorVariables = auto.Variables;
            if (preparedSvg != null) preparedSvg = auto.Variables.Apply(preparedSvg);
        }
        if (chart.LayoutMode == TopologyLayoutMode.Regions) return RenderRegionFragment(chart, options, includeAssets, preparedSvg, preparedWidth, renderSvg, auto, writeAutoStyle);
        var id = PlacementId(chart, options);
        var theme = new TopologyPaint(chart.Theme, chart.ThemeMode, options.SvgColorVariables);
        var cssPrefix = CssClassPrefix(options);
        var wrapperClass = cssPrefix + "-wrapper";
        var viewportClass = cssPrefix + "-viewport";
        var controlsClass = cssPrefix + "-controls";
        var scenariosClass = cssPrefix + "-scenarios";
        var scenarioPanelClass = cssPrefix + "-scenario-panel";
        var forceControlsClass = cssPrefix + "-force-controls";
        var enableViewportControls = options.Html.Interactions && options.Html.ViewportControls;
        var enableExportControls = options.Html.Interactions && options.Html.ExportControls;
        var enableFullscreenControl = options.Html.Interactions && options.Html.FullscreenControl;
        var enableScenarioInteractions = options.Html.Interactions && chart.Scenarios.Count > 0;
        var isGraphExplorationLayout = chart.LayoutMode == TopologyLayoutMode.ForceDirected || chart.LayoutMode == TopologyLayoutMode.RelationshipRadial;
        var enableForceGraphControls = options.Html.Interactions && options.Html.ForceGraphControls && isGraphExplorationLayout;
        var enableFindControls = options.Html.Interactions && options.Html.FindControls && !enableForceGraphControls;
        var renderScenarioControls = enableScenarioInteractions && options.Html.ScenarioControls;
        var enableScenarioPanel = enableScenarioInteractions && options.Html.ScenarioPanel;
        var enableSelectionPanel = options.Html.Interactions && options.Html.SelectionPanel;
        var enableScenarioUrlState = enableScenarioInteractions && options.Html.ScenarioUrlState;
        var enableSync = options.Html.Interactions && options.Html.SynchronizedState && !string.IsNullOrWhiteSpace(options.Html.SyncGroupName);
        var syncGroup = enableSync ? options.Html.SyncGroupName!.Trim() : string.Empty;
        var activeScenarioId = enableScenarioInteractions ? ResolveActiveScenarioId(chart, options.ActiveScenarioId) : options.ActiveScenarioId;
        var forceControlsChart = enableForceGraphControls ? TopologyLayoutEngine.Prepare(chart, options.View, options) : chart;
        if (renderSvg != null) {
            var prepared = chart.Prepare(EmbeddedSvgOptions(options, enableScenarioInteractions, enableForceGraphControls));
            if (enableExportControls) prepared = prepared.ForInteractivePngExport();
            preparedSvg = renderSvg(prepared);
            if (string.IsNullOrWhiteSpace(preparedSvg)) {
                throw new InvalidOperationException("The topology presentation renderer must return SVG for the supplied prepared topology.");
            }
            preparedWidth = prepared.Width;
        }
        // The SVG can be wider than the authored viewport when its content needs the room, so the wrapper follows the SVG.
        var svgMarkup = preparedSvg ?? RenderEmbeddedSvg(chart, options, enableScenarioInteractions, enableForceGraphControls);
        var topologyWidth = preparedWidth ?? SvgWidth(svgMarkup) ?? chart.Viewport.Width;
        // A scoped placement keeps the chart's identity for events and adds the scope to everything that has to stay apart
        // when the same chart appears twice: scenario sequence ids and the scenario keys in the address (data-cfx-key).
        var placement = PlacementKey(options, id);
        var sequences = enableScenarioInteractions && options.Html.ScenarioSequence ? ScenarioSequenceFigures(chart, SequenceScope(placement)) : new List<ScenarioSequenceFigure>();
        // The playback page shows the topology above sequence diagrams, so they share one type scale: each fits the column
        // only while that costs at most an eighth of its size, and otherwise scrolls in its own frame. Anything placed over
        // the diagram (zoom, export and fullscreen controls, the selection panel) keeps the regular fitted view.
        var keepTextSize = sequences.Count > 0 && !enableViewportControls && !enableExportControls && !enableFullscreenControl && !enableSelectionPanel;
        var displayWidth = Math.Max(topologyWidth, sequences.Select(sequence => sequence.Width).DefaultIfEmpty(0).Max());
        var writer = new HtmlMarkupWriter();
        if (includeAssets) {
            writer.StartElement("style")
                .Attribute("data-cfx-topology-assets", "true")
                .RawTrusted(BuildStyleSheet(cssPrefix, CssFontFamily(theme.FontFamily), theme.Background, includePageShell: false))
                .EndElement();
        }

        // A rail stands beside the drawing, in the 48 pixels the stylesheet keeps for it, so the drawing doesn't have to shrink.
        var railWidth = options.Html.ControlPlacement is TopologyHtmlControlPlacement.LeftRail or TopologyHtmlControlPlacement.RightRail
            && (enableViewportControls || enableExportControls || enableFullscreenControl) ? 48 : 0;
        writer.StartElement("div")
            .Attribute("class", wrapperClass).Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, auto?.Id)
            .Attribute("lang", messages.Language)
            .Attribute("dir", messages.Direction)
            .Attribute("data-cfx-ui", messages.Json)
            .Attribute("data-cfx-asset-source", assetSource)
            .Attribute("data-chart-id", id)
            .Attribute("data-cfx-key", placement)
            .Attribute("data-cfx-scenario-url-key", scenarioUrlKey)
            .Attribute("data-layout-mode", chart.LayoutMode.ToString())
            .Attribute("data-cfx-interactive", options.Html.Interactions)
            .Attribute("data-cfx-viewport-controls", enableViewportControls)
            .Attribute("data-cfx-narrow-minimum-height", enableViewportControls && options.Html.NarrowMinimumHeight > 0 ? options.Html.NarrowMinimumHeight.ToString("0.###", CultureInfo.InvariantCulture) : null)
            .Attribute("data-cfx-export-controls", enableExportControls)
            .Attribute("data-cfx-fullscreen-control", enableFullscreenControl)
            .Attribute("data-cfx-scenario-controls", enableScenarioInteractions)
            .Attribute("data-cfx-scenario-control-mode", options.Html.ScenarioControlMode == TopologyHtmlScenarioControlMode.Checkboxes ? "checkboxes" : "buttons")
            .Attribute("data-cfx-force-graph-controls", enableForceGraphControls)
            .Attribute("data-cfx-scenario-panel", enableScenarioPanel)
            .Attribute("data-cfx-selection-panel", enableSelectionPanel)
            .Attribute("data-cfx-controls-placement", ControlPlacementValue(options.Html.ControlPlacement))
            .Attribute("data-cfx-opening-view", options.Html.OpeningView == TopologyHtmlOpeningView.Fit ? "fit" : null)
            .Attribute("data-cfx-wheel-zoom", options.Html.WheelZoom == TopologyHtmlWheelZoom.WithModifier ? "modifier" : null)
            .Attribute("data-cfx-scenario-url-state", enableScenarioUrlState)
            .Attribute("data-cfx-active-scenario", string.IsNullOrWhiteSpace(activeScenarioId) ? null : activeScenarioId)
            .Attribute("data-cfx-sync-enabled", enableSync)
            .Attribute("data-cfx-sync-group", syncGroup)
            .Attribute("data-cfx-theme-mode", auto != null ? AutoThemeStyle.AttributeValue : chart.ThemeMode == ThemeMode.Dark ? "dark" : "light")
            .Attribute("data-cfx-theme-adaptive", options.SvgColorVariables != null && auto == null ? "true" : null)
            .Attribute("data-cfx-text-size", keepTextSize ? "kept" : null)
            .Attribute("style", ThemeVariables(theme) + (keepTextSize ? "--cfx-topology-min-width:" + (topologyWidth * MinimumTextScale).ToString("0.###", CultureInfo.InvariantCulture) + "px;" : string.Empty)
                + "width:100%;max-width:" + (displayWidth + railWidth).ToString("0.###", CultureInfo.InvariantCulture) + "px;box-sizing:border-box;overflow:visible" + (enableViewportControls && options.Html.NarrowMinimumHeight > 0 ? ";--cfx-topology-narrow-minimum-height:" + options.Html.NarrowMinimumHeight.ToString("0.###", CultureInfo.InvariantCulture) + "px" : string.Empty))
            .EndStartElement();
        if (auto != null && writeAutoStyle) writer.RawTrusted(auto.StyleElement);
        if (renderScenarioControls) WriteScenarioControls(writer, scenariosClass, chart, activeScenarioId, options.Html.ScenarioControlMode, messages);
        if (enableScenarioPanel) WriteScenarioPanel(writer, scenarioPanelClass, chart, activeScenarioId, enableScenarioUrlState, messages);
        if (enableForceGraphControls) WriteForceGraphControls(writer, forceControlsClass, forceControlsChart, options, messages);
        if (enableFindControls) WriteFindControls(writer, cssPrefix + "-find", chart, messages);
        // A zoomable viewport is a keyboard target of its own: +/- zoom, 0 fits, arrows pan.
        var focusableViewport = keepTextSize || enableViewportControls;
        writer.StartElement("div").Attribute("class", viewportClass)
            .Attribute("tabindex", focusableViewport ? "0" : null)
            .Attribute("role", focusableViewport ? "region" : null)
            .Attribute("aria-label", focusableViewport ? (string.IsNullOrWhiteSpace(chart.Title) ? messages["TopologyDiagram"] : chart.Title) : null)
            .Attribute("aria-keyshortcuts", enableViewportControls ? "+ - 0 ArrowUp ArrowDown ArrowLeft ArrowRight" : null)
            .EndStartElement();
        if (enableViewportControls || enableExportControls || enableFullscreenControl) {
            writer.StartElement("div").Attribute("class", controlsClass).Attribute("aria-label", messages["TopologyControls"]).EndStartElement();
            if (enableViewportControls) {
                WriteIconButton(writer, "data-cfx-topology-zoom", "in", messages["ZoomIn"], messages["ZoomIn"], null, IconPlus());
                WriteIconButton(writer, "data-cfx-topology-zoom", "out", messages["ZoomOut"], messages["ZoomOut"], null, IconMinus());
                WriteIconButton(writer, "data-cfx-topology-fit", "true", messages["TopologyFit"], messages["TopologyFit"], null, IconFit());
                WriteIconButton(writer, "data-cfx-topology-reset", "true", messages["TopologyResetViewport"], messages["TopologyResetViewport"], null, IconReset());
            }

            if (enableFullscreenControl) {
                WriteIconButton(writer, "data-cfx-topology-fullscreen", "true", messages["TopologyOpenFullscreen"], messages["TopologyOpenFullscreen"], null, IconFullscreen());
            }

            if (enableExportControls) {
                WriteIconButton(writer, "data-cfx-topology-export", "svg", messages["TopologyExportSvg"], messages["TopologyExportSvg"], null, IconDownload(), "SVG");
                WriteIconButton(writer, "data-cfx-topology-export", "png", messages["TopologyExportPng"], messages["TopologyExportPng"], null, IconImage(), "PNG");
            }

            writer.EndElement();
        }

        if (enableSelectionPanel) WriteSelectionPanel(writer, cssPrefix + "-selection-panel", messages);

        writer.RawTrusted(svgMarkup);
        writer.EndElement();
        if (enableScenarioInteractions && options.Html.ScenarioSequence) WriteScenarioSequences(writer, cssPrefix + "-scenario-sequences", sequences, activeScenarioId, keepTextSize);
        writer.EndElement();
        return writer.Build();
    }

    /// <summary>The smallest scale the playback page applies to the topology before it scrolls instead.</summary>
    internal const double MinimumTextScale = 0.875;

    private static double? SvgWidth(string svg) {
        var match = System.Text.RegularExpressions.Regex.Match(svg, "^\\s*<svg\\b[^>]*?\\swidth=\"([0-9.]+)\"");
        return match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && width > 0 ? width : null;
    }

    // Controls and panels take the chart's own surface, ink and accent, so they match the diagram in either theme.
    private static string ThemeVariables(TopologyPaint theme) =>
        "--cfx-topology-canvas:" + theme.Background + ";--cfx-topology-card:" + theme.Card + ";--cfx-topology-elevated:" + theme.Surface + ";--cfx-topology-ink:" + theme.Foreground +
        ";--cfx-topology-muted-ink:" + theme.MutedForeground + ";--cfx-topology-line:" + theme.Border + ";--cfx-topology-chart-accent:" + theme.Accent + ";";

    private string RenderEmbeddedSvg(TopologyChart chart, TopologyRenderOptions options, bool interactiveScenarioControls, bool forceGraphControls) {
        var nativeOptions = EmbeddedSvgOptions(options, interactiveScenarioControls, forceGraphControls);
        var prepared = chart.Prepare(nativeOptions);
        if (options.Html.Interactions && options.Html.ExportControls) prepared = prepared.ForInteractivePngExport();
        return prepared.Visual.ToSvgWithoutProductFonts();
    }

    private static TopologyRenderOptions EmbeddedSvgOptions(TopologyRenderOptions options, bool interactiveScenarioControls, bool forceGraphControls) {
        if (!interactiveScenarioControls && !forceGraphControls) return options;
        var snapshot = options.Clone();
        if (interactiveScenarioControls) snapshot.ActiveScenarioId = null;
        if (forceGraphControls) {
            snapshot.IncludeEdgeLabels = true;
            snapshot.IncludeGroups = true;
        }
        return snapshot;
    }

    /// <summary>
    /// Renders a complete static HTML page containing one topology chart.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="options">Optional render options.</param>
    /// <returns>A complete HTML page.</returns>
    public string RenderPage(TopologyChart chart, TopologyRenderOptions? options = null) {
        return RenderPreparedPage(chart, options, null);
    }

    /// <summary>Wraps a validated prepared SVG using the same static page owner, without re-running layout.</summary>
    internal string RenderPreparedPage(TopologyChart chart, TopologyRenderOptions? options, string? preparedSvg, double? preparedWidth = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        options ??= chart.DefaultRenderOptions;
        EnsureStatic(options);
        options ??= new TopologyRenderOptions();
        var (page, pageStyle) = PageTheme(chart, options);
        var title = chart.Labels.Name(chart);
        var writer = new HtmlMarkupWriter();
        writer.Doctype().Line()
            .StartElement("html").Attribute("lang", string.IsNullOrWhiteSpace(chart.Accessibility.Language) ? "en" : chart.Accessibility.Language).EndStartElement().Line()
            .StartElement("head").EndStartElement().Line();
        HtmlChartRenderer.WriteDocumentHead(writer, title, pageStyle);
        writer.EndElement().Line()
            .StartElement("body").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, page?.Id)
            .Attribute(AutoThemeStyle.Attribute, page == null ? null : AutoThemeStyle.AttributeValue).EndStartElement().Line()
            .RawTrusted(RenderFragmentCore(chart, options, includeAssets: false, assetSource: "document", preparedSvg, preparedWidth)).Line();
        writer.EndElement().Line()
            .EndElement().Line();
        return HtmlStrictStyles.Apply(writer.Build(), Nonce(options));
    }

    internal static string? Nonce(TopologyRenderOptions? options) => string.IsNullOrWhiteSpace(options?.Html.Nonce) ? null : options!.Html.Nonce!.Trim();

    /// <summary>
    /// Builds the scoped stylesheet that lets a <see cref="ThemeMode.Auto"/> topology follow the viewer's colour scheme, or
    /// returns null for an explicit mode or when the options carry their own SVG colour variables.
    /// </summary>
    /// <param name="chart">The topology the fragment is rendered from.</param>
    /// <param name="options">The same render options passed to the fragment.</param>
    /// <returns>Plain CSS for the fragment root's <c>data-cfx-auto-theme</c> scope, or null.</returns>
    /// <remarks>Self-contained fragments and pages include it. Register it once per distinct theme for fragments from
    /// <see cref="RenderFragmentWithoutAssets"/>, next to <see cref="StyleSheet"/>.</remarks>
    public static string? AutoThemeStyleSheet(TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        return AutoTheme(chart, chart.ResolveRenderOptions(options))?.StyleSheet;
    }

    internal static AutoThemeStyle? AutoTheme(TopologyChart chart, TopologyRenderOptions options) {
        var auto = AutoThemeStyle.ForHtml(chart.Theme, chart.ThemeMode, options.SvgColorVariables);
        if (auto != null && chart.LayoutMode == TopologyLayoutMode.Regions && !options.RegionPrint)
            // Region chrome reads the Auto role properties, so a host's shared status roles reach the ring and edge rules too.
            auto.WithRule("&", _ => RegionAutoColors(chart.Theme.Resolve(ThemeMode.Light)));
        return auto;
    }

    // The id a placement goes by: the chart's, with a named view's id after it, so each view keeps its own state.
    private static string PlacementId(TopologyChart chart, TopologyRenderOptions options) {
        var id = string.IsNullOrWhiteSpace(chart.Id) ? "topology" : chart.Id!;
        return options.View != null && !string.IsNullOrWhiteSpace(options.View.Id) ? id + "-" + options.View.Id : id;
    }

    // The key a placement's runtime state goes by: "c." and the chart's id, or "s.", the scope, "." and the id when the host
    // scopes the placement. Each part is spelled in lower-case letters, digits and dashes, every other character as -hex-,
    // so no two placements, scoped or not, ever share a key.
    internal static string PlacementKey(TopologyRenderOptions options, string id) =>
        // The scope as given, as the SVG id namespace takes it, so placements that differ by spaces stay apart too.
        string.IsNullOrWhiteSpace(options.IdScope) ? "c." + KeyPart(id) : "s." + KeyPart(options.IdScope!) + "." + KeyPart(id);

    // Sequence SVG ids keep only letters, digits and dashes, so the placement key travels hex-encoded and stays unique.
    private static string SequenceScope(string key) {
        var hex = new System.Text.StringBuilder("k");
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(key)) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return hex.ToString();
    }

    private static string KeyPart(string value) {
        var key = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value) {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9') key.Append(ch);
            else key.Append('-').Append(((int)ch).ToString("x", CultureInfo.InvariantCulture)).Append('-');
        }
        return key.ToString();
    }

    /// <summary>
    /// Builds the renderer-owned stylesheet used by topology HTML fragments.
    /// </summary>
    /// <param name="options">Optional render options whose CSS prefix should be honored.</param>
    /// <param name="theme">Optional topology theme whose font family should be used.</param>
    /// <returns>CSS ready to register once in a host document.</returns>
    /// <param name="mode">The explicit palette mode for the host surface.</param>
    /// <remarks>This is style-only CSS. Also register <see cref="ChartForgeX.Typography.ChartFontAssets.StyleSheet"/>
    /// once when using bundled fonts, unless the host already supplies them. Explicitly registered families require matching host-provided browser CSS.</remarks>
    /// <example><code>
    /// var css = ChartFontAssets.StyleSheet + TopologyHtmlRenderer.StyleSheet(options, theme);
    /// var fragment = renderer.RenderFragmentWithoutAssets(chart, options);
    /// // Register css once outside the asset-free fragments.
    /// </code></example>
    public static string StyleSheet(TopologyRenderOptions? options = null, VisualTheme? theme = null, ThemeMode mode = ThemeMode.Light) {
        options ??= new TopologyRenderOptions();
        var paint = new TopologyPaint(theme ?? VisualTheme.Graphite(), mode, options.SvgColorVariables);
        return BuildStyleSheet(CssClassPrefix(options), CssFontFamily(paint.FontFamily), paint.Background, includePageShell: false);
    }

    private static void WriteIconButton(HtmlMarkupWriter writer, string dataAttribute, string dataValue, string title, string ariaLabel, bool? pressed, string icon, string? text = null) {
        writer.StartElement("button")
            .Attribute("type", "button")
            .Attribute(dataAttribute, dataValue)
            .Attribute("title", title)
            .Attribute("aria-label", ariaLabel)
            .Attribute("aria-pressed", pressed)
            .EndStartElement()
            .RawTrusted(icon);
        if (!string.IsNullOrWhiteSpace(text)) {
            writer.StartElement("span").EndStartElement().Text(text!).EndElement();
        }

        writer
            .EndElement();
    }

    private static void WriteButton(HtmlMarkupWriter writer, string dataAttribute, string dataValue, string title, string ariaLabel, bool? pressed, string text) {
        writer.StartElement("button")
            .Attribute("type", "button")
            .Attribute(dataAttribute, dataValue)
            .Attribute("title", title)
            .Attribute("aria-label", ariaLabel)
            .Attribute("aria-pressed", pressed)
            .EndStartElement()
            .Text(text)
            .EndElement();
    }

    private static void WriteSelectionPanel(HtmlMarkupWriter writer, string className, TopologyHtmlText messages) {
        writer.StartElement("aside")
            .Attribute("class", className)
            .Attribute("data-cfx-topology-selection-panel", "true")
            .Attribute("aria-live", "polite")
            .BooleanAttribute("hidden")
            .EndStartElement()
            .StartElement("div").Attribute("class", className + "__head").EndStartElement()
            .StartElement("span").Attribute("class", className + "__eyebrow").Attribute("data-cfx-selection-kind", "true").EndStartElement().Text(messages["ExplorerSelection"]).EndElement()
            .StartElement("strong").Attribute("class", className + "__title").Attribute("data-cfx-selection-title", "true").EndStartElement().Text(messages["ExplorerNoItemSelected"]).EndElement()
            .StartElement("span").Attribute("class", className + "__status").Attribute("data-cfx-selection-status", "true").EndStartElement().EndElement()
            .EndElement()
            .StartElement("dl").Attribute("class", className + "__facts").Attribute("data-cfx-selection-facts", "true").EndStartElement().EndElement()
            .StartElement("div").Attribute("class", className + "__meta").Attribute("data-cfx-selection-meta", "true").EndStartElement().EndElement()
            .StartElement("div").Attribute("class", className + "__related").Attribute("data-cfx-selection-related", "true").EndStartElement().EndElement()
            .EndElement();
    }

    private static string IconPlus() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M12 5v14M5 12h14\"/></svg>";

    private static string IconMinus() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M5 12h14\"/></svg>";

    private static string IconFit() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M8 3H3v5M16 3h5v5M8 21H3v-5M16 21h5v-5M9 9h6v6H9z\"/></svg>";

    private static string IconReset() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M5 12a7 7 0 1 0 2.05-4.95M5 5v5h5\"/></svg>";

    private static string IconFullscreen() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M8 3H3v5M16 3h5v5M8 21H3v-5M16 21h5v-5\"/></svg>";

    private static string IconDownload() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M12 3v12M7 10l5 5 5-5M5 21h14\"/></svg>";

    private static string IconImage() => "<svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"M5 5h14v14H5zM8 15l3-3 2 2 3-4 3 5M8 8h.01\"/></svg>";

    private static void WriteForceGraphControls(HtmlMarkupWriter writer, string className, TopologyChart chart, TopologyRenderOptions options, TopologyHtmlText messages) {
        writer.StartElement("div")
            .Attribute("class", className)
            .Attribute("data-cfx-force-graph-panel", "true")
            .Attribute("aria-label", messages["TopologyForceControls"])
            .EndStartElement();
        writer.StartElement("div").Attribute("class", className + "__row").EndStartElement();
        writer.StartElement("input")
            .Attribute("type", "search")
            .Attribute("data-cfx-force-search", "true")
            .Attribute("placeholder", messages["TopologyFindPlaceholder"])
            .Attribute("aria-label", messages["TopologyFind"])
            .EndVoidElement();
        WriteForceSelect(writer, "data-cfx-force-status", messages["ExplorerStatus"], new[] { "All", "Healthy", "Warning", "Critical", "Unknown", "Disabled" }, messages);
        WriteGroupSelect(writer, chart, messages);
        writer.EndElement();
        writer.StartElement("div").Attribute("class", className + "__toggles").EndStartElement();
        WriteToggle(writer, "data-cfx-force-toggle", "edges", messages["TopologyEdges"], true);
        WriteToggle(writer, "data-cfx-force-toggle", "focus", messages["ExplorerFocus"], true);
        WriteToggle(writer, "data-cfx-force-toggle", "edge-labels", messages["TopologyLabels"], options.IncludeEdgeLabels);
        WriteToggle(writer, "data-cfx-force-toggle", "groups", messages["TopologyGroups"], options.IncludeGroups);
        WriteToggle(writer, "data-cfx-force-toggle", "hide-moving-edges", messages["TopologyQuietPan"], true);
        writer.EndElement();
        writer.StartElement("output").Attribute("data-cfx-force-summary", "true").EndStartElement().Text(messages["TopologyGraphReady"]).EndElement();
        writer.EndElement();
    }

    private static void WriteFindControls(HtmlMarkupWriter writer, string className, TopologyChart chart, TopologyHtmlText messages) {
        writer.StartElement("div")
            .Attribute("class", className)
            .Attribute("role", "search")
            .Attribute("data-cfx-topology-find-panel", "true")
            .EndStartElement();
        writer.StartElement("input")
            .Attribute("type", "search")
            .Attribute("data-cfx-topology-find", "true")
            .Attribute("placeholder", messages["TopologyFindNodesPlaceholder"])
            .Attribute("aria-label", messages["TopologyFindNodes"])
            .EndVoidElement();
        var groups = chart.Groups.Where(group => !string.IsNullOrWhiteSpace(group.Id)).ToList();
        if (groups.Count > 1) {
            writer.StartElement("select").Attribute("data-cfx-topology-find-group", "true").Attribute("aria-label", messages["ExplorerGroup"]).EndStartElement();
            writer.StartElement("option").Attribute("value", string.Empty).EndStartElement().Text(messages["TopologyAllGroups"]).EndElement();
            foreach (var group in groups.OrderBy(group => group.Label, StringComparer.OrdinalIgnoreCase)) {
                writer.StartElement("option").Attribute("value", group.Id).EndStartElement().Text(string.IsNullOrWhiteSpace(group.Label) ? group.Id : group.Label).EndElement();
            }

            writer.EndElement();
        }

        var kinds = chart.Nodes.Select(node => node.Kind.ToString()).Distinct(StringComparer.Ordinal).OrderBy(kind => kind, StringComparer.Ordinal).ToList();
        if (kinds.Count > 1) {
            writer.StartElement("select").Attribute("data-cfx-topology-find-kind", "true").Attribute("aria-label", messages["ExplorerKind"]).EndStartElement();
            writer.StartElement("option").Attribute("value", string.Empty).EndStartElement().Text(messages["TopologyAllKinds"]).EndElement();
            // Kinds read as the legend names them; an unnamed kind keeps its stable value.
            var named = (chart.Legend?.Items ?? new List<TopologyLegendItem>()).Where(item => item.NodeKind != null && !string.IsNullOrWhiteSpace(item.Label))
                .GroupBy(item => item.NodeKind!.Value.ToString(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Label, StringComparer.Ordinal);
            foreach (var kind in kinds) writer.StartElement("option").Attribute("value", kind).EndStartElement().Text(named.TryGetValue(kind, out var label) ? label : kind).EndElement();
            writer.EndElement();
        }

        writer.StartElement("output").Attribute("data-cfx-topology-find-summary", "true").Attribute("aria-live", "polite").EndStartElement().EndElement();
        writer.EndElement();
    }

    private static void WriteForceSelect(HtmlMarkupWriter writer, string dataAttribute, string ariaLabel, string[] values, TopologyHtmlText messages) {
        writer.StartElement("select").Attribute(dataAttribute, "true").Attribute("aria-label", ariaLabel).EndStartElement();
        foreach (var value in values) {
            writer.StartElement("option").Attribute("value", value == "All" ? string.Empty : value).EndStartElement()
                .Text(messages[value == "All" ? "All" : "Topology" + value]).EndElement();
        }
        writer.EndElement();
    }

    private static void WriteGroupSelect(HtmlMarkupWriter writer, TopologyChart chart, TopologyHtmlText messages) {
        writer.StartElement("select").Attribute("data-cfx-force-group", "true").Attribute("aria-label", messages["ExplorerGroup"]).EndStartElement();
        writer.StartElement("option").Attribute("value", string.Empty).EndStartElement().Text(messages["TopologyAllGroups"]).EndElement();
        foreach (var group in chart.Groups.Where(group => !string.IsNullOrWhiteSpace(group.Id)).OrderBy(group => group.Label, StringComparer.OrdinalIgnoreCase)) {
            writer.StartElement("option").Attribute("value", group.Id).EndStartElement().Text(string.IsNullOrWhiteSpace(group.Label) ? group.Id : group.Label).EndElement();
        }

        writer.EndElement();
    }

    private static void WriteToggle(HtmlMarkupWriter writer, string dataAttribute, string dataValue, string text, bool isChecked) {
        writer.StartElement("label").EndStartElement();
        writer.StartElement("input")
            .Attribute("type", "checkbox")
            .Attribute(dataAttribute, dataValue)
            .Attribute("checked", isChecked ? "checked" : null)
            .EndVoidElement();
        writer.Text(text).EndElement();
    }

    private static string BuildStyleSheet(string cssPrefix, string fontFamily, string background, bool includePageShell = true) {
        var stylesheet = string.Empty;
        if (includePageShell) {
            stylesheet += HtmlSurfacePolish.ReportBodyCss(background, fontFamily, "24px");
        }

        stylesheet += TopologyHtmlAssets.Style.Replace("__CFX_FONT_FAMILY__", fontFamily);
        if (includePageShell) {
            stylesheet += HtmlSurfacePolish.ResponsiveCenteredBodyCss;
            stylesheet += HtmlSurfacePolish.PrintBodyCss("0", string.Empty);
        }

        return stylesheet
            .Replace(".cfx-topology-wrapper", "." + cssPrefix + "-wrapper")
            .Replace(".cfx-topology-viewport", "." + cssPrefix + "-viewport")
            .Replace(".cfx-topology-adaptive", "." + cssPrefix + "-adaptive")
            .Replace(".cfx-topology-controls", "." + cssPrefix + "-controls")
            .Replace(".cfx-topology-scenarios", "." + cssPrefix + "-scenarios")
            .Replace(".cfx-topology-scenario-panel", "." + cssPrefix + "-scenario-panel")
            .Replace(".cfx-topology-scenario-sequences", "." + cssPrefix + "-scenario-sequences")
            .Replace(".cfx-topology-selection-panel", "." + cssPrefix + "-selection-panel")
            .Replace(".cfx-topology-force-controls", "." + cssPrefix + "-force-controls")
            .Replace(".cfx-topology-find", "." + cssPrefix + "-find")
            .Replace(".cfx-topology-card", "." + cssPrefix + "-card")
            .Replace(".cfx-topology-heading", "." + cssPrefix + "-heading")
            .Replace(".cfx-topology__edge--premium-layer", "[data-cfx-role^='topology-edge-line-']")
            .Replace(".cfx-topology__edge", "[data-cfx-role='topology-edge-line']")
            .Replace(".cfx-topology__node-card", "[data-cfx-role='topology-node-surface']")
            .Replace(".cfx-topology-html-", "." + cssPrefix + "-html-");
    }

    private static string CssClassPrefix(TopologyRenderOptions options) {
        return NormalizeCssClassPrefix(options.CssClassPrefix, DefaultCssClassPrefix);
    }

    // A page of an Auto topology paints its polished background per mode from the scoped rule on its body.
    internal static (AutoThemeStyle? Page, string Style) PageTheme(TopologyChart chart, TopologyRenderOptions options, string? fontStyle = null) {
        var theme = new TopologyPaint(chart.Theme, chart.ThemeMode, options.SvgColorVariables);
        var page = AutoThemeStyle.ForHtml(chart.Theme, chart.ThemeMode, options.SvgColorVariables);
        if (page == null) return (null, BuildPageStyle(options, theme, fontStyle));
        string Background(ThemeMode mode) => ChartForgeX.Rendering.ChartSurfacePolish.CssGradient(chart.Theme.Resolve(mode).Background);
        page.WithPageBackground(Background);
        return (page, (fontStyle ?? ChartForgeX.Typography.ChartFontAssets.StyleSheet) + BuildStyleSheet(CssClassPrefix(options), CssFontFamily(theme.FontFamily),
            AutoThemeStyle.Var(AutoThemeStyle.PageBackground, Background(ThemeMode.Light))) + page.StyleSheet);
    }

    internal static string BuildPageStyle(TopologyRenderOptions options, TopologyPaint theme, string? fontStyle = null) {
        return (fontStyle ?? ChartForgeX.Typography.ChartFontAssets.StyleSheet) + BuildStyleSheet(CssClassPrefix(options), CssFontFamily(theme.FontFamily), theme.Background);
    }

    internal static string GetCssClassPrefix(TopologyRenderOptions options) => CssClassPrefix(options);

    internal static void EnsureStatic(TopologyRenderOptions? options) {
        if (options?.Html.Interactions == true) {
            throw new InvalidOperationException("Interactive topology HTML is owned by ChartForgeX.Interactivity.Html. Use ToInteractiveHtmlPage or HtmlInteractiveTopologyRenderer from that package.");
        }
    }

    private static string ControlPlacementValue(TopologyHtmlControlPlacement placement) => placement switch {
        TopologyHtmlControlPlacement.TopRight => "top-right",
        TopologyHtmlControlPlacement.LeftRail => "left-rail",
        TopologyHtmlControlPlacement.RightRail => "right-rail",
        TopologyHtmlControlPlacement.BottomLeft => "bottom-left",
        TopologyHtmlControlPlacement.BottomRight => "bottom-right",
        _ => "top-left"
    };

}
