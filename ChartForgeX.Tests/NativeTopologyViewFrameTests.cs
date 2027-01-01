using System.Linq;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class NativeTopologyViewFrameTests {
    [Fact]
    public void FocusedViewHeadingsUseTheSameSingleFrameReservationAsSourceHeadings() {
        var source = Diagram().Title("Source").Subtitle("Source detail");
        var view = new TopologyView { Id = "focused", Title = "Focused network", Subtitle = "Selected services" };
        var options = new TopologyRenderOptions { IncludeLegend = false, View = view };
        var focused = source.Prepare(options);
        var plain = Diagram().Title(view.Title!).Subtitle(view.Subtitle!).Prepare(new TopologyRenderOptions { IncludeLegend = false });
        var envelope = focused.ToInterchangeEnvelope(); var ordinary = plain.ToInterchangeEnvelope();
        Assert.Equal("network-focused", envelope.Id);
        Assert.Equal(view.Title, envelope.Title); Assert.Equal(view.Subtitle, envelope.Subtitle);
        Assert.Equal(view.Title, focused.Visual.Accessibility.Name);
        Assert.Equal(ordinary.Width, envelope.Width); Assert.Equal(ordinary.Height, envelope.Height);
        foreach (var node in envelope.Nodes) {
            var expected = ordinary.Nodes.Single(item => item.Id == node.Id);
            Assert.Equal(expected.X, node.X); Assert.Equal(expected.Y, node.Y);
            Assert.Equal(expected.Width, node.Width); Assert.Equal(expected.Height, node.Height);
        }
        Assert.Equal("Source", source.Title); Assert.Equal("Source detail", source.Subtitle);
        Assert.Equal("Focused network", view.Title); Assert.Equal("Selected services", options.View!.Subtitle);
    }

    private static TopologyChart Diagram() => new TopologyChart().Id("network").Viewport(new TopologyViewport(480, 300, 20)).Legend((TopologyLegend?)null)
        .Node("left", "Left", 20, 20, n => n.Width(100).Height(64))
        .Node("right", "Right", 300, 20, n => n.Width(100).Height(64))
        .Edge("link", "left", "right", n => n.Routing(TopologyEdgeRouting.Straight));
}
