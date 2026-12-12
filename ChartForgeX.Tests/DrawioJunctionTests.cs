using System.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioJunctionTests {
    [Theory]
    [InlineData("Label")]
    [InlineData("&lt;b&gt;Label&lt;/b&gt;")]
    public void TextBoxesKeepTheirAuthoredCornersAfterReplay(string label) {
        var page = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="a" vertex="1" parent="1" style="text;html=1;align=left;verticalAlign=top;" value="{label}">
              <mxGeometry width="200" height="90"/></mxCell>
            <mxCell id="b" vertex="1" parent="1" style="text;html=1;align=right;verticalAlign=bottom;" value="{label}">
              <mxGeometry x="240" width="200" height="90"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var artifact = page.Artifact;
        var replay = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson()).ToTopologyChart().ToVisualArtifact();
        Assert.Equal(artifact.ToPng(), replay.ToPng());
        var png = Raster.PngReader.Decode(replay.ToPng());
        var ink = Enumerable.Range(0, png.Width * png.Height)
            .Where(i => png.Pixels[i * 4 + 3] > 128 && png.Pixels[i * 4] < 100)
            .Select(i => (X: i % png.Width, Y: i / png.Width)).ToList();
        Assert.Contains(ink, p => p.X < 60 && p.Y < 35);
        Assert.Contains(ink, p => p.X > png.Width - 60 && p.Y > png.Height - 35);
        Assert.DoesNotContain(ink, p => p.X > 60 && p.X < png.Width - 60);
    }

    [Fact]
    public void PathShapesDoNotAdvertiseRectangularCaptionPlacement() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="a" vertex="1" parent="1" style="shape=triangle;align=right;verticalAlign=top;" value="X">
              <mxGeometry width="200" height="100"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());
        var node = Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes);
        Assert.Null(node.Topology!.PrimaryLabelAlignment);
        Assert.Null(node.Topology.ContentVerticalAlignment);
        Assert.DoesNotContain("drawio.align", node.Extensions.Keys);
    }

    [Fact]
    public void RelativeCaptionUsesTheExteriorBendsOfAnOrthogonalLoop() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="box" vertex="1" parent="1"><mxGeometry x="40" y="40" width="80" height="80"/></mxCell>
            <mxCell id="loop" edge="1" parent="1" source="box" target="box" value="Loop"
              style="edgeStyle=orthogonalEdgeStyle;rounded=0;exitX=0.5;exitY=0;entryX=1;entryY=0.5;"><mxGeometry relative="1"/></mxCell>
            <mxCell id="extra" vertex="1" parent="loop" style="edgeLabel;" value="Extra"><mxGeometry relative="1" x="-0.5"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var graph = result.Topology.ToInterchangeEnvelope();
        var box = graph.Nodes.Single(n => n.Id == "box");
        var extra = graph.Nodes.Single(n => n.Id == "extra");
        var route = Assert.Single(graph.Edges).ResolvedRoute;
        Assert.True(extra.Y + extra.Height / 2 < box.Y);
        Assert.Equal(route[1].Y, extra.Y + extra.Height / 2);
        Assert.Contains(result.Diagnostics, d => d.Code == "RouteApproximated");
        Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());
    }

    [Fact]
    public void BranchOnAWaypointLoopClipsToThePaintedSegment() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="branch" edge="1" parent="1" target="loop" style="rounded=0;"><mxGeometry relative="1">
              <mxPoint x="85" y="130" as="sourcePoint"/></mxGeometry></mxCell>
            <mxCell id="box" vertex="1" parent="1"><mxGeometry x="40" y="40" width="80" height="80"/></mxCell>
            <mxCell id="loop" edge="1" parent="1" source="box" target="box" style="rounded=0;"><mxGeometry relative="1">
              <Array as="points"><mxPoint x="200" y="80"/><mxPoint x="200" y="10"/><mxPoint x="80" y="10"/></Array>
            </mxGeometry></mxCell></root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var graph = result.Topology.ToInterchangeEnvelope();
        var box = graph.Nodes.Single(n => n.Id == "box");
        var tip = graph.Edges.Single(e => e.Id == "branch").ResolvedRoute.Last();
        Assert.Equal(box.X + box.Width, tip.X);
        Assert.Equal(box.Y + box.Height / 2, tip.Y);
    }

    [Theory]
    [InlineData("left", "top", false)]
    [InlineData("right", "bottom", false)]
    [InlineData("center", "middle", false)]
    [InlineData("unknown", "unknown", true)]
    public void SizedCaptionValidatesContentAlignment(string align, string vertical, bool loss) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="bus" edge="1" parent="1" value="Bus"><mxGeometry relative="1">
              <mxPoint x="40" y="160" as="sourcePoint"/><mxPoint x="440" y="160" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="label" vertex="1" parent="bus" style="edgeLabel;align={align};verticalAlign={vertical};" value="X">
              <mxGeometry relative="1" width="200" height="60" y="80"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        if (!loss) result.ThrowIfLoss();
        else {
            Assert.Contains(result.Diagnostics, d => d.CellId == "label" && d.Message.Contains("'align'"));
            Assert.Contains(result.Diagnostics, d => d.CellId == "label" && d.Message.Contains("'verticalAlign'"));
            Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void MixedPortsStayOrthogonalFromTheTriangleContourToTheRectangle(int targetY) {
        var ports = new[] { ("0.5", "0"), ("1", "0.5"), ("0.5", "1"), ("0", "0.5") };
        foreach (var (x, y) in ports)
        foreach (var (u, v) in ports) {
            var result = DrawioDocument.Parse($"""
                <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
                <mxCell id="s" vertex="1" parent="1" style="shape=triangle;"><mxGeometry width="100" height="100"/></mxCell>
                <mxCell id="t" vertex="1" parent="1"><mxGeometry x="300" y="{targetY}" width="100" height="100"/></mxCell>
                <mxCell id="e" edge="1" parent="1" source="s" target="t"
                  style="edgeStyle=orthogonalEdgeStyle;rounded=0;exitX={x};exitY={y};entryX={u};entryY={v};"><mxGeometry relative="1"/></mxCell>
                </root></mxGraphModel>
                """).Pages[0].Render();
            var graph = result.Topology.ToInterchangeEnvelope();
            var route = Assert.Single(graph.Edges).ResolvedRoute;
            Assert.True(route.Count >= 2);
            if (y == "0") Assert.Equal(graph.Nodes.Single(n => n.Id == "s").Y + 25, route[0].Y);
            if (x == "0") Assert.True(route[1].X < route[0].X);
            if (x == "1") Assert.True(route[1].X > route[0].X);
            if (y == "0") Assert.True(route[1].Y < route[0].Y);
            if (y == "1") Assert.True(route[1].Y > route[0].Y);
            for (var i = 1; i < route.Count; i++)
                Assert.True(route[i].X == route[i - 1].X || route[i].Y == route[i - 1].Y, $"({x},{y}) to ({u},{v})");
        }
    }

    [Theory]
    [InlineData("fontColor=none;", false)]
    [InlineData("textOpacity=0;", false)]
    [InlineData("fontColor=none;labelBackgroundColor=#FFFFFF;", true)]
    [InlineData("fontColor=#FF0000;", true)]
    public void CaptionStackingChecksOnlyVisibleInk(string style, bool visible) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="bus" edge="1" parent="1" value="Bus"><mxGeometry relative="1">
              <mxPoint x="40" y="60" as="sourcePoint"/><mxPoint x="440" y="60" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="caption" vertex="1" parent="bus" style="edgeLabel;{style}" value="Note">
              <mxGeometry relative="0" x="100" y="100" width="200" height="70"/></mxCell>
            <mxCell id="later" edge="1" parent="1"><mxGeometry relative="1">
              <mxPoint x="100" y="120" as="sourcePoint"/><mxPoint x="300" y="120" as="targetPoint"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        Assert.Equal(visible, result.Diagnostics.Any(d => d.Code == "StackingApproximated" && d.CellId == "later"));
        if (!visible) result.ThrowIfLoss();
    }

    [Theory]
    [InlineData("triangle", "")]
    [InlineData("triangle", "exitX=0.5;exitY=0;")]
    [InlineData("mxgraph.flowchart.manual_input", "")]
    public void AutomaticTurnsStartOnThePaintedContour(string shape, string anchor) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="s" vertex="1" parent="1" style="shape={shape};"><mxGeometry y="250" width="100" height="100"/></mxCell>
            <mxCell id="t" vertex="1" parent="1"><mxGeometry x="100" width="100" height="100"/></mxCell>
            <mxCell id="e" edge="1" parent="1" source="s" target="t" style="edgeStyle=orthogonalEdgeStyle;{anchor}"><mxGeometry relative="1"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var graph = result.Topology.ToInterchangeEnvelope();
        var source = graph.Nodes.Single(n => n.Id == "s");
        var start = Assert.Single(graph.Edges).ResolvedRoute.First();
        Assert.Equal(source.X + 50, start.X);
        Assert.Equal(source.Y + (shape == "triangle" ? 25 : 12.5), start.Y);
    }

    [Fact]
    public void SameSideTrunkAndAbsoluteChildCaptionsUsePaintedGeometryAndSourceOrder() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="branch" edge="1" parent="1" target="bus" value="Branch"><mxGeometry relative="1">
              <mxPoint x="140" y="150" as="sourcePoint"/></mxGeometry></mxCell>
            <mxCell id="early" vertex="1" parent="branch" style="edgeLabel;align=right;verticalAlign=bottom;" value="Early"><mxGeometry relative="0" x="50" y="30" width="200" height="70"/></mxCell>
            <mxCell id="s" vertex="1" parent="1"><mxGeometry width="40" height="40"/></mxCell>
            <mxCell id="t" vertex="1" parent="1"><mxGeometry x="200" y="100" width="40" height="40"/></mxCell>
            <mxCell id="bus" edge="1" parent="1" source="s" target="t" value="Bus"
              style="edgeStyle=orthogonalEdgeStyle;exitX=1;exitY=0.5;entryX=1;entryY=0.5;rounded=0;"><mxGeometry relative="1"/></mxCell>
            <mxCell id="late" vertex="1" parent="bus" style="edgeLabel;align=left;" value="Long title&#10;X"><mxGeometry relative="0" x="50" y="30"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var envelope = result.Topology.ToInterchangeEnvelope();
        var captions = envelope.Nodes.Where(n => n.Id == "early" || n.Id == "late").ToList();
        Assert.Equal(new[] { "early", "s", "t", "late" },
            envelope.Nodes.Where(n => n.Id is "early" or "late" or "s" or "t").Select(n => n.Id));
        var origin = envelope.Nodes.Single(n => n.Id == "s");
        Assert.All(captions, n => { Assert.Equal(origin.X + 50, n.X); Assert.Equal(origin.Y + 30, n.Y); });
        Assert.Equal(Typography.TextAlignment.Right, captions[0].Topology!.PrimaryLabelAlignment);
        Assert.Equal(Topology.TopologyLabelVerticalAlignment.Bottom, captions[0].Topology!.ContentVerticalAlignment);
        Assert.Equal(Typography.TextAlignment.Left, captions[1].Topology!.PrimaryLabelAlignment);
        var route = envelope.Edges.Single(e => e.Id == "bus").ResolvedRoute;
        var tip = envelope.Edges.Single(e => e.Id == "branch").ResolvedRoute.Last();
        Assert.Contains(Enumerable.Range(1, route.Count - 1), i =>
            (tip.X - route[i].X) * (tip.X - route[i - 1].X) <= 0 &&
            (tip.Y - route[i].Y) * (tip.Y - route[i - 1].Y) <= 0 &&
            (route[i].X == route[i - 1].X || route[i].Y == route[i - 1].Y));
    }

    [Fact]
    public void StyledCaptionUsesItsOwnFontAndPrecedesALaterOpaqueShape() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="bus" edge="1" parent="1" value="Bus"><mxGeometry relative="1">
              <mxPoint x="40" y="160" as="sourcePoint"/><mxPoint x="440" y="160" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="early" vertex="1" parent="bus" style="edgeLabel;html=1;fontFamily=monospace;fontSize=18;fontStyle=3;"
                value="&lt;b&gt;iiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiii&lt;/b&gt;"><mxGeometry relative="1" y="60"/></mxCell>
            <mxCell id="cover" vertex="1" parent="1"><mxGeometry x="200" y="80" width="100" height="40"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var nodes = result.Topology.ToInterchangeEnvelope().Nodes.Where(n => n.Id is "early" or "cover");
        Assert.Equal(new[] { "early", "cover" }, nodes.Select(n => n.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NestedStencilsShareResolvedDashesAndRespectPaintRestore(bool save) {
        var options = new DrawioRenderOptions { RequireLossless = true };
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse($"""
            <shapes name="probe">
              <shape name="Part" strokewidth="inherit"><foreground>
                <fillcolor color="#FF0000"/><rect w="100" h="100"/><fillstroke/>
              </foreground></shape>
              <shape name="Badge"><foreground>
                <dashed dashed="1"/><dashpattern pattern="4 2"/><fillcolor color="#0000FF"/>
                {(save ? "<save/>" : "")}
                <strokewidth width="6"/>
                <include-shape name="probe.part" x="0" y="0" w="50" h="50"/>
                {(save ? "<restore/>" : "")}
                <rect x="50" y="50" w="50" h="50"/><fillstroke/>
              </foreground></shape>
            </shapes>
            """));
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="badge" vertex="1" parent="1" style="shape=probe.badge;"><mxGeometry width="100" height="100"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(options);
        var parts = Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes).Topology!.SurfacePaths;
        Assert.Equal(2, parts.Count);
        Assert.Equal(1d, parts[0].StrokeWidth);
        Assert.All(parts, p => Assert.Equal(new double[] { 4, 2 }, p.DashPattern));
        Assert.Equal(save ? 0 : 255, parts[1].Fill!.Value.R);
    }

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
