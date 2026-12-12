using System.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioJunctionTests {
    [Fact]
    public void BranchBeforeTrunkUsesNearestSegmentAndKeepsAllCaptions() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="branch" edge="1" parent="1" target="bus"><mxGeometry relative="1">
              <mxPoint x="150" y="200" as="sourcePoint"/></mxGeometry></mxCell>
            <mxCell id="bus" edge="1" parent="1" value="Bus"><mxGeometry relative="1">
              <mxPoint x="40" y="60" as="sourcePoint"/><mxPoint x="440" y="60" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="a" vertex="1" parent="bus" style="edgeLabel;fontColor=#FF0000;labelBackgroundColor=#FFFFAA;" value="One"><mxGeometry relative="1" x="-0.7" y="24"/></mxCell>
            <mxCell id="b" vertex="1" parent="bus" style="edgeLabel;" value="Two"><mxGeometry relative="1" x="-0.4" y="-24"/></mxCell>
            <mxCell id="c" vertex="1" parent="bus" style="edgeLabel;" value="Three"><mxGeometry relative="1" x="0.6"><mxPoint as="offset" y="28"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var envelope = result.Topology.ToInterchangeEnvelope();
        Assert.Equal(2, envelope.Edges.Count);
        Assert.Single(envelope.Nodes.Single(node => node.Id == "a").Topology!.SurfacePaths);
        Assert.Contains("L 150 60", envelope.Edges.Single(edge => edge.Id == "branch").Topology!.PathGeometry!.PathData);
        var text = System.Xml.Linq.XDocument.Parse(result.Artifact.ToSvg()).Root!.Value;
        foreach (var value in new[] { "Bus", "One", "Two", "Three" }) Assert.Contains(value, text);
        Assert.NotEmpty(result.Artifact.ToPng());
    }

    [Theory]
    [InlineData("")]
    [InlineData("edgeStyle=orthogonalEdgeStyle;")]
    public void BranchStopsAtVisibleBusInsteadOfItsSourceCenter(string style) {
        var page = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="branch" edge="1" parent="1" source="bus"><mxGeometry relative="1">
              <mxPoint x="150" y="200" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="s" vertex="1" parent="1"><mxGeometry x="20" y="40" width="200" height="40"/></mxCell>
            <mxCell id="t" vertex="1" parent="1"><mxGeometry x="400" y="40" width="40" height="40"/></mxCell>
            <mxCell id="bus" edge="1" parent="1" style="{style}" source="s" target="t"><mxGeometry relative="1"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var branch = page.Topology.ToInterchangeEnvelope().Edges.Single(e => e.Id == "branch");
        Assert.StartsWith("M 220 60 ", branch.Topology!.PathGeometry!.PathData);
    }

    [Theory]
    [InlineData("process")]
    [InlineData("decision")]
    [InlineData("manual_input")]
    [InlineData("predefined_process")]
    [InlineData("terminator")]
    public void RendersFlowchartSymbolsOffline(string name) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="symbol" vertex="1" parent="1" style="shape=mxgraph.flowchart.{name};"><mxGeometry width="150" height="70"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        Assert.NotEmpty(Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes).Topology!.SurfacePaths);
    }

    [Theory]
    [InlineData("probe.dot", true)]
    [InlineData("probe.badge", false)]
    [InlineData("probe.missing", false)]
    public void ComposesLocalStencilsAndRejectsCyclesAndMissingParts(string nested, bool valid) {
        var options = new DrawioRenderOptions();
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse($"""
            <shapes name="probe">
              <shape name="Dot"><foreground><ellipse x="0" y="0" w="100" h="100"/><fillstroke/></foreground></shape>
              <shape name="Badge"><foreground><include-shape name="{nested}" x="20" y="10" w="40" h="20"/></foreground></shape>
            </shapes>
            """));
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="badge" vertex="1" parent="1" style="shape=probe.badge;"><mxGeometry width="100" height="100"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(options);
        if (!valid) {
            Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());
            return;
        }
        result.ThrowIfLoss();
        var path = Assert.Single(Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes).Topology!.SurfacePaths);
        Assert.Contains("60 20", path.PathData);
    }
}
