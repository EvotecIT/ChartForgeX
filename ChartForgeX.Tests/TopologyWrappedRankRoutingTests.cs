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
        var chart = Wrapped(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Curved).Group("roles", "Server roles");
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
        var chart = new TopologyChart().Viewport(new TopologyViewport(680, 1200, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom);
        for (var i = 0; i < 5; i++) chart.Node("s" + i, "Source " + i, n => n.Width(160).Height(56));
        for (var i = 0; i < 3; i++) chart.Node("t" + i, "Target " + i, n => n.Width(240).Height(64));
        for (var i = 0; i < 5; i++) {
            for (var j = 0; j < 3; j++) chart.Edge("s" + i + "t" + j, "s" + i, "t" + j, n => n.Routing(TopologyEdgeRouting.Straight));
        }
        var options = new TopologyRenderOptions { IncludeLegend = false, FitContentToViewport = true, LayeredRankSpacing = 200, LayeredNodeSpacing = 36 };

        var overlaps = chart.Prepare(options).Analyze().RouteOverlaps.Where(overlap => !overlap.IsIntentional);

        Assert.Empty(overlaps.Select(overlap => overlap.FirstEdgeId + " / " + overlap.SecondEdgeId));
    }

    [Theory]
    // People drawn as actors carry their caption below the figure; the routed end on that side must go around it.
    [InlineData(TopologyLayoutDirection.TopToBottom, "admins")]
    [InlineData(TopologyLayoutDirection.BottomToTop, "role-web")]
    public void Analyze_ActorAtTheCaptionEndOfAWrappedRoute_LeadsAroundItsCaption(TopologyLayoutDirection direction, string actor) {
        var chart = Wrapped(direction, TopologyEdgeRouting.Orthogonal);
        var node = chart.Nodes.Single(item => item.Id == actor);
        node.Shape = TopologyNodeShape.Actor;
        node.Subtitle = "Tier 0 operators";
        var prepared = chart.Prepare(Options());

        var placed = prepared.LayoutChart.Nodes.Single(item => item.Id == actor);
        var caption = TopologyActorCaption.Prepare(placed, Options(), prepared.LayoutChart.TextMeasurement).Bounds;
        var routed = prepared.LayoutChart.Edges.Where(edge => (edge.SourceNodeId == actor || edge.TargetNodeId == actor)
            && edge.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel").ToArray();
        Assert.NotEmpty(routed);
        foreach (var edge in routed) {
            // The leg between the actor and its nearest bend is where the caption sits in the way.
            var fromActor = edge.SourceNodeId == actor;
            var port = fromActor ? edge.SourcePort : edge.TargetPort;
            var end = port switch {
                TopologyEdgePort.Left => new ChartPoint(placed.X, placed.Y + placed.Height / 2),
                TopologyEdgePort.Right => new ChartPoint(placed.X + placed.Width, placed.Y + placed.Height / 2),
                TopologyEdgePort.Top => new ChartPoint(placed.X + placed.Width / 2, placed.Y),
                _ => new ChartPoint(placed.X + placed.Width / 2, placed.Y + placed.Height)
            };
            var bend = fromActor ? edge.Waypoints[0] : edge.Waypoints[edge.Waypoints.Count - 1];
            var crosses = Enumerable.Range(0, 41).Select(i => i / 40d).Any(t => {
                var x = end.X + (bend.X - end.X) * t; var y = end.Y + (bend.Y - end.Y) * t;
                return x > caption.Left + 0.5 && x < caption.Right - 0.5 && y > caption.Top + 0.5 && y < caption.Bottom - 0.5;
            });
            Assert.False(crosses, edge.Id + " runs through the caption of " + actor);
        }
    }

    [Fact]
    public void Prepare_WrappedSourcesLinkedToAVerticalHierarchyBranch_LeavesTheLinkToTheRouter() {
        // The children stack in one column under their parent, not in the rows of a grid. A channel route treated them all
        // as the first row and brought a link to the last child down from the bus through the children above it.
        var items = new List<TopologyHierarchyItem> {
            new("ops", "Operations"), new("audit", "Audit"),
            new("lead", "Lead") { LayoutPolicy = TopologyHierarchyLayoutPolicy.Vertical }
        };
        for (var i = 0; i < 3; i++) items.Add(new TopologyHierarchyItem("child-" + i, "Child " + i, "lead"));
        var chart = new TopologyChart().Viewport(new TopologyViewport(360, 1600, 24)).Legend((TopologyLegend?)null)
            .Hierarchy(items, new TopologyHierarchyOptions { NodeWidth = 200, NodeHeight = 56 });
        chart.Edge("audit-child", "audit", "child-2", n => n.Routing(TopologyEdgeRouting.Orthogonal));
        var prepared = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false });

        Assert.True(WrappedRows(prepared, "child") > 1, "The children should stack for this test to mean anything.");
        var link = prepared.LayoutChart.Edges.Single(edge => edge.Id == "audit-child");
        Assert.False(link.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel");
    }

    [Fact]
    public void WrappedChannelTrack_OuterStretchWithManyUsers_GivesEveryOneItsOwnTrack() {
        var along = (0d, 100d);
        var taken = new List<TopologyLayoutEngine.WrappedTrack>();
        for (var i = 0; i < 80; i++) taken.Add(new TopologyLayoutEngine.WrappedTrack(TopologyLayoutEngine.WrappedChannelTrack(taken, 40, (double.NegativeInfinity, 40), along), (double.NegativeInfinity, 40), along));

        var tracks = taken.Select(item => item.Value).OrderBy(value => value).ToArray();
        Assert.All(tracks.Zip(tracks.Skip(1), (low, high) => high - low), gap => Assert.True(gap >= 12 - 0.01, string.Join(", ", tracks)));
    }

    [Fact]
    public void Prepare_DeepChartOfWrappedRanks_KeepsTheOuterChannelsAsWideAsAShallowOne() {
        // Every rank wraps into two rows of one card at phone width and both cards link to both cards of the next rank.
        // The channels beside the cards serve different ranks, so a deeper chart must not push them further out.
        static double OuterReach(int ranks) {
            var chart = new TopologyChart().Viewport(new TopologyViewport(360, 4000, 24)).Legend((TopologyLegend?)null)
                .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom);
            for (var rank = 0; rank < ranks; rank++) {
                for (var card = 0; card < 2; card++) {
                    chart.Node("n" + rank + card, "Card " + rank + card, nodeOptions => nodeOptions.Width(200).Height(56));
                    chart.Nodes[chart.Nodes.Count - 1].Metadata["layer"] = rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            for (var rank = 0; rank + 1 < ranks; rank++) {
                for (var from = 0; from < 2; from++) {
                    for (var to = 0; to < 2; to++) chart.Edge("e" + rank + from + to, "n" + rank + from, "n" + (rank + 1) + to, nodeOptions => nodeOptions.Routing(TopologyEdgeRouting.Orthogonal));
                }
            }
            var prepared = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, LayeredRankSpacing = 120, LayeredNodeSpacing = 36 });
            var routed = prepared.LayoutChart.Edges.Where(edge => edge.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel").ToArray();
            Assert.NotEmpty(routed);
            var cards = prepared.LayoutChart.Nodes;
            return routed.SelectMany(edge => edge.Waypoints).Max(point => Math.Max(cards.Min(node => node.X) - point.X, point.X - cards.Max(node => node.X + node.Width)));
        }

        Assert.Equal(OuterReach(3), OuterReach(8), 3);
    }

    [Theory]
    // Both ranks wrap at phone width. The edge from the last source row to the first target row goes straight across
    // the bus between the ranks; it used to turn on a routed track (orthogonal) or share its card's centre with a routed
    // edge leaving the same side (straight).
    [InlineData(TopologyEdgeRouting.Orthogonal)]
    [InlineData(TopologyEdgeRouting.Straight)]
    public void Analyze_DirectEdgeAcrossTheBus_KeepsClearOfTheRoutedTracks(TopologyEdgeRouting routing) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(360, 1600, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom);
        for (var i = 0; i < 3; i++) chart.Node("s" + i, "Source " + i, n => n.Width(120).Height(56));
        for (var i = 0; i < 3; i++) chart.Node("t" + i, "Target " + i, n => n.Width(160).Height(64));
        foreach (var (source, target) in new[] { (0, 0), (0, 2), (1, 1), (2, 0), (2, 2) }) {
            chart.Edge("s" + source + "t" + target, "s" + source, "t" + target, n => n.Routing(routing));
        }
        var options = new TopologyRenderOptions { IncludeLegend = false, FitContentToViewport = true, LayeredRankSpacing = 200, LayeredNodeSpacing = 36 };

        var overlaps = chart.Prepare(options).Analyze().RouteOverlaps.Where(overlap => !overlap.IsIntentional);

        Assert.Empty(overlaps.Select(overlap => overlap.FirstEdgeId + " / " + overlap.SecondEdgeId));
    }

    [Fact]
    public void Analyze_WrappedColumnsOfTilesWithStyledSubtitles_KeepsChannelsOffTheCaptions() {
        // Tile captions and their styled subtitles hang below the tiles, into the space between the wrapped columns.
        var chart = Wrapped(TopologyLayoutDirection.LeftToRight, TopologyEdgeRouting.Curved);
        chart.Viewport = new TopologyViewport(960, 420, 24);
        foreach (var node in chart.Nodes) {
            node.Width = 72; node.Height = 56; node.Subtitle = "Platform standby";
            node.SubtitleTextStyle = new ChartForgeX.Typography.TextStyleOverride { FontSize = 15 };
        }
        var options = Options();
        options.NodeDisplayMode = TopologyNodeDisplayMode.Tile;
        options.IncludeTileSubtitles = true;
        options.ReadableDenseLayout = true;
        options.IncludeEdgeLabels = false;
        var prepared = chart.Prepare(options);

        Assert.True(WrappedRows(prepared, "role") > 1, "The target rank should wrap for this test to mean anything.");
        var crossings = prepared.Analyze().RouteCrossings.Where(c => c.Kind is TopologyLayoutRouteCrossingKind.Node or TopologyLayoutRouteCrossingKind.NodeCaption)
            .Where(c => prepared.LayoutChart.Edges.Single(edge => edge.Id == c.EdgeId) is var edge && c.ObstacleId != edge.SourceNodeId && c.ObstacleId != edge.TargetNodeId);
        Assert.Empty(crossings.Select(c => c.EdgeId + " -> " + c.ObstacleId));
    }

    [Fact]
    public void Prepare_RankWithAnAuthoredPeer_LeavesItsEdgesToTheRouter() {
        // A peer with authored coordinates sits outside the grid of rows, so the gaps around the rank can't be derived
        // from its rows. Placed below the first target row, it used to push the bus between the ranks past the targets.
        var chart = Wrapped(TopologyLayoutDirection.TopToBottom, TopologyEdgeRouting.Curved);
        var peer = chart.Nodes.Single(node => node.Id == "admins");
        peer.X = 40; peer.Y = 500;
        var prepared = chart.Prepare(Options());

        Assert.DoesNotContain(prepared.LayoutChart.Edges, edge => edge.Metadata.TryGetValue("layout.route", out var route) && route == "wrapped-rank-channel");
    }

    [Theory]
    // A narrow stretch already holds a track at 200; the wider stretch around it must not stack its two users on one track.
    [InlineData(new[] { 200d }, 199d, 201d, new[] { 206d, 212d }, 200d, 218d)]
    // An outer stretch holds 68, 56 and 44; the outer stretch inside it asks for 58, 46 and 34.
    [InlineData(new[] { 68d, 56d, 44d }, double.NegativeInfinity, 68d, new[] { 58d, 46d, 34d }, double.NegativeInfinity, 58d)]
    // A narrower stretch holds 374 at the edge of an outer stretch whose two users ask for 374 and 362.
    [InlineData(new[] { 374d }, 370d, 380d, new[] { 374d, 362d }, double.NegativeInfinity, 374d)]
    public void WrappedChannelTrack_StretchOverlappingPlacedTracks_KeepsEveryTrackApart(double[] placed, double placedFrom, double placedTo, double[] wanted, double from, double to) {
        var along = (0d, 100d);
        var taken = placed.Select(value => new TopologyLayoutEngine.WrappedTrack(value, (placedFrom, placedTo), along)).ToList();
        foreach (var value in wanted) taken.Add(new TopologyLayoutEngine.WrappedTrack(TopologyLayoutEngine.WrappedChannelTrack(taken, value, (from, to), along), (from, to), along));

        var tracks = taken.Select(item => item.Value).OrderBy(value => value).ToArray();
        Assert.All(tracks.Zip(tracks.Skip(1), (low, high) => high - low), gap => Assert.True(gap >= 6, string.Join(", ", tracks)));
        Assert.All(taken.Skip(placed.Length), item => Assert.InRange(item.Value, from, to));
    }

    // Three source groups above five server roles that need two rows in a phone-shaped drawing.
    private static TopologyChart Wrapped(TopologyLayoutDirection direction, TopologyEdgeRouting routing) {
        var vertical = direction is TopologyLayoutDirection.TopToBottom or TopologyLayoutDirection.BottomToTop;
        var chart = new TopologyChart().Viewport(vertical ? new TopologyViewport(680, 960, 24) : new TopologyViewport(960, 360, 24))
            .Legend((TopologyLegend?)null).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction);
        foreach (var (id, name) in new[] { ("admins", "Administrators"), ("internal", "Internal networks"), ("other", "Other addresses") }) {
            chart.Node(id, name, n => n.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Healthy).Width(200).Height(56));
        }
        foreach (var (id, name) in new[] { ("role-dc", "Domain controllers"), ("role-ca", "Certificate authorities"), ("role-sync", "Directory sync"),
            ("role-mail", "Mail servers"), ("role-web", "Web servers") }) {
            chart.Node(id, name, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("host-1, host-2").Width(240).Height(64));
        }
        var labels = new[] { "RDP", "LDAP, Kerberos", "RPC +3", "SMB", "HTTPS" };
        var edge = 0;
        foreach (var (source, targets) in new[] {
            ("admins", new[] { "role-dc", "role-ca", "role-sync", "role-mail", "role-web" }),
            ("internal", new[] { "role-dc", "role-mail", "role-web" }),
            ("other", new[] { "role-ca", "role-web" }) }) {
            foreach (var target in targets) {
                chart.Edge("e" + edge, source, target, labels[edge % labels.Length], n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(routing));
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
