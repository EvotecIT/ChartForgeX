using System;
using ChartForgeX.Core;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologySharedPortsSpreadFanRoutes() {
        var chart = new TopologyChart()
            .Id("port-fan")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("hub", "Inter-Forest", 88, 86, n => n.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(56).Height(56).Symbol("CL"))
            .Node("a", "Site A", 244, 42, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "Site B", 244, 92, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Node("c", "Site C", 244, 142, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Width(44).Height(44).Symbol("DC"))
            .Edge("hub-a", "hub", "a", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("hub-b", "hub", "b", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("hub-c", "hub", "c", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("hub-a", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("hub-b", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("hub-c", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        var firstY = GetAttribute(svg, "data-edge-id=\"hub-a\"", "data-route-start-y");
        var secondY = GetAttribute(svg, "data-edge-id=\"hub-b\"", "data-route-start-y");
        var thirdY = GetAttribute(svg, "data-edge-id=\"hub-c\"", "data-route-start-y");
        Assert(firstY < secondY && secondY < thirdY, "Edges sharing one explicit hub port should spread along that side instead of all starting from the same midpoint.");
        Assert(chart.ToPng(options).Length > 64, "Port-spread fan routes should render as PNG.");
    }

    private static void TopologyOrthogonalReciprocalRoutesKeepPortAnchors() {
        var chart = new TopologyChart()
            .Id("reciprocal-orthogonal")
            .Viewport(new TopologyViewport(360, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("top", "Top", 150, 56, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(56).Height(44).Symbol("DC"))
            .Node("bottom", "Bottom", 150, 176, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(56).Height(44).Symbol("DC"))
            .Edge("top-bottom", "top", "bottom", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("bottom-top", "bottom", "top", "112 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("top-bottom", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("bottom-top", e => e.SourcePort(TopologyEdgePort.Top).TargetPort(TopologyEdgePort.Bottom))
            .UpdateEdge("top-bottom", edge => edge.RouteLane(-18))
            .UpdateEdge("bottom-top", edge => edge.RouteLane(18));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        var downStartY = GetAttribute(svg, "data-edge-id=\"top-bottom\"", "data-route-start-y");
        var upStartY = GetAttribute(svg, "data-edge-id=\"bottom-top\"", "data-route-start-y");
        Assert(Math.Abs(downStartY - (56 + 44)) < 0.01, "Orthogonal reciprocal routes should keep source endpoints anchored to explicit ports.");
        Assert(Math.Abs(upStartY - 176) < 0.01, "Orthogonal reciprocal routes should not receive a whole-route parallel offset that pulls them off their ports.");
        Assert(chart.ToPng(options).Length > 64, "Port-anchored reciprocal orthogonal routes should render as PNG.");
    }

    private static void TopologyEdgeRouteBundlesAssignCenteredLanes() {
        var chart = new TopologyChart()
            .Id("route-bundle")
            .Viewport(new TopologyViewport(380, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 80, 66, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "B", 256, 66, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("c", "C", 168, 176, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Edge("a-c", "a", "c", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("b-c", "b", "c", "112 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("c-a", "c", "a", "107 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("a-c", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("b-c", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("c-a", e => e.SourcePort(TopologyEdgePort.Top).TargetPort(TopologyEdgePort.Bottom))
            .EdgeRouteBundle(0, 18, "a-c", "b-c", "c-a");

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());

        Assert(svg.Contains("data-edge-id=\"a-c\"", StringComparison.Ordinal), "Bundled route lanes should preserve the first edge.");
        Assert(svg.Contains("data-route-lane=\"-18\"", StringComparison.Ordinal), "Centered route bundles should assign the first lane below center.");
        Assert(svg.Contains("data-route-lane=\"0\"", StringComparison.Ordinal), "Centered route bundles should assign the middle lane at the center.");
        Assert(svg.Contains("data-route-lane=\"18\"", StringComparison.Ordinal), "Centered route bundles should assign the last lane above center.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle()).Length > 64, "Bundled route lanes should render as PNG.");
    }

    private static void TopologyReciprocalEdgeRouteBundlesInferCenteredLanes() {
        var chart = new TopologyChart()
            .Id("reciprocal-route-bundle")
            .Viewport(new TopologyViewport(340, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 82, 86, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "B", 228, 86, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Edge("a-b", "a", "b", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("b-a", "b", "a", "107 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("a-b", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("b-a", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Right))
            .ReciprocalEdgeRouteBundles(20);

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle());

        Assert(svg.Contains("data-route-lane=\"-10\"", StringComparison.Ordinal), "Reciprocal route bundling should assign the first unconfigured edge below center.");
        Assert(svg.Contains("data-route-lane=\"10\"", StringComparison.Ordinal), "Reciprocal route bundling should assign the second unconfigured edge above center.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle()).Length > 64, "Inferred reciprocal bundles should render as PNG.");
    }
}
