using System;
using System.Collections.Generic;
using System.Text;
using ChartForgeX.Rendering;

namespace ChartForgeX.Interactivity.Html;

/// <summary>An asset-free interactive chart section and the detached scene used to render it.</summary>
/// <remarks>The section and prepared visual are captured together by one preparation. They do not retain
/// the mutable chart or configuration callback. Register the shared HTML assets once in the host document.</remarks>
public sealed class HtmlChartSection {
    internal HtmlChartSection(string html, PreparedVisual preparedVisual, PreparedVisual? narrowPreparedVisual = null, VisualSvgOptions? svgOptions = null)
        : this(html, preparedVisual, narrowPreparedVisual, svgOptions, null, null) { }
    internal HtmlChartSection(string html, PreparedVisual preparedVisual, PreparedVisual? narrowPreparedVisual, VisualSvgOptions? svgOptions,
        VisualSvgEmission? wideEmission, VisualSvgEmission? narrowEmission, IReadOnlyList<HtmlCapturedFontAssets.Payload>? fontPayloads = null) {
        Html = html; _fontPayloads = fontPayloads == null ? Array.Empty<HtmlCapturedFontAssets.Payload>() : System.Linq.Enumerable.ToArray(fontPayloads);
        SvgOptions = svgOptions ?? new VisualSvgOptions();
        WideEmission = wideEmission; NarrowEmission = narrowEmission;
        PreparedVisual = preparedVisual;
        NarrowPreparedVisual = narrowPreparedVisual;
    }

    private readonly IReadOnlyList<HtmlCapturedFontAssets.Payload> _fontPayloads;
    // The generated root observation omits its own font bytes. Embedded drawings keep their independent records.
    internal string TransitionHtml {
        get {
            if (_fontPayloads.Count == 0) return Html;
            var destination = new StringBuilder();
            var cursor = 0;
            foreach (var payload in _fontPayloads) {
                // The renderer appends the root's font records after all embedded sections.
                var offset = Html.LastIndexOf(payload.Full, StringComparison.Ordinal);
                if (offset < cursor)
                    throw new InvalidOperationException("A native font transition requires its exact captured root payload.");
                destination.Append(Html, cursor, offset - cursor).Append(payload.Observation);
                cursor = offset + payload.Full.Length;
            }
            return destination.Append(Html, cursor, Html.Length - cursor).ToString();
        }
    }
    internal bool UsesFrameAlignment { get; set; }
    internal VisualSvgOptions SvgOptions { get; }
    internal VisualSvgEmission? WideEmission { get; }
    internal VisualSvgEmission? NarrowEmission { get; }
    internal (HtmlChartFeatureBundles Bundles, bool FullRuntime, bool BrowserFonts) DrilldownAssets { get; set; }

    /// <summary>Gets the interactive section markup, without stylesheet or script assets.</summary>
    public string Html { get; }

    /// <summary>Gets the detached native scene and X projection matching the section markup.</summary>
    public PreparedVisual PreparedVisual { get; }

    /// <summary>
    /// Gets the scoped stylesheet that lets a <see cref="ThemeMode.Auto"/> section follow the viewer's colour scheme, or null
    /// for an explicit mode or a chart with its own SVG colour variables. Register it once per distinct theme in the host
    /// document, as plain CSS; the section root carries the <c>data-cfx-auto-theme</c> scope it targets.
    /// </summary>
    public string? AutoThemeStyleSheet { get; internal set; }

    /// <summary>Gets the detached narrow scene embedded by adaptive layout, or null for a single drawing.</summary>
    public PreparedVisual? NarrowPreparedVisual { get; }
}
