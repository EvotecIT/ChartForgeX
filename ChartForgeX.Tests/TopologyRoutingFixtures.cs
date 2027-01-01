using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static class TopologyRoutingFixtures {
    internal static TopologyRenderOptions Options() => new() {
        ReadableDenseLayout = true, IncludeLegend = false, IncludeEdgeLabels = false, IncludeTitle = false
    };

    internal static TopologyChart PaintedHeader() => new TopologyChart().Id("painted-header").Viewport(new TopologyViewport(1000, 400)).Legend((TopologyLegend?)null)
        .Group("group", "Middle", 430, 40, 240, 220)
        .Node("a", "Source", 350, 40, n => n.Width(60).Height(40))
        .Node("b", "Target", 650, 40, n => n.Width(60).Height(40))
        .Edge("planned", "a", "b", n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

    internal static TopologyChart Mixed(TopologyEdgeRouting routing) => new TopologyChart().Id("mixed-routes").Viewport(new TopologyViewport(900, 440)).Legend((TopologyLegend?)null)
        .Node("a", "Source", 100, 120, n => n.Width(60).Height(44))
        .Node("b", "Target", 700, 120, n => n.Width(60).Height(44))
        .Node("c", "Fixed source", 100, 300, n => n.Width(60).Height(44))
        .Node("d", "Fixed target", 700, 300, n => n.Width(60).Height(44))
        .Edge("planned", "a", "b", n => n.Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
        .Edge("fixed", "c", "d", n => n.Status(TopologyHealthStatus.Warning).Routing(routing));

    internal static TopologyChart FanIn(bool named) {
        var chart = new TopologyChart().Id("shared-trunks").Viewport(new TopologyViewport(900, 460)).Legend((TopologyLegend?)null)
            .Node("target", "Service", 700, 180, n => n.Width(100).Height(44));
        if (named) chart.NodePort("target", "bus", TopologyEdgePort.Left, 0.35);
        for (var i = 0; i < 3; i++) {
            chart.Node("n" + i, "Input " + i, 100, 60 + i * 120, node => node.Width(100).Height(44))
                .Edge("e" + i, "n" + i, "target", node => node.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
                .UpdateEdge("e" + i, e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
            if (named) chart.UpdateEdge("e" + i, e => e.SourcePortId(null).TargetPortId("bus"));
        }
        return chart;
    }
}
