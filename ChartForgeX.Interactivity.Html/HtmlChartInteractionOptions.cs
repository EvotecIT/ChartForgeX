using System;
using System.Collections.Generic;
using ChartForgeX.Interactivity;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Holds settings used by the self-contained HTML interaction adapter.
/// </summary>
[Fluent]
public sealed class HtmlChartInteractionOptions {
    private string? _pageTitle;
    private string? _idScope;
    private string? _nonce;

    /// <summary>
    /// Initializes a new instance of the <see cref="HtmlChartInteractionOptions"/> class.
    /// </summary>
    public HtmlChartInteractionOptions() {
        Interaction = ChartInteractionOptions.ReportReview();
        IncludeResetButton = true;
        ResponsiveLayout = HtmlChartResponsiveLayout.Readable;
    }

    /// <summary>
    /// Gets the host-neutral interaction options consumed by the HTML adapter.
    /// </summary>
    public ChartInteractionOptions Interaction { get; }

    /// <summary>
    /// Gets or sets the optional HTML document title. When null, the chart title is used.
    /// </summary>
    public string? PageTitle {
        get => _pageTitle;
        set => _pageTitle = NormalizeOptionalText(value, nameof(value));
    }

    /// <summary>
    /// Gets or sets a deterministic SVG ID scope for the embedded chart.
    /// </summary>
    public string? IdScope {
        get => _idScope;
        set => _idScope = NormalizeOptionalText(value, nameof(value));
    }

    /// <summary>
    /// Gets or sets the content security policy nonce. Script elements carry it, and the output has no <c>style</c>
    /// attributes: every inline style and style element moves into one <c>style</c> element with this nonce (see
    /// <see cref="ChartForgeX.Html.HtmlStrictStyles"/>), and the runtime restores the inline styles through the CSS object model.
    /// </summary>
    public string? Nonce {
        get => _nonce;
        set => _nonce = NormalizeOptionalText(value, nameof(value));
    }

    /// <summary>
    /// Gets or sets whether the generated chart includes a contextual "Reset view" button. The button stays hidden
    /// until the reader selects marks, zooms, pans, brushes, mutes, or isolates series, and hides again after the view is reset.
    /// Resetting also clears selections, focus trails, and pinned tooltips.
    /// </summary>
    public bool IncludeResetButton { get; set; }

    /// <summary>Gets or sets whether right-click and the Context Menu key expose the chart's existing reset and export actions.</summary>
    /// <remarks>Disabled by default. Actions retain their feature flags, translations and ordinary toolbar behavior.</remarks>
    public bool IncludeContextMenu { get; set; }

    /// <summary>Gets host-defined context-menu items, listed after the built-in actions. Any item enables the menu.</summary>
    /// <remarks>Choosing an item dispatches <c>cfxcontextaction</c> from the chart section with the item's id,
    /// the selection and the exported data rows. Identifiers must be unique.</remarks>
    public IList<HtmlChartContextMenuItem> ContextMenuItems { get; } = new List<HtmlChartContextMenuItem>();

    /// <summary>Gets or sets the URL of a static TrueType font that replaces the default Archivo PDF family.</summary>
    /// <remarks>Set this for a different repertoire, such as Greek or Cyrillic. The chart can also read
    /// <c>data-cfx-pdf-font</c> from the chart or an ancestor.</remarks>
    public string? PdfFontUrl { get; set; }

    /// <summary>Gets or sets the optional bold face for the family supplied through <see cref="PdfFontUrl"/>.</summary>
    /// <remarks>Use this with a regular override. Without a bold override, the replacement regular face also covers
    /// bold text. The chart or an ancestor can supply <c>data-cfx-pdf-font-bold</c>.</remarks>
    public string? PdfBoldFontUrl { get; set; }

    /// <summary>Gets load and transition motion options. Motion is on by default and honours reduced-motion preferences.</summary>
    public HtmlChartMotionOptions Motion { get; } = new HtmlChartMotionOptions();

    /// <summary>The panel's index when the dashboard's legend names its series, so its own legend shows only in downloads.</summary>
    internal int? SharedLegendPanel { get; set; }
    internal bool HasContextMenu => IncludeContextMenu || ContextMenuItems.Count > 0;

