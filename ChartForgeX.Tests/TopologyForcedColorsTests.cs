using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// A topology can keep its status marks in their colours in forced-colours mode, as charts can, without pinning the node
/// and group cards whose labels sit on the canvas.
/// </summary>
public sealed class TopologyForcedColorsTests {
    [Fact]
    public void PinStateColorsInForcedColors_IsOptIn() {
        Assert.DoesNotContain("forced-color-adjust", Diagram().ToSvg(), StringComparison.Ordinal);
        Assert.False(new TopologyRenderOptions().PinStateColorsInForcedColors);

        var pinned = Diagram().ToSvg("report", new TopologyRenderOptions().PinStateColorsInForcedColors());
        var document = XDocument.Parse(pinned);
        var groups = document.Descendants().Where(element => (string?)element.Attribute("data-cfx-pin-state-colors") == "true").ToArray();
        Assert.NotEmpty(groups);
        Assert.All(groups, group => Assert.Equal("forced-color-adjust:none", (string?)group.Attribute("style")));
        Assert.Contains(groups, group => group.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-marker"));
        Assert.Contains(groups, group => group.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-status"));
        Assert.Contains(groups, group => group.Ancestors().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-legend-item"));
        // Pin only status ink; card labels and surfaces remain available to forced-color adaptation.
        Assert.DoesNotContain(groups.SelectMany(group => group.Descendants()), element =>
            (string?)element.Attribute("data-cfx-role") == "topology-node" || (string?)element.Attribute("data-cfx-role") == "topology-group");

        Assert.Equal(Diagram().ToPng(), Diagram().ToPng(new TopologyRenderOptions().PinStateColorsInForcedColors()));
    }

    [Fact]
    public void PinStateColorsInForcedColors_UsesBoundedGroupsWithoutStylesheets() {
        var svg = Diagram().ToSvg(new TopologyRenderOptions { IncludeCss = false, PinStateColorsInForcedColors = true });
        Assert.Contains("style=\"forced-color-adjust:none\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("font-synthesis", svg, StringComparison.Ordinal);
        var styles = XDocument.Parse(Diagram().ToSvg(new TopologyRenderOptions { IncludeCss = false })).Descendants()
            .Where(element => element.Name.LocalName == "style").Select(element => element.Value);
        // Shared embedded-font palette declarations are allowed; topology pinning must stay bounded to its groups.
        Assert.DoesNotContain(styles, style => style.Contains("forced-color-adjust", StringComparison.Ordinal));
    }

    private static TopologyChart Diagram() => new TopologyChart().Id("sites").Viewport(new TopologyViewport(720, 420))
        .Group("waw", "Warsaw", n => n.Status(TopologyHealthStatus.Warning))
        .Node("dc1", "DC01", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("waw"))
        .Node("dc2", "DC02", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("waw"))
        .Node("dc3", "DC03", n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning))
        .Edge("a", "dc1", "dc2", n => n.Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward))
        .Edge("b", "dc2", "dc3", n => n.Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional))
        .Legend(new TopologyLegend("Health").Status("Healthy", TopologyHealthStatus.Healthy).Status("Critical", TopologyHealthStatus.Critical));
}
