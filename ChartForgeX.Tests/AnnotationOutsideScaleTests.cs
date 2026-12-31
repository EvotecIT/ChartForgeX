using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class AnnotationOutsideScaleTests {
    [Fact]
    public void ALineBeyondTheAxisIsDescribedButNotDrawnAtTheEdge() {
        var chart = Bounded().HorizontalLine(20, "Limit").HorizontalLine(10, "Edge");
        var svg = XDocument.Parse(chart.ToSvg());
        Assert.Single(Role(svg, "annotation-line"));
        Assert.Equal("Edge", Assert.Single(Role(svg, "annotation-label")).Value);
        var limit = Role(svg, "annotation").Single(group => (string?)group.Attribute("data-cfx-value") == "20");
        Assert.Contains("outside the axis range", (string?)limit.Attribute("data-cfx-description"));
        Assert.Contains(chart.Prepare(VisualExportRequest.ForChart(chart).Context).Diagnostics, item => item.Code == "annotation.outside-scale");
    }

    [Fact]
    public void ABandKeepsOnlyThePartInsideTheAxis() {
        var svg = XDocument.Parse(Bounded().HorizontalBand(5, 20, "Partly").HorizontalBand(12, 20, "Beyond").VerticalBand(30, 40, "Later").ToSvg());
        Assert.Single(Role(svg, "annotation-band"));
        Assert.Equal("Partly", Assert.Single(Role(svg, "annotation-label")).Value);
    }

    private static Chart Bounded() => new Chart().Size(600, 320).Line("Load", new[] { new ChartPoint(1, 2), new ChartPoint(2, 6), new ChartPoint(3, 4) })
        .YAxis(axis => axis.Bounds(0, 10)).XAxis(axis => axis.Bounds(1, 3));

    private static XElement[] Role(XDocument svg, string role) => svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();
}
