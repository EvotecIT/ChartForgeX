using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Themes;

namespace ChartForgeX.Html;

public sealed partial class HtmlChartRenderer {
    /// <summary>The standard dashboard widths: desktop card, tablet and phone.</summary>
    public static IReadOnlyList<int> StandardWidths { get; } = Array.AsReadOnly(new[] { 800, 600, 390 });

    /// <summary>Renders one native drawing per width and lets the container choose between them, without script.</summary>
    /// <param name="chart">The chart; its authored size is restored afterwards.</param>
    /// <param name="idScope">A stable scope; each drawing gets its own ID scope inside it.</param>
    /// <param name="widths">Drawing widths in CSS pixels, at least two, each from 160 to 8192.
    /// Defaults to <see cref="StandardWidths"/>.</param>
    /// <returns>A fragment that shows the widest drawing that fits its container, or the narrowest one scaled down.
    /// Every drawing is prepared natively at its own width, so ticks, captions and legends are laid out for that width,
    /// and grows until the next one takes over; the widest keeps its native width.</returns>
    /// <remarks>The container query needs a browser from 2023 or later; older browsers show the narrowest drawing.
    /// Print shows the widest drawing. The drawings are compact: they keep links, tooltips and accessible names, but no
    /// interaction metadata. Use <c>ToSvg</c> or an interactive chart where scripts read the marks.</remarks>
    public string RenderWidths(Chart chart, string idScope, params int[] widths) => RenderWidths(chart, new HtmlWidthSetOptions(), idScope, widths);

    /// <summary>Renders one native drawing per width, as <see cref="RenderWidths(Chart, string, int[])"/> does, and optionally the
    /// chart's data for scripts.</summary>
    /// <param name="chart">The chart; its authored size is restored afterwards.</param>
    /// <param name="options">Whether the fragment carries the data block and hover positions.</param>
    /// <param name="idScope">A stable scope; each drawing gets its own ID scope inside it.</param>
    /// <param name="widths">Drawing widths in CSS pixels, at least two, each from 160 to 8192.
    /// Defaults to <see cref="StandardWidths"/>.</param>
    /// <returns>The fragment. The data block is one <c>script</c> element of type <c>application/json</c> inside it: browsers never run it, so
    /// content security policies do not apply to it.</returns>
    public string RenderWidths(Chart chart, HtmlWidthSetOptions options, string idScope, params int[] widths) {
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (idScope == null) throw new ArgumentNullException(nameof(idScope));
        var ordered = (widths == null || widths.Length == 0 ? StandardWidths.ToArray() : widths).Distinct().OrderByDescending(width => width).ToArray();
        if (ordered.Length < 2 || ordered.Any(width => width < 160 || width > 8192))
            throw new ArgumentOutOfRangeException(nameof(widths), "A width set needs at least two widths from 160 to 8192 pixels.");
        var size = chart.Options.Size;
        var writer = new HtmlMarkupWriter();
        // An Auto chart follows the viewer's colour scheme in every drawing, unless the caller supplied colour variables.
        var auto = AutoThemeStyle.ForHtml(chart.Options.Theme, chart.Options.ThemeMode, chart.Options.SvgColorVariables);
        var paints = new CompactSvgPaints();
        var textures = new VisualSceneSvgRenderer.WidthSetTextures(VisualSvgOptions.ShortNamespace(idScope + "|textures"));
        var drawings = new List<CompactSvgDrawing>(ordered.Length);
        var block = options.IncludeData || options.Hover ? new ChartDataBlock(chart, options.MaxRows) : null;
        var hover = block != null && options.Hover && block.SupportsHover;
        var prepared = new List<(int Width, PreparedVisual Prepared)>();
        IReadOnlyDictionary<int, string>? seriesPaints = null;
        try {
            foreach (var width in ordered) {
                chart.Size(width, size.Height);
                var scope = VisualSvgOptions.ShortNamespace(idScope + "|w" + N(width));
                var svgOptions = new VisualSvgOptions(scope, chart.Options.SvgColorVariables, responsive: true).WithPatternTiles().AsWidthSetDrawing();
                if (auto != null) svgOptions = svgOptions.WithColorScope(auto.Variables).WithSharedFont();
                var visual = chart.PrepareNamingTimeZoneOnce(staticWidth: !hover);
                if (hover) {
                    prepared.Add((width, visual));
                    seriesPaints ??= VisualSceneSvgRenderer.SeriesPaints(visual.Scene, svgOptions);
                }
                var svg = visual.ToSvg(svgOptions);
                var drawing = CompactSvgDrawing.Create(svg, scope);
                textures.Collect(visual.Scene, svgOptions, drawing, scope);
                paints.Collect(drawing.Root);
                drawings.Add(drawing);
            }
        } finally {
            chart.Size(size.Width, size.Height);
        }
        writer.StartElement("style").EndStartElement().RawTrusted(string.Concat(drawings.SelectMany(drawing => drawing.StyleSheets).Distinct()))
            .RawTrusted(WidthSetCss(ordered)).RawTrusted(paints.Apply()).RawTrusted(textures.Rules()).EndElement().RawTrusted(auto?.StyleElement);
        writer.StartElement("div").Attribute("class", "chartforgex-widths").Attribute("data-cfx-widths", string.Join(" ", ordered.Select(N)))
            .Attribute(VisualSceneSvgRenderer.TextureScope, textures.Scope)
            .Attribute(AutoThemeStyle.ScopeAttribute, auto?.Id).Attribute(AutoThemeStyle.Attribute, auto == null ? null : AutoThemeStyle.AttributeValue).EndStartElement();
        for (var i = 0; i < ordered.Length; i++) {
            var markup = new SvgMarkupWriter(4096);
            drawings[i].Root.Write(markup);
            writer.StartElement("div").Attribute("class", "chartforgex-chart")
                .Attribute("data-cfx-width", N(ordered[i]))
                .Attribute("data-cfx-from", i == ordered.Length - 1 ? "0" : N(ordered[i]))
                .Attribute("data-cfx-until", i == 0 ? null : N(ordered[i - 1]))
                .EndStartElement().RawTrusted(markup.Build()).EndElement();
        }
        writer.RawTrusted(textures.Patterns());
        if (block != null) writer.StartElement("script").Attribute("type", "application/json").BooleanAttribute(HtmlWidthSetOptions.DataAttribute).EndStartElement()
            .RawTrusted(block.ToJson(prepared, seriesPaints)).EndElement();
        writer.EndElement();
        return HtmlStrictStyles.Apply(writer.Build(), _nonce);
    }