    /// <summary>
    /// Gets or sets shared asset references. When set, <see cref="HtmlInteractiveChartRenderer.RenderPage(ChartForgeX.Core.Chart, System.Action{HtmlChartInteractionOptions})"/>
    /// links the runtime and stylesheet from <see cref="HtmlAssetReferences.BasePath"/> instead of inlining them; write the
    /// files once per bundle with <see cref="HtmlInteractiveAssetFiles.Charts(HtmlChartInteractionOptions)"/> using these
    /// options. Null (the default) keeps pages self-contained.
    /// Fragments are unaffected.
    /// </summary>
    public HtmlAssetReferences? ExternalAssets { get; set; }

    /// <summary>Gets or sets the WOFF2 file names and SHA-256 hex digests already supplied by the page host.</summary>
    /// <remarks>Only matching faces are omitted. See <see cref="ChartForgeX.Typography.ChartFontAssets.WebFontHashes"/>.</remarks>
    public IReadOnlyDictionary<string, string>? HostFontHashes { get; set; }

    /// <summary>Gets or sets whether output includes native host APIs or a feature-selected offline reader runtime.</summary>
    public HtmlChartRuntime Runtime { get; set; } = HtmlChartRuntime.Full;

    /// <summary>Gets or sets how the adapter protects chart readability in narrow containers.</summary>
    public HtmlChartResponsiveLayout ResponsiveLayout { get; set; }

    /// <summary>Gets or sets opt-in full authored native Pie/Donut raw values or finite Bubble, RangeBand/RangeArea, ErrorBar and Candlestick/OHLC component capture, including actual native domain and membership facts.</summary>
    /// <remarks>False preserves ordinary metadata and finite positive value admission. True requires authored series/observation IDs and representable captured native policy; unsupported capture rejects before a section is returned. Raw source rows do not invent painted targets.</remarks>
    public bool CaptureNativeValueSource { get; set; }

    /// <summary>Gets or sets how HTML supplies prepared text. Automatic delivers eligible owned faces and keeps native contours for unsupported or unavailable browser faces.</summary>
    /// <remarks>NativeContours retains captured glyph placement. Browser uses the host font system. Native static SVG/PNG defaults are independent.</remarks>
    public HtmlChartTextPresentation TextPresentation { get; set; } = HtmlChartTextPresentation.Automatic;

    /// <summary>Gets the native narrow drawing and container breakpoint used by <see cref="HtmlChartResponsiveLayout.Adaptive"/>.</summary>
    public HtmlChartAdaptiveLayoutOptions Adaptive { get; } = new HtmlChartAdaptiveLayoutOptions();

    /// <summary>Gets or sets when the mouse wheel zooms a chart with the Zoom feature. The default is <see cref="HtmlChartWheelZoom.Always"/>.</summary>
    /// <remarks>Use <see cref="HtmlChartWheelZoom.WithModifier"/> for charts inside a scrolling page, so the wheel scrolls the page past them.
    /// A pinch on a touchpad or touch screen, the toolbar and the brush still zoom.</remarks>
    public HtmlChartWheelZoom WheelZoom { get; set; } = HtmlChartWheelZoom.Always;

    /// <summary>Gets or sets whether the compare tray keeps its space while it's empty. The default is <see cref="HtmlChartCompareTray.ReserveSpace"/>.</summary>
    /// <remarks>Use <see cref="HtmlChartCompareTray.Collapse"/> for charts in cards and report sections, where the empty space reads as a gap.
    /// The content below then moves down when a reader selects the first mark, as a result of their own action.</remarks>
    public HtmlChartCompareTray CompareTray { get; set; } = HtmlChartCompareTray.ReserveSpace;

    /// <summary>Gets or sets the toolbar presentation. The default is the floating <see cref="HtmlChartToolbarLayout.Compact"/>.</summary>
    public HtmlChartToolbarLayout Toolbar { get; set; } = HtmlChartToolbarLayout.Compact;

    /// <summary>Gets or sets where the chart frame sits when its container is wider than the chart. The default is <see cref="HtmlChartFrameAlignment.Center"/>.</summary>
    /// <remarks>Static SVG and PNG output has no frame and sits at the inline start of its container; use <see cref="HtmlChartFrameAlignment.Start"/> to match it. The value is a stylesheet hook, so it works under a strict CSP and with split external assets.</remarks>
    public HtmlChartFrameAlignment FrameAlignment { get; set; } = HtmlChartFrameAlignment.Center;

