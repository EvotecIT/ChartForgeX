using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class LayeredGroupRegressionTests {
    [Fact]
    public void AutomaticLeftToRightChainFollowsEdgesAcrossNodeKinds() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1100, 260)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Node("client", "Client", n => n.Kind(TopologyNodeKind.Endpoint))
            .Node("api", "Application API", n => n.Kind(TopologyNodeKind.Service))
            .Node("cluster", "Database cluster", n => n.Kind(TopologyNodeKind.Group))
            .Edge("call", "client", "api").Edge("store", "api", "cluster");

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert.True(nodes["client"].X < nodes["api"].X);
        Assert.True(nodes["api"].X < nodes["cluster"].X);
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight)]
    [InlineData(TopologyLayoutDirection.RightToLeft)]
    [InlineData(TopologyLayoutDirection.TopToBottom)]
    [InlineData(TopologyLayoutDirection.BottomToTop)]
    public void GroupDeclarationOrderDoesNotReverseDependencyFlow(TopologyLayoutDirection direction) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(300, 330)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction)
            .Group("b", "B").Group("a", "A")
            .Node("source", "Source", n => n.GroupId("a")).Node("target", "Target", n => n.GroupId("b"))
            .Edge("link", "source", "target");
        var prepared = TopologyLayoutEngine.Prepare(chart);
        var source = prepared.Nodes[0]; var target = prepared.Nodes[1];
        Assert.True(direction switch {
            TopologyLayoutDirection.LeftToRight => source.X + source.Width < target.X,
            TopologyLayoutDirection.RightToLeft => target.X + target.Width < source.X,
            TopologyLayoutDirection.TopToBottom => source.Y + source.Height < target.Y,
            _ => target.Y + target.Height < source.Y
        });
    }

    [Fact]
    public void InterleavedGroupPackingKeepsEveryDependencyInRankOrder() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 500)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "Group A").Group("b", "Group B")
            .Node("a1", "A1", n => n.GroupId("a")).Node("b1", "B1", n => n.GroupId("b"))
            .Node("a2", "A2", n => n.GroupId("a"))
            .Edge("first", "a1", "b1").Edge("second", "b1", "a2");

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Assert.True(nodes["a1"].X < nodes["b1"].X && nodes["b1"].X < nodes["a2"].X,
            $"Interleaved dependencies must keep rank order: A1={nodes["a1"].X}, B1={nodes["b1"].X}, A2={nodes["a2"].X}.");
        var groups = prepared.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        Assert.False(groups["a"].X < groups["b"].X + groups["b"].Width && groups["a"].X + groups["a"].Width > groups["b"].X
            && groups["a"].Y < groups["b"].Y + groups["b"].Height && groups["a"].Y + groups["a"].Height > groups["b"].Y);
    }

    [Fact]
    public void GroupCompactionKeepsWideUngroupedRanksBetweenGroupMembers() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1600, 600)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "Group A").Group("b", "Group B")
            .Node("a1", "A1", n => n.GroupId("a")).Node("middle", "Wide ungrouped service")
            .Node("a2", "A2", n => n.GroupId("a")).Node("other", "Other", n => n.GroupId("b"))
            .Edge("first", "a1", "middle").Edge("second", "middle", "a2");
        chart.Nodes.Single(node => node.Id == "middle").Width = 480;

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert.True(nodes["middle"].X + nodes["middle"].Width <= nodes["a2"].X,
            $"The ungrouped rank must remain a flow-axis barrier: middle={nodes["middle"].X}-{nodes["middle"].X + nodes["middle"].Width}; A2={nodes["a2"].X}.");
    }

    [Fact]
    public void GroupRankCompactionDoesNotOverlapUngroupedPeersWithReversedCrossOrder() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1400, 620)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("group", "Grouped services")
            .Node("source-a", "Source A").Node("source-b", "Source B")
            .Node("group-one", "Grouped one", n => n.GroupId("group")).Node("peer-one", "Peer one")
            .Node("group-two", "Grouped two", n => n.GroupId("group")).Node("peer-two", "Peer two")
            .Node("target-a", "Target A").Node("target-b", "Target B")
            .Edge("source-a-group", "source-a", "group-one").Edge("source-b-peer", "source-b", "peer-one")
            .Edge("group-to-peer", "group-one", "peer-two").Edge("peer-to-group", "peer-one", "group-two")
            .Edge("group-target", "group-two", "target-a").Edge("peer-target", "peer-two", "target-b");

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Assert.True(nodes["group-one"].X < nodes["group-two"].X, "The grouped members should occupy successive flow ranks.");
        AssertNoOverlap(nodes["group-one"], nodes["peer-one"]);
        AssertNoOverlap(nodes["group-two"], nodes["peer-two"]);

        static void AssertNoOverlap(TopologyNode first, TopologyNode second) {
            var overlaps = first.X < second.X + second.Width && first.X + first.Width > second.X
                && first.Y < second.Y + second.Height && first.Y + first.Height > second.Y;
            Assert.False(overlaps, $"Grouped node '{first.Id}' must not overlap ungrouped peer '{second.Id}'.");
        }
    }

    [Fact]
    public void ThreeInterleavedGroupShellsAreRecheckedUntilAllAreSeparated() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1300, 700)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "Group A").Group("b", "Group B").Group("c", "Group C")
            .Node("a1", "A1", n => n.GroupId("a")).Node("b1", "B1", n => n.GroupId("b"))
            .Node("c1", "C1", n => n.GroupId("c")).Node("a2", "A2", n => n.GroupId("a"))
            .Node("c2", "C2", n => n.GroupId("c"))
            .Edge("a-to-b", "a1", "b1").Edge("b-to-a", "b1", "a2")
            .Edge("c-to-b", "c1", "b1").Edge("b-to-c", "b1", "c2");

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var groups = prepared.Groups.Where(group => group.Id is "a" or "b" or "c").ToArray();

        for (var first = 0; first < groups.Length; first++) {
            for (var second = first + 1; second < groups.Length; second++) {
                var overlaps = groups[first].X < groups[second].X + groups[second].Width
                    && groups[first].X + groups[first].Width > groups[second].X
                    && groups[first].Y < groups[second].Y + groups[second].Height
                    && groups[first].Y + groups[first].Height > groups[second].Y;
                Assert.False(overlaps, $"Automatic group shells {groups[first].Id} and {groups[second].Id} must not overlap.");
            }
        }

        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Assert.True(nodes["a1"].X < nodes["b1"].X && nodes["b1"].X < nodes["a2"].X);
        Assert.True(nodes["c1"].X < nodes["b1"].X && nodes["b1"].X < nodes["c2"].X);
    }

    [Fact]
    public void AutomaticGroupPackingFindsAFreeIntervalBetweenReversedExplicitShells() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 620)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("before", "Explicit before", 300, 0, 220, 300)
            .Group("middle", "Automatic middle")
            .Group("after", "Explicit after", 0, 0, 220, 300)
            .Node("before-node", "Before", 350, 90, n => n.GroupId("before").Width(120).Height(64))
            .Node("middle-node", "Middle", n => n.GroupId("middle"))
            .Node("after-node", "After", 50, 90, n => n.GroupId("after").Width(120).Height(64))
            .Edge("first", "before-node", "middle-node")
            .Edge("second", "middle-node", "after-node");

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var groups = prepared.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);

        Assert.DoesNotContain(new[] { groups["before"], groups["after"] }, fixedGroup =>
            groups["middle"].X < fixedGroup.X + fixedGroup.Width && groups["middle"].X + groups["middle"].Width > fixedGroup.X
            && groups["middle"].Y < fixedGroup.Y + fixedGroup.Height && groups["middle"].Y + groups["middle"].Height > fixedGroup.Y);
    }

    [Fact]
    public void AutomaticGroupRankOriginIgnoresExplicitNodeCoordinates() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1000, 500)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("automatic", "Automatic group")
            .Node("member", "Automatic member", n => n.GroupId("automatic"))
            .Node("fixed", "Explicit node");
        chart.Nodes.Single(node => node.Id == "fixed").X = -200;
        chart.Nodes.Single(node => node.Id == "fixed").Y = 40;

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert.True(nodes["member"].X > nodes["fixed"].X + nodes["fixed"].Width,
            "Automatic group compaction must not overwrite or overlap a separately positioned node.");
    }

    [Fact]
    public void SameRankRelationshipLabelDoesNotWidenLayeredRankGaps() {
        static TopologyChart Create(bool longSameRankLabel) {
            var chart = new TopologyChart().Viewport(new TopologyViewport(900, 320)).LayoutMode(TopologyLayoutMode.Layered)
                .LayoutDirection(TopologyLayoutDirection.LeftToRight)
                .Node("a", "A").Node("peer", "Peer").Node("target", "Target")
                .Edge("forward", "a", "target", "short");
            if (longSameRankLabel) chart.Edge("peer-link", "peer", "peer", new string('L', 80));
            return chart;
        }

        var baseline = TopologyLayoutEngine.Prepare(Create(false));
        var labelled = TopologyLayoutEngine.Prepare(Create(true));
        Assert.Equal(baseline.Nodes.Single(node => node.Id == "target").X, labelled.Nodes.Single(node => node.Id == "target").X);
    }

    [Fact]
    public void SeparatedGroupsKeepHierarchyRoutesClearAfterAutomaticLayout() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1000, 700)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("parent-group", "Parent group").Group("child-group", "Child group")
            .Node("peer", "Peer", n => n.GroupId("child-group"))
            .Hierarchy(new[] {
                new TopologyHierarchyItem("root", "Root") { GroupId = "parent-group" },
                new TopologyHierarchyItem("child-1", "Child 1", "root") { GroupId = "child-group" },
                new TopologyHierarchyItem("child-2", "Child 2", "root") { GroupId = "child-group" },
                new TopologyHierarchyItem("child-3", "Child 3", "root") { GroupId = "child-group" }
            });

        var prepared = TopologyLayoutEngine.Prepare(chart);
        var edges = prepared.Edges.Where(edge => edge.SourceNodeId == "root").ToArray();
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var groups = prepared.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);

        Assert.True(groups["parent-group"].Y + groups["parent-group"].Height <= groups["child-group"].Y
            || groups["child-group"].Y + groups["child-group"].Height <= groups["parent-group"].Y
            || groups["parent-group"].X + groups["parent-group"].Width <= groups["child-group"].X
            || groups["child-group"].X + groups["child-group"].Width <= groups["parent-group"].X,
            $"Automatic hierarchy group shells must remain separate: parent={groups["parent-group"].X},{groups["parent-group"].Y},{groups["parent-group"].Width},{groups["parent-group"].Height}; child={groups["child-group"].X},{groups["child-group"].Y},{groups["child-group"].Width},{groups["child-group"].Height}.");
        Assert.All(edges, edge => Assert.Equal(0, TopologyEdgeRouter.Diagnose(prepared, edge, nodes).ObstacleHits));
    }

    [Fact]
    public void WaypointEdgeWithMissingEndpointReachesTopologyValidation() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(800, 420)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "Group A").Group("b", "Group B")
            .Node("source", "Source", n => n.GroupId("a")).Node("target", "Target", n => n.GroupId("b"))
            .Edge("broken", "source", "missing", "invalid");
        chart.Edges[0].Waypoints.Add(new ChartPoint(160, 100));

        var exception = Assert.Throws<TopologyValidationException>(() => chart.ToSvg());

        Assert.Contains(exception.Result.Errors, error => error.Code == "missing-edge-target");
    }

    [Fact]
    public void ViewFilteredEdgesRetainTheirAuthoredRouteAndPortsAfterGroupPacking() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 700)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "Group A").Group("b", "Group B")
            .Node("a0", "A0", n => n.GroupId("a")).Node("b1", "B1", n => n.GroupId("b"))
            .Node("a2", "A2", n => n.GroupId("a")).Node("b3", "B3", n => n.GroupId("b"))
            .Edge("omitted", "a0", "b1")
            .Edge("first", "a0", "b1").Edge("second", "b1", "a2")
            .Edge("third", "a2", "b3").Edge("skip", "b1", "b3");
        chart.Edges[0].SourcePort = TopologyEdgePort.Top;
        chart.Edges[0].TargetPort = TopologyEdgePort.Bottom;
        chart.Edges[^1].SourcePort = TopologyEdgePort.Left;
        chart.Edges[^1].TargetPort = TopologyEdgePort.Right;
        chart.Edges[^1].Metadata["layout.route"] = "long-edge-lane";
        var view = new TopologyView();
        view.EdgeIds.AddRange(new[] { "first", "second", "third", "skip" });

        var prepared = TopologyLayoutEngine.Prepare(chart, view);

        var repaired = prepared.Edges.Single(edge => edge.Id == "skip");
        Assert.Equal(TopologyEdgePort.Left, repaired.SourcePort);
        Assert.Equal(TopologyEdgePort.Right, repaired.TargetPort);
        Assert.Equal("packed-group-obstacle-route", repaired.Metadata["layout.route"]);
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight)]
    [InlineData(TopologyLayoutDirection.TopToBottom)]
    public void GroupCompactionPreservesAuthoredRankAndNodeSpacing(TopologyLayoutDirection direction) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(500, 500)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction)
            .Group("a", "A").Group("b", "B")
            .Node("one", "One", n => n.GroupId("a")).Node("peer", "Peer", n => n.GroupId("a"))
            .Node("far", "Far", n => n.GroupId("a")).Node("other", "Other", n => n.GroupId("b"))
            .Edge("span", "one", "far");
        chart.Edges[0].MinimumRankSpan = 20;
        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { LayeredNodeSpacing = 80, LayeredRankSpacing = 50 });
        var one = prepared.Nodes[0]; var peer = prepared.Nodes[1]; var far = prepared.Nodes[2];
        if (direction == TopologyLayoutDirection.LeftToRight) {
            Assert.True(far.X - one.X - one.Width >= 1000);
            Assert.True(Math.Abs(peer.Y - one.Y) - one.Height >= 80);
        } else {
            Assert.True(far.Y - one.Y - one.Height >= 1000);
            Assert.True(Math.Abs(peer.X - one.X) - one.Width >= 80);
        }
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight)]
    [InlineData(TopologyLayoutDirection.TopToBottom)]
    public void PackedGroupLongEdgeAvoidsItsIntermediateNode(TopologyLayoutDirection direction) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 800)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction)
            .Group("a", "A").Group("b", "B")
            .Node("one", "One", node => node.GroupId("a")).Node("middle", "Middle", node => node.GroupId("a"))
            .Node("last", "Last", node => node.GroupId("a")).Node("other", "Other", node => node.GroupId("b"))
            .Edge("first", "one", "middle").Edge("second", "middle", "last").Edge("skip", "one", "last");
        var prepared = TopologyLayoutEngine.Prepare(chart);
        var edge = prepared.Edges.Single(e => e.Id == "skip");
        var middle = prepared.Nodes.Single(n => n.Id == "middle");
        var route = TopologyEdgeRouter.Route(prepared, edge, prepared.Nodes[0], prepared.Nodes[2]).Points;
        Assert.True(route.Count > 2);
        for (var i = 1; i < route.Count; i++) {
            var a = route[i - 1]; var b = route[i];
            var crosses = Math.Abs(a.X - b.X) < .001
                ? a.X > middle.X && a.X < middle.X + middle.Width && Math.Max(a.Y, b.Y) > middle.Y && Math.Min(a.Y, b.Y) < middle.Y + middle.Height
                : a.Y > middle.Y && a.Y < middle.Y + middle.Height && Math.Max(a.X, b.X) > middle.X && Math.Min(a.X, b.X) < middle.X + middle.Width;
            Assert.False(crosses, "The rank-skipping route must avoid the middle card.");
        }
        Assert.NotEmpty(chart.ToPng());
    }

    [Fact]
    public void PackedGroupRouteRepairPreservesSupportedDuplicateEdgeIds() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1200, 800)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("a", "A").Group("b", "B")
            .Node("one", "One", n => n.GroupId("a")).Node("middle", "Middle", n => n.GroupId("a"))
            .Node("last", "Last", n => n.GroupId("a")).Node("other", "Other", n => n.GroupId("b"))
            .Edge("shared", "one", "middle").Edge("shared", "middle", "last")
            .Edge("skip", "one", "last");

        var prepared = TopologyLayoutEngine.Prepare(chart);

        Assert.Equal(3, prepared.Edges.Count);
        Assert.NotEmpty(prepared.ToPng());
    }

    [Fact]
    public void OrthogonalSkipEdgesRouteAroundIntermediateCards() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(900, 300, 0)).Legend((TopologyLegend?)null)
            .Node("source", "Source", 30, 110, n => n.Width(110).Height(64))
            .Node("middle", "Intermediate", 380, 92, n => n.Width(150).Height(100))
            .Node("target", "Target", 740, 110, n => n.Width(110).Height(64))
            .Edge("skip", "source", "target", n => n.Routing(TopologyEdgeRouting.Orthogonal));
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        var route = TopologyEdgeRouter.Route(chart, chart.Edges[0], nodes["source"], nodes["target"]);

        Assert.Equal("ObstacleAvoidingOrthogonal", route.Diagnostics.Strategy);
        Assert.True(route.Diagnostics.ObstacleHits == 0);
        Assert.NotEmpty(chart.ToPng());
    }
}
