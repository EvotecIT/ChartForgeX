using ChartForgeX.Drawio;
using ChartForgeX.Mermaid;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class FlowchartImportPresentationTests {
    [Theory]
    [InlineData("database", 2)]
    [InlineData("direct_data", 2)]
    [InlineData("delay", 1)]
    [InlineData("display", 1)]
    [InlineData("stored_data", 1)]
    [InlineData("internal_storage", 2)]
    [InlineData("loop_limit", 1)]
    [InlineData("extract_or_measurement", 1)]
    [InlineData("merge_or_storage", 1)]
    [InlineData("sort", 2)]
    [InlineData("on-page_reference;perimeter=ellipsePerimeter;verticalLabelPosition=bottom;verticalAlign=top", 1)]
    [InlineData("or_2;perimeter=ellipsePerimeter", 2)]
    [InlineData("summing_junction;perimeter=ellipsePerimeter", 2)]
    [InlineData("document2;size=0.25", 1)]
    public void PaletteSymbolRetainsItsOutlineAndDetailStrokes(string symbol, int parts) {
        var result = Symbol(symbol);
        var artifact = result.Artifact;
        var replay = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson());
        var paths = Assert.Single(replay.Nodes).Topology!.SurfacePaths;
        Assert.Equal(parts, paths.Count);
        Assert.True(paths[0].Close);
        if (parts == 2) Assert.False(paths[1].Close);
        Assert.Equal(artifact.ToPng(), replay.ToTopologyChart().ToVisualArtifact().ToPng());
    }

    private static DrawioPageRenderResult Symbol(string symbol) => DrawioDocument.Parse($"""
        <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
        <mxCell id="symbol" vertex="1" parent="1" style="strokeWidth=2;html=1;shape=mxgraph.flowchart.{symbol};whiteSpace=wrap;">
          <mxGeometry width="150" height="90"/></mxCell>
        </root></mxGraphModel>
        """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });

    [Theory]
    [InlineData("document")]
    [InlineData("mxgraph.flowchart.document2")]
    public void FullWaveAttachesAtTheCellCenter(string name) {
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="source" vertex="1" parent="1" style="shape={name};size=1;">
              <mxGeometry width="100" height="100"/></mxCell>
            <mxCell id="edge" edge="1" parent="1" source="source">
              <mxGeometry relative="1"><mxPoint x="50" y="200" as="targetPoint"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var graph = result.Topology.ToInterchangeEnvelope();
        var source = graph.Nodes.Single(n => n.Id == "source");
        var first = Assert.Single(graph.Edges).ResolvedRoute.First();
        Assert.Equal(50, first.Y - source.Y!.Value, 5);
    }

    [Fact]
    public void LinkDefaultWarnsOnceAtTheDeclaration() {
        var result = MermaidRenderer.Render("flowchart LR\nA --> B --> C\nlinkStyle default text-align:right");
        Assert.Equal(3, Assert.Single(result.Diagnostics).Span.Line);
    }

    [Theory]
    [InlineData("database")]
    [InlineData("document2")]
    public void SuppliedDefinitionWinsOverBothKindsOfPaletteSymbol(string name) {
        var options = new DrawioRenderOptions { RequireLossless = true };
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse($"""
            <shapes name="mxgraph.flowchart"><shape name="{name}"><foreground>
              <path><move x="0" y="100"/><line x="50" y="0"/><line x="100" y="100"/><close/></path><fillstroke/>
            </foreground></shape></shapes>
            """));
        var result = DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="item" vertex="1" parent="1" style="shape=mxgraph.flowchart.{name};">
              <mxGeometry width="150" height="100"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(options);
        var node = Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes);
        var outline = Assert.Single(node.Topology!.SurfacePaths);
        Assert.DoesNotContain(outline.Commands, command => command.Command == 'C');
    }

    [Fact]
    public void DocumentWaveDepthChangesPaint() {
        var shallow = Symbol("document2;size=0.1").Artifact;
        var deep = Symbol("document2;size=0.6").Artifact;
        Assert.NotEqual(shallow.ToSvg(), deep.ToSvg());
        Assert.False(shallow.ToPng().SequenceEqual(deep.ToPng()));
    }

    [Fact]
    public void CompoundRuleDoesNotReplaceOuterEllipseAsConnectionBoundary() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="source" vertex="1" parent="1" style="shape=mxgraph.flowchart.or_2;perimeter=ellipsePerimeter;">
              <mxGeometry width="100" height="100"/></mxCell>
            <mxCell id="edge" edge="1" parent="1" source="source">
              <mxGeometry relative="1"><mxPoint x="250" y="250" as="targetPoint"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var graph = result.Topology.ToInterchangeEnvelope();
        var source = graph.Nodes.Single(n => n.Id == "source");
        var first = Assert.Single(graph.Edges).ResolvedRoute.First();
        Assert.InRange(first.X - source.X!.Value, 84, 86);
        Assert.InRange(first.Y - source.Y!.Value, 84, 86);
    }

    [Theory]
    [InlineData("flowchart LR", "left", TextAlignment.Left)]
    [InlineData("flowchart LR", "right", TextAlignment.Right)]
    [InlineData("swimlane-beta LR", "right", TextAlignment.Right)]
    public void MultilineNodeStylesAlignEachLineThroughReplay(string header, string alignment, TextAlignment expected) {
        var source = header + "\nA[Long caption<br/>X]:::caption\nclassDef caption text-align:left";
        if (alignment != "left") source += "\nstyle A text-align:" + alignment;
        var result = MermaidRenderer.Render(source, new MermaidRenderOptions { WarningPolicy = MermaidWarningPolicy.Reject });
        Assert.Empty(result.Diagnostics);
        var artifact = result.Artifact!;
        var chart = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson()).ToTopologyChart();
        var node = Assert.Single(chart.Nodes);
        Assert.Equal(expected, node.PrimaryLabelAlignment);
        var visual = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, MaxNodeLabelLines = 2, AllowMultilineNodeLabels = true }).Visual;
        var labels = visual.Scene.Nodes.OfType<VisualSceneText>().Where(t => t.Role == "topology-node-label");
        var ends = labels.SelectMany(t => t.Text.Lines.Select(line => t.LineLeft(line) + (expected == TextAlignment.Right ? line.Width : 0))).ToList();
        Assert.Equal(2, ends.Count);
        Assert.Equal(ends[0], ends[1], 3);
        var centered = MermaidRenderer.Render(source + "\nstyle A text-align:center");
        Assert.False(artifact.ToPng().SequenceEqual(centered.Artifact!.ToPng()));
    }

    [Theory]
    [InlineData("A{Question}", "right")]
    [InlineData("A[Task]", "diagonal")]
    public void UnsupportedAlignmentStillReportsTheDeclaration(string node, string alignment) {
        var result = MermaidRenderer.Render($"flowchart LR\n{node}\nstyle A text-align:{alignment}");
        Assert.Equal(3, Assert.Single(result.Diagnostics).Span.Line);
        Assert.Null(Assert.Single(Assert.IsType<TopologyChart>(result.Artifact!.Model).Nodes).PrimaryLabelAlignment);
    }
}
