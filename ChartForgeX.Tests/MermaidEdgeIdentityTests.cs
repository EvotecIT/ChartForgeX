using System.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Mermaid 12.4.1 names edges in Flowchart, Swimlane, Use case and Agentflow only; the other families reject the notation.</summary>
public sealed class MermaidEdgeIdentityTests {
    [Theory]
    [InlineData("flowchart LR\nA e1@--> B\n")]
    [InlineData("swimlane-beta LR\nsubgraph one\nA\nend\nsubgraph two\nB\nend\nA e1@--> B\n")]
    [InlineData("usecase-beta\nactor A\nB(\"Pay\")\nA e1@--> B\n")]
    [InlineData("agentflow-beta LR\nA[A] e1@--> B[B]\n")]
    public void NamedEdgesTakeClassesAndInlineStyles(string source) {
        var styled = Edge(source + "classDef hot stroke:#ff0000,stroke-width:3px\nclass e1 hot");
        Assert.Equal("#FF0000", styled.Color?.ToHex(), ignoreCase: true);
        Assert.Null(Edge(source).Color);
    }

    [Theory]
    [InlineData("classDiagram\nA e1@--> B")]
    [InlineData("erDiagram\nA e1@||--o{ B : has")]
    [InlineData("requirementDiagram\nrequirement a {\nid: 1\n}\nelement b {\ntype: x\n}\na - e1@satisfies -> b")]
    [InlineData("architecture-beta\nservice a(server)[A]\nservice b(server)[B]\na:R e1@-- L:b")]
    public void FamiliesWithoutNamedEdgesRejectThem(string source) => Assert.True(MermaidRenderer.Render(source).HasErrors);

    private static TopologyEdge Edge(string source) {
        var result = MermaidRenderer.Render(source); Assert.False(result.HasErrors, string.Join("\n", result.Diagnostics.Select(item => item.Message)));
        return Assert.Single(Assert.IsType<TopologyChart>(result.Artifact!.Model).Edges);
    }
}
