using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.Svg;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioCommonShapesTests {
    [Fact]
    public void SwimlaneHeadersKeepBothOrientationsAndAuthoredChildPlacementAcrossStaticOutputs() {
        var result = Workflow().Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson());
        var top = Assert.Single(envelope.Groups, group => group.Id == "lane-intake");
        var left = Assert.Single(envelope.Groups, group => group.Id == "lane-dispatch");
        var child = Assert.Single(envelope.Nodes, node => node.Id == "dispatch");
        Assert.Equal(left.Id, child.GroupId);
        Assert.Equal(75, child.X!.Value - left.X!.Value, 5);
        Assert.Equal(57, child.Y!.Value - left.Y!.Value, 5);
        Assert.Equal(33, top.Topology!.HeaderBand!.Thickness);
        Assert.False(top.Topology.HeaderBand.OnLeft);
        Assert.Equal(35, left.Topology!.HeaderBand!.Thickness);
        Assert.True(left.Topology.HeaderBand.OnLeft);

        CheckSvg(result.Artifact.ToSvg());
        CheckPng(result.Artifact.ToPng());
        Assert.Contains("rotate(-90 ", result.Artifact.ToHtmlPage(), StringComparison.Ordinal);

        var replay = envelope.ToTopologyChart().Prepare().ToArtifact();
        CheckSvg(replay.ToSvg());
        CheckPng(replay.ToPng());

        static void CheckSvg(string svg) {
            var root = XDocument.Parse(svg);
            Assert.Equal(2, root.Descendants().Count(element => Role(element) == "topology-group-divider"));
            var titles = root.Descendants().Where(element => Role(element) == "topology-group-label").ToArray();
            var dispatch = Assert.Single(titles, element => element.Value == "Dispatch");
            Assert.Contains(dispatch.Ancestors(), element => ((string?)element.Attribute("transform"))?.StartsWith("rotate(-90 ", StringComparison.Ordinal) == true);
            var intake = Assert.Single(titles, element => element.Value == "Service desk");
            Assert.DoesNotContain(intake.Ancestors(), element => element.Attribute("transform") != null);
        }

        void CheckPng(byte[] bytes) {
            var png = RasterImageDecoder.Decode(bytes);
            Assert.Equal(new byte[] { 242, 174, 56, 255 }, Pixel(png, top.X + 12, top.Y + 12));
            Assert.Equal(new byte[] { 250, 237, 215, 255 }, Pixel(png, top.X + 12, top.Y + 55));
            Assert.Equal(new byte[] { 113, 180, 144, 255 }, Pixel(png, left.X + 12, left.Y + 12));
            Assert.Equal(new byte[] { 233, 245, 237, 255 }, Pixel(png, left.X + 47, left.Y + 12));
        }
    }

    [Fact]
    public void NonSquareCommonPolygonsMatchMeasuredEditorContoursAndRasterSilhouettes() {
        var result = Workflow().Pages[1].Render(new DrawioRenderOptions { RequireLossless = true });
        var envelope = result.Topology.ToInterchangeEnvelope();
        var png = RasterImageDecoder.Decode(result.Artifact.ToPng());
        var shapes = new[] {
            (Id: "triangle", Path: "M 0 0 L 106 43 L 0 86", Fill: new byte[] { 207, 53, 99, 255 }, InteriorX: 30, CornerX: 100),
            (Id: "hexagon", Path: "M 27.5 0 L 82.5 0 L 110 43 L 82.5 86 L 27.5 86 L 0 43", Fill: new byte[] { 64, 139, 185, 255 }, InteriorX: 55, CornerX: 4),
            (Id: "parallelogram", Path: "M 0 86 L 23 0 L 115 0 L 92 86", Fill: new byte[] { 98, 142, 57, 255 }, InteriorX: 55, CornerX: 4)
        };
        foreach (var shape in shapes) {
            var node = Assert.Single(envelope.Nodes, node => node.Id == shape.Id);
            var surface = Assert.Single(node.Topology!.SurfacePaths);
            Assert.Equal(shape.Path, surface.PathData);
            Assert.True(surface.Close);
            Assert.Equal(shape.Fill, Pixel(png, node.X + shape.InteriorX, node.Y + 67));
            Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(png, node.X + shape.CornerX, node.Y + 4));
        }
        var svg = XDocument.Parse(result.Artifact.ToSvg());
        Assert.Equal(3, svg.Descendants().Count(element => element.Name.LocalName == "path" && Role(element) == "topology-node-surface"));
    }

    [Fact]
    public void GroupOnlyWrappedSwimlaneKeepsItsCaptionRowsAfterPortableReplay() {
        var page = Assert.Single(DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="lane" parent="1" vertex="1" value="Alpha Bravo Delta Gamma"
                      style="swimlane;startSize=92;whiteSpace=wrap;">
                <mxGeometry width="54" height="130" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);
        var result = page.Render(new DrawioRenderOptions { RequireLossless = true });
        var replay = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson()).ToTopologyChart().Prepare().ToArtifact();

        var expected = new[] { "Alpha", "Bravo", "Delta", "Gamma" };
        Assert.Equal(expected, CaptionRows(result.Artifact.ToSvg()));
        Assert.Equal(expected, CaptionRows(replay.ToSvg()));

        static string[] CaptionRows(string svg) => XDocument.Parse(svg).Descendants()
            .Where(element => Role(element) == "topology-group-label").Select(element => element.Value).ToArray();
    }

    [Fact]
    public void DashedSwimlaneKeepsUsableStrokeAndReportsTheApproximatedDashPhase() {
        var page = Assert.Single(DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="lane" parent="1" vertex="1" style="swimlane;startSize=23;dashed=1;dashPattern=5 3;">
                <mxGeometry width="103" height="77" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);
        var result = page.Render();
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal("lane", warning.CellId);
        Assert.Equal("UnsupportedFeature", warning.Code);
        Assert.Contains("dash phase", warning.Message, StringComparison.Ordinal);
        var outline = Assert.Single(XDocument.Parse(result.Artifact.ToSvg()).Descendants(),
            element => Role(element) == "topology-group-surface");
        Assert.Equal("5 3", (string?)outline.Attribute("stroke-dasharray"));
        Assert.Throws<DrawioFidelityException>(() => page.Render(new DrawioRenderOptions { RequireLossless = true }));
    }

    [Fact]
    public void DocumentWaveAndUmlSeparatorUseTheirOwnContoursAcrossVectorAndRaster() {
        var page = Assert.Single(DrawioDocument.Parse("""
            <mxGraphModel grid="0" page="0" background="#ffffff" adaptiveColors="none"><root>
                <mxCell id="0"/><mxCell id="1" parent="0"/>
                <mxCell id="record" parent="1" vertex="1" style="shape=document;fillColor=#67B1E1;strokeColor=none;shadow=0;">
                    <mxGeometry x="20" y="20" width="120" height="80" as="geometry"/>
                </mxCell>
                <mxCell id="separator" parent="1" vertex="1" style="line;strokeColor=#375168;strokeWidth=2;">
                    <mxGeometry x="20" y="120" width="160" height="8" as="geometry"/>
                </mxCell>
                <mxCell id="connection" parent="1" edge="1" source="record" target="separator"
                        style="edgeStyle=none;endArrow=none;exitX=0.5;exitY=1;entryX=0;entryY=0.5;">
                    <mxGeometry relative="1" as="geometry"/>
                </mxCell>
            </root></mxGraphModel>
            """).Pages);
        var result = page.Render(new DrawioRenderOptions { RequireLossless = true });
        var nodes = result.Topology.ToInterchangeEnvelope().Nodes;
        var record = Assert.Single(nodes, node => node.Id == "record");
        var separator = Assert.Single(nodes, node => node.Id == "separator");
        var svg = XDocument.Parse(result.Artifact.ToSvg());
        var paths = svg.Descendants().Where(element => element.Name.LocalName == "path" && Role(element) == "topology-node-surface")
            .Select(element => SvgPathData.Parse((string)element.Attribute("d")!)).ToArray();
        Assert.Equal(2, paths.Length);
        Assert.Equal(new[] { 'M', 'L', 'L', 'C', 'C', 'Z' }, paths[0].Commands.Select(command => command.Command));
        Assert.Equal(record.Y!.Value + 53.6, paths[0].Commands[3].Values[1], 3);
        Assert.Equal(record.Y.Value + 82.4, paths[0].Commands[4].Values[1], 3);
        Assert.Equal(new[] { 'M', 'L' }, paths[1].Commands.Select(command => command.Command));
        Assert.Equal(new[] { separator.X!.Value, separator.Y!.Value + 4 }, paths[1].Commands[0].Values);
        Assert.Equal(new[] { separator.X.Value + 160, separator.Y.Value + 4 }, paths[1].Commands[1].Values);

        var png = RasterImageDecoder.Decode(result.Artifact.ToPng());
        Assert.Equal(new byte[] { 103, 177, 225, 255 }, Pixel(png, record.X + 30, record.Y + 73));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(png, record.X + 90, record.Y + 73));
        Assert.Equal(new byte[] { 55, 81, 104, 255 }, Pixel(png, separator.X + 60, separator.Y + 4));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(png, separator.X + 60, separator.Y + 1));
    }

    [Fact]
    public void ProcessLanesAndDatabaseRimRemainSeparateFromFilledBodies() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="store" parent="1" vertex="1" style="shape=cylinder3;size=12;fillColor=#FF9900;strokeWidth=3;">
                <mxGeometry x="20" y="20" width="100" height="80"/></mxCell>
              <mxCell id="process" parent="1" vertex="1" style="shape=process;direction=south;size=0.2;fillColor=#FF9900;strokeWidth=3;">
                <mxGeometry x="150" y="20" width="100" height="80"/></mxCell>
              <mxCell id="cloud" parent="1" vertex="1" style="ellipse;shape=cloud;fillColor=#FF9900;">
                <mxGeometry x="280" y="20" width="100" height="80"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson());
        var png = RasterImageDecoder.Decode(envelope.ToTopologyChart().Prepare().ToArtifact().ToPng());
        var orange = new byte[] { 255, 153, 0, 255 };
        var black = new byte[] { 0, 0, 0, 255 };
        var white = new byte[] { 255, 255, 255, 255 };
        var store = Assert.Single(envelope.Nodes, n => n.Id == "store");
        Assert.Equal(black, Pixel(png, store.X + 50, store.Y + 24));
        Assert.Equal(orange, Pixel(png, store.X + 50, store.Y + 12));
        Assert.Equal(white, Pixel(png, store.X + 2, store.Y + 1));
        var process = Assert.Single(envelope.Nodes, n => n.Id == "process");
        Assert.Equal(black, Pixel(png, process.X + 50, process.Y + 16));
        Assert.Equal(black, Pixel(png, process.X + 50, process.Y + 64));
        var cloud = Assert.Single(envelope.Nodes, n => n.Id == "cloud");
        Assert.Equal(white, Pixel(png, cloud.X + 50, cloud.Y + 2));
        Assert.Equal(orange, Pixel(png, cloud.X + 50, cloud.Y + 40));
    }

    [Fact]
    public void SequenceFrameLeavesActivationBarsAndHorizontalMessagesVisible() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="client" parent="1" vertex="1" value="Client" style="shape=umlLifeline;participant=umlActor;">
                <mxGeometry x="80" y="60" width="20" height="210"/></mxCell>
              <mxCell id="request" parent="client" vertex="1" style="perimeter=orthogonalPerimeter;fillColor=#FF9900;">
                <mxGeometry x="5" y="80" width="10" height="100"/></mxCell>
              <mxCell id="server" parent="1" vertex="1" value="Server" style="shape=umlLifeline;">
                <mxGeometry x="250" y="60" width="100" height="210"/></mxCell>
              <mxCell id="reply" parent="server" vertex="1" style="perimeter=orthogonalPerimeter;">
                <mxGeometry x="45" y="100" width="10" height="30"/></mxCell>
              <mxCell id="send" edge="1" parent="1" source="request" target="reply" style="entryX=0;entryY=0;strokeWidth=3;"/>
              <mxCell id="frame" parent="1" vertex="1" value="sd" style="shape=umlFrame;fillColor=#CCAA00;">
                <mxGeometry x="20" y="20" width="380" height="290"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var envelope = result.Topology.ToInterchangeEnvelope();
        var route = Assert.Single(envelope.Edges).ResolvedRoute;
        Assert.All(route, p => Assert.Equal(160, p.Y, 5));
        var png = RasterImageDecoder.Decode(result.Artifact.ToPng());
        Assert.Equal(new byte[] { 255, 153, 0, 255 }, Pixel(png, 90, 180));
        var ink = Pixel(png, 196, 160);
        Assert.All(ink.Take(3), channel => Assert.InRange(channel, (byte)0, (byte)16));
        Assert.Equal(255, ink[3]);
        var text = XDocument.Parse(result.Artifact.ToSvg()).Root!.Value;
        Assert.Contains("Client", text);
        Assert.Contains("Server", text);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 0)]
    [InlineData(100, 1)]
    public void HollowTerminalsLeaveTheUnderlyingGroupVisible(int opacity, int dashed) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="g" parent="1" vertex="1" style="swimlane;swimlaneFillColor=#FF9900;">
                <mxGeometry x="20" y="20" width="260" height="140"/></mxCell>
              <mxCell id="link" parent="g" edge="1" style="startArrow=oval;startFill=0;endArrow=oval;endFill=0;opacity={opacity};dashed={dashed};">
                <mxGeometry relative="1"><mxPoint x="30" y="80" as="sourcePoint"/>
                  <mxPoint x="230" y="80" as="targetPoint"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var replay = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson()).ToTopologyChart().Prepare().ToArtifact();
        foreach (var artifact in new[] { result.Artifact, replay }) {
            var svg = XDocument.Parse(artifact.ToSvg());
            Assert.DoesNotContain(svg.Descendants(), el => Role(el) == "topology-marker" && (string?)el.Attribute("fill") is not (null or "none"));
            var png = RasterImageDecoder.Decode(artifact.ToPng());
            Assert.Equal(new byte[] { 255, 153, 0, 255 }, Pixel(png, 53, 100));
            Assert.Equal(new byte[] { 255, 153, 0, 255 }, Pixel(png, 247, 100));
            Assert.Equal(opacity != 0, Enumerable.Range(90, 20).Any(x => Pixel(png, x, 100)[1] < 153));
        }
    }

    [Fact]
    public void ThickFrameBorderBehindAnEarlierShapeReportsStackingLoss() {
        var page = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="box" parent="1" vertex="1" style="strokeColor=none;">
                <mxGeometry x="85" y="160" width="10" height="10"/></mxCell>
              <mxCell id="frame" parent="1" vertex="1" style="shape=umlFrame;strokeWidth=20;">
                <mxGeometry x="100" y="100" width="100" height="100"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0];
        Assert.Contains(page.Render().Diagnostics, d => d.Code == "StackingApproximated" && d.CellId == "frame");
        Assert.Throws<DrawioFidelityException>(() => page.Render(new DrawioRenderOptions { RequireLossless = true }));
    }

    [Fact]
    public void LifelineStemBehindAnEarlierShapeReportsStackingLoss() {
        var page = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="box" parent="1" vertex="1"><mxGeometry x="20" y="120" width="120" height="60"/></mxCell>
              <mxCell id="line" parent="1" vertex="1" style="shape=umlLifeline;">
                <mxGeometry x="20" y="40" width="100" height="200"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0];
        Assert.Contains(page.Render().Diagnostics, d => d.Code == "StackingApproximated" && d.CellId == "line");
    }

    private static DrawioDocument Workflow() {
        using var source = File.OpenRead(DrawioImportTests.Fixture("workflow-shapes.drawio"));
        return DrawioDocument.Load(source);
    }

    private static string? Role(XElement element) => (string?)element.Attribute("data-cfx-role");

    private static byte[] Pixel(RgbaImage png, double? x, double? y) {
        var pixel = ((int)y!.Value * png.Width + (int)x!.Value) * 4;
        return png.Pixels.AsSpan(pixel, 4).ToArray();
    }
}
