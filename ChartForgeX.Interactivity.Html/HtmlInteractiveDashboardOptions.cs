using System;
using System.Collections.Generic;
using ChartForgeX.Interactivity;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Holds settings used by the self-contained HTML dashboard interaction adapter.
/// </summary>
[Fluent]
public sealed class HtmlInteractiveDashboardOptions {
    private string? _pageTitle;
    private string? _idScope;
    private string? _nonce;
    private int _columns = 2;

    /// <summary>Gets or sets whether the dashboard includes native host APIs or a feature-selected offline reader runtime.</summary>
    public HtmlChartRuntime Runtime { get; set; } = HtmlChartRuntime.Full;

    /// <summary>
    /// Initializes a new instance of the <see cref="HtmlInteractiveDashboardOptions"/> class.
    /// </summary>
    public HtmlInteractiveDashboardOptions() {
        Interaction = ChartInteractionOptions.ReportReview();
        IncludeResetButton = true;
        ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
    }

    /// <summary>
    /// Gets the host-neutral interaction options shared by all dashboard charts.
    /// </summary>
    public ChartInteractionOptions Interaction { get; }

    /// <summary>
    /// Gets or sets the optional HTML document title.
    /// </summary>
    public string? PageTitle {
        get => _pageTitle;
        set => _pageTitle = NormalizeOptionalText(value, nameof(value));
    }

    /// <summary>
    /// Gets or sets a deterministic ID scope used for generated child chart IDs.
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
    /// Gets or sets shared asset references. When set, the page links the chart runtime and stylesheet from
    /// <see cref="HtmlAssetReferences.BasePath"/> instead of inlining them (see <see cref="HtmlInteractiveAssetFiles.Charts()"/>
    /// or its runtime/features overload for standalone dashboards).
    /// </summary>
    public HtmlAssetReferences? ExternalAssets { get; set; }

    /// <summary>Gets or sets the WOFF2 file names and SHA-256 hex digests already supplied by the page host.</summary>
    /// <remarks>Only matching faces are omitted. See <see cref="ChartForgeX.Typography.ChartFontAssets.WebFontHashes"/>.</remarks>
    public IReadOnlyDictionary<string, string>? HostFontHashes { get; set; }

    /// <summary>
    /// Gets or sets the preferred dashboard column count.
    /// </summary>
    public int Columns {
        get => _columns;
        set {
            if (value < 1 || value > 4) throw new ArgumentOutOfRangeException(nameof(value), "Dashboard columns must be between 1 and 4.");
            _columns = value;
        }
    }

    /// <summary>
    /// Gets or sets whether each chart includes a contextual "Reset view" button. The button stays hidden until
    /// the reader selects marks, zooms, pans, brushes, mutes, or isolates series, and hides again after the view is reset.
    /// </summary>
    public bool IncludeResetButton { get; set; }

    /// <summary>Gets or sets how every dashboard chart sizes itself in its column. The default fits each chart to its column;
    /// set <see cref="HtmlChartResponsiveLayout.Readable"/> to keep the full design size inside a horizontal scroller.</summary>
    public HtmlChartResponsiveLayout ResponsiveLayout { get; set; }

    /// <summary>Gets the narrow drawing and container breakpoint shared by every adaptive dashboard chart.</summary>
    public HtmlChartAdaptiveLayoutOptions Adaptive { get; } = new HtmlChartAdaptiveLayoutOptions();

    /// <summary>Gets or sets whether one legend above the charts replaces their own. The default is false.</summary>
    /// <remarks>Entries that read the same (name, colour and key) appear once. With
    /// <see cref="ChartInteractionFeatures.LegendToggles"/> each entry shows or hides its series in every chart that has it.
    /// A downloaded chart keeps its own legend. Charts with a legend at the side, with values in it or with a colour scale keep theirs on the page too.</remarks>
    public bool SharedLegend { get; set; }

    /// <summary>Gets or sets the toolbar presentation shared by every chart. The default is the floating compact toolbar.</summary>
    public HtmlChartToolbarLayout Toolbar { get; set; } = HtmlChartToolbarLayout.Compact;

    /// <summary>
    /// Gets the tooltip content, acquisition, timing and position options shared by every dashboard chart.
    /// </summary>
    public HtmlChartTooltipOptions Tooltip { get; } = new HtmlChartTooltipOptions();

    /// <summary>Gets the crosshair presentation options shared by every dashboard chart.</summary>
    public HtmlChartCrosshairOptions Crosshair { get; } = new HtmlChartCrosshairOptions();

    /// <summary>Gets the transient mark and branch emphasis options shared by every dashboard chart.</summary>
    public HtmlChartHighlightOptions Highlight { get; } = new HtmlChartHighlightOptions();

    /// <summary>Gets load and transition motion applied to every child chart. Motion honours reduced-motion preferences.</summary>
    public HtmlChartMotionOptions Motion { get; } = new HtmlChartMotionOptions();

    /// <summary>Gets control translations, language and direction shared by the dashboard charts.</summary>
    public HtmlChartLocalization Localization { get; } = new HtmlChartLocalization();

    private static string? NormalizeOptionalText(string? value, string parameterName) {
        if (value == null) return null;
        var trimmed = value.Trim();
        if (trimmed.Length == 0) throw new ArgumentException("HTML dashboard option values must not be empty.", parameterName);
        return trimmed;
    }
}
