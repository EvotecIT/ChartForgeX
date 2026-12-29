using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyGroupLinkEndTests {
    private const string Er = "erDiagram\ndirection LR\nsubgraph Domain\ndirection BT\nA ||--o{ B : contains\nend\nB ||--o{ C : follows";
    private const string Opposed = "erDiagram\ndirection LR\nsubgraph Domain\ndirection RL\nA ||--o{ B : contains\nend\nB ||--o{ C : follows\nB ||--o{ D : also";
    private const string Crowded = "erDiagram\ndirection LR\nsubgraph Domain\ndirection RL\nA ||--o{ B : c\nB ||--o{ K : k\nend\nB ||--o{ N0 : n\nM0 ||--o{ B : m\nM1 ||--o{ B : m\nM2 ||--o{ B : m";
    private const string State = "stateDiagram-v2\ndirection LR\nstate Domain {\ndirection BT\nA --> B : contains\n}\nB --> C : follows";
    private const string Flowchart = "flowchart LR\nsubgraph Domain\ndirection BT\nA -->|contains| B\nend\nB -->|follows| C";
    private const string Returning = "erDiagram\ndirection LR\nsubgraph Domain\ndirection TB\nA ||--o{ B : contains\nend\nB ||--o{ C : follows\nB ||--o{ D : also\nD ||--o{ A : back";
    private const string Dense = "stateDiagram-v2\ndirection LR\nstate Domain {\ndirection BT\nA --> B : holds\nB --> E : leads\n}\n"
        + "B --> C : follows\nB --> D : also\nB --> F : more\nA --> C : into\nD --> E : back\nF --> A : loop";

    [Theory]
    [InlineData(Er)]
    [InlineData(Opposed)]
    [InlineData(State)]
    [InlineData(Flowchart)]
    [InlineData(Returning)]
    [InlineData(Dense)]
    public void MermaidLinksThatLeaveAGroupHaveTheirOwnPlaceOnTheBox(string source) =>
        AssertSeparateEnds(Assert.IsType<TopologyChart>(MermaidRenderer.Render(source).Artifact!.Model));

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, TopologyLayoutDirection.BottomToTop)]
    [InlineData(TopologyLayoutDirection.RightToLeft, TopologyLayoutDirection.BottomToTop)]
    [InlineData(TopologyLayoutDirection.LeftToRight, TopologyLayoutDirection.TopToBottom)]
    [InlineData(TopologyLayoutDirection.TopToBottom, TopologyLayoutDirection.RightToLeft)]
    [InlineData(TopologyLayoutDirection.BottomToTop, TopologyLayoutDirection.LeftToRight)]
    [InlineData(TopologyLayoutDirection.LeftToRight, TopologyLayoutDirection.RightToLeft)]
    [InlineData(TopologyLayoutDirection.RightToLeft, TopologyLayoutDirection.LeftToRight)]
    [InlineData(TopologyLayoutDirection.TopToBottom, TopologyLayoutDirection.BottomToTop)]
    [InlineData(TopologyLayoutDirection.BottomToTop, TopologyLayoutDirection.TopToBottom)]
    public void TopologyLinksThatLeaveAGroupHaveTheirOwnPlaceOnTheBox(TopologyLayoutDirection direction, TopologyLayoutDirection inside) {
        foreach (var placement in new[] { TopologyRankPlacement.Aligned, default }) {
            var chart = TopologyChart.Create().LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction).AddAutoGroup("domain", "Domain")
                .AddAutoNode("a", "A", groupId: "domain").AddAutoNode("b", "B", groupId: "domain").AddAutoNode("c", "C")
                .AddEdge("inside", "a", "b", "contains").AddEdge("leaving", "b", "c", "follows");
            chart.RankPlacement = placement;
            chart.Groups[0].LayoutDirection = inside;

            AssertSeparateEnds(chart);
        }
    }

    [Fact]
    public void ALinkThatFansOutBesideAnotherKeepsItsSingleBend() {
        var chart = Assert.IsType<TopologyChart>(MermaidRenderer.Render(Dense).Artifact!.Model);
        var (_, _, points) = Routes(chart).Single(route => route.Source == "F" && route.Target == "A");

        Assert.Equal(3, points.Count);
    }

    [Fact]
    public void ManyLinksBesideAPlannedOneShareTheRoomOnASmallBox() =>
        AssertSeparateEnds(Assert.IsType<TopologyChart>(MermaidRenderer.Render(Crowded).Artifact!.Model), 3);

    private static void AssertSeparateEnds(TopologyChart chart, double apart = 8) {
        var ends = Routes(chart).SelectMany((route, index) => new[] {
            (Edge: index, Node: route.Source, End: route.Points[0]), (Edge: index, Node: route.Target, End: route.Points[^1])
        }).ToArray();
        foreach (var first in ends) foreach (var second in ends.Where(end => end.Edge > first.Edge && end.Node == first.Node))
            Assert.True(Math.Max(Math.Abs(first.End.X - second.End.X), Math.Abs(first.End.Y - second.End.Y)) >= apart,
                $"Links {first.Edge} and {second.Edge} meet '{first.Node}' at the same place ({first.End.X}, {first.End.Y}).");
    }

    // The renderer's own prepared chart, so SVG and PNG draw exactly these points.
    private static List<(string Source, string Target, List<ChartPoint> Points)> Routes(TopologyChart chart) {
        var prepared = chart.Prepare().LayoutChart;
        var nodes = TopologyGroupEndpoints.Resolve(prepared);
        return prepared.Edges.Select(edge => (edge.SourceNodeId, edge.TargetNodeId, TopologyRenderPrimitives.EdgePoints(prepared, edge, nodes))).ToList();
    }
}