    /// <summary>
    /// Gets the tooltip content, acquisition, timing and position options.
    /// </summary>
    public HtmlChartTooltipOptions Tooltip { get; } = new HtmlChartTooltipOptions();

    /// <summary>Gets the crosshair presentation options.</summary>
    public HtmlChartCrosshairOptions Crosshair { get; } = new HtmlChartCrosshairOptions();

    /// <summary>Gets the transient mark and branch emphasis options.</summary>
    public HtmlChartHighlightOptions Highlight { get; } = new HtmlChartHighlightOptions();

    /// <summary>Gets opt-in progress editing through the existing native host-preparation connection.</summary>
    public HtmlChartProgressEditingOptions ProgressEditing { get; } = new HtmlChartProgressEditingOptions();

    /// <summary>Gets opt-in editing of Gantt lane items, classic Gantt tasks and state timeline segments, with host validation. Off by default.</summary>
    /// <remarks>Use <see cref="HtmlInteractiveAssetFiles.Charts(ChartForgeX.Core.Chart, HtmlChartInteractionOptions)"/>
    /// when writing shared assets for a page with schedule editing.</remarks>
    public HtmlChartScheduleEditingOptions ScheduleEditing { get; } = new HtmlChartScheduleEditingOptions();

    /// <summary>Gets optional source-domain navigator, range preset and position scrollbar controls.</summary>
    public HtmlChartXNavigationOptions XNavigation { get; } = new HtmlChartXNavigationOptions();

    /// <summary>Gets the child charts that bar and line categories open, embedded or supplied by the host on demand.</summary>
    public HtmlChartDrilldownOptions Drilldown { get; } = new HtmlChartDrilldownOptions();

    // A saved navigator windows the drawing in the browser, so it selects the standalone reader as zoom does.
    internal ChartInteractionFeatures ReaderFeatures => XNavigation.Enabled ? Interaction.Features | ChartInteractionFeatures.Zoom : Interaction.Features;

    /// <summary>Gets HTML control translations, language and direction independently from native data formatting.</summary>
    public HtmlChartLocalization Localization { get; } = new HtmlChartLocalization();

    private static string? NormalizeOptionalText(string? value, string parameterName) {
        if (value == null) return null;
        var trimmed = value.Trim();
        if (trimmed.Length == 0) throw new ArgumentException("HTML interaction option values must not be empty.", parameterName);
        return trimmed;
    }
}

/// <summary>Controls how a fixed-design SVG behaves inside a responsive HTML container.</summary>
public enum HtmlChartResponsiveLayout {
    /// <summary>Always scales the full chart to the available width.</summary>
    Fit,
    /// <summary>Preserves a readable minimum chart width inside a contained horizontal viewport on narrow screens.</summary>
    Readable,
    /// <summary>Uses a separately prepared native drawing in narrow containers, retaining interaction state.</summary>
    Adaptive
}

/// <summary>Controls where an interactive chart frame sits inside a wider container.</summary>
public enum HtmlChartFrameAlignment {
    /// <summary>Centers the frame inside the chart section.</summary>
    Center,
    /// <summary>Places the frame at the inline start of its container, like static SVG output.</summary>
    Start,
    /// <summary>Places the frame at the inline end of its container.</summary>
    End
}

/// <summary>Controls when the mouse wheel zooms a chart.</summary>
public enum HtmlChartWheelZoom {
    /// <summary>The wheel zooms whenever the pointer is over the plot, as in a full-page chart.</summary>
    Always,
    /// <summary>The wheel zooms only with Ctrl or ⌘ held. A plain wheel scrolls the page and briefly shows how to zoom.</summary>
    WithModifier
}

/// <summary>Controls whether an empty compare tray keeps its space below the chart.</summary>
public enum HtmlChartCompareTray {
    /// <summary>The empty tray keeps its space, so selecting a mark moves nothing on the page.</summary>
    ReserveSpace,
    /// <summary>The empty tray takes no space and opens below the chart when a mark is selected.</summary>
    Collapse
}

/// <summary>Controls the chart toolbar's frame and button density.</summary>
public enum HtmlChartToolbarLayout {
    /// <summary>Uses right-aligned compact buttons without a surrounding band.</summary>
    Compact,
    /// <summary>Uses the framed toolbar band.</summary>
    Band
}
