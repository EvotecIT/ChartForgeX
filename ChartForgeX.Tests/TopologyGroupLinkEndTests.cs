using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyGroupLinkEndTests {
    private const string Er = "erDiagram\ndirection LR\nsubgraph Domain\ndirection BT\nA ||--o{ B : contains\nend\nB ||--o{ C : follows";
    private const string Opposed = "erDiagram\ndirection LR\nsubgraph Domain\ndirection RL\nA ||--o{ B : contains\nend\nB ||--o{ C : follows\nB ||--o{ D : also";
    private const string Crowded = "erDiagram\ndirection LR\nsubgraph Domain\ndirection RL\nA ||--o{ B : c\nB ||--o{ K : k\nend\nB ||--o{ N0 : n\nM0 ||--o{ B : m\nM1 ||--o{ B : m\nM2 ||--o{ B : m";
    private const string Between = "erDiagram\ndirection LR\nsubgraph Domain\ndirection RL\nA ||--o{ B : l\nK0 ||--o{ B : l\nB ||--o{ K1 : l\nK2 ||--o{ B : l\nend\nB ||--o{ N0 : l\nB ||--o{ N1 : l";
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

    [Fact]
    public void LinksThatWouldPassTheEndOfASmallBoxUseTheRoomBetweenPlannedOnes() =>
        AssertSeparateEnds(Assert.IsType<TopologyChart>(MermaidRenderer.Render(Between).Artifact!.Model), 3.9);

    [Theory]
    [InlineData(TopologyEdgePort.Right, 3, 0, 16)]
    [InlineData(TopologyEdgePort.Right, 3, 1, 16)]
    [InlineData(TopologyEdgePort.Right, 3, 3, 16)]
    [InlineData(TopologyEdgePort.Bottom, 3, 0, 16)]
    [InlineData(TopologyEdgePort.Bottom, 3, 1, 16)]
    [InlineData(TopologyEdgePort.Bottom, 3, 3, 16)]
    [InlineData(TopologyEdgePort.Right, 6, 0, 32 / 3.0)]
    [InlineData(TopologyEdgePort.Bottom, 6, 6, 32 / 3.0)]
    public void LinksBesideAPlannedOneStayApartOnAShapedBox(TopologyEdgePort side, int others, int plannedPosition, double apart) {
        var right = side == TopologyEdgePort.Right;
        var chart = TopologyChart.Create().AddNode("box", "Box", 0, 460, width: 80, height: 80);
        chart.Nodes[0].Shape = TopologyNodeShape.Rectangle;
        if (!right) (chart.Nodes[0].X, chart.Nodes[0].Y) = (460, 0);
        for (var i = 0; i <= others; i++) {
            var across = 120.0 * i;
            chart.AddNode("n" + i, "N", right ? 400 : across, right ? across : 400, width: 80, height: 80);
            chart.AddEdge("e" + i, "box", "n" + i, null);
            var edge = chart.Edges[i];
            (edge.Routing, edge.SourcePort, edge.TargetPort) = (TopologyEdgeRouting.Orthogonal, side, right ? TopologyEdgePort.Left : TopologyEdgePort.Top);
            if (i != plannedPosition) continue;
            foreach (var (along, cross) in new[] { (80.0, 500.0), (240, 500), (240, across + 40), (400, across + 40) })
                edge.Waypoints.Add(right ? new ChartPoint(along, cross) : new ChartPoint(cross, along));
            edge.LayoutInference |= TopologyEdgeLayoutInference.RouteEnds;
        }

        var nodes = TopologyGroupEndpoints.Resolve(chart);
        var ends = chart.Edges.Select(edge => TopologyRenderPrimitives.EdgePoints(chart, edge, nodes)[0]).Select(end => (right ? end.Y : end.X) - 500).ToArray();

        Assert.Equal(0, ends[plannedPosition], 3);
        var links = ends.Where((_, i) => i != plannedPosition).ToArray();
        Assert.Equal(links.OrderBy(end => end), links);
        Assert.All(ends, end => Assert.InRange(end, -32.001, 32.001));
        var sorted = ends.OrderBy(end => end).ToArray();
        Assert.All(sorted.Skip(1).Zip(sorted, (next, end) => next - end), gap => Assert.InRange(gap, apart - 0.01, 16.01));
    }

    [Theory]
    [InlineData(TopologyEdgePort.Right, new[] { -28.0, 28.0 }, 3, 14)]
    [InlineData(TopologyEdgePort.Bottom, new[] { -28.0, 28.0 }, 3, 14)]
    [InlineData(TopologyEdgePort.Right, new[] { -30.0, 0.0, 30.0 }, 2, 15)]
    [InlineData(TopologyEdgePort.Right, new[] { -30.0, 10.0 }, 4, 10)]
    public void LinksUseTheRoomBetweenPlannedOnesOnASmallBox(TopologyEdgePort side, double[] planned, int others, double apart) {
        var right = side == TopologyEdgePort.Right;
        var chart = TopologyChart.Create().AddNode("box", "Box", right ? 0 : 460, right ? 460 : 0, width: 80, height: 80);
        chart.Nodes[0].Shape = TopologyNodeShape.Rectangle;
        for (var i = 0; i < planned.Length + others; i++) {
            var across = 120.0 * i;
            chart.AddNode("n" + i, "N", right ? 400 : across, right ? across : 400, width: 80, height: 80);
            chart.AddEdge("e" + i, "box", "n" + i, null);
            var edge = chart.Edges[i];
            (edge.Routing, edge.SourcePort, edge.TargetPort) = (TopologyEdgeRouting.Orthogonal, side, right ? TopologyEdgePort.Left : TopologyEdgePort.Top);
            if (i >= planned.Length) continue;
            var start = 500 + planned[i];
            foreach (var (along, cross) in new[] { (80.0, start), (240, start), (240, across + 40), (400, across + 40) })
                edge.Waypoints.Add(right ? new ChartPoint(along, cross) : new ChartPoint(cross, along));
            edge.LayoutInference |= TopologyEdgeLayoutInference.RouteEnds;
        }

        var nodes = TopologyGroupEndpoints.Resolve(chart);
        var ends = chart.Edges.Select(edge => TopologyRenderPrimitives.EdgePoints(chart, edge, nodes)[0]).Select(end => (right ? end.Y : end.X) - 500).ToArray();

        for (var i = 0; i < planned.Length; i++) Assert.Equal(planned[i], ends[i], 3);
        Assert.All(ends, end => Assert.InRange(end, -32.001, 32.001));
        Assert.Equal(ends.Skip(planned.Length).OrderBy(end => end), ends.Skip(planned.Length));
        var sorted = ends.OrderBy(end => end).ToArray();
        Assert.All(sorted.Skip(1).Zip(sorted, (next, end) => next - end), gap => Assert.True(gap >= apart - 0.01, $"Two links are {gap} px apart."));
    }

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
