using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class StaticDenseBarTests {
    private const int Dense = DensePolyline.MinimumPoints + 904;

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void DenseBarsBecomeOnePathThatKeepsBothExtremes(bool horizontal) {
        var values = Enumerable.Range(0, 20_000).Select(index => new ChartPoint(index, index == 8_321 ? 90 : index == 14_654 ? -80 : 5 + index % 7)).ToArray();
        var chart = Bars(values, horizontal);
        var svg = chart.ToSvg();
        Assert.Empty(Role(svg, "point")); Assert.True(svg.Length < 1_000_000, $"{svg.Length} characters");
        var bars = Assert.Single(Role(svg, horizontal ? "horizontal-bar" : "bar"));
        // The axis ends on both extremes, so the bars must reach from one end of the plot to the other.
        var plot = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions.Where(region => region.Role == "point").Select(region => region.Bounds).ToArray();
        var numbers = Regex.Matches((string)bars.Attribute("d")!, @"-?\d+(\.\d+)?").Select(match => double.Parse(match.Value, CultureInfo.InvariantCulture)).ToArray();
        var ends = numbers.Where((_, index) => index % 2 == (horizontal ? 0 : 1)).ToArray();
        Assert.Equal(plot.Min(bounds => horizontal ? bounds.Left : bounds.Top), ends.Min(), 1);
        Assert.Equal(plot.Max(bounds => horizontal ? bounds.Right : bounds.Bottom), ends.Max(), 1);
    }

    [Fact]
    public void ABarWithItsOwnColourKeepsItsElement() {
        var chart = Bars(Enumerable.Range(0, Dense).Select(index => new ChartPoint(index, 1 + index % 9)).ToArray(), false);
        chart.Series[0].PointColor(700, ChartColor.FromHex("#aa0000"));
        var kept = Assert.Single(Role(chart.ToSvg(), "point"));
        Assert.Equal("700", (string?)kept.Attribute("data-cfx-point"));
        Assert.Equal(3, Role(chart.ToSvg(), "bar").Length);
    }

    [Fact]
    public void ShortSeriesAndReadingOutputsKeepEveryBar() {
        var points = Enumerable.Range(0, Dense).Select(index => new ChartPoint(index, 1 + index % 9)).ToArray();
        Assert.Equal(DensePolyline.MinimumPoints - 1, Role(Bars(points.Take(DensePolyline.MinimumPoints - 1).ToArray(), false).ToSvg(), "point").Length);
        var chart = Bars(points, false);
        Assert.Equal(Dense, chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions.Count(region => region.Role == "point"));
    }

    private static Chart Bars(ChartPoint[] points, bool horizontal) {
        var chart = new Chart().Size(800, 440).Legend(false);
        return horizontal ? chart.HorizontalBar("Load", points) : chart.Bar("Load", points);
    }

    private static XElement[] Role(string svg, string role) => XDocument.Parse(svg).Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();
}
