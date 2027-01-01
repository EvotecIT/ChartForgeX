using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyDenseGroupedLayoutHandlesAdReplicationSubnetFixtures() {
        var chart = new TopologyChart()
            .Id("ad-dense-fixture")
            .Viewport(new TopologyViewport(1040, 540, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("amer", "AMER", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Symbol("region").Color(ChartColor.FromHex("#16A34A")))
            .Group("emea", "EMEA", n => n.Status(TopologyHealthStatus.Warning).Subtitle("56 sites").Symbol("region").Color(ChartColor.FromHex("#2563EB")))
            .Group("apac", "APAC", n => n.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Symbol("region").Color(ChartColor.FromHex("#8B5CF6")))
            .Node("amer-hub", "AMER Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.0.0.0/16").Width(72).Height(46).Symbol("H"))
            .Node("amer-west", "NAM West", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.1.0.0/24").Width(72).Height(46).Symbol("S"))
            .Node("amer-east", "NAM East", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.2.0.0/24").Width(72).Height(46).Symbol("S"))
            .Node("amer-subnet", "NY Subnet", n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.2.1.0/24").Width(72).Height(46).Symbol("NET"))
            .Node("emea-hub", "EMEA Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("emea").Subtitle("10.10.0.0/16").Width(72).Height(46).Symbol("H"))
            .Node("emea-west", "EU West", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("emea").Subtitle("10.10.1.0/24").Width(72).Height(46).Symbol("S"))
            .Node("emea-east", "EU East", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("emea").Subtitle("10.10.3.0/24").Width(72).Height(46).Symbol("S"))
            .Node("emea-subnet", "TR Subnet", n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Warning).GroupId("emea").Subtitle("10.10.31.0/24").Width(72).Height(46).Symbol("NET"))
            .Node("apac-hub", "APAC Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("apac").Subtitle("10.20.0.0/16").Width(72).Height(46).Symbol("H"))
            .Node("apac-anz", "ANZ", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("apac").Subtitle("10.20.2.0/24").Width(72).Height(46).Symbol("S"))
            .Node("apac-in", "IN India", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("apac").Subtitle("10.20.3.0/24").Width(72).Height(46).Symbol("S"))
            .Node("apac-subnet", "SYD Subnet", n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Critical).GroupId("apac").Subtitle("10.20.2.0/24").Width(72).Height(46).Symbol("NET"))
            .Edge("amer-emea-site-link", "amer-hub", "emea-hub", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS"))
            .Edge("emea-apac-site-link", "emea-hub", "apac-hub", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS"))
            .Edge("amer-branch-replication", "amer-east", "emea-west", "32 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("Q:128").TertiaryLabel("2m ago"))
            .Edge("apac-critical-replication", "apac-hub", "apac-anz", "142 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:915").TertiaryLabel("Just now"))
            .Edge("subnet-overlap", "emea-subnet", "apac-subnet", "Overlap", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("10.20.2.0/24"))
            .UpdateGroup("amer", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid))
            .UpdateGroup("emea", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid))
            .UpdateGroup("apac", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid));

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeTileSubtitles = true,
            IncludeEdgeLabelBackplates = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile
        }.MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var labelLayouts = TopologyRenderPrimitives.EdgeLabelLayouts(prepared, options);

        Assert(svg.Contains("data-node-id=\"apac-subnet\"", StringComparison.Ordinal), "Dense AD fixtures should include subnet nodes, not only site nodes.");
        Assert(svg.Contains("data-edge-id=\"amer-branch-replication\"", StringComparison.Ordinal), "Dense AD fixtures should include replication routes across groups.");
        Assert(svg.Contains("data-edge-id=\"emea-apac-site-link\"", StringComparison.Ordinal), "Dense AD fixtures should include inter-region site-link routes.");
        Assert(svg.Contains("data-edge-layout-inference=\"source-port target-port", StringComparison.Ordinal), "Inter-group AD fixtures should infer outside-facing route ports.");
        Assert(!LabelLayoutsOverlap(labelLayouts), "Replication, site-link, and subnet labels should be placed on readable lanes in dense monitoring layouts.");
        Assert(chart.ToPng(options).Length > 64, "Dense AD topology fixtures should render as PNG.");
    }

    private static void TopologyForceDirectedLayoutSeparatesDenseMembershipClusters() {
        var chart = new TopologyChart()
            .Id("force-users")
            .Viewport(new TopologyViewport(1040, 640, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("tenant", "Tenant", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("3 populations").Symbol("T"))
            .Group("segments", "User Segments", n => n.Status(TopologyHealthStatus.Warning).Subtitle("sampled cohorts").Symbol("SEG"))
            .Node("directory", "Directory", n => n.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Healthy).GroupId("tenant").Subtitle("5000 users").Width(104).Height(56).Symbol("AD"));

        for (var i = 0; i < 18; i++) {
            var id = "segment-" + i.ToString("00", CultureInfo.InvariantCulture);
            chart.Node(id, "Segment " + (i + 1).ToString(CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Team).Status(i % 7 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).GroupId("segments").Subtitle((100 + i * 270).ToString(CultureInfo.InvariantCulture) + " users").Width(86).Height(48).Symbol("G"));
            chart.Edge("membership-" + i.ToString("00", CultureInfo.InvariantCulture), "directory", id, (100 + i * 270).ToString(CultureInfo.InvariantCulture), n => n.Kind(TopologyEdgeKind.Membership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
            if (i > 0 && i % 4 == 0) {
                chart.Edge("cross-segment-" + i.ToString("00", CultureInfo.InvariantCulture), id, "segment-" + (i - 3).ToString("00", CultureInfo.InvariantCulture), "shared", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional));
            }
        }

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }
            .MonitoringDashboardStyle()
            .FitContentToViewport();
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var segmentNodes = prepared.Nodes.Where(node => node.Id.StartsWith("segment-", StringComparison.Ordinal)).ToList();
        var tenant = prepared.Groups.Single(group => group.Id == "tenant");
        var segments = prepared.Groups.Single(group => group.Id == "segments");

        Assert(prepared.LayoutMode == TopologyLayoutMode.ForceDirected, "Force-directed topology should preserve the requested layout mode.");
        Assert(segmentNodes.Count == 18, "Force-directed user overview should keep sampled cohort nodes visible.");
        Assert(segmentNodes.Select(node => Math.Round(node.X, 1)).Distinct().Count() > 8, "Force-directed layout should spread dense cohorts horizontally.");
        Assert(segmentNodes.Select(node => Math.Round(node.Y, 1)).Distinct().Count() > 6, "Force-directed layout should spread dense cohorts vertically.");
        Assert(!AnyOverlap(segmentNodes), "Force-directed layout should use node repulsion to avoid overlapping cohort tiles.");
        Assert(segments.Width > tenant.Width, "Force-directed group bounds should reflect the wider sampled cohort cluster.");
        Assert(prepared.Edges.All(edge => edge.Routing == TopologyEdgeRouting.Straight), "Force-directed layout should default relationships to straight physics-style links.");
        Assert(prepared.Edges.All(edge => edge.Metadata.TryGetValue("layout.force", out var value) && value == "true"), "Force-directed edges should expose layout diagnostics.");
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-layout-mode=\"ForceDirected\"", StringComparison.Ordinal), "SVG should expose force-directed layout mode for host adapters.");
        Assert(svg.Contains("data-cfx-meta-layout-force=\"true\"", StringComparison.Ordinal), "SVG should expose force layout edge diagnostics.");
        Assert(chart.ToPng(options).Length > 64, "Force-directed dense user overview should render as PNG.");
    }

    private static void TopologyForceDirectedLayoutAnchorsGroupHubs() {
        var chart = new TopologyChart()
            .Id("force-hub-anchor")
            .Viewport(new TopologyViewport(760, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("population", "Population", n => n.Status(TopologyHealthStatus.Warning).Subtitle("cohorts"))
            .Node("population-root", "5000 Users", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Warning).GroupId("population").Subtitle("population").Width(112).Height(58).Symbol("U"));

        for (var i = 0; i < 10; i++) {
            var id = "cohort-" + i.ToString("00", CultureInfo.InvariantCulture);
            chart.Node(id, "Cohort " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy).GroupId("population").Subtitle("500 users").Width(82).Height(46).Symbol("U"))
                .Edge("membership-" + i.ToString("00", CultureInfo.InvariantCulture), "population-root", id, "500", n => n.Kind(TopologyEdgeKind.Membership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
        }

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }
            .MonitoringDashboardStyle()
            .FitContentToViewport();
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var group = prepared.Groups.Single(item => item.Id == "population");
        var root = prepared.Nodes.Single(node => node.Id == "population-root");
        var leaves = prepared.Nodes.Where(node => node.Id.StartsWith("cohort-", StringComparison.Ordinal)).ToList();
        var groupCenterX = group.X + group.Width / 2;
        var groupCenterY = group.Y + group.Height / 2;
        var rootDistance = Distance(root, groupCenterX, groupCenterY);
        var averageLeafDistance = leaves.Average(node => Distance(node, groupCenterX, groupCenterY));

        Assert(root.Metadata.TryGetValue("layout.force.role", out var role) && role == "hub", "Force-directed layout should mark the inferred group hub.");
        Assert(rootDistance < averageLeafDistance, "Force-directed group hubs should settle closer to the group center than their leaves.");
        Assert(!AnyOverlap(prepared.Nodes), "Force-directed hub anchoring should not reintroduce node overlaps.");
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-cfx-meta-layout-force-role=\"hub\"", StringComparison.Ordinal), "SVG should expose force hub metadata for host adapters.");
    }

    private static void TopologyForceDirectedLayoutHonorsExplicitGroupAnchors() {
        var chart = new TopologyChart()
            .Id("force-explicit-anchors")
            .Viewport(new TopologyViewport(640, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("left", "Left", 80, 90, 180, 120, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 380, 100, 180, 120, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left-1", "Left 1", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("left"))
            .Node("left-2", "Left 2", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy).GroupId("left"))
            .Node("right-1", "Right 1", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Warning).GroupId("right"))
            .Node("right-2", "Right 2", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Warning).GroupId("right"))
            .Edge("cross", "left-1", "right-1", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var left = prepared.Groups.Single(group => group.Id == "left");
        var right = prepared.Groups.Single(group => group.Id == "right");

        Assert(left.Metadata["layout.force.anchor.strategy"] == "explicit", "Small force layouts should not replace explicit group anchors with weighted-row anchors.");
        Assert(right.Metadata["layout.force.anchor.strategy"] == "explicit", "Small force layouts should keep every explicit group anchor.");
        Assert(Math.Abs(double.Parse(left.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture) - 170) < 0.001, "Explicit left group anchor should preserve the provided X and width.");
        Assert(Math.Abs(double.Parse(right.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture) - 470) < 0.001, "Explicit right group anchor should preserve the provided X and width.");
    }

    private static void TopologyForceDirectedLayoutHandlesZeroSizeExplicitGroupAnchors() {
        var chart = new TopologyChart()
            .Id("force-zero-size-anchor")
            .Viewport(new TopologyViewport(640, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("left", "Left", 90, 80, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 360, 90, 0, 0, n => n.Status(TopologyHealthStatus.Warning));

        for (var i = 0; i < 4; i++) {
            chart.Node("left-" + i.ToString("00", CultureInfo.InvariantCulture), "Left " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy).GroupId("left").Width(50).Height(34))
                .Node("right-" + i.ToString("00", CultureInfo.InvariantCulture), "Right " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Warning).GroupId("right").Width(50).Height(34));
        }

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var left = prepared.Groups.Single(group => group.Id == "left");
        var leftNodes = prepared.Nodes.Where(node => node.GroupId == "left").ToList();

        Assert(double.Parse(left.Metadata["layout.force.anchor.width"], CultureInfo.InvariantCulture) > 1, "Zero-size explicit force groups should receive a usable fallback anchor width.");
        Assert(double.Parse(left.Metadata["layout.force.anchor.height"], CultureInfo.InvariantCulture) > 1, "Zero-size explicit force groups should receive a usable fallback anchor height.");
        Assert(leftNodes.Select(node => Math.Round(node.X, 1)).Distinct().Count() > 1 || leftNodes.Select(node => Math.Round(node.Y, 1)).Distinct().Count() > 1, "Zero-size explicit force anchors should not collapse their particles to one point.");
    }

    private static void TopologyForceDirectedLayoutTreatsZeroOriginGroupsAsExplicitAnchors() {
        var chart = new TopologyChart()
            .Id("force-zero-origin-anchor")
            .Viewport(new TopologyViewport(640, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("origin", "Origin", 0, 0, 160, 120, n => n.Status(TopologyHealthStatus.Healthy))
            .UpdateGroup("origin", g => g.X(0).Y(0))
            .Group("auto", "Auto", n => n.Status(TopologyHealthStatus.Warning))
            .Node("origin-node", "Origin", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("origin"))
            .Node("auto-node", "Auto", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Warning).GroupId("auto"))
            .Edge("origin-auto", "origin-node", "auto-node", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var origin = prepared.Groups.Single(group => group.Id == "origin");

        Assert(origin.Metadata["layout.force.anchor.strategy"] == "explicit", "Force-directed groups pinned at zero origin should still be treated as explicit anchors.");
        Assert(Math.Abs(double.Parse(origin.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture) - 80) < 0.001, "Zero-origin force anchors should preserve the caller-provided X coordinate.");
        Assert(Math.Abs(double.Parse(origin.Metadata["layout.force.anchor.y"], CultureInfo.InvariantCulture) - 60) < 0.001, "Zero-origin force anchors should preserve the caller-provided Y coordinate.");
    }

    private static void TopologyForceDirectedLayoutKeepsSizeOnlyGroupsAutoAnchored() {
        var chart = new TopologyChart()
            .Id("force-size-only-auto-anchor")
            .Viewport(new TopologyViewport(640, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("left", "Left", 0, 0, 160, 120, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 0, 0, 160, 120, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left-node", "Left", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("left"))
            .Node("right-node", "Right", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Warning).GroupId("right"))
            .Edge("left-right", "left-node", "right-node", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var left = prepared.Groups.Single(group => group.Id == "left");
        var right = prepared.Groups.Single(group => group.Id == "right");

        Assert(left.Metadata["layout.force.anchor.strategy"] == "weighted-row", "Force-directed groups with only size overrides should still use automatic weighted anchors.");
        Assert(right.Metadata["layout.force.anchor.strategy"] == "weighted-row", "Force-directed size-only groups should not be treated as explicit origin anchors.");
        Assert(Math.Abs(double.Parse(left.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture) - double.Parse(right.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture)) > 50, "Force-directed size-only groups should be spread by auto anchoring.");
    }

    private static void TopologyForceDirectedLayoutKeepsWeightedAnchorsInsideNarrowViewport() {
        var chart = new TopologyChart()
            .Id("force-narrow-weighted-anchors")
            .Viewport(new TopologyViewport(160, 240, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("one", "One", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("two", "Two", n => n.Status(TopologyHealthStatus.Warning))
            .Group("three", "Three", n => n.Status(TopologyHealthStatus.Critical))
            .Node("one-node", "One", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy).GroupId("one").Width(16).Height(16))
            .Node("two-node", "Two", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Warning).GroupId("two").Width(16).Height(16))
            .Node("three-node", "Three", n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Critical).GroupId("three").Width(16).Height(16));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot });
        var anchorXs = prepared.Groups
            .Select(group => double.Parse(group.Metadata["layout.force.anchor.x"], CultureInfo.InvariantCulture))
            .ToList();

        Assert(anchorXs.All(x => x >= 24 && x <= 136), "Weighted force anchors should stay inside the actual narrow viewport bounds.");
        Assert(prepared.Groups.All(group => group.Metadata["layout.force.anchor.strategy"] == "weighted-row"), "The narrow viewport fixture should exercise the weighted-row fast path.");
        Assert(prepared.Groups.All(group => group.X >= 24 && group.X + group.Width <= 136), "Weighted force group panels should stay inside their narrow viewport anchor spans.");
        Assert(prepared.Groups.All(group => group.Width <= double.Parse(group.Metadata["layout.force.anchor.width"], CultureInfo.InvariantCulture) + 0.01), "Weighted force group panels should not exceed narrow anchor widths.");
    }

    private static void TopologyForceDirectedLayoutKeepsTinyAnchorParticlesConstrained() {
        var chart = new TopologyChart()
            .Id("force-tiny-explicit-anchors")
            .Viewport(new TopologyViewport(220, 180, 16))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.ForceDirected)
            .Group("left", "Left", 60, 42, 24, 44, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 136, 42, 24, 44, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left-node", "Left Node", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("left").Width(96).Height(48))
            .Node("right-node", "Right Node", n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Warning).GroupId("right").Width(96).Height(48));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var leftGroup = prepared.Groups.Single(group => group.Id == "left");
        var rightGroup = prepared.Groups.Single(group => group.Id == "right");
        var leftNode = prepared.Nodes.Single(node => node.Id == "left-node");
        var rightNode = prepared.Nodes.Single(node => node.Id == "right-node");

        Assert(Math.Abs(leftNode.X + leftNode.Width / 2 - 72) < 0.01, "Force particles should remain constrained to tiny explicit anchor centers when the node is wider than the anchor.");
        Assert(Math.Abs(rightNode.X + rightNode.Width / 2 - 148) < 0.01, "Tiny explicit anchors should keep particles separated instead of falling back to viewport-wide clamps.");
        Assert(leftGroup.X >= 60 && leftGroup.X + leftGroup.Width <= 84, "Tiny explicit force group panels should not exceed the left anchor span.");
        Assert(rightGroup.X >= 136 && rightGroup.X + rightGroup.Width <= 160, "Tiny explicit force group panels should not exceed the right anchor span.");
    }

    private static void TopologyMonitoringBundleRouteLabelsRemainReadable() {
        var chart = new TopologyChart()
            .Id("dense-route-label-bundle")
            .Viewport(new TopologyViewport(1080, 520, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("source", "Source Site", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("6 DCs"))
            .Group("target", "Target Site", n => n.Status(TopologyHealthStatus.Warning).Subtitle("6 DCs"))
            .UpdateGroup("source", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid))
            .UpdateGroup("target", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.Grid));

        for (var i = 0; i < 6; i++) {
            chart
                .Node("source-dc-" + i.ToString("00", CultureInfo.InvariantCulture), "SRC-DC-" + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("source").Width(76).Height(46).Symbol("DC"))
                .Node("target-dc-" + i.ToString("00", CultureInfo.InvariantCulture), "TGT-DC-" + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(i % 3 == 0 ? TopologyHealthStatus.Critical : TopologyHealthStatus.Warning).GroupId("target").Width(76).Height(46).Symbol("DC"));
        }

        for (var i = 0; i < 6; i++) {
            chart.Edge("replication-bundle-" + i.ToString("00", CultureInfo.InvariantCulture), "source-dc-" + i.ToString("00", CultureInfo.InvariantCulture), "target-dc-" + ((i * 2) % 6).ToString("00", CultureInfo.InvariantCulture), (95 + i * 17).ToString(CultureInfo.InvariantCulture) + " ms", n => n.Kind(TopologyEdgeKind.Replication).Status(i % 3 == 0 ? TopologyHealthStatus.Critical : TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("Q:" + (180 + i * 41).ToString(CultureInfo.InvariantCulture)).TertiaryLabel((i + 2).ToString(CultureInfo.InvariantCulture) + "m ago"));
        }

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeTileSubtitles = true,
            IncludeEdgeLabelBackplates = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile
        }.MonitoringDashboardStyle();
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var labels = TopologyRenderPrimitives.EdgeLabelLayouts(prepared, options);
        var svg = chart.ToSvg(options);

        Assert(labels.Count == 6, "Dense replication bundles should produce one route label layout per labeled edge.");
        Assert(!LabelLayoutsOverlap(labels), "Dense replication bundle route labels should be placed without label-to-label overlap.");
        Assert(labels.All(label => Math.Abs(label.Edge.RouteLane) > 0.001 || label.Edge.Id == "replication-bundle-02" || label.Edge.Id == "replication-bundle-03"), "Dense replication bundle labels should inherit fanned route lanes.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"topology-edge-label-clearance\"") >= 6, "Dense replication bundle labels should draw clearance masks when backplates are disabled.");
        Assert(CountOccurrences(svg, "data-label-width=") >= 6 && CountOccurrences(svg, "data-label-height=") >= 6, "Dense replication bundle labels should expose final label dimensions for host diagnostics.");
        Assert(CountOccurrences(svg, "data-label-line-count=\"3\"") >= 6, "Dense replication bundle labels should expose line counts for host diagnostics.");
        Assert(CountOccurrences(svg, "data-label-clearance=\"true\"") >= 6, "Dense replication bundle labels should expose whether route clearance was applied.");
    }

    private static void TopologyDenseGroupedLayoutPreparesLargeAdSiteSubnetFixture() {
        var chart = new TopologyChart()
            .Id("large-ad-site-subnet-fixture")
            .Viewport(new TopologyViewport(1400, 760, 28))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("amer", "AMER", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Symbol("region").Color(ChartColor.FromHex("#16A34A")))
            .Group("emea", "EMEA", n => n.Status(TopologyHealthStatus.Warning).Subtitle("56 sites").Symbol("region").Color(ChartColor.FromHex("#2563EB")))
            .Group("apac", "APAC", n => n.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Symbol("region").Color(ChartColor.FromHex("#8B5CF6")))
            .UpdateGroup("amer", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.CollapsedDots))
            .UpdateGroup("emea", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.CollapsedDots))
            .UpdateGroup("apac", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.CollapsedDots));

        var amerSites = AddDenseSitesAndSubnets(chart, "amer", "AMER", 47, 104, 10);
        var emeaSites = AddDenseSitesAndSubnets(chart, "emea", "EMEA", 56, 122, 20);
        var apacSites = AddDenseSitesAndSubnets(chart, "apac", "APAC", 39, 86, 30);
        chart
            .Edge("site-link-amer-emea", "amer-hub", "emea-hub", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS"))
            .Edge("site-link-emea-apac", "emea-hub", "apac-hub", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS"))
            .Edge("site-link-amer-apac", "amer-hub", "apac-hub", "142 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("Backup"));

        AddReplicationPairs(chart, amerSites, emeaSites, "amer-emea-repl", 18, TopologyHealthStatus.Healthy);
        AddReplicationPairs(chart, emeaSites, apacSites, "emea-apac-repl", 18, TopologyHealthStatus.Warning);
        AddReplicationPairs(chart, apacSites, amerSites, "apac-amer-repl", 12, TopologyHealthStatus.Critical);

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeNodeLabels = false, IncludeEdgeLabels = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot }
            .MonitoringDashboardStyle()
            .FitContentToViewport();
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var interGroupEdges = prepared.Edges.Where(edge => edge.Kind is TopologyEdgeKind.Link or TopologyEdgeKind.Replication).ToList();
        var nodeLookup = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert(prepared.Nodes.Count(node => node.Kind == TopologyNodeKind.Branch) == 142, "Large AD fixtures should prepare all 142 site nodes.");
        Assert(prepared.Nodes.Count(node => node.Kind == TopologyNodeKind.Network) == 312, "Large AD fixtures should prepare all 312 subnet nodes.");
        Assert(prepared.Edges.Count(edge => edge.Kind == TopologyEdgeKind.Mapping) == 312, "Large AD fixtures should include subnet-to-site mapping edges.");
        Assert(prepared.Edges.Count(edge => edge.Kind == TopologyEdgeKind.Replication) == 48, "Large AD fixtures should include deterministic cross-region replication edges.");
        Assert(prepared.Groups.All(group => group.AppliedLayoutPolicy == TopologyGroupLayoutPolicy.CollapsedDots), "Large AD fixtures should keep region panels in collapsed-dot mode.");
        Assert(prepared.Groups.All(group => group.Width > 400 && group.Height > 300), "Large AD region panels should auto-size for dense site and subnet populations.");
        Assert(interGroupEdges.All(edge => edge.SourcePort != TopologyEdgePort.Auto && edge.TargetPort != TopologyEdgePort.Auto), "Large AD inter-region routes should infer outside-facing ports.");
        Assert(prepared.Nodes.All(node => string.IsNullOrWhiteSpace(node.GroupId) || NodeInsideGroup(node, prepared.Groups.Single(group => group.Id == node.GroupId))), "Large AD site and subnet nodes should remain inside generated region bounds.");
        AssertDenseBundleLanes(prepared, interGroupEdges.Where(edge => edge.Id == "site-link-amer-emea" || edge.Id.StartsWith("amer-emea-repl-", StringComparison.Ordinal)).ToList(), 19);
        AssertDenseBundleLanes(prepared, interGroupEdges.Where(edge => edge.Id == "site-link-emea-apac" || edge.Id.StartsWith("emea-apac-repl-", StringComparison.Ordinal)).ToList(), 19);
        AssertDenseBundleLanes(prepared, interGroupEdges.Where(edge => edge.Id == "site-link-amer-apac" || edge.Id.StartsWith("apac-amer-repl-", StringComparison.Ordinal)).ToList(), 13);
        Assert(interGroupEdges.All(edge => TopologyRenderPrimitives.EdgeRouteDiagnostics(prepared, edge, nodeLookup).CandidateCount > 1), "Large AD inter-region routes should use obstacle-aware candidate routing.");
    }

    private static void TopologyCollapsedDotPlacementUsesSizingColumnCount() {
        var chart = new TopologyChart()
            .Id("collapsed-dot-column-count")
            .Viewport(new TopologyViewport(720, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("users", "Users", n => n.Status(TopologyHealthStatus.Warning))
            .UpdateGroup("users", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.CollapsedDots));

        for (var i = 0; i < 49; i++) {
            chart.Node("user-" + i.ToString("00", CultureInfo.InvariantCulture), "User " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy).GroupId("users"));
        }

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot });
        var users = prepared.Nodes.Where(node => node.GroupId == "users").ToList();
        var columns = users.Select(node => Math.Round(node.X, 1)).Distinct().Count();

        Assert(columns == 8, "Collapsed-dot placement should use the same dense column count that sizing used for the group bounds.");
    }

    private static void TopologyMonitoringSingleLineRouteLabelsUseClearance() {
        var chart = new TopologyChart()
            .Id("single-line-route-label-clearance")
            .Viewport(new TopologyViewport(520, 220, 24))
            .Legend((TopologyLegend?)null)
            .Node("amer", "AMER Hub", 70, 86, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(96).Height(56))
            .Node("emea", "EMEA Hub", 354, 86, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(96).Height(56))
            .Edge("amer-emea", "amer", "emea", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal));

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeEdgeLabelBackplates = false
        }.MonitoringDashboardStyle();
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var edge = prepared.Edges.Single(item => item.Id == "amer-emea");
        var points = TopologyRenderPrimitives.EdgePoints(prepared, edge, nodes);
        var routePoint = TopologyRenderPrimitives.EdgeLabelPoint(points);
        var label = TopologyRenderPrimitives.EdgeLabelLayouts(prepared, options).Single(item => item.Edge.Id == "amer-emea");
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-clearance\"", StringComparison.Ordinal), "Monitoring-style one-line route labels should draw a clearance mask when backplates are disabled.");
        Assert(Math.Abs(label.CenterY - routePoint.Y) > label.Height / 2 || Math.Abs(label.CenterX - routePoint.X) > label.Width / 2, "Monitoring-style one-line route labels should be offset from the route centerline instead of sitting directly on the edge.");
    }

    private static void TopologyLayeredHierarchyRoutesAvoidNodesForWrappedChildren() {
        var chart = new TopologyChart()
            .Id("tiered-hierarchy-buses")
            .Viewport(new TopologyViewport(620, 520, 24))
            .Legend((TopologyLegend?)null)
            .Hierarchy(ManyChildHierarchyItems(), new TopologyHierarchyOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, NodeWidth = 70, NodeHeight = 46 });

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var children = prepared.Nodes.Where(node => node.Metadata.TryGetValue("hierarchy.parentId", out var parent) && parent == "root").ToList();
        var edges = prepared.Edges.Where(edge => edge.SourceNodeId == "root").ToList();
        var sharedBusEdges = edges.Where(edge => edge.Metadata["hierarchy.route"] == "shared-bus").ToList();
        var tieredTrunkEdges = edges.Where(edge => edge.Metadata["hierarchy.route"] == "tiered-trunk").ToList();
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert(children.Select(node => node.Metadata["layout.row"]).Distinct(StringComparer.Ordinal).Count() > 1, "The fixture should wrap many hierarchy children into multiple rows.");
        Assert(sharedBusEdges.Count > 0, "The first wrapped hierarchy band should retain a clean shared bus.");
        Assert(tieredTrunkEdges.Count > 0 && tieredTrunkEdges.All(edge => edge.Routing == TopologyEdgeRouting.Orthogonal && edge.Waypoints.Count >= 4), "Later wrapped hierarchy bands should route through deterministic exterior trunks.");
        Assert(tieredTrunkEdges.Select(edge => edge.Waypoints[1].X.ToString("0.###", CultureInfo.InvariantCulture)).Distinct(StringComparer.Ordinal).Count() == 1, "One wrapped subtree should share one exterior trunk instead of drawing a separate route cage per child.");
        Assert(sharedBusEdges.All(edge => Math.Abs(double.Parse(edge.Metadata["hierarchy.route.busY"], CultureInfo.InvariantCulture) - edge.Waypoints[0].Y) < 0.001), "Shared hierarchy bus diagnostics should match the final normalized waypoint geometry.");
        var routeHits = edges.Select(edge => new { edge.Id, Hits = TopologyRenderPrimitives.EdgeRouteDiagnostics(prepared, edge, nodes).ObstacleHits }).Where(item => item.Hits > 0).ToList();
        Assert(routeHits.Count == 0, "Wrapped hierarchy routes should not cross any unrelated node card. Hits: " + string.Join(", ", routeHits.Select(item => item.Id + "=" + item.Hits)));
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle()).Length > 64, "Obstacle-aware hierarchy fan-outs should render as PNG.");
    }

    private static void TopologyLayeredHierarchySupportsReverseDirections() {
        var bottomToTop = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("bottom-to-top-hierarchy")
            .Viewport(new TopologyViewport(620, 520, 24))
            .Legend((TopologyLegend?)null)
            .Hierarchy(ManyChildHierarchyItems(), new TopologyHierarchyOptions { LayoutDirection = TopologyLayoutDirection.BottomToTop, NodeDisplayMode = TopologyNodeDisplayMode.Tile, NodeWidth = 70, NodeHeight = 46 }), options: new TopologyRenderOptions { IncludeLegend = false });
        var bottomRoot = bottomToTop.Nodes.Single(node => node.Id == "root");
        var bottomChildren = bottomToTop.Nodes.Where(node => node.Metadata.TryGetValue("hierarchy.parentId", out var parent) && parent == "root").ToList();
        var bottomEdges = bottomToTop.Edges.Where(edge => edge.SourceNodeId == "root").ToList();
        var bottomNodes = bottomToTop.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert(bottomRoot.Y > bottomChildren.Max(node => node.Y), "Bottom-to-top hierarchy should place parents below their children.");
        Assert(bottomEdges.All(edge => edge.TargetPort == TopologyEdgePort.Bottom), "Bottom-to-top hierarchy routes should enter children from below after mirroring.");
        Assert(bottomEdges.Any(edge => edge.Metadata["hierarchy.route"] == "tiered-trunk"), "Bottom-to-top wrapped fan-outs should preserve exterior-trunk later tiers.");
        var bottomHits = bottomEdges.Select(edge => new { edge.Id, Hits = TopologyRenderPrimitives.EdgeRouteDiagnostics(bottomToTop, edge, bottomNodes).ObstacleHits }).Where(item => item.Hits > 0).ToList();
        Assert(bottomHits.Count == 0, "Bottom-to-top wrapped routes should avoid node cards. Hits: " + string.Join(", ", bottomHits.Select(item => item.Id + "=" + item.Hits)));

        var rightToLeft = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("right-to-left-hierarchy")
            .Viewport(new TopologyViewport(720, 440, 24))
            .Legend((TopologyLegend?)null)
            .Hierarchy(ManyChildHierarchyItems(), new TopologyHierarchyOptions { LayoutDirection = TopologyLayoutDirection.RightToLeft, NodeDisplayMode = TopologyNodeDisplayMode.Tile, NodeWidth = 70, NodeHeight = 46 }), options: new TopologyRenderOptions { IncludeLegend = false });
        var rightRoot = rightToLeft.Nodes.Single(node => node.Id == "root");
        var rightChildren = rightToLeft.Nodes.Where(node => node.Metadata.TryGetValue("hierarchy.parentId", out var parent) && parent == "root").ToList();
        var rightEdges = rightToLeft.Edges.Where(edge => edge.SourceNodeId == "root").ToList();
        var rightNodes = rightToLeft.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);

        Assert(rightRoot.X > rightChildren.Max(node => node.X), "Right-to-left hierarchy should place parents to the right of their children.");
        Assert(rightEdges.All(edge => edge.TargetPort == TopologyEdgePort.Right), "Right-to-left hierarchy routes should enter children from the right after mirroring.");
        Assert(rightEdges.Any(edge => edge.Metadata["hierarchy.route"] == "tiered-trunk"), "Right-to-left wrapped fan-outs should preserve exterior-trunk later tiers.");
        var rightHits = rightEdges.Select(edge => new { edge.Id, Hits = TopologyRenderPrimitives.EdgeRouteDiagnostics(rightToLeft, edge, rightNodes).ObstacleHits }).Where(item => item.Hits > 0).ToList();
        Assert(rightHits.Count == 0, "Right-to-left wrapped routes should avoid node cards. Hits: " + string.Join(", ", rightHits.Select(item => item.Id + "=" + item.Hits)));
    }

    private static void TopologyLayeredHierarchyMirrorsSingleChildPorts() {
        var items = new List<TopologyHierarchyItem> {
            new("root", "Root") { Kind = TopologyNodeKind.Team },
            new("child", "Child", "root") { Kind = TopologyNodeKind.Person }
        };
        var bottomToTop = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("single-bottom-to-top-hierarchy")
            .Viewport(new TopologyViewport(320, 280, 24))
            .Legend((TopologyLegend?)null)
            .Hierarchy(items, new TopologyHierarchyOptions { LayoutDirection = TopologyLayoutDirection.BottomToTop, NodeDisplayMode = TopologyNodeDisplayMode.Tile, NodeWidth = 70, NodeHeight = 46 }), options: new TopologyRenderOptions { IncludeLegend = false });
        var bottomEdge = bottomToTop.Edges.Single();

        Assert(bottomEdge.SourcePort == TopologyEdgePort.Top, "Bottom-to-top single-child hierarchy routes should leave parents upward after mirroring.");
        Assert(bottomEdge.TargetPort == TopologyEdgePort.Bottom, "Bottom-to-top single-child hierarchy routes should enter children from below after mirroring.");

        var rightToLeft = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("single-right-to-left-hierarchy")
            .Viewport(new TopologyViewport(360, 240, 24))
            .Legend((TopologyLegend?)null)
            .Hierarchy(items, new TopologyHierarchyOptions { LayoutDirection = TopologyLayoutDirection.RightToLeft, NodeDisplayMode = TopologyNodeDisplayMode.Tile, NodeWidth = 70, NodeHeight = 46 }), options: new TopologyRenderOptions { IncludeLegend = false });
        var rightEdge = rightToLeft.Edges.Single();

        Assert(rightEdge.SourcePort == TopologyEdgePort.Left, "Right-to-left single-child hierarchy routes should leave parents toward the left after mirroring.");
        Assert(rightEdge.TargetPort == TopologyEdgePort.Right, "Right-to-left single-child hierarchy routes should enter children from the right after mirroring.");
    }

    private static void TopologyHierarchyWithoutLayeredLayoutUsesFinalDirectionPorts() {
        var items = new List<TopologyHierarchyItem> {
            new("root", "Root") { Kind = TopologyNodeKind.Team },
            new("child", "Child", "root") { Kind = TopologyNodeKind.Person }
        };
        var bottomToTop = new TopologyChart()
            .Hierarchy(items, new TopologyHierarchyOptions { ApplyLayeredLayout = false, LayoutDirection = TopologyLayoutDirection.BottomToTop });
        var rightToLeft = new TopologyChart()
            .Hierarchy(items, new TopologyHierarchyOptions { ApplyLayeredLayout = false, LayoutDirection = TopologyLayoutDirection.RightToLeft });
        var bottomEdge = bottomToTop.Edges.Single();
        var rightEdge = rightToLeft.Edges.Single();

        Assert(bottomEdge.SourcePort == TopologyEdgePort.Top && bottomEdge.TargetPort == TopologyEdgePort.Bottom, "Non-layered bottom-to-top hierarchy edges should use final bottom-to-top ports without relying on mirroring.");
        Assert(rightEdge.SourcePort == TopologyEdgePort.Left && rightEdge.TargetPort == TopologyEdgePort.Right, "Non-layered right-to-left hierarchy edges should use final right-to-left ports without relying on mirroring.");
    }

    private static void TopologyLayoutModeNumericValuesRemainCompatible() {
        Assert((int)TopologyLayoutMode.Manual == 0, "Topology layout mode numeric values should remain stable for persisted payloads.");
        Assert((int)TopologyLayoutMode.DenseGrouped == 5, "DenseGrouped layout mode numeric value should remain stable.");
        Assert((int)TopologyLayoutMode.Geographic == 6, "Geographic layout mode numeric value should remain stable after adding force-directed layout.");
        Assert((int)TopologyLayoutMode.ForceDirected == 7, "New topology layout modes should append numeric values.");
        Assert((int)TopologyLayoutMode.RelationshipRadial == 8, "New topology layout modes should continue to append numeric values.");
        Assert((int)TopologyLayoutMode.MindMap == 9, "New topology layout modes should keep appending numeric values.");
    }

    private static void TopologyDenseGroupedLayoutSupportsRightToLeftFlow() {
        var chart = new TopologyChart()
            .Id("dense-right-left")
            .Viewport(new TopologyViewport(920, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("amer", "AMER", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("emea", "EMEA", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("apac", "APAC", n => n.Status(TopologyHealthStatus.Healthy))
            .Node("amer-hub", "AMER Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("amer"))
            .Node("emea-hub", "EMEA Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("emea"))
            .Node("apac-hub", "APAC Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("apac"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("emea-apac", "emea-hub", "apac-hub", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());
        var amer = prepared.Groups.Single(group => group.Id == "amer");
        var emea = prepared.Groups.Single(group => group.Id == "emea");
        var apac = prepared.Groups.Single(group => group.Id == "apac");
        var link = prepared.Edges.Single(edge => edge.Id == "amer-emea");
        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());

        Assert(amer.X > emea.X && emea.X > apac.X, "Right-to-left dense grouped layout should mirror group ordering.");
        Assert(link.SourcePort == TopologyEdgePort.Left && link.TargetPort == TopologyEdgePort.Right, "Right-to-left dense grouped edge defaults should mirror outside-facing ports.");
        Assert(svg.Contains("data-layout-direction=\"RightToLeft\"", StringComparison.Ordinal), "Right-to-left dense grouped SVG should expose the layout direction.");
    }

    private static void TopologyDenseReverseLayoutsPreserveExplicitGroupCoordinates() {
        var rightToLeft = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("dense-explicit-rtl")
            .Viewport(new TopologyViewport(760, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("pinned", "Pinned", 80, 90, 180, 150, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("auto", "Auto", n => n.Status(TopologyHealthStatus.Warning))
            .Node("pinned-node", "Pinned", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("pinned"))
            .Node("auto-node", "Auto", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("auto"))
            .Edge("link", "pinned-node", "auto-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional)), options: new TopologyRenderOptions { IncludeLegend = false });
        var bottomToTop = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("dense-explicit-btt")
            .Viewport(new TopologyViewport(760, 520, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.BottomToTop)
            .Group("pinned", "Pinned", 90, 120, 180, 150, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("auto", "Auto", n => n.Status(TopologyHealthStatus.Warning))
            .Node("pinned-node", "Pinned", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("pinned"))
            .Node("auto-node", "Auto", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("auto"))
            .Edge("link", "pinned-node", "auto-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional)), options: new TopologyRenderOptions { IncludeLegend = false });
        var rtlPinned = rightToLeft.Groups.Single(group => group.Id == "pinned");
        var bttPinned = bottomToTop.Groups.Single(group => group.Id == "pinned");

        Assert(Math.Abs(rtlPinned.X - 80) < 0.001 && Math.Abs(rtlPinned.Y - 90) < 0.001, "Right-to-left dense grouped layouts should preserve caller-pinned group coordinates.");
        Assert(Math.Abs(bttPinned.X - 90) < 0.001 && Math.Abs(bttPinned.Y - 120) < 0.001, "Bottom-to-top dense grouped layouts should preserve caller-pinned group coordinates.");
        Assert(NodeInsideGroup(rightToLeft.Nodes.Single(node => node.Id == "pinned-node"), rtlPinned), "Right-to-left dense grouped layouts should translate pinned group nodes back with the group.");
        Assert(NodeInsideGroup(bottomToTop.Nodes.Single(node => node.Id == "pinned-node"), bttPinned), "Bottom-to-top dense grouped layouts should translate pinned group nodes back with the group.");
    }

    private static void TopologyDenseReverseLayoutsKeepSizeOnlyGroupsAutoPacked() {
        var prepared = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("dense-size-only-rtl")
            .Viewport(new TopologyViewport(760, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("left", "Left", 0, 0, 180, 150, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 0, 0, 180, 150, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left-node", "Left", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("left"))
            .Node("right-node", "Right", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("right"))
            .Edge("link", "left-node", "right-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional)), options: new TopologyRenderOptions { IncludeLegend = false });
        var left = prepared.Groups.Single(group => group.Id == "left");
        var right = prepared.Groups.Single(group => group.Id == "right");

        Assert(Math.Abs(left.X - right.X) > 100, "Right-to-left dense grouped layouts should still auto-pack groups that only override size.");
        Assert(NodeInsideGroup(prepared.Nodes.Single(node => node.Id == "left-node"), left), "Size-only dense group nodes should remain inside their auto-packed group.");
        Assert(NodeInsideGroup(prepared.Nodes.Single(node => node.Id == "right-node"), right), "Size-only dense group nodes should remain inside their auto-packed group.");
    }

    private static void TopologyDenseReverseLayoutsRefreshRestoredEdgeGeometry() {
        var prepared = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("dense-restored-manual-route")
            .Viewport(new TopologyViewport(760, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("pinned", "Pinned", 80, 90, 180, 150, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("auto", "Auto", n => n.Status(TopologyHealthStatus.Warning))
            .Node("pinned-node", "Pinned", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("pinned"))
            .Node("auto-node", "Auto", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("auto"))
            .Edge("link", "pinned-node", "auto-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal))
            .EdgeWaypoints("link", new ChartForgeX.Primitives.ChartPoint(260, 180)), options: new TopologyRenderOptions { IncludeLegend = false });
        var edge = prepared.Edges.Single(item => item.Id == "link");
        var pinned = prepared.Groups.Single(group => group.Id == "pinned");
        var auto = prepared.Groups.Single(group => group.Id == "auto");
        var dx = auto.X + auto.Width / 2 - (pinned.X + pinned.Width / 2);

        Assert(edge.Waypoints.Single().X < 260, "Manual dense waypoints should be translated when pinned groups are restored after mirroring.");
        Assert(edge.SourcePort == (dx >= 0 ? TopologyEdgePort.Right : TopologyEdgePort.Left), "Dense edge source port inference should match final restored group geometry.");
        Assert(edge.TargetPort == (dx >= 0 ? TopologyEdgePort.Left : TopologyEdgePort.Right), "Dense edge target port inference should match final restored group geometry.");
    }

    private static void TopologyMirroringInvertsRouteLanes() {
        var rightToLeft = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("rtl-route-lane")
            .Viewport(new TopologyViewport(720, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Group("left", "Left", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", n => n.Status(TopologyHealthStatus.Warning))
            .Node("left-node", "Left", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("left"))
            .Node("right-node", "Right", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("right"))
            .Edge("link", "left-node", "right-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("link", edge => edge.RouteLane(24)), options: new TopologyRenderOptions { IncludeLegend = false });
        var bottomToTop = TopologyLayoutEngine.Prepare(new TopologyChart()
            .Id("btt-route-lane")
            .Viewport(new TopologyViewport(360, 620, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.BottomToTop)
            .Group("top", "Top", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("bottom", "Bottom", n => n.Status(TopologyHealthStatus.Warning))
            .Node("top-node", "Top", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("top"))
            .Node("bottom-node", "Bottom", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("bottom"))
            .Edge("link", "top-node", "bottom-node", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("link", edge => edge.RouteLane(18)), options: new TopologyRenderOptions { IncludeLegend = false });

        Assert(Math.Abs(rightToLeft.Edges.Single().RouteLane + 24) < 0.001, "Right-to-left mirroring should invert the route-lane sign for regenerated edge geometry.");
        Assert(Math.Abs(bottomToTop.Edges.Single().RouteLane + 18) < 0.001, "Bottom-to-top mirroring should invert the route-lane sign for regenerated edge geometry.");
    }

    private static void TopologyDenseGroupedLayoutSupportsBottomToTopFlow() {
        var chart = new TopologyChart()
            .Id("dense-bottom-top")
            .Viewport(new TopologyViewport(520, 720, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.BottomToTop)
            .Group("core", "Core", n => n.Status(TopologyHealthStatus.Healthy))
            .Group("middle", "Middle", n => n.Status(TopologyHealthStatus.Warning))
            .Group("edge", "Edge", n => n.Status(TopologyHealthStatus.Critical))
            .Node("core-hub", "Core Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("core"))
            .Node("middle-hub", "Middle Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("middle"))
            .Node("edge-hub", "Edge Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("edge"))
            .Edge("core-middle", "core-hub", "middle-hub", "32 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("middle-edge", "middle-hub", "edge-hub", "58 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());
        var core = prepared.Groups.Single(group => group.Id == "core");
        var middle = prepared.Groups.Single(group => group.Id == "middle");
        var edge = prepared.Groups.Single(group => group.Id == "edge");
        var link = prepared.Edges.Single(edgeItem => edgeItem.Id == "core-middle");
        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());

        Assert(core.Y > middle.Y && middle.Y > edge.Y, "Bottom-to-top dense grouped layout should mirror group ordering vertically.");
        Assert(link.SourcePort == TopologyEdgePort.Top && link.TargetPort == TopologyEdgePort.Bottom, "Bottom-to-top dense grouped edge defaults should mirror outside-facing ports.");
        Assert(svg.Contains("data-layout-direction=\"BottomToTop\"", StringComparison.Ordinal), "Bottom-to-top dense grouped SVG should expose the layout direction.");
    }

    private static void TopologyDenseGroupedBottomToTopKeepsMultiColumnPacking() {
        var chart = new TopologyChart()
            .Id("dense-bottom-top-columns")
            .Viewport(new TopologyViewport(900, 720, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.BottomToTop);

        for (var i = 0; i < 6; i++) {
            var id = "group-" + i.ToString("00", CultureInfo.InvariantCulture);
            chart.Group(id, "Group " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Status(TopologyHealthStatus.Healthy))
                .Node(id + "-hub", "Hub " + i.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId(id));
        }

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions { IncludeLegend = false });
        var columns = prepared.Groups.Select(group => Math.Round(group.X, 1)).Distinct().Count();

        Assert(columns > 1, "Bottom-to-top dense grouped layouts should keep multi-column packing before the final vertical mirror.");
    }

    private static List<TopologyHierarchyItem> ManyChildHierarchyItems() {
        var items = new List<TopologyHierarchyItem> { new("root", "Directory") { Kind = TopologyNodeKind.Team, IconId = "team" } };
        for (var i = 0; i < 32; i++) {
            items.Add(new TopologyHierarchyItem("user-" + i.ToString("000", CultureInfo.InvariantCulture), "User " + i.ToString("000", CultureInfo.InvariantCulture), "root") { Kind = TopologyNodeKind.Person, IconId = "person" });
        }

        return items;
    }

    private static List<string> AddDenseSitesAndSubnets(TopologyChart chart, string groupId, string labelPrefix, int siteCount, int subnetCount, int cidrOctet) {
        var siteIds = new List<string>(siteCount);
        chart.Node(groupId + "-hub", labelPrefix + " Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId(groupId).Subtitle(cidrOctet.ToString(CultureInfo.InvariantCulture) + ".0.0.0/16").Width(48).Height(36).Symbol("H"));
        for (var i = 0; i < siteCount; i++) {
            var id = groupId + "-site-" + i.ToString("000", CultureInfo.InvariantCulture);
            var status = i % 31 == 0 ? TopologyHealthStatus.Critical : i % 11 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            siteIds.Add(id);
            chart.Node(id, labelPrefix + " Site " + i.ToString("000", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Branch).Status(status).GroupId(groupId).Subtitle(cidrOctet.ToString(CultureInfo.InvariantCulture) + "." + i.ToString(CultureInfo.InvariantCulture) + ".0.0/24").Width(48).Height(36).Symbol("S"));
        }

        for (var i = 0; i < subnetCount; i++) {
            var site = siteIds[i % siteIds.Count];
            var subnet = groupId + "-subnet-" + i.ToString("000", CultureInfo.InvariantCulture);
            var status = i % 43 == 0 ? TopologyHealthStatus.Critical : i % 17 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            chart
                .Node(subnet, labelPrefix + " Subnet " + i.ToString("000", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Network).Status(status).GroupId(groupId).Subtitle(cidrOctet.ToString(CultureInfo.InvariantCulture) + "." + (i / 255).ToString(CultureInfo.InvariantCulture) + "." + (i % 255).ToString(CultureInfo.InvariantCulture) + ".0/24").Width(48).Height(36).Symbol("N"))
                .Edge("map-" + subnet, subnet, site, n => n.Kind(TopologyEdgeKind.Mapping).Status(status).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));
        }

        return siteIds;
    }

    private static void AddReplicationPairs(TopologyChart chart, IReadOnlyList<string> sourceSites, IReadOnlyList<string> targetSites, string prefix, int count, TopologyHealthStatus status) {
        for (var i = 0; i < count; i++) {
            chart.Edge(prefix + "-" + i.ToString("000", CultureInfo.InvariantCulture), sourceSites[(i * 5) % sourceSites.Count], targetSites[(i * 7) % targetSites.Count], (32 + i * 3).ToString(CultureInfo.InvariantCulture) + " ms", n => n.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("Q:" + (100 + i * 13).ToString(CultureInfo.InvariantCulture)).TertiaryLabel((i + 1).ToString(CultureInfo.InvariantCulture) + "m ago"));
        }
    }

    private static void AssertDenseBundleLanes(TopologyChart prepared, IReadOnlyList<TopologyEdge> edges, int expectedCount) {
        Assert(edges.Count == expectedCount, "Dense inter-region bundles should contain the expected site-link and replication routes.");
        var lanes = edges.Select(edge => Math.Round(edge.RouteLane, 3)).OrderBy(value => value).ToList();
        Assert(lanes.Distinct().Count() == expectedCount, "Dense inter-region bundles should assign each route a distinct lane.");
        Assert(lanes.First() < 0 && lanes[lanes.Count - 1] > 0, "Dense inter-region bundle lanes should fan out around the center route.");
        Assert(Math.Abs(lanes.Sum()) < 0.001, "Dense inter-region bundle lanes should remain centered around zero.");
        Assert(edges.All(edge => (edge.LayoutInference & TopologyEdgeLayoutInference.RouteLane) == TopologyEdgeLayoutInference.RouteLane), "Dense inter-region bundle lanes should be marked as inferred.");
        Assert(edges.All(edge => TopologyRenderPrimitives.EdgePoints(prepared, edge, prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal)).Count >= 2), "Dense inter-region bundle routes should resolve to drawable edge geometry.");
    }

    private static bool NodeInsideGroup(TopologyNode node, TopologyGroup group) {
        return node.X >= group.X
            && node.X + node.Width <= group.X + group.Width
            && node.Y >= group.Y
            && node.Y + node.Height <= group.Y + group.Height;
    }

    private static double Distance(TopologyNode node, double x, double y) {
        var dx = node.X + node.Width / 2 - x;
        var dy = node.Y + node.Height / 2 - y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static bool LabelLayoutsOverlap(IReadOnlyList<TopologyEdgeLabelLayout> labels) {
        for (var i = 0; i < labels.Count; i++) {
            for (var j = i + 1; j < labels.Count; j++) {
                if (Math.Abs(labels[i].CenterX - labels[j].CenterX) * 2 < labels[i].Width + labels[j].Width + 8 &&
                    Math.Abs(labels[i].CenterY - labels[j].CenterY) * 2 < labels[i].Height + labels[j].Height + 8) {
                    return true;
                }
            }
        }

        return false;
    }

}
