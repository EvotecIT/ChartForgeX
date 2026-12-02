using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class NativeTopologySurfacePathTests {
    [Fact]
    public void FittedSurfaceReplaysGeometryAndStrokeAtTheCapturedScale() {
        var chart = new TopologyChart { PreserveManualGeometry = true, Viewport = new TopologyViewport(120, 80, 8) };
        chart.Nodes.Add(new TopologyNode {
            Id = "machine", ShowLabel = false, X = 24, Y = 24, Width = 200, Height = 80, Shape = TopologyNodeShape.Rectangle
        });
        chart.Nodes[0].SurfacePaths.Add(new TopologyPathDecoration("body", "M 10 5 L 190 5 L 190 75 L 10 75",
            ChartColor.FromHex("#DC6F20"), ChartColor.FromHex("#16212C"), 10, true, new[] { 10d, 6d }));
        var prepared = chart.Prepare(new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false });
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(prepared.ToArtifact().ToInterchangeJson());
        var node = Assert.Single(envelope.Nodes);
        Assert.InRange(node.Width!.Value, 50, 119);
        Assert.InRange(node.Topology!.SurfacePaths[0].StrokeWidth, 2, 6);

        var restored = envelope.ToTopologyChart().Prepare();
        var originalStroke = Surface(prepared.ToSvg());
        var restoredStroke = Surface(restored.ToSvg());
        foreach (var attribute in new[] { "d", "stroke-width", "stroke-dasharray" })
            Assert.Equal((string?)originalStroke.Attribute(attribute), (string?)restoredStroke.Attribute(attribute));
    }

    [Fact]
    public void CustomDotSurfaceKeepsTheMiterTipInsideTheNaturalViewport() {
        var chart = SharpSurface();
        var prepared = chart.Prepare();
        var node = Assert.Single(prepared.ToInterchangeEnvelope().Nodes);
        Assert.True(node.X >= 14);
        var png = RasterImageDecoder.Decode(prepared.ToPng());
        var x = (int)Math.Ceiling(node.X!.Value - 9);
        var y = (int)Math.Floor(node.Y!.Value + 10);
        var pixel = png.Pixels.AsSpan((y * png.Width + x) * 4, 4).ToArray();
        Assert.Equal(new byte[] { 0x10, 0x20, 0x30, 0xff }, pixel);
    }

    [Fact]
    public void LiveForceControlsRejectAnOtherwiseUnstyledCustomSurface() {
        var options = new TopologyRenderOptions { Html = { Interactions = true, ForceGraphControls = true } };
        Assert.Throws<NotSupportedException>(() => SharpSurface().ToSvg(options));
    }

    private static TopologyChart SharpSurface() {
        var chart = new TopologyChart { PreserveManualGeometry = true, Viewport = new TopologyViewport(42, 42, 0) };
        chart.Nodes.Add(new TopologyNode {
            Id = "sharp", ShowLabel = false, Width = 22, Height = 20, DisplayMode = TopologyNodeDisplayMode.Dot
        });
        chart.Nodes[0].SurfacePaths.Add(new TopologyPathDecoration("sharp-body", "M 20 4 L 0 10 L 20 16",
            stroke: ChartColor.FromHex("#102030"), strokeWidth: 8));
        return chart;
    }

    private static XElement Surface(string svg) => Assert.Single(XDocument.Parse(svg).Descendants(),
        item => item.Name.LocalName == "path" && (string?)item.Attribute("data-cfx-role") == "topology-node-surface");
}
