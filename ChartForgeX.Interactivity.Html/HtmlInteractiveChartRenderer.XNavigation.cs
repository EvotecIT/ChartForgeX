using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Rendering;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlInteractiveChartRenderer {
    private static string BuildXNavigation(Chart chart, HtmlChartInteractionOptions options, PreparedVisual prepared,
        VisualRenderContext context, ChartCartesianViewport? viewport, string scope, PreparedVisual? fullDrawing = null) {
        if (!options.XNavigation.Enabled || prepared.XProjection == null) return string.Empty;
        // A saved page names why it cannot window this chart without a host; a connected host still prepares it natively.
        var issues = HtmlChartXNavigationSupport.Diagnose(chart, prepared).Select(issue => issue.Issue.ToString()).Distinct().ToArray();
        var writer = new HtmlMarkupWriter();
        writer.StartElement("div").Attribute("class", "cfx-x-navigation").Attribute("data-cfx-x-navigation", "true")
            .Attribute("data-cfx-x-standalone-issues", issues.Length == 0 ? null : string.Join(" ", issues))
            .Attribute("role", "group").Attribute("aria-label", options.Localization[HtmlChartText.XNavigation])
            .BooleanAttribute("hidden").EndStartElement()
            .StartElement("div").Attribute("class", "cfx-x-navigation__header").EndStartElement()
            .StartElement("strong").Text(options.Localization[HtmlChartText.XNavigation]).EndElement()
            .StartElement("div").Attribute("class", "cfx-x-navigation__presets").EndStartElement();
        var index = 0;
        foreach (var preset in options.XNavigation.RangePresets) {
            if (preset == null) throw new ArgumentException("Range presets must not contain null.", nameof(options));
            writer.StartElement("button").Attribute("type", "button").Attribute("class", "cfx-tool")
                .Attribute("data-cfx-x-preset", preset.SpanBefore(prepared.XProjection.FullMinimum, prepared.XProjection.FullMaximum, chart.Options.XAxis).ToString("R", CultureInfo.InvariantCulture))
                .Attribute("data-cfx-x-control", "preset-" + (index++).ToString(CultureInfo.InvariantCulture))
                .Attribute("aria-pressed", "false").EndStartElement().Text(preset.Label).EndElement();
        }
        writer.StartElement("button").Attribute("type", "button").Attribute("class", "cfx-tool")
            .Attribute("data-cfx-x-full", "true").Attribute("data-cfx-x-control", "full")
            .Attribute("aria-pressed", "true").EndStartElement().Text(options.Localization[HtmlChartText.XFullRange]).EndElement()
            .EndElement().EndElement();
        if (options.XNavigation.IncludeNavigator) {
            // Reuse the real full-domain scene, drawn as a data image so its IDs stay outside the main chart's
            // interaction/query surface. The image is decorative and stretched, so it is written compact: no semantic
            // catalog, and none of the text or fonts, which only the drawing above it can show legibly.
            var full = fullDrawing ?? (viewport == null ? prepared : chart.Prepare(context));
            var plot = full.XProjection!.PlotBounds;
            var svg = full.ToSvg(new VisualSvgOptions(VisualSvgOptions.NamespaceFromExternalId(scope + "-navigator")).WithCompactMarkup().WithoutProductFonts());
            writer.StartElement("div").Attribute("class", "cfx-x-navigation__overview").Attribute("aria-hidden", "true").EndStartElement()
                .StartElement("svg").Attribute("xmlns", "http://www.w3.org/2000/svg")
                .Attribute("viewBox", string.Join(" ", new[] { plot.X, plot.Y, plot.Width, plot.Height }.Select(value => value.ToString("R", CultureInfo.InvariantCulture))))
                .Attribute("preserveAspectRatio", "none").Attribute("focusable", "false").EndStartElement()
                .StartElement("image").Attribute("width", full.Scene.Size.Width.ToString("R", CultureInfo.InvariantCulture))
                .Attribute("height", full.Scene.Size.Height.ToString("R", CultureInfo.InvariantCulture))
                .Attribute("href", ImageDataUri(OverviewText.Replace(svg, string.Empty)))
                .EndStartElement().EndElement().EndElement()
                .StartElement("svg").Attribute("class", "cfx-x-navigation__selection").Attribute("viewBox", "0 0 100 100")
                .Attribute("preserveAspectRatio", "none").EndStartElement()
                .StartElement("rect").Attribute("class", "cfx-x-navigation__window").Attribute("data-cfx-x-window", "true")
                .Attribute("width", "100").Attribute("height", "100").EndStartElement().EndElement()
                .StartElement("line").Attribute("data-cfx-x-edge", "left").Attribute("y1", "35").Attribute("y2", "65").EndStartElement().EndElement()
                .StartElement("line").Attribute("data-cfx-x-edge", "right").Attribute("x1", "100").Attribute("x2", "100")
                .Attribute("y1", "35").Attribute("y2", "65").EndStartElement().EndElement()
                .EndElement()
                .EndElement();
        }
        writer.StartElement("div").Attribute("class", "cfx-x-navigation__limits").EndStartElement();
        WriteXNavigationRange(writer, options, "start", HtmlChartText.XRangeStart);
        WriteXNavigationRange(writer, options, "end", HtmlChartText.XRangeEnd);
        writer.EndElement();
        if (options.XNavigation.IncludeScrollbar) WriteXNavigationRange(writer, options, "position", HtmlChartText.XWindowPosition);
        writer.StartElement("span").Attribute("class", "cfx-x-navigation__status").Attribute("data-cfx-x-status", "true")
            .Attribute("role", "status").Attribute("aria-live", "polite").EndStartElement().EndElement().EndElement();
        return writer.Build();
    }

    private static readonly Regex OverviewText = new("<(text|title|desc)\\b[^>]*>.*?</\\1>", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    // Percent-encoding keeps path data as written; base64 would add a third and hide its repetition from compression.
    private static string ImageDataUri(string svg) {
        var uri = new StringBuilder("data:image/svg+xml;charset=utf-8,", svg.Length + svg.Length / 8);
        foreach (var value in Encoding.UTF8.GetBytes(svg)) {
            if (value is > 31 and < 127 && "%\"#<>&'".IndexOf((char)value) < 0) uri.Append((char)value);
            else uri.Append('%').Append(value.ToString("X2", CultureInfo.InvariantCulture));
        }
        return uri.ToString();
    }

    private static void WriteXNavigationRange(HtmlMarkupWriter writer, HtmlChartInteractionOptions options, string kind, HtmlChartText label) {
        writer.StartElement("label").Attribute("class", "cfx-x-navigation__range").EndStartElement()
            .StartElement("span").EndStartElement().Text(options.Localization[label])
            .StartElement("output").Attribute("data-cfx-x-value", kind).EndStartElement().EndElement().EndElement()
            .StartElement("input").Attribute("type", "range").Attribute("min", "0").Attribute("max", "1").Attribute("step", "any")
            .Attribute("data-cfx-x-range", kind).Attribute("data-cfx-x-control", kind)
            .Attribute("aria-label", options.Localization[label]).BooleanAttribute("disabled").EndVoidElement().EndElement();
    }
}
