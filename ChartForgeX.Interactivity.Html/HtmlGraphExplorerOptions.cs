using System.Collections.Generic;
using PowerForge.Fluent;
namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Configures the self-contained HTML graph explorer adapter.
/// </summary>
[Fluent]
public sealed class HtmlGraphExplorerOptions {
    /// <summary>Localizes explorer controls without changing authored graph labels, identities or numeric facts.</summary>
    public HtmlChartLocalization Localization { get; } = new HtmlChartLocalization();

    /// <summary>Gets or sets an optional page title for complete HTML documents.</summary>
    public string? PageTitle { get; set; }

    /// <summary>Gets or sets the content security policy nonce. Script elements carry it, and the output has no <c>style</c>
    /// attributes: inline styles and style elements move into one <c>style</c> element with this nonce
    /// (see <see cref="ChartForgeX.Html.HtmlStrictStyles"/>).</summary>
    public string? Nonce { get; set; }

    /// <summary>
    /// Gets or sets shared asset references. When set, <see cref="HtmlGraphExplorerRenderer.RenderPage"/> links the explorer
    /// runtime and stylesheet from <see cref="HtmlAssetReferences.BasePath"/> instead of inlining them (see
    /// <see cref="HtmlInteractiveAssetFiles.GraphExplorer"/>). Null keeps pages self-contained; fragments are unaffected.
    /// </summary>
    public HtmlAssetReferences? ExternalAssets { get; set; }

    /// <summary>Gets or sets the WOFF2 file names and SHA-256 hex digests already supplied by the host of inline output. The linked stylesheet always carries both faces.</summary>
    /// <remarks>Only matching faces are omitted. See <see cref="ChartForgeX.Typography.ChartFontAssets.WebFontHashes"/>.</remarks>
    public IReadOnlyDictionary<string, string>? HostFontHashes { get; set; }

    /// <summary>Gets or sets an optional deterministic SVG id scope for repeated embeds of the same scene on one page.</summary>
    public string? IdScope { get; set; }

    /// <summary>Gets or sets the initial graph renderer backend advertised to host code.</summary>
    public HtmlGraphRenderBackend RenderBackend { get; set; } = HtmlGraphRenderBackend.Svg;

    /// <summary>
    /// Gets or sets where runtime physics runs. <see cref="HtmlGraphPhysicsThread.Automatic"/> moves large scenes to a
    /// worker built in the page, which a content security policy without <c>blob:</c> in <c>worker-src</c> refuses;
    /// <see cref="HtmlGraphPhysicsThread.Main"/> keeps physics on the page's own thread.
    /// </summary>
    public HtmlGraphPhysicsThread PhysicsThread { get; set; }

    /// <summary>Gets or sets whether large SVG scenes may switch to the dependency-free Canvas runtime.</summary>
    public bool AllowCanvasFallback { get; set; } = true;

    /// <summary>Gets or sets whether the explorer title and query toolbar are rendered above the graph stage.</summary>
    public bool IncludeHeader { get; set; } = true;

    /// <summary>Gets or sets whether the explorer should fill the available host viewport instead of reserving a standalone page aspect ratio.</summary>
    public bool FillAvailableHeight { get; set; }

    /// <summary>Gets or sets whether the built-in search field should be rendered.</summary>
    public bool IncludeSearch { get; set; } = true;

    /// <summary>Gets or sets whether basic status and kind filter controls should be rendered.</summary>
    public bool IncludeFilters { get; set; } = true;

    /// <summary>Gets or sets whether clustering controls should be rendered when the scene advertises clusters.</summary>
    public bool IncludeClusterControls { get; set; } = true;

    /// <summary>Gets or sets whether viewport fit and zoom controls should be rendered when viewport behavior is enabled.</summary>
    public bool IncludeViewportControls { get; set; } = true;

    /// <summary>Gets or sets whether physics controls should be rendered when runtime physics is enabled.</summary>
    public bool IncludePhysicsControls { get; set; } = true;

    /// <summary>Gets or sets whether an expandable development-time physics configurator should be rendered.</summary>
    public bool IncludePhysicsConfigurator { get; set; }

    /// <summary>Gets or sets whether the opt-in graph authoring controls should be rendered when manipulation is enabled.</summary>
    public bool IncludeManipulationControls { get; set; } = true;

    /// <summary>Gets or sets the explorer color theme used when the document first opens.</summary>
    public ThemeMode ThemeMode { get; set; } = ThemeMode.Auto;

    /// <summary>Gets or sets whether the built-in appearance control should let people choose system, light, or dark mode.</summary>
    public bool IncludeThemeToggle { get; set; } = true;

    /// <summary>Gets or sets whether an appearance choice made in the browser should be reused by other graph explorers on the same origin.</summary>
    public bool PersistThemePreference { get; set; } = true;

    /// <summary>Gets or sets whether reusable graph interaction state should be restored from and saved to browser local storage.</summary>
    public bool PersistInteractionState { get; set; }

    /// <summary>Gets or sets an optional browser storage key used when <see cref="PersistInteractionState"/> is enabled.</summary>
    public string? InteractionStateStorageKey { get; set; }

    /// <summary>Gets or sets how long the pointer must rest on a node or edge before its tooltip appears, in milliseconds. The default is zero (immediate); keyboard focus is always immediate.</summary>
    public int TooltipDelayMilliseconds { get; set; }

    /// <summary>
    /// Gets or sets whether a progress bar shows while the first physics layout arranges a large graph. The bar reports progress
    /// through the iteration budget, hides when the layout settles or is paused, and raises <c>cfxgraphlayoutprogress</c> events. Default: true.
    /// </summary>
    public bool IncludeLayoutProgress { get; set; } = true;

    /// <summary>Gets or sets the smallest number of nodes that shows the layout progress bar. Smaller graphs settle too quickly for it to help. Default: 150.</summary>
    public int LayoutProgressMinimumNodes { get; set; } = 150;
}

/// <summary>Names where the graph explorer runs runtime physics.</summary>
public enum HtmlGraphPhysicsThread {
    /// <summary>Large scenes run physics in a worker; smaller ones, and pages that refuse the worker, on the main thread.</summary>
    Automatic,
    /// <summary>Physics always runs on the page's main thread, so no worker is created.</summary>
    Main
}

/// <summary>
/// Names browser rendering backends supported or planned by the graph explorer adapter.
/// </summary>
public enum HtmlGraphRenderBackend {
    /// <summary>Render the initial graph as inline SVG.</summary>
    Svg,

    /// <summary>Reserve the scene for a Canvas-backed runtime renderer.</summary>
    Canvas,

    /// <summary>Render large graph geometry with the dependency-free WebGL2 runtime, falling back to Canvas when unavailable.</summary>
    WebGl
}
