using ChartForgeX.Markup.Mermaid;
using ChartForgeX.Mermaid;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class MermaidGraphStyleSettingsRenderingTests {
    [Theory]
    [InlineData("flowchart")][InlineData("agentflow")]
    public void FamilyFixturesShareDirectFencePortableAndSourceFacts(string family) {
        var source=Fixture(family);var direct=MermaidRenderer.Render(source);MermaidGraphStyleSettingsCausalTests.Capture(direct,family+"-styles-settings-fixture");
        Assert.Empty(direct.Diagnostics);Assert.Equal(source,direct.Document!.SourceText);
        var fenced=new MermaidVisualMarkupParser().Parse("```mermaid\n"+source+"\n```");Assert.False(fenced.HasErrors);
        var artifact=direct.Artifact!;var fence=Assert.Single(fenced.Artifacts);
        Assert.Equal(artifact.ToSvg(),fence.ToSvg());Assert.Equal(artifact.ToPng(),fence.ToPng());
        var envelope=artifact.ToInterchangeEnvelope();
        Assert.Equal(envelope.ToJson(),VisualArtifactInterchangeEnvelope.FromUtf8Json(envelope.ToUtf8Json()).ToJson());
        var chart=Assert.IsType<TopologyChart>(artifact.Model);var group=Assert.Single(chart.Groups);var edge=Assert.Single(chart.Edges);
        Assert.Equal(new[]{"work","done"},chart.Nodes.Select(node=>node.Id));Assert.Equal(ChartColor.FromHex("#e9f0fa"),group.BackgroundColor);
        Assert.Equal(ChartColor.FromHex("#345678"),group.BorderColor);Assert.Equal(ChartColor.FromHex("#234567"),group.LabelColor);Assert.Equal("framed",group.Metadata["mermaid.classes"]);
        Assert.Equal("reads",edge.Id);Assert.Equal(3,edge.StrokeWidth);Assert.Equal(.6,edge.Opacity);
        Assert.Equal(new double[]{9,4,2,9,4,2},edge.DashPattern);Assert.Equal("association",edge.Metadata["mermaid.classes"]);
        Assert.Equal(44,chart.Viewport.Padding);Assert.Equal(75,chart.DefaultRenderOptions!.LayeredNodeSpacing);Assert.Equal(140,chart.DefaultRenderOptions.LayeredRankSpacing);
    }

    [Fact]
    public void ExplicitHostPaddingAndSizingRetainAuthorityOverSourceDefaults() {
        var source=MermaidGraphStyleSettingsCausalTests.SettingsSource("agentflow");
        var document=Assert.IsType<MermaidAgentflowDocument>(new MermaidParser().Parse(source).Document);
        var chart=document.ToTopologyChart(new MermaidTopologyRenderOptions {Padding=18,
            Presentation=new MermaidPresentationOptions{TopologySizing=MermaidTopologySizing.FixedViewport}});
        Assert.Equal(18,chart.Viewport.Padding);Assert.True(chart.DefaultRenderOptions!.FitContentToViewport);
    }

    [Theory]
    [InlineData("flowchart LR")]
    [InlineData("agentflow-beta LR")]
    public void NamedEdgeStylePaintsOnlyTheSelectedConnector(string header) {
        var source = header + "\n" + """
            classDef marked stroke:#aabbcc,stroke-width:2px
            A reads@-->|Reads| B
            B --> C
            class reads marked
            linkStyle default stroke:#223344
            style reads stroke:#123456,stroke-width:4px
            style reads color:#654321,opacity:0.7
            linkStyle 0 stroke-width:5px
            """;
        var rendered = MermaidRenderer.Render(source, new MermaidRenderOptions { WarningPolicy = MermaidWarningPolicy.Reject });
        Assert.Empty(rendered.Diagnostics);
        var artifact = rendered.Artifact!;
        var chart = Assert.IsType<TopologyChart>(artifact.Model);
        Assert.Equal(3, chart.Nodes.Count);
        var edge = chart.Edges[0];
        Assert.Equal("reads", edge.Id);
        Assert.Equal(ChartColor.FromHex("#123456"), edge.Color);
        Assert.Equal(ChartColor.FromHex("#654321"), edge.LabelColor);
        Assert.Equal(5, edge.StrokeWidth);
        Assert.Equal(.7, edge.Opacity);
        Assert.Equal(ChartColor.FromHex("#223344"), chart.Edges[1].Color);
        var control = MermaidRenderer.Render(source.Replace("style reads stroke:#123456,stroke-width:4px", ""));
        Assert.NotEqual(control.Artifact!.ToSvg(), artifact.ToSvg());
        Assert.False(control.Artifact!.ToPng().SequenceEqual(artifact.ToPng()));
        var replay = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson()).ToTopologyChart();
        Assert.Equal(edge.Color, replay.Edges[0].Color);
        Assert.Equal(edge.StrokeWidth, replay.Edges[0].StrokeWidth);
    }

    [Theory]
    [InlineData("agentflow-beta\nclass missing marked\na:::external-box-->b\nclassDef external-box fill:#ffeedd")]
    [InlineData("agentflow-beta\nclass missing marked\na:::external-box --> b\nclassDef external-box fill:#ffeedd")]
    public void AgentflowInlineClassesKeepTheFamilyIdentityAndUnknownClassNoop(string source) {
        var rendered=MermaidRenderer.Render(source);Assert.Empty(rendered.Diagnostics);
        var chart=Assert.IsType<TopologyChart>(rendered.Artifact!.Model);Assert.Equal(new[]{"a","b"},chart.Nodes.Select(node=>node.Id));Assert.Equal(ChartColor.FromHex("#ffeedd"),chart.Nodes[0].BackgroundColor);
    }

    internal static string Fixture(string family)=>File.ReadAllText(Path.Combine(TestRepository.Root,"tests","mermaid-conformance","fixtures",family+"-style-settings.mmd"));
}
