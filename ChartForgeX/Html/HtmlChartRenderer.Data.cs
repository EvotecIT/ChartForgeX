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
    /// <summary>The class of the element a data chart fragment (<see cref="TryRenderData"/>) draws into.</summary>
    public const string DataChartClass = "chartforgex-data";

    /// <summary>
    /// Returns whether the browser renderer can draw the chart from its data, as <see cref="TryRenderData"/> writes it: categorical
    /// heatmaps, state timelines, and line, area, stacked-area, column, stacked column and bar charts whose series share one kind and one value axis, and scatters.
    /// Horizontal limits and bands are drawn on all of these but bars, heatmaps and timelines.
    /// Lines and areas may be straight or step at the same position in every series. Series are judged with the theme's defaults
    /// for their kind resolved, as the native renderer draws them.
    /// </summary>
    /// <remarks>A scatter is drawn from up to 250,000 points a series on a numeric or time axis and a linear value axis, with its series colours and radii, axis bounds,
    /// titles, units, formats, labels, tooltips and observation ids. It is refused with a series of another kind; markers with a shape, fill or outline; a radius of zero or above 100;
    /// points with a marker, colour or pattern of their own; value-mapped colours, semantic roles or series states; visible data labels, suppressed tooltips, labels or tooltips over 1,800 characters or on a decimated series;
    /// secondary, additional, hidden, reversed, logarithmic or crossed axes, named positions, authored grid styles, axis lines, minor ticks, tick spacing, caption density, angles or groups;
    /// authored tick formats, counts or spacing over time; a subtitle, a hidden grid, a sparkline, marks outside the plot, and custom, per-point or partial legends.</remarks>
    /// <param name="chart">The chart.</param>
    /// <returns>False for every other chart, and for charts with a subtitle, mark options, item styles or point colours, series charts with visible data labels, tooltip formatters, hidden axes or grids, sparklines or custom or partial legends, other annotations, plot regions, additional value axes, uneven category
    /// positions, a logarithmic or bounded category axis, a reversed axis, a value axis that isn't linear or has set bounds, smooth, dashed or restyled lines, series that step differently, ordinal or session time spacing, normalized stacks, more than one stacked-area group,
    /// aligned stacked-area missing-data policies with a missing value, horizontal bars stacked by the bar mode,
    /// text longer than 2,000 characters, links with control characters, line breaks or skipped samples the data doesn't mark, samples out of row order, time samples between two milliseconds, more than 32 series, 10,000 categories (250,000 for lines and areas) or 1,000,000 values, or a
    /// heatmap of more than 5,000 rows, 1,000 columns, 250,000 cells, or no state or more than 64. State timelines need instants on an elapsed time axis without authored tick labels, open groups, and at most 1,000 lanes and 20,000 periods.</returns>
    public static bool CanRenderData(Chart chart) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        return ChartDataBlock.DrawingType(chart) != null;
    }

    /// <summary>
    /// Writes the chart as its data, which the browser draws at the width of its container, in place of the drawings of
    /// <see cref="RenderWidths(Chart, HtmlWidthSetOptions, string, int[])"/>. The fragment is one element of class
    /// <see cref="DataChartClass"/> that holds the inert data block; the page loads the data reader and the browser renderer
    /// (<c>HtmlChartDataAssets.ReaderScriptFile</c> and <c>HtmlDataChartAssets.ScriptFile</c> in ChartForgeX.Interactivity.Html),
    /// which draw every such element when the page loads and when one is added later.
    /// </summary>
    /// <param name="chart">The chart.</param>
    /// <param name="options">Hover values for line, area, stacked-area and scatter charts and the row limit for tables. A series chart with more rows than <see cref="HtmlWidthSetOptions.MaxRows"/>
    /// isn't written as data, so the browser never draws part of a chart; the caller writes its width set instead.</param>
    /// <param name="idScope">A stable scope for the drawing's identifiers.</param>
    /// <param name="html">The fragment, or an empty string when the chart can't be drawn from its data.</param>
    /// <returns>True when <paramref name="html"/> holds the fragment; false when <see cref="CanRenderData"/> is false, so the caller
    /// writes <see cref="RenderWidths(Chart, HtmlWidthSetOptions, string, int[])"/> instead.</returns>
    /// <remarks>The browser draws the chart's marks, names, legend and axis captions from the data, with its tooltips and links;
    /// it doesn't repeat the native typography or every layout rule. The block is a <c>script</c> element of type
    /// <c>application/json</c>, which browsers never run, so content security policies don't apply to it. Without scripts the
    /// element stays empty, so pages that must read without scripts use the width set.</remarks>
    public bool TryRenderData(Chart chart, HtmlWidthSetOptions options, string idScope, out string html) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (idScope == null) throw new ArgumentNullException(nameof(idScope));
        html = string.Empty;
        // Labels and tooltips a scatter writes with callbacks are taken once.
        chart = ChartDataBlock.WithPointTexts(chart);
        var type = ChartDataBlock.DrawingType(chart);
        if (type == null || type != "heatmap" && options.MaxRows is int limit && Rows(chart, type) > limit) return false;
        var name = chart.Accessibility.Name ?? (!string.IsNullOrWhiteSpace(chart.Title) ? chart.Title : chart.Options.Labels.UntitledChart);
        var description = chart.Accessibility.Description ?? chart.Options.Labels.Describe(ChartAccessibleDescription.Facts(chart));
        var height = chart.Options.Size.Height;
        // An Auto chart paints with the same custom properties as its width set, so it follows the page's colour scheme and
        // the shared colour roles; host colour variables are used as given.
        var auto = AutoThemeStyle.ForHtml(chart.Options.Theme, chart.Options.ThemeMode, chart.Options.SvgColorVariables);
        var variables = auto?.Variables ?? chart.Options.SvgColorVariables;
        var drawing = new ChartDataDrawing(type, height, string.IsNullOrWhiteSpace(chart.Title) ? null : chart.Title, description) { Variables = variables };
        if (type == "scatter") drawing.Scatter = ChartDataBlock.Scatter(chart);
        if (type is "line" or "area" or "stacked-area" or "scatter") drawing.Live = (options.LiveMaximumPoints, new ChartDataSource(chart).IsTime ? options.LiveMaximumAge?.TotalMilliseconds : null);
        if (options.RangeNavigation && (type == "timeline" || drawing.Scatter?.Zooms == true || type is "line" or "area" or "stacked-area" && new ChartDataSource(chart).IsTime))
            drawing.Range = (type == "scatter" ? null : options.RangeGroup, chart.Options.Labels.ResetRange);
        var block = new ChartDataBlock(chart, options.MaxRows) { Drawing = drawing };
        // Series take the paint their native legend shows.
        IReadOnlyDictionary<int, string>? seriesPaints = null;
        if (type is not ("heatmap" or "timeline")) {
            var svgOptions = new VisualSvgOptions(VisualSvgOptions.ShortNamespace(idScope), chart.Options.SvgColorVariables, responsive: true);
            if (auto != null) svgOptions = svgOptions.WithColorScope(auto.Variables).WithSharedFont();
            seriesPaints = VisualSceneSvgRenderer.SeriesPaints(chart, svgOptions);
        }
        var writer = new HtmlMarkupWriter();
        if (auto != null) writer.RawTrusted(auto.StyleElement);
        // The height is reserved before the browser draws, so the page doesn't move when the chart appears.
        writer.StartElement("div").Attribute("class", DataChartClass).Attribute("data-cfx-data-chart", type)
            .Attribute("data-cfx-scope", VisualSvgOptions.ShortNamespace(idScope)).Attribute("role", "figure").Attribute("aria-label", name)
            .Attribute("data-cfx-hover", options.Hover && (type is "line" or "area" or "stacked-area" or "scatter") ? chart.Options.Labels.NoData : null)
            .Attribute(AutoThemeStyle.ScopeAttribute, auto?.Id).Attribute(AutoThemeStyle.Attribute, auto == null ? null : AutoThemeStyle.AttributeValue)
            .Attribute("style", "min-height:" + Math.Round((double)height).ToString(CultureInfo.InvariantCulture) + "px").EndStartElement();
        writer.StartElement("script").Attribute("type", "application/json").BooleanAttribute(HtmlWidthSetOptions.DataAttribute).EndStartElement()
            .RawTrusted(block.ToJson(Array.Empty<(int, PreparedVisual)>(), seriesPaints)).EndElement();
        writer.EndElement();
        html = HtmlStrictStyles.Apply(writer.Build(), _nonce);
        return true;
    }

    private static int Rows(Chart chart, string type) {
        var source = new ChartDataSource(chart);
        return type == "timeline" ? source.Lanes.Sum(lane => lane.Periods.Count) : source.Keys().Length;
    }
}
