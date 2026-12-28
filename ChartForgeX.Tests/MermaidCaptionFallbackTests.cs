using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects captions at the edges of what a family writes: nothing visible, escaped quotes, and backticks.</summary>
public sealed class MermaidCaptionFallbackTests {
    [Theory]
    [InlineData("architecture-beta\ngroup api(cloud)[\"<br/>\"]\nservice db(database)[\"<br/>\"] in api", "api", "db")]
    [InlineData("C4Context\nBoundary(b, \"<br/>\") {\nPerson(a, \"<br/>\")\n}", "b", "a")]
    [InlineData("classDiagram\nnamespace N {\nclass A[\"<br/>\"]\n}", "N", "A")]
    [InlineData("erDiagram\nA[\"<br/>\"]", null, "A")]
    [InlineData("swimlane-beta LR\nsubgraph lane[\"**#32;**\"]\na[\"<br/>\"]\nend", "lane", "a")]
    [InlineData("agentflow-beta LR\nflow review[\"<br/>\"]\nwork[\"<br/>\"]\nend", "review", "work")]
    [InlineData("agentflow-beta LR\nflow review[\"<br/>\"]\nwork[\"Work\"]\nend\nreview@{ view: collapsed }", null, "review")]
    public void ACaptionWithNothingVisibleShowsTheIdentity(string source, string? group, string node) {
        var artifact = Render(source); var chart = Assert.IsType<TopologyChart>(artifact.Model);
        if (group != null) Assert.Equal(group, Assert.Single(chart.Groups).Label);
        Assert.Equal(node, Assert.Single(chart.Nodes).Label);
        Assert.NotEmpty(artifact.ToSvg()); Assert.NotEmpty(artifact.ToPng());
    }

    [Theory]
    [InlineData("ishikawa-beta\n    Late\n    People\n        <br/>")]
    [InlineData("ishikawa-beta\n    <br/>\n    People\n        Training")]
    public void AnIshikawaCaptionWithNothingVisibleKeepsItsSource(string source) {
        var artifact = Render(source);
        Assert.Contains("&lt;br/&gt;", artifact.ToSvg()); Assert.NotEmpty(artifact.ToPng());
    }

    [Fact]
    public void AnArchitectureEdgeCaptionReadsEscapedQuotes() {
        var chart = Assert.IsType<TopologyChart>(Render("architecture-beta\nservice a(server)[A]\nservice b(server)[B]\na:R -[\"say \\\"hi\\\"\"]- L:b").Model);
        Assert.Equal("say \"hi\"", Assert.Single(chart.Edges).Label);
    }

    [Fact]
    public void ABlockCaptionKeepsItsBackticks() {
        var block = Assert.IsType<BlockLayoutBlock>(Render("block-beta\na[\"`**bold**`\"]").Model);
        Assert.Equal("`**bold**`", Assert.Single(block.Items).Label); Assert.False(Assert.Single(block.Items).LabelContent?.IsStructured ?? false);
    }

    private static VisualArtifact Render(string source) {
        var result = MermaidRenderer.Render(source); Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(item => item.Message)));
        return result.Artifact!;
    }
}