    // The switching rules name their complete width set, so different sets on one page cannot select each other's
    // drawings, while equal sets share identical rules.
    private static string WidthSetCss(IReadOnlyList<int> descending) {
        var set = ".chartforgex-widths[data-cfx-widths=\"" + string.Join(" ", descending.Select(N)) + "\"]>";
        var css = new System.Text.StringBuilder(".chartforgex-widths{container-type:inline-size;width:100%}")
            .Append(".chartforgex-widths>[data-cfx-width]{display:none;box-sizing:border-box;overflow:visible}")
            .Append(".chartforgex-widths>[data-cfx-width] svg{display:block;width:100%;height:auto;max-width:100%}")
            .Append(".chartforgex-widths>[data-cfx-from=\"0\"]{display:block}");
        // A drawing grows until the next one takes over, so a card between two widths has no gap. The widest keeps its native
        // width, like an ordinary fragment. Browsers without container queries stop the narrowest at the same size.
        for (var i = 0; i < descending.Count; i++)
            css.Append(set).Append("[data-cfx-width=\"").Append(N(descending[i])).Append("\"]{max-width:").Append(N(descending[Math.Max(0, i - 1)])).Append("px}");
        foreach (var width in descending.Take(descending.Count - 1).Reverse())
            css.Append("@container (min-width:").Append(N(width)).Append("px){")
                .Append(set).Append("[data-cfx-from=\"").Append(N(width)).Append("\"]{display:block}")
                .Append(set).Append("[data-cfx-until=\"").Append(N(width)).Append("\"]{display:none}}");
        css.Append("@media print{").Append(set).Append("[data-cfx-width]{display:none}").Append(set).Append("[data-cfx-width=\"")
            .Append(N(descending[0])).Append("\"]{display:block}}");
        return css.ToString();
    }

    private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
}
