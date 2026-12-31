using System.Xml.Linq;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class NativeTopologyResponsiveTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResponsivePolicySurvivesConveniencePreparationFittingAndMotion(bool responsive) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 360, 20)).Legend((TopologyLegend?)null)
            .Node("source", "Source", 40, 100, n => n.Width(100).Height(60))
            .Node("target", "Target", 900, 100, n => n.Width(100).Height(60))
            .Edge("route", "source", "target");
        var options = new TopologyRenderOptions { IncludeLegend = false, ResponsiveSvg = responsive };
        var expected = responsive ? "max-width:100%;height:auto;display:block" : null;
        Assert.Equal(expected, (string?)XDocument.Parse(chart.ToSvg(options)).Root!.Attribute("style"));
        var prepared = chart.Prepare(options);
        Assert.Equal(expected, (string?)XDocument.Parse(prepared.ToSvg()).Root!.Attribute("style"));
        var fitted = XDocument.Parse(prepared.WithOutputSize(600, 200).ToSvg());
        Assert.Equal(expected, (string?)fitted.Root!.Attribute("style"));
        Assert.Equal(600, (double)fitted.Root.Attribute("width")!);
        var animated = XDocument.Parse(chart.Motion(TopologyMotionOptions.RoutePulseForEdges("route"), options).ToSvg());
        Assert.Equal(expected, (string?)animated.Root!.Attribute("style"));
        Assert.Contains(animated.Descendants(), element => element.Name.LocalName == "animateMotion");
    }
}
