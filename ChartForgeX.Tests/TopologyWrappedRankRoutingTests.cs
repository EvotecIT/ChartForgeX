using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyWrappedRankRoutingTests {
    [Theory]
    // A rank too wide for the drawing wraps into a second row (top to bottom) or column (left to right). Edges to the
    // later rows must go around the cards of the earlier ones, or they read as flows between the targets.
    [InlineData(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Curved)]
    [InlineData(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Straight)]
    [InlineData(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Orthogonal)]
    [InlineData(TopologyLayoutDirection.LeftToRight, TopologyEdgeRouting.Curved)]
    [InlineData(TopologyLayoutDirection.BottomToTop, TopologyEdgeRouting.Curved)]
    public void Analyze_RankWrappedIntoSeveralRows_RoutesNoEdgeThroughAnotherCard(TopologyLayoutDirection direction, TopologyEdgeRouting routing) {
        var chart = Wrapped(direction, routing);
        var prepared = chart.Prepare(Options());

        Assert.True(WrappedRows(prepared, "role") > 1, "The target rank should wrap for this test to mean anything.");
        var crossings = prepared.Analyze().RouteCrossings.Where(c => c.Kind == TopologyLayoutRouteCrossingKind.Node).Select(c => c.EdgeId + " -> " + c.ObstacleId);
        Assert.Empty(crossings);
    }

    [Fact]
    public void Analyze_RankWrappedIntoSeveralRows_KeepsEveryLabelOnItsOwnRoute() {
        var report = Wrapped(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Curved).Prepare(Options()).Analyze();

        Assert.All(report.EdgeLabels, label => Assert.Equal(0, label.RouteDistance));
    }

    [Fact]
    public void Analyze_WrappedRankInsideAnAutomaticGroup_ReplansChannelsAfterTheGroupIsPacked() {
        var chart = Wrapped(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Curved).AddAutoGroup("roles", "Server roles");
        foreach (var node in chart.Nodes.Where(node => node.Id.StartsWith("role", StringComparison.Ordinal))) node.GroupId = "roles";
        var prepared = chart.Prepare(Options());

        // Packing the group puts its members in one row; channels planned for the wrapped rows would end inside the cards.
        Assert.DoesNotContain(prepared.LayoutChart.Edges, edge => edge.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel"
            && prepared.LayoutChart.Nodes.Single(node => node.Id == edge.TargetNodeId).GroupId == "roles");
        Assert.Empty(prepared.Analyze().RouteCrossings.Where(c => c.Kind == TopologyLayoutRouteCrossingKind.Node).Select(c => c.EdgeId + " -> " + c.ObstacleId));
    }

    [Fact]
    public void Prepare_RankWrappedIntoSeveralRows_MarksTheChannelPortsAsInferred() {
        var routed = Wrapped(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Orthogonal).Prepare(Options()).LayoutChart.Edges
            .Where(edge => edge.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel").ToArray();

        Assert.NotEmpty(routed);
        Assert.All(routed, edge => Assert.Equal(TopologyEdgeLayoutInference.SourcePort | TopologyEdgeLayoutInference.TargetPort, edge.LayoutInference));
    }

    [Fact]
    public void Analyze_ChannelsOfNarrowAndWideCardGuttersSharingACentre_KeepTheirTracksApart() {
        // The gutter between the narrow source cards and the one between the wide target cards are centred on the same
        // line; a channel in each used to take that centre and draw one edge on top of the other.
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(680, 1200, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom);
        for (var i = 0; i < 5; i++) chart.AddAutoNode("s" + i, "Source " + i, width: 160, height: 56);
        for (var i = 0; i < 3; i++) chart.AddAutoNode("t" + i, "Target " + i, width: 240, height: 64);
        for (var i = 0; i < 5; i++) {
            for (var j = 0; j < 3; j++) chart.AddEdge("s" + i + "t" + j, "s" + i, "t" + j, routing: TopologyEdgeRouting.Straight);
        }
        var options = new TopologyRenderOptions { IncludeLegend = false, FitContentToViewport = true, LayeredRankSpacing = 200, LayeredNodeSpacing = 36 };

        var overlaps = chart.Prepare(options).Analyze().RouteOverlaps.Where(overlap => !overlap.IsIntentional);

        Assert.Empty(overlaps.Select(overlap => overlap.FirstEdgeId + " / " + overlap.SecondEdgeId));
    }

    // Three source groups above five server roles that need two rows in a phone-shaped drawing.
    private static TopologyChart Wrapped(TopologyLayoutDirection direction, TopologyEdgeRouting routing) {
        var vertical = direction is TopologyLayoutDirection.TopToBottom or TopologyLayoutDirection.BottomToTop;
        var chart = TopologyChart.Create().Viewport(vertical ? new TopologyViewport(680, 960, 24) : new TopologyViewport(960, 360, 24))
            .Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction);
        foreach (var (id, name) in new[] { ("admins", "Administrators"), ("internal", "Internal networks"), ("other", "Other addresses") }) {
            chart.AddAutoNode(id, name, TopologyNodeKind.NetworkSegment, TopologyHealthStatus.Healthy, null, null, null, width: 200, height: 56);
        }
        foreach (var (id, name) in new[] { ("role-dc", "Domain controllers"), ("role-ca", "Certificate authorities"), ("role-sync", "Directory sync"),
            ("role-mail", "Mail servers"), ("role-web", "Web servers") }) {
            chart.AddAutoNode(id, name, TopologyNodeKind.Server, TopologyHealthStatus.Healthy, null, "host-1, host-2", null, width: 240, height: 64);
        }
        var labels = new[] { "RDP", "LDAP, Kerberos", "RPC +3", "SMB", "HTTPS" };
        var edge = 0;
        foreach (var (source, targets) in new[] {
            ("admins", new[] { "role-dc", "role-ca", "role-sync", "role-mail", "role-web" }),
            ("internal", new[] { "role-dc", "role-mail", "role-web" }),
            ("other", new[] { "role-ca", "role-web" }) }) {
            foreach (var target in targets) {
                chart.AddEdge("e" + edge, source, target, labels[edge % labels.Length], TopologyEdgeKind.Connectivity, TopologyHealthStatus.Healthy,
                    VisualLinkDirection.Forward, routing);
                edge++;
            }
        }
        return chart;
    }

    private static TopologyRenderOptions Options() => new() {
        NodeDisplayMode = TopologyNodeDisplayMode.Card, WrapNodeLabels = true, MaxNodeLabelLines = 2, IncludeEdgeLabels = true,
        IncludeEdgeLabelBackplates = true, IncludeEdgeLabelLeaders = true, IncludeLegend = false, FitContentToViewport = true,
        LayeredRankSpacing = 360, LayeredNodeSpacing = 36, KeepEdgeLabelsOnRoute = true
    };

    private static int WrappedRows(PreparedTopology prepared, string prefix) {
        var chart = prepared.LayoutChart;
        var vertical = chart.LayoutDirection is TopologyLayoutDirection.TopToBottom or TopologyLayoutDirection.BottomToTop;
        return chart.Nodes.Where(node => node.Id.StartsWith(prefix, StringComparison.Ordinal))
            .Select(node => Math.Round(vertical ? node.Y : node.X)).Distinct().Count();
    }
}
