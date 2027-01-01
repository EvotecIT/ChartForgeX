using ChartForgeX.Themes;
using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyIconLabelFittingUsesRenderedPlateWidth() {
        var chart = new TopologyChart()
            .Id("icon-label-fit")
            .Viewport(new TopologyViewport(160, 110, 12))
            .Legend((TopologyLegend?)null)
            .Node("edge", "OK", 0, 28, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(24).Height(24).Symbol("S"))
            .UpdateNode("edge", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, IncludeIconLabels = true });
        var plateX = GetAttribute(svg, "data-cfx-role=\"topology-node-icon-label\"", "x");

        Assert(plateX >= 0, "Viewport fitting should reserve the rendered minimum icon-label plate width.");
    }

    private static void TopologyIconLabelsStackBelowIconBadges() {
        var chart = new TopologyChart()
            .Id("icon-label-badge")
            .Viewport(new TopologyViewport(220, 150, 12))
            .Legend((TopologyLegend?)null)
            .Node("edge", "Payments Team", 72, 36, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(48).Height(42).Symbol("TM"))
            .UpdateNode("edge", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .UpdateNode("edge", n => n.Badge("OK"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeIconLabels = true };
        var svg = chart.ToSvg(options);
        var badgeY = GetAttribute(svg, "data-cfx-role=\"topology-node-badge-surface\"", "y");
        var badgeHeight = GetAttribute(svg, "data-cfx-role=\"topology-node-badge-surface\"", "height");
        var plateY = GetAttribute(svg, "data-cfx-role=\"topology-node-icon-label\"", "y");

        Assert(badgeHeight > 0 && plateY >= badgeY + badgeHeight, "Icon label plates should stack below icon badges instead of sharing the badge slot.");
        Assert(chart.ToPng(options).Length > 64, "Stacked icon labels and badges should render as PNG.");
    }

    private static void TopologyWrappedTileLabelsHonorNodeCharacterLimits() {
        var chart = new TopologyChart()
            .Id("wrapped-tile-limit")
            .Viewport(new TopologyViewport(260, 150, 20))
            .Legend((TopologyLegend?)null)
            .Node("service", "Authentication Relationship Service", 60, 50, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(140).Height(58).Symbol("S"));
        chart.Nodes.Single().MaximumLabelCharacters = 12;
        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile,
            WrapNodeLabels = true,
            MaxNodeLabelLines = 2
        };

        var svg = chart.ToSvg(options);

        Assert(svg.Contains(">Authentic...<", StringComparison.Ordinal), "Wrapped tile labels should honor node-specific character limits before line wrapping.");
        Assert(!svg.Contains("Relationship", StringComparison.Ordinal), "Wrapped tile labels should not bypass node-specific character limits on later lines.");
        Assert(chart.ToPng(options).Length > 64, "Character-limited wrapped tile labels should preserve PNG parity.");
    }

    private static void TopologyIconLabelsHonorNodeCharacterLimits() {
        var chart = new TopologyChart()
            .Id("icon-label-limit")
            .Viewport(new TopologyViewport(180, 120, 16))
            .Legend((TopologyLegend?)null)
            .Node("dc", "NYC-DC1", 56, 36, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(46).Height(42).Symbol("DC"));
        chart.Nodes.Single().MaximumLabelCharacters = 6;
        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeIconLabels = true,
            NodeDisplayMode = TopologyNodeDisplayMode.Icon
        };

        var svg = chart.ToSvg(options);

        Assert(svg.Contains(">NYC...<", StringComparison.Ordinal), "Icon-mode labels should honor node-specific character limits.");
        Assert(!svg.Contains(">NYC-DC1<", StringComparison.Ordinal), "Icon-mode labels should not bypass node-specific character limits.");
        Assert(chart.ToPng(options).Length > 64, "Character-limited icon labels should preserve PNG parity.");
    }

    private static void TopologyRoundedRoutesTolerateDuplicateWaypoints() {
        var chart = new TopologyChart()
            .Id("duplicate-waypoint-routes")
            .Viewport(new TopologyViewport(560, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 40, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 360, 40, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("left-right", "left", "right", "via route", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .EdgeWaypoints("left-right", new ChartPoint(200, 180), new ChartPoint(200, 180), new ChartPoint(300, 180));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());

        var numericMarkup = NumericMarkup(svg);
        Assert(!numericMarkup.Contains("NaN", StringComparison.Ordinal) && !numericMarkup.Contains("Infinity", StringComparison.Ordinal), "Rounded topology routes should tolerate duplicate consecutive waypoints.");
    }

    private static void TopologyEdgeLabelsTolerateDuplicateEdgeIds() {
        var chart = new TopologyChart()
            .Id("duplicate-edge-labels")
            .Viewport(new TopologyViewport(360, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 72, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(48).Height(42))
            .Node("right", "Right", 260, 72, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).Width(48).Height(42))
            .Edge("dup", "left", "right", "primary", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("dup", "right", "left", "backup", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var options = new TopologyRenderOptions { IncludeLegend = false };
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-edge-id=\"dup\"", StringComparison.Ordinal), "Duplicate edge ids should not crash edge-label ordering.");
        Assert(chart.ToPng(options).Length > 64, "Duplicate edge ids should not crash PNG edge-label ordering.");
    }

    private static void TopologyDuplicatePortPeersUseEdgeInstanceIdentity() {
        var chart = new TopologyChart()
            .Id("duplicate-port-peers")
            .Viewport(new TopologyViewport(340, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("hub", "Hub", 70, 82, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(52).Height(52))
            .Node("a", "A", 230, 48, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(42).Height(38))
            .Node("b", "B", 230, 122, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(42).Height(38))
            .Edge("dup", "hub", "a", "A", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("dup", "hub", "b", "B", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));
        foreach (var edge in chart.Edges) {
            edge.SourcePort = TopologyEdgePort.Right;
            edge.TargetPort = TopologyEdgePort.Left;
        }

        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var first = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges[0], nodes);
        var second = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges[1], nodes);

        Assert(Math.Abs(first[0].Y - second[0].Y) > 0.01, "Duplicate edge ids sharing one explicit port should still receive distinct fan slots.");
    }

    private static void TopologyOrthogonalDuplicateEdgesUseInferredRouteLanes() {
        var chart = new TopologyChart()
            .Id("orthogonal-duplicates")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 70, 64, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(52).Height(42))
            .Node("right", "Right", 286, 160, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).Width(52).Height(42))
            .Edge("primary", "left", "right", "primary", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("backup", "left", "right", "backup", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));

        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var primary = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges[0], nodes);
        var backup = TopologyRenderPrimitives.EdgePoints(chart, chart.Edges[1], nodes);

        Assert(Math.Abs(primary[1].X - backup[1].X) > 0.01, "Default duplicate orthogonal edges should infer distinct route lanes instead of collapsing.");

        var named = new TopologyChart()
            .Id("named-port-parallel-routes")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("source", "Source", 60, 80, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(60).Height(44))
            .Node("target", "Target", 300, 80, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Width(60).Height(44))
            .NodePort("source", "out", TopologyEdgePort.Right, 0.35)
            .NodePort("target", "in", TopologyEdgePort.Left, 0.65)
            .Edge("named-primary", "source", "target", "primary", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("named-backup", "source", "target", "backup", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("named-primary", e => e.SourcePortId("out").TargetPortId("in"))
            .UpdateEdge("named-backup", e => e.SourcePortId("out").TargetPortId("in"));
        var namedReport = TopologyLayoutDiagnostics.Analyze(named, new TopologyRenderOptions { IncludeLegend = false });
        var firstNamed = namedReport.Edges[0].Points;
        var secondNamed = namedReport.Edges[1].Points;
        Assert(Math.Abs(firstNamed[0].X - secondNamed[0].X) < 0.001 && Math.Abs(firstNamed[0].Y - secondNamed[0].Y) < 0.001 && Math.Abs(firstNamed[firstNamed.Count - 1].X - secondNamed[secondNamed.Count - 1].X) < 0.001 && Math.Abs(firstNamed[firstNamed.Count - 1].Y - secondNamed[secondNamed.Count - 1].Y) < 0.001, "Parallel route offsets should preserve the shared named-port attachment points.");
        Assert(firstNamed.Count == 4 && secondNamed.Count == 4 && (Math.Abs(firstNamed[1].X - secondNamed[1].X) > 0.01 || Math.Abs(firstNamed[1].Y - secondNamed[1].Y) > 0.01), "Parallel named-port routes should retain distinct interior geometry after restoring their shared endpoints.");
        foreach (var edge in named.Edges) edge.Routing = TopologyEdgeRouting.Curved;
        var motionSvg = named.Motion(TopologyMotionOptions.RoutePulseForEdges("named-primary"),
            new TopologyRenderOptions { IncludeLegend = false }).ToSvg();
        var motionRoute = System.Xml.Linq.XDocument.Parse(motionSvg).Descendants().Single(element =>
            (string?)element.Attribute("data-cfx-role") == "topology-motion-route");
        var motionPoints = ChartMapPathParser.ParseSubpaths((string)motionRoute.Attribute("d")!, 1).Single().Points;
        Assert(motionPoints.Count > 4, "Motion should sample the same named-port cubic rendered by static SVG and PNG routes.");
    }

    private static void TopologyExplicitZeroRouteLaneStaysCentered() {
        var chart = new TopologyChart()
            .Id("explicit-zero-route-lane")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 70, 64, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(52).Height(42))
            .Node("right", "Right", 286, 160, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).Width(52).Height(42))
            .Edge("center", "left", "right", "center", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("backup", "left", "right", "backup", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("center", edge => edge.RouteLane(0));

        Assert(Math.Abs(TopologyRenderPrimitives.EdgeRouteLane(chart, chart.Edges[0])) < 0.0001, "Explicit zero route lanes should stay centered instead of being replaced by inferred parallel offsets.");
        Assert(Math.Abs(TopologyRenderPrimitives.EdgeRouteLane(chart, chart.Edges[1])) > 0.0001, "Unset duplicate route lanes should still infer a parallel offset.");
    }

    private static void TopologyEdgeLabelObstaclesFollowRenderedGroupOptions() {
        var headerChart = new TopologyChart()
            .Id("headerless-label")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Group("middle", "Hidden Header", 150, 118, 100, 80, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left", "Left", 40, 130, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Node("right", "Right", 320, 130, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Edge("link", "left", "right", "64 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var headerless = TopologyRenderPrimitives.EdgeLabelLayouts(headerChart, new TopologyRenderOptions { IncludeLegend = false, IncludeGroupLabels = false }).Single();
        Assert(Math.Abs(headerless.CenterY - 150) < 0.01, "Hidden group headers should not reserve phantom edge-label obstacles.");
        var hiddenGroups = TopologyRenderPrimitives.EdgeLabelLayouts(headerChart, new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, IncludeGroupLabels = true }).Single();
        Assert(Math.Abs(hiddenGroups.CenterY - 150) < 0.01, "Hidden group cards should not reserve phantom group-header obstacles.");

        var groupChart = new TopologyChart()
            .Id("groupless-label")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Group("left-group", "Left Group", 95, 110, 90, 90, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right-group", "Right Group", 205, 110, 90, 90, n => n.Status(TopologyHealthStatus.Warning))
            .Node("left", "Left", 40, 130, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("left-group").Width(40).Height(40))
            .Node("right", "Right", 320, 130, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("right-group").Width(40).Height(40))
            .Edge("link", "left", "right", "64 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var groupless = TopologyRenderPrimitives.EdgeLabelLayouts(groupChart, new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, IncludeGroupLabels = false }).Single();
        Assert(Math.Abs(groupless.CenterY - 150) < 0.01, "Hidden group surfaces should not reserve phantom edge-label obstacles.");
    }

    private static void TopologyEdgeLabelObstaclesReserveIconLabelPlates() {
        var chart = new TopologyChart()
            .Id("icon-label-obstacle")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 130, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Node("right", "Right", 320, 130, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Node("owner", "Payments Platform Owner", 176, 88, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(48).Height(42))
            .Edge("link", "left", "right", "64 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateNode("owner", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null));

        var hiddenIconLabel = TopologyRenderPrimitives.EdgeLabelLayouts(chart, new TopologyRenderOptions { IncludeLegend = false, IncludeNodeLabels = false, IncludeIconLabels = true }).Single();
        var visibleIconLabel = TopologyRenderPrimitives.EdgeLabelLayouts(chart, new TopologyRenderOptions { IncludeLegend = false, IncludeNodeLabels = true, IncludeIconLabels = true }).Single();

        Assert(Math.Abs(hiddenIconLabel.CenterY - 150) < 0.01, "Hidden icon labels should not reserve edge-label obstacles.");
        var owner = chart.Nodes.Single(node => node.Id == "owner");
        var plateWidth = TopologyRenderPrimitives.IconLabelPlateWidth(owner);
        var plateTop = TopologyRenderPrimitives.IconLabelPlateY(owner);
        var plateHeight = TopologyRenderPrimitives.IconLabelPlateHeight(owner);
        Assert(visibleIconLabel.CenterX + visibleIconLabel.Width / 2 <= owner.X + owner.Width / 2 - plateWidth / 2 ||
            visibleIconLabel.CenterX - visibleIconLabel.Width / 2 >= owner.X + owner.Width / 2 + plateWidth / 2 ||
            visibleIconLabel.CenterY + visibleIconLabel.Height / 2 <= plateTop || visibleIconLabel.CenterY - visibleIconLabel.Height / 2 >= plateTop + plateHeight,
            "Rendered icon-label plates should reserve edge-label obstacles on both axes.");
    }

    private static void TopologyHiddenNodesDoNotAffectViewportFitOrEdgeLabels() {
        var viewportChart = new TopologyChart()
            .Id("hidden-fit")
            .Viewport(new TopologyViewport(220, 160, 18))
            .Legend((TopologyLegend?)null)
            .Node("visible", "Visible", 34, 58, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(52).Height(40))
            .Node("anchor", "Anchor", 1200, 740, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Critical).Width(60).Height(44))
            .UpdateNode("anchor", n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));

        var fitSvg = viewportChart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(GetAttribute(fitSvg, string.Empty, "width") < 400, "Hidden anchor nodes should not expand normalized viewport bounds.");

        var labelChart = new TopologyChart()
            .Id("hidden-label-obstacle")
            .Viewport(new TopologyViewport(420, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 130, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Node("right", "Right", 320, 130, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(40).Height(40))
            .Node("anchor", "Anchor", 176, 139, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Critical).Width(48).Height(22))
            .Edge("link", "left", "right", "64 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateNode("anchor", n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));

        var label = TopologyRenderPrimitives.EdgeLabelLayouts(labelChart, new TopologyRenderOptions { IncludeLegend = false }).Single();
        Assert(Math.Abs(label.CenterY - 150) < 0.01, "Hidden anchor nodes should not reserve phantom edge-label obstacles.");
    }

    private static void TopologyEdgeLabelClearanceTintsAnyGroupColourAndUsesBackgroundWhenGroupsAreHidden() {
        (ChartColor Fill, string? SvgFill, byte[] Png) Clearance(string color, bool includeGroups) {
            var chart = new TopologyChart().Theme(VisualTheme.Graphite().Configure(builder => builder.Light.Background = ChartColor.White)).Viewport(new TopologyViewport(600, 360, 20)).Legend((TopologyLegend?)null)
                .Group("services", "Services", 10, 10, 560, 320, n => n.Color(ChartColorText.Parse(color)))
                .Node("source", "Source", 70, 150, n => n.GroupId("services"))
                .Node("target", "Target", 350, 150, n => n.GroupId("services"))
                .Edge("connection", "source", "target", "Connection", n => n.Routing(TopologyEdgeRouting.Straight));
            var prepared = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = includeGroups, VisualStyle = TopologyVisualStyle.MonitoringDashboard, IncludeEdgeLabelBackplates = false });
            var svg = System.Xml.Linq.XDocument.Parse(prepared.ToSvg()).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-label-clearance");
            var fill = prepared.Visual.Scene.Nodes.OfType<ChartForgeX.Rendering.VisualSceneRectangle>().Single(rectangle => rectangle.Role == "topology-edge-label-clearance").Fill!.Value;
            return (fill, (string?)svg.Attribute("fill"), prepared.ToPng());
        }

        var hex = Clearance("#FF0000", true);
        Assert(hex.Fill.R == 255 && hex.Fill.G < 255, "A grouped monitoring caption clearance should carry the group tint.");
        foreach (var color in new[] { "rgb(255, 0, 0)", "red" }) {
            var functional = Clearance(color, true);
            Assert(functional.Fill.Equals(hex.Fill) && functional.SvgFill == hex.SvgFill && functional.Png.SequenceEqual(hex.Png), "Group colour '" + color + "' should tint the caption clearance exactly like its hex form in SVG and PNG.");
        }

        var hidden = Clearance("rgb(255, 0, 0)", false).Fill;
        Assert(hidden.R == 255 && hidden.G == 255 && hidden.B == 255, "Monitoring edge-label clearance should use the actual background when group cards are hidden.");
    }

    private static void TopologyGeographicCalloutsAvoidUnlabeledLinkRoutes() {
        var link = new TopologyEdge { Kind = TopologyEdgeKind.Link };
        var dependency = new TopologyEdge { Kind = TopologyEdgeKind.Dependency };

        Assert(TopologyRenderPrimitives.ShouldReserveGeographicCalloutRouteObstacle(link), "Visible unlabeled geographic site links should reserve callout route obstacles.");
        Assert(!TopologyRenderPrimitives.ShouldReserveGeographicCalloutRouteObstacle(dependency), "Unlabeled non-route edges should not add geographic callout obstacles.");

        var routeSamples = TopologyGeographicCallouts.SampleRouteObstaclePoints(new[] { new ChartPoint(0, 0), new ChartPoint(126, 0) });
        Assert(routeSamples.Count >= 4 && routeSamples.Any(point => point.X > 40 && point.X < 90), "Straight route obstacles should sample interior route geometry instead of only endpoints.");
    }

    private static void TopologyExplicitCalloutPlacementAddsMapEdgeCandidates() {
        var chart = new TopologyChart()
            .Id("explicit-callout-placement")
            .Viewport(new TopologyViewport(640, 340, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("apac", "APAC", 0, 0, 0, 0, node => node.Status(TopologyHealthStatus.Warning).Subtitle("1 site").Symbol("region"))
            .Node("sin", "Singapore", 0, 0, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Warning).GroupId("apac").Width(48).Height(36))
            .UpdateGroup("apac", g => g.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("sin", n => n.Longitude(103.8198).Latitude(1.3521));
        chart.Groups[0].Metadata["calloutPlacement"] = "left-corner";

        var callout = TopologyGeographicCallouts.Build(chart, new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true, PreferCalloutMapEdges = false } }.MonitoringDashboardStyle(), chart.ResolvedTheme).Single();

        Assert(string.Equals(callout.Placement, "left-corner", StringComparison.Ordinal), "Explicit calloutPlacement metadata should be honored even when global map-edge preference is disabled.");
    }

    private static void TopologySingleGeographicCalloutUsesNearestMapCorner() {
        var chart = new TopologyChart()
            .Id("single-callout-corner")
            .Viewport(new TopologyViewport(640, 340, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("apac", "APAC", 0, 0, 0, 0, node => node.Status(TopologyHealthStatus.Warning).Subtitle("1 site").Symbol("region"))
            .Node("sin", "Singapore", 0, 0, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Warning).GroupId("apac").Width(48).Height(36))
            .UpdateGroup("apac", g => g.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("sin", n => n.Longitude(103.8198).Latitude(1.3521));

        var callout = TopologyGeographicCallouts.Build(chart, new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true, PreferCalloutMapEdges = true } }.MonitoringDashboardStyle(), chart.ResolvedTheme).Single();

        Assert(string.Equals(callout.Placement, "right-corner", StringComparison.Ordinal), "A single eastern callout should prefer the right map corner instead of defaulting to the left.");
    }

    private static void TopologyPngHalosUseHighlightAlpha() {
        var chart = new TopologyChart()
            .Id("highlight-alpha")
            .Viewport(new TopologyViewport(300, 180, 20))
            .Legend((TopologyLegend?)null)
            .Group("g", "Group", 40, 40, 160, 100, n => n.Status(TopologyHealthStatus.Healthy))
            .Node("a", "A", 60, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("g").Width(42).Height(36))
            .Node("b", "B", 200, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("g").Width(42).Height(36))
            .Edge("a-b", "a", "b", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));
        var activeHighlight = TopologyHighlightState.From(chart, new TopologyRenderOptions { HighlightStatuses = { TopologyHealthStatus.Critical }, DimmedOpacity = 0.25 });
        var inactiveHighlight = TopologyHighlightState.From(chart, new TopologyRenderOptions { DimmedOpacity = 0.25 });

        Assert(TopologyRenderPrimitives.HighlightAlpha(224, false, activeHighlight) == 56, "PNG route halos should use the same dimmed alpha factor as highlighted edge strokes.");
        Assert(TopologyRenderPrimitives.HighlightAlpha(194, false, activeHighlight) == 48, "PNG callout leader halos should dim with the same highlight state as callout leaders.");
        Assert(TopologyRenderPrimitives.HighlightAlpha(224, true, activeHighlight) == 224, "Highlighted halos should keep their full base alpha.");
        Assert(TopologyRenderPrimitives.HighlightAlpha(224, false, inactiveHighlight) == 224, "Inactive highlight state should not dim halos.");
    }

    private static void TopologyGeographicCalloutIconObstaclesUseRenderedLabelWidth() {
        var node = new TopologyNode {
            Id = "owner",
            Label = "Payments Platform Ownership Team",
            X = 80,
            Y = 60,
            Width = 42,
            Height = 36,
            Kind = TopologyNodeKind.Service,
            DisplayMode = TopologyNodeDisplayMode.Icon
        };
        var options = new TopologyRenderOptions { IncludeIconLabels = true };
        var obstacle = TopologyGeographicCallouts.CalloutBox.FromNodeVisual(node, options);
        var expectedWidth = TopologyRenderPrimitives.IconLabelPlateWidth(node) + 16;

        Assert(obstacle.Width >= expectedWidth, "Geographic callout icon obstacles should reserve the rendered icon-label plate width.");
    }

    private static void TopologyGeographicCalloutIconObstaclesFollowRenderedLabels() {
        var node = new TopologyNode {
            Id = "owner",
            Label = "Payments Platform Ownership Team",
            X = 80,
            Y = 60,
            Width = 42,
            Height = 36,
            Kind = TopologyNodeKind.Service,
            DisplayMode = TopologyNodeDisplayMode.Icon
        };
        var hiddenLabelObstacle = TopologyGeographicCallouts.CalloutBox.FromNodeVisual(node, new TopologyRenderOptions { IncludeNodeLabels = false, IncludeIconLabels = true });
        var visibleLabelObstacle = TopologyGeographicCallouts.CalloutBox.FromNodeVisual(node, new TopologyRenderOptions { IncludeNodeLabels = true, IncludeIconLabels = true });

        Assert(visibleLabelObstacle.Width > hiddenLabelObstacle.Width, "Geographic callout icon obstacles should only reserve icon-label plates when node labels are rendered.");
    }

    private static void TopologyReciprocalBundleMarksAssignedLanesExplicit() {
        var chart = new TopologyChart()
            .Id("reciprocal-center-lane")
            .Viewport(new TopologyViewport(340, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 82, 86, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "B", 228, 86, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Edge("z-center", "a", "b", "center", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("a-left", "a", "b", "left", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("m-right", "b", "a", "right", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .ReciprocalEdgeRouteBundles(20);

        var center = chart.Edges.Single(edge => edge.Id == "z-center");

        Assert(Math.Abs(center.RouteLane) < 0.0001, "Reciprocal route bundles should assign the sorted middle edge to the center lane.");
        Assert(Math.Abs(TopologyRenderPrimitives.EdgeRouteLane(chart, center)) < 0.0001, "Reciprocal route bundle lanes should be treated as explicit so inferred duplicate offsets do not move the center lane.");
    }

    private static void TopologyGeographicRegionHullsIgnoreHiddenNodes() {
        var chart = new TopologyChart()
            .Id("hidden-hull")
            .Viewport(new TopologyViewport(640, 340, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("amer", "AMER", 0, 0, 0, 0, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("1 site").Symbol("region"))
            .Node("visible", "Visible", 0, 0, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy).GroupId("amer").Width(48).Height(36))
            .Node("anchor", "Anchor", 0, 0, node => node.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Critical).GroupId("amer").Width(24).Height(24))
            .UpdateGroup("amer", g => g.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("visible", n => n.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("anchor", n => n.Longitude(-10).Latitude(52))
            .UpdateNode("anchor", n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeRegionHulls = true } };
        var svg = chart.ToSvg(options);
        var radius = GetAttribute(svg, "data-cfx-role=\"topology-geographic-hull\"", "rx");

        Assert(Math.Abs(radius - options.Geography.RegionHullMinRadius) < 0.01, "Hidden geographic anchor nodes should not enlarge rendered region hulls.");
        Assert(chart.ToPng(options).Length > 64, "Hidden geographic anchor nodes should not break PNG region hull rendering.");
    }
}
