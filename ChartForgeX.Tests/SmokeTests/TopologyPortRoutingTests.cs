using System;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyPortSpreadingPreservesOrthogonalEndpointLegs() {
        var chart = new TopologyChart()
            .Id("orthogonal-port-fan")
            .Viewport(new TopologyViewport(420, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("hub", "Hub", 180, 52, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(60).Height(44).Symbol("H"))
            .Node("left", "Left", 92, 196, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(54).Height(40).Symbol("DC"))
            .Node("middle", "Middle", 183, 196, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(54).Height(40).Symbol("DC"))
            .Node("right", "Right", 274, 196, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Width(54).Height(40).Symbol("DC"))
            .Edge("hub-left", "hub", "left", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("hub-middle", "hub", "middle", "112 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .Edge("hub-right", "hub", "right", "142 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("hub-left", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("hub-middle", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("hub-right", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top));

        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        foreach (var edge in chart.Edges) {
            var points = TopologyRenderPrimitives.EdgePoints(chart, edge, nodes);
            Assert(Math.Abs(points[0].X - points[1].X) < 0.01, "Port spreading should keep the source endpoint leg vertical for orthogonal routes.");
            Assert(Math.Abs(points[points.Count - 1].X - points[points.Count - 2].X) < 0.01, "Port spreading should keep the target endpoint leg vertical for orthogonal routes.");
        }

        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }.MonitoringDashboardStyle()).Length > 64, "Orthogonal port-spread fan routes should render as PNG.");
    }
}
