using System;
using ChartForgeX.Core;
using ChartForgeX.Rendering;

namespace ChartForgeX.Html;

public sealed partial class HtmlChartRenderer {
    /// <summary>The class of the hidden element that holds a chart's data block on its own (<see cref="RenderDataBlock"/>).</summary>
    public const string DataBlockClass = "chartforgex-data-block";

    /// <summary>
    /// Writes only the chart's data block, for a host that draws the chart another way (an interactive chart, say) and still
    /// offers its values as a table. The fragment is one hidden element of class <see cref="DataBlockClass"/> holding the same
    /// inert <c>script type="application/json"</c> block that <see cref="RenderWidths(Chart, HtmlWidthSetOptions, string, int[])"/>
    /// writes; <c>CfxEnhance.data</c> reads it given that element or one that holds it.
    /// </summary>
    /// <param name="chart">The chart.</param>
    /// <param name="maxRows">The most rows a table keeps; null keeps them all.</param>
    /// <returns>The fragment. It carries no drawing and no hover positions; browsers never run the block, so content security
    /// policies do not apply to it.</returns>
    public string RenderDataBlock(Chart chart, int? maxRows = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (maxRows is int limit && limit < 0) throw new ArgumentOutOfRangeException(nameof(maxRows), "The row limit must be zero or greater.");
        var block = new ChartDataBlock(chart, maxRows);
        return new HtmlMarkupWriter()
            .StartElement("div").Attribute("class", DataBlockClass).BooleanAttribute("hidden").EndStartElement()
            .StartElement("script").Attribute("type", "application/json").BooleanAttribute(HtmlWidthSetOptions.DataAttribute).EndStartElement()
            .RawTrusted(block.ToJson(Array.Empty<(int, PreparedVisual)>(), null)).EndElement()
            .EndElement().Build();
    }
}
