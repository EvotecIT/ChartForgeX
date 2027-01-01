using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    private static TopologyChart BuildReadableDenseReplication() {
        var chart = new TopologyChart().Id("visual-readable-dense-replication")
            .Title("Regional replication")
            .Subtitle("Site panels wrap within the viewport; routes share corridors on separate lanes and carry their labels.")
            .Viewport(new TopologyViewport(1400, 760, 24))
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Legend(TopologyLegend.Default());

        for (var site = 0; site < 8; site++) {
            var groupId = "site-" + (site + 1).ToString("00", CultureInfo.InvariantCulture);
            var count = site == 0 ? 12 : 3 + site % 3;
            chart.Group(groupId, "Site " + (site + 1).ToString(CultureInfo.InvariantCulture), n => n.Status(TopologyHealthStatus.Healthy).Subtitle(count.ToString(CultureInfo.InvariantCulture) + " servers"));
            for (var node = 0; node < count; node++) {
                var nodeId = groupId + "-server-" + (node + 1).ToString("00", CultureInfo.InvariantCulture);
                chart.Node(nodeId, "S" + (site + 1).ToString("00", CultureInfo.InvariantCulture) + "-N" + (node + 1).ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(node == count - 1 && site == 4 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).GroupId(groupId).Width(88).Height(40));
                if (node > 0) chart.Edge(groupId + "-local-" + node.ToString("00", CultureInfo.InvariantCulture), groupId + "-server-" + node.ToString("00", CultureInfo.InvariantCulture), nodeId, n => n.Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
            }
        }

        // Links between sites compete for the same corridors: every site reports to the first, and neighbours pair up.
        for (var site = 1; site < 8; site++) {
            var groupId = "site-" + (site + 1).ToString("00", CultureInfo.InvariantCulture);
            chart.Edge(groupId + "-uplink", groupId + "-server-01", "site-01-server-" + (1 + site % 4).ToString("00", CultureInfo.InvariantCulture), "cost " + (100 + site * 10).ToString(CultureInfo.InvariantCulture), n => n.Kind(TopologyEdgeKind.Link).Status(site == 5 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
            if (site % 2 == 1 && site + 1 < 8) {
                chart.Edge(groupId + "-peer", groupId + "-server-02", "site-" + (site + 2).ToString("00", CultureInfo.InvariantCulture) + "-server-02", n => n.Kind(TopologyEdgeKind.Replication).Status(site == 3 ? TopologyHealthStatus.Critical : TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
            }
        }

        return chart;
    }
}
