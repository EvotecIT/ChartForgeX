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

    [Fact]
    public void AScheduleReportsALineOutsideItsRangeAndTellsUnnamedAnnotationsApart() {
        var start = new DateTime(2026, 3, 2);
        var chart = new Chart().Size(800, 320).GanttTask("Build", start, start.AddDays(5), 0)
            .XAxis(axis => axis.Bounds(start.ToOADate(), start.AddDays(5).ToOADate()))
            .VerticalLine(start.AddDays(1), "Review").VerticalBand(start.AddDays(2), start.AddDays(3), "Freeze").VerticalLine(start.AddDays(400), "Audit");
        var svg = XDocument.Parse(chart.ToSvg());

        Assert.Contains(chart.Prepare(VisualExportRequest.ForChart(chart).Context).Diagnostics, item => item.Code == "annotation.outside-scale");
        Assert.Single(Role(svg, "annotation-line"));
        Assert.Equal(new[] { "annotation-0", "annotation-1", "annotation-2" },
            Role(svg, "annotation").Select(group => (string?)group.Attribute("data-cfx-source-id") ?? (string?)group.Attribute("id")).OrderBy(id => id));
    }

    private static Chart Bounded() => new Chart().Size(600, 320).Line("Load", new[] { new ChartPoint(1, 2), new ChartPoint(2, 6), new ChartPoint(3, 4) })
        .YAxis(axis => axis.Bounds(0, 10)).XAxis(axis => axis.Bounds(1, 3));

    private static XElement[] Role(XDocument svg, string role) => svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();
}
