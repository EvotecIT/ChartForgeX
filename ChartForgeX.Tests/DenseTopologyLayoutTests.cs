using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DenseTopologyLayoutTests {
    private static readonly TopologyRenderOptions TileOptions = new() { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };

    [Fact]
    public void OrthogonalRerouteDoesNotTreatItsOwnLabelAsAnObstacle() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(560, 300, 0)).Legend((TopologyLegend?)null)
            .Node("source", "Source", 30, 118, n => n.Width(72).Height(44))
            .Node("blocker", "Blocker", 250, 90, n => n.Width(70).Height(100))
            .Node("target", "Target", 460, 118, n => n.Width(72).Height(44))
            .Edge("route", "source", "target", "The route label belongs to this relationship", n => n.Routing(TopologyEdgeRouting.Orthogonal));
        var edge = chart.Edges.Single();
        chart.RenderOptions = new TopologyRenderOptions { IncludeLegend = false };
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        var route = TopologyEdgeRouter.Route(chart, edge, nodes["source"], nodes["target"]);

        Assert.Equal(1, route.Diagnostics.ObstacleCount);
        Assert.Equal(0, route.Diagnostics.ObstacleHits);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void SparseLabelsRetainEveryTextAndMetricSlot(int slot, bool metric) {
        var chart = DenseRouteFixture.Small();
        var options = DenseRouteFixture.Options(legend: false);
        var edge = chart.Edges[chart.Edges.Count - 1];
        edge.RoutingPriority = -10; // Empty relationships are visited before the only labeled relationship.
        const string text = "Replication latency";
        if (metric) {
            edge.Metrics["latency"] = text;
            if (slot == 0) options.EdgeLabelMetricKey = "latency";
            else if (slot == 1) options.EdgeSecondaryLabelMetricKey = "latency";
            else options.EdgeTertiaryLabelMetricKey = "latency";
        } else {
            if (slot == 0) edge.Label = text;
            else if (slot == 1) edge.SecondaryLabel = text;
            else edge.TertiaryLabel = text;
        }

        var prepared = chart.Prepare(options);
        var report = prepared.Analyze();
        Assert.Equal(edge.Id, Assert.Single(report.EdgeLabels).EdgeId);
        Assert.Contains(text, prepared.ToSvg(), StringComparison.Ordinal);
        Assert.All(report.Edges, route => Assert.True(route.SourceAttached && route.TargetAttached));
    }

    [Fact]
    public void LeftToRight_ManySites_WrapIntoRowsWithinViewportWidth() {
        var chart = Sites(12, 3);
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        Assert.True(prepared.Groups.Max(group => group.X + group.Width) <= chart.Viewport.Width);
        Assert.True(prepared.Groups.Select(group => group.Y).Distinct().Count() > 1, "Twelve sites should wrap onto several rows.");
        Assert.Equal(prepared.Groups.Select(group => group.Id), chart.Groups.Select(group => group.Id));
        var rows = prepared.Groups.GroupBy(group => group.Y).OrderBy(row => row.Key).ToArray();
        for (var i = 1; i < rows.Length; i++) Assert.True(rows[i].Key >= rows[i - 1].Max(group => group.Y + group.Height) + 40);
    }

    [Fact]
    public void LeftToRight_FewSites_KeepOneRowWhenItFits() {
        var prepared = TopologyLayoutEngine.Prepare(Sites(5, 3), options: TileOptions);
        Assert.Single(prepared.Groups.Select(group => group.Y).Distinct());
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, 660)]
    [InlineData(TopologyLayoutDirection.BottomToTop, 1400)]
    public void FewSites_OneRowOfCards_SizePanelsAndCanvasToTheirContent(TopologyLayoutDirection direction, int height) {
        // Two and one controllers per site in a viewport much taller than the content: the panels take the height of
        // their cards and captions, share one height per row, and the legend follows them instead of the viewport bottom.
        var chart = new TopologyChart().Id("small").Title("Replication").Viewport(new TopologyViewport(1180, height, 24))
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(direction).Legend(TopologyLegend.Default());
        var counts = new[] { 2, 1, 2 };
        for (var site = 0; site < counts.Length; site++) {
            chart.Group("s" + site, "Site " + site);
            for (var dc = 0; dc < counts[site]; dc++) chart.Node("s" + site + "-dc" + dc, "S" + site + "-DC" + dc, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("s" + site).Width(64).Height(40));
        }

        chart.Edge("e0", "s0-dc0", "s1-dc0", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("e1", "s1-dc0", "s2-dc1", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("e2", "s0-dc1", "s2-dc0", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeEdgeLabels = false };
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);

        Assert.Single(prepared.Groups.Select(group => group.Height).Distinct());
        foreach (var group in prepared.Groups) {
            var contentBottom = prepared.Nodes.Where(node => node.GroupId == group.Id).Max(node => node.Y + TopologyNodeFootprint.Height(prepared, node));
            Assert.InRange(group.Y + group.Height - contentBottom, 0, 120);
        }

        var legendTop = prepared.Viewport.Height - prepared.Viewport.Padding - (TopologyRenderPrimitives.LegendReservedHeight(prepared.Legend, prepared.Viewport) - 24);
        Assert.InRange(legendTop - prepared.Groups.Max(group => group.Y + group.Height), 20, 60);
        Assert.True(prepared.Viewport.Height < height, $"The canvas should shrink to its content, was {prepared.Viewport.Height}.");
        // The first row of panels sits under the title in both directions, bottom-to-top included.
        Assert.InRange(prepared.Groups.Min(group => group.Y), 90, 130);
    }

    [Fact]
    public void DefaultOptions_KeepClassicDenseLayout() {
        var classic = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };
        var wide = TopologyLayoutEngine.Prepare(Sites(12, 3), options: classic);
        Assert.Single(wide.Groups.Select(group => group.Y).Distinct());
        Assert.Equal(TopologyGroupLayoutPolicy.CollapsedDots, TopologyLayoutEngine.Prepare(Sites(1, 10), options: classic).Groups[0].AppliedLayoutPolicy);
        Assert.Equal(TopologyGroupLayoutPolicy.CollapsedDots, TopologyLayoutEngine.Prepare(Sites(1, 10)).Groups[0].AppliedLayoutPolicy);
        var pair = TopologyLayoutEngine.Prepare(Sites(1, 4), options: classic);
        Assert.Equal(0, TopologyNodeFootprint.Caption(pair, pair.Nodes[0]).Height);
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(12, 4)]
    [InlineData(20, 6)]
    public void WrappedRows_LegendStaysBelowContent(int sites, int controllers) {
        var chart = Sites(sites, controllers).Legend(TopologyLegend.Default());
        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile });
        var legendTop = prepared.Viewport.Height - prepared.Viewport.Padding - (TopologyRenderPrimitives.LegendReservedHeight(prepared.Legend, prepared.Viewport) - 24);
        Assert.True(prepared.Groups.Max(group => group.Y + group.Height) + 20 <= legendTop, "The legend must not overlap wrapped site rows.");
    }

    [Theory]
    [InlineData(9, TopologyGroupLayoutPolicy.PairRows)]
    [InlineData(18, TopologyGroupLayoutPolicy.Grid)]
    [InlineData(24, TopologyGroupLayoutPolicy.Grid)]
    [InlineData(25, TopologyGroupLayoutPolicy.CollapsedDots)]
    public void AutoPolicy_KeepsCardsUpToTwentyFourNodes(int controllers, TopologyGroupLayoutPolicy expected) {
        var prepared = TopologyLayoutEngine.Prepare(Sites(1, controllers), options: TileOptions);
        Assert.Equal(expected, prepared.Groups[0].AppliedLayoutPolicy);
    }

    [Fact]
    public void GridCards_LeaveRoomForCaptionsAndRoutes() {
        var prepared = TopologyLayoutEngine.Prepare(Sites(1, 16), options: TileOptions);
        var nodes = prepared.Nodes.OrderBy(node => node.Y).ThenBy(node => node.X).ToArray();
        var rowPitch = nodes.Select(node => node.Y).Distinct().OrderBy(y => y).Take(2).ToArray();
        var caption = TopologyNodeFootprint.Caption(prepared, nodes[0]);
        Assert.True(rowPitch[1] - rowPitch[0] >= nodes[0].Height + caption.Height + 30, "Rows must fit the caption plus a routing gutter.");
        var sameRow = nodes.Where(node => Math.Abs(node.Y - nodes[0].Y) < 0.1).OrderBy(node => node.X).ToArray();
        var captionWidth = Math.Max(nodes[0].Width, caption.Width);
        for (var i = 1; i < sameRow.Length; i++) Assert.True(sameRow[i].X - sameRow[i - 1].X >= captionWidth + 20, "Card columns must fit the caption plus a routing gutter.");
    }

    [Fact]
    public void ObstacleAvoidingRoute_ReachesCardEnclosedOnThreeSides() {
        // B is boxed in on the left, top, and bottom, so only a route that wraps around to its right side is clear.
        var chart = new TopologyChart().Id("cup").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20, 200, n => n.Width(60).Height(40))
            .Node("b", "B", 640, 200, n => n.Width(60).Height(40))
            .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
            .Node("top", "T", 560, 90, n => n.Width(190).Height(30))
            .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30));
        chart.Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var report = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false }).Analyze();
        Assert.Equal(0, ReplicationTopologyFixture.NodeCardCrossings(report));
        Assert.Equal("maze", report.Edges.Single().Corridor);

        var classic = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false });
        Assert.NotEqual("maze", classic.Analyze().Edges.Single().Corridor);
        Assert.Equal(classic.ToSvg(), chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = false, IncludeLegend = false }).ToSvg());
    }

    [Fact]
    public void RightToLeft_ManySites_WrapWithinViewportWidth() {
        var chart = Sites(12, 3).LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft);
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        Assert.True(prepared.Groups.Max(group => group.X + group.Width) - prepared.Groups.Min(group => group.X) <= chart.Viewport.Width);
        Assert.True(prepared.Groups.Select(group => group.Y).Distinct().Count() > 1);
    }

    [Fact]
    public void PlannedRoute_FractionalCoordinates_StayStrictlyOrthogonal() {
        var chart = new TopologyChart().Id("cup-fraction").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20.37, 200.21, n => n.Width(60.3).Height(40.1))
            .Node("b", "B", 640.13, 200.77, n => n.Width(60.3).Height(40.1))
            .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
            .Node("top", "T", 560, 90, n => n.Width(190).Height(30))
            .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var edge = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false }).Analyze().Edges.Single();
        Assert.Equal("maze", edge.Corridor);
        for (var i = 1; i < edge.Points.Count; i++) {
            var horizontal = Math.Abs(edge.Points[i].Y - edge.Points[i - 1].Y) < 0.0001;
            var vertical = Math.Abs(edge.Points[i].X - edge.Points[i - 1].X) < 0.0001;
            Assert.True(horizontal || vertical, "Segment " + i.ToString(CultureInfo.InvariantCulture) + " is diagonal.");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlannedRoute_BottomPort_DoesNotCrossItsTileCaption(bool sourceBottom) {
        var chart = CupChart().UpdateEdge("a-b", e => e.SourcePort(sourceBottom ? TopologyEdgePort.Bottom : TopologyEdgePort.Right).TargetPort(sourceBottom ? TopologyEdgePort.Left : TopologyEdgePort.Bottom));
        var layout = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        var report = chart.Prepare(TileOptions).Analyze();
        var edge = report.Edges.Single();
        var node = layout.Nodes.Single(item => item.Id == (sourceBottom ? "a" : "b"));
        var caption = TopologyNodeFootprint.Caption(layout, node);
        Assert.True(caption.Height > 0);
        var endpoint = sourceBottom ? 0 : edge.Points.Count - 1;
        var neighbor = sourceBottom ? 1 : edge.Points.Count - 2;
        Assert.False(CrossesCaption(edge.Points[endpoint], edge.Points[neighbor], node, caption.Height));
        Assert.Equal(0, ReplicationTopologyFixture.NodeCardCrossings(report));
    }

    [Fact]
    public void PlannedRoute_StaysWithinRenderedViewport() {
        var chart = new TopologyChart().Id("viewport-maze").Viewport(new TopologyViewport(360, 240, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20, 100, n => n.Width(50).Height(40))
            .Node("b", "B", 290, 100, n => n.Width(50).Height(40))
            .Node("barrier", "Barrier", 145, 10, n => n.Width(50).Height(220))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var prepared = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false });
        var edge = chart.Prepare(TileOptions).Analyze().Edges.Single();
        Assert.All(edge.Points, point => {
            Assert.InRange(point.X, 0, prepared.Width);
            Assert.InRange(point.Y, 0, prepared.Height);
        });
    }

    [Fact]
    public void PlannedRoute_InferredBlockedPort_UsesClearAlternateSide() {
        var chart = new TopologyChart().Id("blocked-inferred-port").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "Source", 20, 200, n => n.Width(60).Height(40))
            .Node("b", "Target", 640, 200, n => n.Width(60).Height(40))
            .Node("block", "Block", 570, 190, n => n.Width(50).Height(46))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("a-b", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        chart.Edges.Single().LayoutInference = TopologyEdgeLayoutInference.TargetPort;
        var report = chart.Prepare(TileOptions).Analyze();
        Assert.Equal("maze", report.Edges.Single().Corridor);
        Assert.Equal(0, ReplicationTopologyFixture.NodeCardCrossings(report));
    }

    [Fact]
    public void AutomaticVerticalRoute_DoesNotLeaveThroughTileCaption() {
        var chart = new TopologyChart().Id("automatic-caption").Viewport(new TopologyViewport(400, 480, 0)).Legend((TopologyLegend?)null)
            .Node("a", "Source", 160, 80, n => n.Width(70).Height(40))
            .Node("b", "Target", 160, 320, n => n.Width(70).Height(40))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        var edge = chart.Prepare(TileOptions).Analyze().Edges.Single();
        var source = prepared.Nodes.Single(node => node.Id == "a");
        var caption = TopologyNodeFootprint.Caption(prepared, source);
        Assert.True(caption.Height > 0);
        Assert.False(CrossesCaption(edge.Points[0], edge.Points[1], source, caption.Height));
    }

    [Fact]
    public void OrthogonalRoute_AvoidsSourceCaptionBeyondItsFirstLeg() {
        var chart = new TopologyChart().Id("wide-endpoint-caption").Viewport(new TopologyViewport(600, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "Source caption extends far beyond its narrow card", 80, 100, n => n.Width(60).Height(40))
            .Node("b", "Target", 145, 160, n => n.Width(60).Height(40))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("a-b", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        var source = prepared.Nodes.Single(node => node.Id == "a");
        var caption = TopologyNodeFootprint.Caption(prepared, source);
        Assert.True(caption.Width > source.Width + 10);
        var captionLeft = source.X + source.Width / 2 - caption.Width / 2;
        var captionRight = captionLeft + caption.Width;
        var points = chart.Prepare(TileOptions).Analyze().Edges.Single().Points;
        for (var i = 0; i + 1 < points.Count; i++)
            Assert.False(Math.Max(points[i].X, points[i + 1].X) > captionLeft &&
                         Math.Min(points[i].X, points[i + 1].X) < captionRight &&
                         Math.Max(points[i].Y, points[i + 1].Y) > source.Y + source.Height &&
                         Math.Min(points[i].Y, points[i + 1].Y) < source.Y + source.Height + caption.Height,
                "The route crosses its source caption after the first segment.");
    }

    [Fact]
    public void NamedBottomPort_BeneathReadableTileCaption_IsRejected() {
        var chart = CupChart().NodePort("a", "underside", TopologyEdgePort.Bottom)
            .UpdateEdge("a-b", e => e.SourcePortId("underside").TargetPortId(null));
        var error = Assert.Throws<InvalidOperationException>(() => chart.Prepare(TileOptions).Analyze());
        Assert.Contains("named Bottom port", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TopologyEdgeRouting.Straight, false)]
    [InlineData(TopologyEdgeRouting.Orthogonal, true)]
    public void NamedBottomPort_OnAuthoredRoute_RemainsAvailable(TopologyEdgeRouting routing, bool manual) {
        var chart = CupChart().NodePort("a", "underside", TopologyEdgePort.Bottom)
            .UpdateEdge("a-b", e => e.SourcePortId("underside").TargetPortId(null));
        chart.Edges.Single().Routing = routing;
        if (manual) chart.EdgeWaypoints("a-b", new ChartForgeX.Primitives.ChartPoint(330, 360));
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        var points = chart.Prepare(TileOptions).Analyze().Edges.Single().Points;
        Assert.True(points.Count >= 2);
        Assert.Equal(prepared.Nodes.Single(node => node.Id == "a").Y + 40, points[0].Y, 6);
    }

    [Fact]
    public void HiddenEdgeLabels_DoNotPenalizeRoutes() {
        var chart = new TopologyChart().Id("hidden-label-route").Viewport(new TopologyViewport(450, 260, 0)).Legend((TopologyLegend?)null)
            .Node("a", "Source", 20, 100, n => n.Width(60).Height(40))
            .Node("b", "Target", 350, 100, n => n.Width(60).Height(40))
            .Node("obstacle", "Obstacle", 180, 90, n => n.Width(50).Height(60))
            .Edge("a-b", "a", "b", "Replication", n => n.Routing(TopologyEdgeRouting.Straight));
        var shown = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false }).Analyze().Edges.Single();
        var hidden = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, IncludeEdgeLabels = false }).Analyze().Edges.Single();
        Assert.True(shown.LabelObstacleHits > 0);
        Assert.Equal(0, hidden.LabelObstacleHits);
    }

    [Fact]
    public void WrappedGroups_DeclaredSmallSizes_AreRaisedBeforeRowPlacement() {
        var chart = Sites(7, 5).Viewport(new TopologyViewport(900, 1200, 24));
        foreach (var group in chart.Groups) { group.Width = 190; group.Height = 170; }
        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        Assert.All(prepared.Groups, group => {
            Assert.True(group.Width > 190 && group.Height > 170);
            foreach (var node in prepared.Nodes.Where(node => node.GroupId == group.Id))
                Assert.True(node.Y + TopologyNodeFootprint.Height(prepared, node) <= group.Y + group.Height);
        });
        var rows = prepared.Groups.GroupBy(group => group.Y).OrderBy(row => row.Key).ToArray();
        Assert.True(rows.Length > 1);
        for (var i = 1; i < rows.Length; i++)
            Assert.True(rows[i].Key >= rows[i - 1].Max(group => group.Y + group.Height) + 40);
    }

    [Fact]
    public void SingleRowGroups_DeclaredSmallSizes_ContainCardsWithoutOverlappingNeighbors() {
        var chart = Sites(5, 5);
        foreach (var group in chart.Groups) { group.Width = 190; group.Height = 170; }

        var prepared = TopologyLayoutEngine.Prepare(chart, options: TileOptions);
        Assert.Single(prepared.Groups.Select(group => group.Y).Distinct());
        foreach (var group in prepared.Groups) {
            Assert.True(group.Width > 190 && group.Height > 170);
            foreach (var node in prepared.Nodes.Where(node => node.GroupId == group.Id)) {
                Assert.True(node.X + node.Width <= group.X + group.Width);
                Assert.True(node.Y + TopologyNodeFootprint.Height(prepared, node) <= group.Y + group.Height);
            }
        }
        for (var i = 1; i < prepared.Groups.Count; i++)
            Assert.True(prepared.Groups[i].X >= prepared.Groups[i - 1].X + prepared.Groups[i - 1].Width + 24);
    }

    [Fact]
    public void WrappedGroups_ReservePanelSurfaceInsetWithinViewport() {
        var chart = Sites(7, 1).Viewport(new TopologyViewport(490, 1800, 24));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, CanvasSurfaceStyle = TopologyCanvasSurfaceStyle.Panel };
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        Assert.True(prepared.Viewport.Width <= chart.Viewport.Width,
            $"Surface inset expanded width from {chart.Viewport.Width} to {prepared.Viewport.Width}.");
        Assert.True(prepared.Groups[1].Y > prepared.Groups[0].Y);
    }

    [Fact]
    public void RoutePlan_RecomputesAfterViewportExpands() {
        var chart = CupChart().Id("viewport-cache")
            .Node("roof", "Roof", 560, 0, n => n.Width(40).Height(100))
            .UpdateEdge("a-b", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Left));
        chart.RenderOptions = TileOptions;
        var edge = chart.Edges.Single();
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        chart.Viewport.Height = 280;
        var narrow = TopologyEdgeRouter.Route(chart, edge, nodes["a"], nodes["b"]);
        chart.Viewport.Height = 440;
        var expanded = TopologyEdgeRouter.Route(chart, edge, nodes["a"], nodes["b"]);
        Assert.NotEqual("maze", narrow.Diagnostics.Corridor);
        Assert.Equal("maze", expanded.Diagnostics.Corridor);
        Assert.All(expanded.Points, point => Assert.InRange(point.Y, 0, chart.Viewport.Height));
    }

    [Fact]
    public void RoutePlan_DuplicateEdgeIds_KeepOppositeEndpoints() {
        var chart = CupChart().Edge("a-b", "b", "a", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        chart.RenderOptions = TileOptions;
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var forward = TopologyEdgeRouter.Route(chart, chart.Edges[0], nodes["a"], nodes["b"]);
        var reverse = TopologyEdgeRouter.Route(chart, chart.Edges[1], nodes["b"], nodes["a"]);
        Assert.Equal("maze", forward.Diagnostics.Corridor);
        Assert.Equal("maze", reverse.Diagnostics.Corridor);
        Assert.True(forward.Points[0].X < forward.Points[^1].X);
        Assert.True(reverse.Points[0].X > reverse.Points[^1].X);
    }

    [Fact]
    public void DuplicateEdgeIds_StillCountSiblingLabelsAndRouteCrossings() {
        var chart = new TopologyChart().Id("duplicate-edge-obstacles").Viewport(new TopologyViewport(400, 260, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20, 100, n => n.Width(40).Height(40))
            .Node("b", "B", 320, 100, n => n.Width(40).Height(40))
            .Edge("link", "a", "b", n => n.Routing(TopologyEdgeRouting.Straight))
            .Edge("link", "a", "b", "Sibling", n => n.Routing(TopologyEdgeRouting.Straight));
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var plan = TopologyEdgeRouter.Route(chart, chart.Edges[0], nodes["a"], nodes["b"]);
        Assert.True(plan.Diagnostics.ObstacleHits > 0, "The sibling label must remain a route obstacle despite sharing an edge ID.");
        Assert.True(plan.Diagnostics.RouteOverlapScore > 0, "The sibling route must count as a crossing despite sharing an edge ID.");
        chart.RenderOptions = new TopologyRenderOptions { IncludeEdgeLabels = false };
        var hidden = TopologyEdgeRouter.Route(chart, chart.Edges[0], nodes["a"], nodes["b"]);
        Assert.Equal(0, hidden.Diagnostics.ObstacleHits);
    }

    [Fact]
    public void PlannedRoute_NamedOffset_AvoidsCardAfterEndpointPlacement() {
        var chart = new TopologyChart().Id("named-maze").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20, 200, n => n.Width(60).Height(40))
            .Node("b", "B", 640, 200, n => n.Width(60).Height(40))
            .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
            .Node("top", "T", 560, 90, n => n.Width(190).Height(30))
            .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .NodePort("a", "upper", TopologyEdgePort.Right, 0.15)
            .UpdateEdge("a-b", e => e.SourcePortId("upper").TargetPortId(null));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false };
        var preparedChart = TopologyLayoutEngine.Prepare(chart, options: options);
        var routed = TopologyEdgeRouter.Route(preparedChart, preparedChart.Edges.Single(),
            preparedChart.Nodes.Single(node => node.Id == "a"), preparedChart.Nodes.Single(node => node.Id == "b"));
        Assert.Equal("maze", routed.Diagnostics.Corridor);
        Assert.Equal(preparedChart.Nodes.Single(node => node.Id == "a").Y + 40 * 0.15, routed.Points[0].Y, 3);
        var report = chart.Prepare(options).Analyze();
        Assert.Equal("maze", report.Edges.Single().Corridor);
        var points = report.Edges.Single().Points;
        for (var i = 1; i < points.Count; i++)
            Assert.True(Math.Abs(points[i].X - points[i - 1].X) < 0.001 ||
                        Math.Abs(points[i].Y - points[i - 1].Y) < 0.001,
                "Named-port placement introduced a diagonal maze segment.");
        Assert.Equal(0, ReplicationTopologyFixture.NodeCardCrossings(report));
        Assert.Equal(0, report.Edges.Single().ObstacleHits);
    }

    [Fact]
    public void PlannedRoute_FanSpreading_DoesNotIntroduceCardCrossing() {
        const double blockerX = 85;
        const double blockerY = 195;
        var chart = new TopologyChart().Id("fan-obstacle").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 20, 200, n => n.Width(60).Height(60))
            .Node("b", "B", 640, 220, n => n.Width(60).Height(40))
            .Node("block", "Block", blockerX, blockerY, n => n.Width(25).Height(20))
            .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
            .Node("top", "T", 560, 90, n => n.Width(190).Height(30))
            .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("a-b", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        for (var i = 0; i < 7; i++)
            chart.Edge("peer" + i, "a", "b", n => n.Routing(TopologyEdgeRouting.Straight))
                .UpdateEdge("peer" + i, e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        chart.RenderOptions = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeNodeLabels = false };
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var route = TopologyEdgeRouter.Route(chart, chart.Edges[0], nodes["a"], nodes["b"]);
        Assert.Equal("maze", route.Diagnostics.Corridor);
        var rendered = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges[0], nodes);
        for (var i = 0; i + 1 < rendered.Count; i++)
            Assert.False(Math.Max(rendered[i].X, rendered[i + 1].X) > blockerX &&
                         Math.Min(rendered[i].X, rendered[i + 1].X) < blockerX + 25 &&
                         Math.Max(rendered[i].Y, rendered[i + 1].Y) > blockerY &&
                         Math.Min(rendered[i].Y, rendered[i + 1].Y) < blockerY + 20,
                "Fan spreading moved the maze endpoint through a foreign card.");
    }

    [Fact]
    public void NamedPortPlacement_NearCard_IsRejectedInsteadOfResetToSideMidpoint() {
        var chart = new TopologyChart().Id("named-near-card").Viewport(new TopologyViewport(500, 300, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 80, 100, n => n.Width(60).Height(40))
            .Node("b", "B", 330, 100, n => n.Width(60).Height(40))
            .Node("block", "Block", 150, 125, n => n.Width(10).Height(20))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .NodePort("a", "lower", TopologyEdgePort.Right, 0.8)
            .UpdateEdge("a-b", e => e.SourcePortId("lower").TargetPortId(null));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeNodeLabels = false };
        chart.RenderOptions = options;
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var plan = TopologyEdgeRouter.Route(chart, chart.Edges.Single(), nodes["a"], nodes["b"]);
        Assert.Equal("aligned-direct", plan.Diagnostics.Corridor);
        var error = Assert.Throws<InvalidOperationException>(() => TopologyRenderPrimitives.EdgePoints(chart, chart.Edges.Single(), nodes));
        Assert.Contains("named port", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AlignedRoute_TwoNamedPorts_RetainIndependentOffsets() {
        var chart = new TopologyChart().Id("two-named-ports").Viewport(new TopologyViewport(500, 300, 0)).Legend((TopologyLegend?)null)
            .Node("a", "A", 80, 100, n => n.Width(60).Height(40))
            .Node("b", "B", 330, 100, n => n.Width(60).Height(40))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .NodePort("a", "lower", TopologyEdgePort.Right, 0.8)
            .NodePort("b", "upper", TopologyEdgePort.Left, 0.2)
            .UpdateEdge("a-b", e => e.SourcePortId("lower").TargetPortId("upper"));
        chart.RenderOptions = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeNodeLabels = false };
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var route = TopologyEdgeRouter.Route(chart, chart.Edges.Single(), nodes["a"], nodes["b"]);
        Assert.Equal(TopologyEdgeRouter.PlannedCorridor, route.Diagnostics.Corridor);

        var points = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges.Single(), nodes);
        Assert.Equal(132, points[0].Y, 3);
        Assert.Equal(108, points[^1].Y, 3);
        Assert.All(Enumerable.Range(1, points.Count - 1), index =>
            Assert.True(Math.Abs(points[index].X - points[index - 1].X) < 0.001 ||
                        Math.Abs(points[index].Y - points[index - 1].Y) < 0.001,
                "Named-port placement introduced a diagonal segment."));
    }

    [Fact]
    public void PlannedRoute_RespectsTitleAndLegendContentBounds() {
        var chart = new TopologyChart().Id("header-footer-maze").Viewport(new TopologyViewport(860, 440, 0))
            .Title("Replication topology")
            .Legend(TopologyLegend.Default().NodeKind("Server", TopologyNodeKind.Server, symbol: "S"))
            .Node("a", "A", 20, 200, n => n.Width(60).Height(40))
            .Node("b", "B", 640, 200, n => n.Width(60).Height(40))
            .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
            .Node("top", "T", 560, 80, n => n.Width(190).Height(30))
            .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = true };
        var prepared = chart.Prepare(options);
        var route = prepared.Analyze().Edges.Single();
        var document = XDocument.Parse(prepared.ToSvg());
        var topology = document.Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology");
        var clipReference = topology.Descendants().Select(element => (string?)element.Attribute("clip-path")).First(value => value != null)!;
        var clipId = clipReference.Substring(5, clipReference.Length - 6);
        var clip = document.Descendants().Single(element => element.Name.LocalName == "clipPath" && (string?)element.Attribute("id") == clipId)
            .Elements().Single();
        var nativeClip = prepared.Visual.Scene.Nodes.SkipWhile(node => node.Role != "topology").OfType<VisualSceneGroup>()
            .First(group => group.Clip.HasValue).Clip!.Value;
        // SVG encodes coordinates to three decimals; keep viewport/route checks on exact native geometry.
        const double halfSvgUnit = .0005 + 1e-9;
        Assert.InRange(Math.Abs(nativeClip.Left - (double)clip.Attribute("x")!), 0, halfSvgUnit);
        Assert.InRange(Math.Abs(nativeClip.Top - (double)clip.Attribute("y")!), 0, halfSvgUnit);
        Assert.InRange(Math.Abs(nativeClip.Width - (double)clip.Attribute("width")!), 0, halfSvgUnit);
        Assert.InRange(Math.Abs(nativeClip.Height - (double)clip.Attribute("height")!), 0, halfSvgUnit);
        var left = nativeClip.Left; var top = nativeClip.Top;
        var right = nativeClip.Right; var bottom = nativeClip.Bottom;
        Assert.True(top > 0 && bottom <= prepared.Height, $"Measured headings and legend must reserve real content space: clip={clipId}, top={top}, bottom={bottom}, height={prepared.Height}.");
        Assert.Contains(document.Descendants(), element => (string?)element.Attribute("data-cfx-role") == "frame-heading");
        Assert.Contains(document.Descendants(), element => (string?)element.Attribute("data-cfx-role") == "legend-entry");
        var headings = prepared.Visual.Scene.Nodes.OfType<VisualSceneText>()
            .Where(text => text.Role is "frame-heading" or "frame-heading-continuation").ToArray();
        Assert.NotEmpty(headings);
        Assert.All(headings, heading => Assert.True(heading.Baseline - heading.Text.Ascent + heading.Text.Metrics.Height <= top));
        var legends = prepared.Visual.Regions.Where(region => region.Role == "legend" && region.Bounds.Height > 0).ToArray();
        Assert.NotEmpty(legends);
        Assert.All(legends, legend => Assert.True(legend.Bounds.Bottom <= top));
        Assert.All(route.Points, point => { Assert.InRange(point.X, left, right); Assert.InRange(point.Y, top, bottom); });
        var renderedRoute = prepared.ToInterchangeEnvelope().Edges.Single().ResolvedRoute;
        Assert.Equal(renderedRoute.Count, route.Points.Count);
        for (var index = 0; index < route.Points.Count; index++) {
            Assert.Equal(renderedRoute[index].X, route.Points[index].X, 6);
            Assert.Equal(renderedRoute[index].Y, route.Points[index].Y, 6);
        }
        Assert.Equal(0, route.ObstacleHits);
        Assert.Equal(0, route.LabelObstacleHits);
    }

    [Fact]
    public void PlannedRoute_HiddenTitle_UsesTheAvailableTopCorridor() {
        var chart = new TopologyChart().Id("hidden-title-corridor").Viewport(new TopologyViewport(500, 220, 0))
            .Title("This title is not rendered").Legend((TopologyLegend?)null)
            .Node("a", "A", 30, 80, n => n.Width(60).Height(30))
            .Node("b", "B", 350, 80, n => n.Width(60).Height(30))
            .Node("wall", "Wall", 175, 36, n => n.Width(80).Height(184))
            .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeTitle = false,
            IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeNodeLabels = false };
        chart.RenderOptions = options;
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var route = TopologyEdgeRouter.Route(chart, chart.Edges.Single(), nodes["a"], nodes["b"]);
        Assert.Equal("maze", route.Diagnostics.Corridor);
        Assert.Equal(0, route.Diagnostics.ObstacleHits);
        Assert.Contains(route.Points, point => point.Y < 36);
    }

    [Fact]
    public void MixedCardAndCaptionHeights_StayInsideWrappedGroup() {
        var chart = Sites(7, 5);
        var firstGroupNodes = chart.Nodes.Where(node => node.GroupId == chart.Groups[0].Id).ToArray();
        firstGroupNodes[0].Height = 96;
        firstGroupNodes[1].Label = "WWW WWW WWW WWW WWW WWW WWW WWW WWW WWW WWW WWW";
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, WrapNodeLabels = true, MaxNodeLabelLines = 3 };
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var group = prepared.Groups[0];
        var nodes = prepared.Nodes.Where(node => node.GroupId == group.Id).ToArray();
        Assert.True(TopologyNodeFootprint.Caption(prepared, nodes[1]).Height >
            TopologyNodeFootprint.Caption(prepared, nodes[0]).Height);
        Assert.All(nodes, node => Assert.True(node.Y + node.Height + TopologyNodeFootprint.Caption(prepared, node).Height <=
            group.Y + group.Height - 16, node.Id + " exceeds its group."));
    }

    [Fact]
    public void TileCaption_RespectsNodeCharacterLimitUsedByRenderers() {
        var chart = new TopologyChart().Id("long-tile-label").Viewport(new TopologyViewport(420, 280, 0)).Legend((TopologyLegend?)null)
            .Node("a", "Alpha Bravo Charlie Delta Echo Foxtrot Golf", 360, 70, n => n.Width(54).Height(36));
        chart.Nodes.Single().MaximumLabelCharacters = 64;
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, WrapNodeLabels = true, MaxNodeLabelLines = 3 };
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var node = prepared.Nodes.Single();
        Assert.Equal(50, TopologyNodeFootprint.Caption(prepared, node).Height);
        var captionRight = node.X + node.Width / 2 + TopologyNodeFootprint.Caption(prepared, node).Width / 2;
        Assert.True(captionRight <= prepared.Viewport.Width,
            $"The rendered caption extends to {captionRight} beyond the normalized width {prepared.Viewport.Width}.");
        Assert.Contains("Alpha", chart.ToSvg(options), StringComparison.Ordinal);
        Assert.True(chart.ToPng(options).Length > 64);
    }

    [Theory]
    [InlineData(TopologyGroupLayoutPolicy.HubAndBranch)]
    [InlineData(TopologyGroupLayoutPolicy.MiniMesh)]
    public void DenseMixedPolicies_ReserveWrappedTileCaptions(TopologyGroupLayoutPolicy policy) {
        var chart = new TopologyChart().Id("caption-policy").Viewport(new TopologyViewport(520, 360, 0))
            .Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("site", "Site").UpdateGroup("site", g => g.LayoutPolicy(policy))
            .Node("hub", "Alpha Bravo Charlie Delta Echo Foxtrot Golf", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(64).Height(40));
        for (var i = 0; i < 5; i++) chart.Node("branch-" + i, "Long branch caption for node " + i, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(64).Height(40));
        foreach (var node in chart.Nodes) node.MaximumLabelCharacters = 64;
        var options = new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile, WrapNodeLabels = true, MaxNodeLabelLines = 3 };
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var nodes = prepared.Nodes.ToArray();
        var group = prepared.Groups.Single();
        Assert.Equal(policy, group.AppliedLayoutPolicy);
        foreach (var node in nodes) {
            var captionWidth = TopologyNodeFootprint.Width(prepared, node);
            var captionLeft = node.X + node.Width / 2 - captionWidth / 2;
            Assert.True(captionLeft >= group.X + 10 && captionLeft + captionWidth <= group.X + group.Width - 10,
                node.Id + " caption extends beyond its group width.");
            Assert.True(node.Y + TopologyNodeFootprint.Height(prepared, node) <=
                group.Y + group.Height - 16, node.Id + " caption extends beyond its group height.");
        }
        foreach (var upper in nodes) foreach (var lower in nodes) {
            if (ReferenceEquals(upper, lower) || lower.Y <= upper.Y + 0.001) continue;
            Assert.True(upper.Y + TopologyNodeFootprint.Height(prepared, upper) < lower.Y,
                upper.Id + " caption overlaps " + lower.Id);
        }
    }

    private static TopologyChart CupChart() => new TopologyChart().Id("cup-caption").Viewport(new TopologyViewport(860, 440, 0)).Legend((TopologyLegend?)null)
        .Node("a", "Source", 20, 200, n => n.Width(60).Height(40))
        .Node("b", "Target", 640, 200, n => n.Width(60).Height(40))
        .Node("left", "L", 560, 130, n => n.Width(40).Height(180))
        .Node("top", "T", 560, 90, n => n.Width(190).Height(30))
        .Node("bottom", "D", 560, 320, n => n.Width(190).Height(30))
        .Edge("a-b", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

    private static bool CrossesCaption(ChartForgeX.Primitives.ChartPoint a, ChartForgeX.Primitives.ChartPoint b, TopologyNode node, double captionHeight) {
        var top = node.Y + node.Height;
        var bottom = top + captionHeight;
        return Math.Max(a.Y, b.Y) > top && Math.Min(a.Y, b.Y) < bottom &&
               Math.Max(a.X, b.X) > node.X && Math.Min(a.X, b.X) < node.X + node.Width;
    }

    [Fact]
    public void ReadableDenseCards_KeepSubtitleAndDetailRowsAtTheFloorInsideTheirCards() {
        // Subtitle and detail rows take a share of the caption size; in a readable dense layout they keep the readable floor
        // and the card grows to hold them.
        var chart = Sites(3, 3);
        foreach (var node in chart.Nodes) {
            node.Subtitle = "Windows Server 2022";
            node.Details.Add(new TopologyNodeDetail { Label = "Role", Text = "Global catalog" });
            node.Details.Add(new TopologyNodeDetail { Label = "Link", Text = "Default site link" });
        }
        var prepared = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Card });
        var floor = Math.Min(chart.Theme.Typography.MinimumReadableTextSize, chart.Theme.Typography.DataLabelSize);
        var cards = prepared.Analyze().Nodes.Select(node => node.Bounds).ToArray();
        var rows = prepared.Visual.Scene.Nodes.OfType<VisualSceneText>()
            .Where(text => text.Role is "topology-node-subtitle" or "topology-node-card-subtitle" or "topology-node-detail").ToArray();
        Assert.NotEmpty(rows);
        Assert.All(rows, text => {
            Assert.True(text.Text.Size >= floor - 1e-9, $"'{text.Text.Lines[0].Text}' is {text.Text.Size}px, under the {floor}px floor.");
            var top = text.Baseline - text.Text.Ascent; var bottom = top + text.Text.Metrics.Height;
            Assert.Contains(cards, card => text.X >= card.Left - .5 && text.X <= card.Right + .5 && top >= card.Top - .5 && bottom <= card.Bottom + .5);
        });
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void ReadableDenseCards_WithSmallCaptionsKeepTheirPlainDetails(double captionSize) {
        // The readable floor can make a detail row taller than its small caption's share of the card.
        var chart = Sites(2, 2);
        foreach (var node in chart.Nodes) {
            node.TextStyle = new TextStyleOverride { FontSize = captionSize };
            node.Details.Add(new TopologyNodeDetail { Text = "Global catalog" });
            node.Details.Add(new TopologyNodeDetail { Text = "Default site link" });
        }
        var prepared = chart.Prepare(new TopologyRenderOptions { ReadableDenseLayout = true, IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Card });
        var details = prepared.Visual.Scene.Nodes.OfType<VisualSceneText>().Where(text => text.Role == "topology-node-detail").ToArray();
        Assert.Equal(chart.Nodes.Count * 2, details.Length);
        Assert.DoesNotContain(prepared.Visual.Scene.Diagnostics, diagnostic => diagnostic.Code == "topology.label-height");
    }

    private static TopologyChart Sites(int sites, int controllers) {
        var chart = new TopologyChart().Id("sites").Viewport(new TopologyViewport(1400, 900, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight);
        for (var site = 0; site < sites; site++) {
            var id = "s" + site.ToString("00", CultureInfo.InvariantCulture);
            chart.Group(id, "Site " + site.ToString(CultureInfo.InvariantCulture));
            for (var dc = 0; dc < controllers; dc++) chart.Node(id + "-dc" + dc.ToString("00", CultureInfo.InvariantCulture), id.ToUpperInvariant() + "-DC" + dc.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId(id).Width(88).Height(40));
        }

        return chart;
    }
}
