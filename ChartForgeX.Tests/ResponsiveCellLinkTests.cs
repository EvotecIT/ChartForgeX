using System.Linq;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ResponsiveCellLinkTests {
    [Fact]
    public void LinkedCellsKeepTheirNamesAndPaintWithoutLosingNeighbouringMarks() {
        var root = HtmlCompactSvg.Compact("""
            <svg xmlns="http://www.w3.org/2000/svg" role="img">
              <g data-cfx-role="heatmap-cell" id="cell1" data-cfx-row="west">
                <a data-cfx-role="heatmap-cell-link" href="#one" tabindex="-1">
                  <title>Up &amp; running</title>
                  <rect data-cfx-role="heatmap-cell-shape" stroke="none" stroke-width="2" />
                </a>
              </g>
              <g data-cfx-role="heatmap-cell">
                <a data-cfx-role="heatmap-cell-link" href="#two"><title>Down</title></a>
                <text>Check</text>
              </g>
            </svg>
            """, 480);
        Assert.Equal("group", (string?)root.Attribute("role"));
        var link = root.Elements().First();
        Assert.Equal("a", link.Name.LocalName);
        Assert.Equal("heatmap-cell", (string?)link.Attribute("data-cfx-role"));
        Assert.Equal("#one", (string?)link.Attribute("href"));
        Assert.Equal("west", (string?)link.Attribute("data-cfx-row"));
        Assert.Null(link.Attribute("id"));
        Assert.Null(link.Attribute("tabindex"));
        Assert.Equal("Up & running", link.Elements().First().Value);
        Assert.Null(link.Elements().Last().Attribute("stroke-width"));
        Assert.Equal("Check", root.Elements().Last().Elements().Last().Value);
    }
}
