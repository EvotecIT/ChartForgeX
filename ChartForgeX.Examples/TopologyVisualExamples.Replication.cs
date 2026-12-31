using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    private static TopologyChart BuildReplicationMeshExplorer() {
        var chart = new TopologyChart()
            .Id("visual-replication-mesh-explorer")
            .Title("Replication Mesh Explorer")
            .Subtitle("Replication paths, lag, queues, route ports, lanes, and icon nodes.")
            .Viewport(new TopologyViewport(1280, 700, 28))
            .Legend(TopologyLegend.Default().NodeKind("Domain Controller", TopologyNodeKind.Server, symbol: "DC").EdgeKind("Replication", TopologyEdgeKind.Replication))
            .Group("HQ-NYC", "HQ-NYC", 80, 132, 230, 142, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs"))
            .Group("LON-LON", "LON-LON", 386, 132, 230, 142, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs"))
            .Group("FRA-FRA", "FRA-FRA", 700, 132, 230, 142, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Warning).Subtitle("2 DCs"))
            .Group("SFO-SFO", "SFO-SFO", 210, 430, 246, 142, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs"))
            .Group("SIN-SIN", "SIN-SIN", 710, 430, 246, 142, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Critical).Subtitle("2 DCs"))
            .Node("nyc-dc1", "NYC-DC1", 112, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("HQ-NYC").Subtitle("12 ms").Symbol("DC"))
            .Node("nyc-dc2", "NYC-DC2", 222, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("HQ-NYC").Subtitle("12 ms").Symbol("DC"))
            .Node("lon-dc1", "LON-DC1", 418, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("LON-LON").Subtitle("14 ms").Symbol("DC"))
            .Node("lon-dc2", "LON-DC2", 528, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("LON-LON").Subtitle("14 ms").Symbol("DC"))
            .Node("fra-dc1", "FRA-DC1", 732, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("FRA-FRA").Subtitle("56 ms").Symbol("DC"))
            .Node("fra-dc2", "FRA-DC2", 842, 194, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("FRA-FRA").Subtitle("56 ms").Symbol("DC"))
            .Node("sfo-dc1", "SFO-DC1", 250, 492, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SFO-SFO").Subtitle("18 ms").Symbol("DC"))
            .Node("sfo-dc2", "SFO-DC2", 360, 492, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SFO-SFO").Subtitle("18 ms").Symbol("DC"))
            .Node("sin-dc1", "SIN-DC1", 750, 492, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("SIN-SIN").Subtitle("124 ms").Symbol("DC"))
            .Node("sin-dc2", "SIN-DC2", 860, 492, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("SIN-SIN").Subtitle("124 ms").Symbol("DC"))
            .Edge("nyc-local", "nyc-dc1", "nyc-dc2", "12 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("lon-local", "lon-dc1", "lon-dc2", "14 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("fra-local", "fra-dc1", "fra-dc2", "56 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("sfo-local", "sfo-dc1", "sfo-dc2", "18 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("sin-local", "sin-dc1", "sin-dc2", "124 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("nyc-lon", "nyc-dc1", "lon-dc1", "105 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:312").TertiaryLabel("15m / 2m"))
            .Edge("lon-nyc", "lon-dc1", "nyc-dc1", "107 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:233").TertiaryLabel("7m ago"))
            .Edge("lon-fra", "lon-dc2", "fra-dc1", "156 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:842").TertiaryLabel("3m ago"))
            .Edge("fra-lon", "fra-dc1", "lon-dc2", "142 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:615").TertiaryLabel("5m ago"))
            .Edge("fra-sin", "fra-dc2", "sin-dc1", "238 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:1124").TertiaryLabel("2m ago"))
            .Edge("sin-fra", "sin-dc1", "fra-dc2", "198 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:876").TertiaryLabel("4m ago"))
            .Edge("sfo-sin", "sfo-dc2", "sin-dc1", "214 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:1552").TertiaryLabel("1m ago"))
            .Edge("sin-sfo", "sin-dc1", "sfo-dc2", "124 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:910").TertiaryLabel("3m ago"))
            .Edge("nyc-sfo", "nyc-dc1", "sfo-dc1", "107 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:233").TertiaryLabel("7m ago"))
            .Edge("sfo-nyc", "sfo-dc1", "nyc-dc1", "112 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:276").TertiaryLabel("9m ago"))
            .Edge("lon-sfo", "lon-dc1", "sfo-dc1", "118 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:301").TertiaryLabel("10m ago"))
            .Edge("sfo-lon", "sfo-dc1", "lon-dc1", "121 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:289").TertiaryLabel("9m ago"))
            .UpdateEdge("nyc-lon", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("lon-nyc", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Right))
            .UpdateEdge("lon-fra", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("fra-lon", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Right))
            // Side approaches enter below site headings and preserve separate reciprocal lanes.
            .UpdateEdge("fra-sin", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("sin-fra", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Right))
            .UpdateEdge("nyc-sfo", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("sfo-nyc", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("lon-sfo", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("sfo-lon", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Left))
            .EdgeWaypoints("nyc-sfo", new ChartPoint(60, 216), new ChartPoint(60, 514))
            .EdgeWaypoints("sfo-nyc", new ChartPoint(72, 514), new ChartPoint(72, 216))
            .EdgeWaypoints("lon-sfo", new ChartPoint(376, 216), new ChartPoint(376, 340), new ChartPoint(184, 340), new ChartPoint(184, 514))
            .EdgeWaypoints("sfo-lon", new ChartPoint(172, 514), new ChartPoint(172, 316), new ChartPoint(366, 316), new ChartPoint(366, 216))
            .EdgeWaypoints("fra-sin", new ChartPoint(974, 216), new ChartPoint(974, 352), new ChartPoint(676, 352), new ChartPoint(676, 514))
            .EdgeWaypoints("sin-fra", new ChartPoint(688, 514), new ChartPoint(688, 370), new ChartPoint(988, 370), new ChartPoint(988, 216))
            .UpdateEdge("sfo-sin", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("sin-sfo", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Right))
            .UpdateEdge("sin-fra", e => e.LabelOffsetX(26).LabelOffsetY(-8))
            .UpdateEdge("sin-sfo", e => e.LabelOffsetX(0).LabelOffsetY(30))
            .UpdateEdge("sfo-nyc", e => e.LabelOffsetX(-30).LabelOffsetY(-180))
            .UpdateEdge("sfo-lon", e => e.LabelOffsetX(130).LabelOffsetY(72))
            .UpdateEdge("nyc-local", e => e.LabelOffsetX(0).LabelOffsetY(34))
            .UpdateEdge("lon-local", e => e.LabelOffsetX(0).LabelOffsetY(34))
            .UpdateEdge("fra-local", e => e.LabelOffsetX(0).LabelOffsetY(34))
            .UpdateEdge("sfo-local", e => e.LabelOffsetX(0).LabelOffsetY(34))
            .UpdateEdge("sin-local", e => e.LabelOffsetX(0).LabelOffsetY(34))
            .UpdateEdge("nyc-local", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("lon-local", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("fra-local", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("sfo-local", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("sin-local", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateGroup("HQ-NYC", g => g.Color(EmeaColor))
            .UpdateGroup("LON-LON", g => g.Color(ApacColor))
            .UpdateGroup("FRA-FRA", g => g.Color(ChartColor.FromHex("#F97316")))
            .UpdateGroup("SFO-SFO", g => g.Color(ChartColor.FromHex("#0891B2")))
            .UpdateGroup("SIN-SIN", g => g.Color(ApacColor))
            .UpdateGroup("HQ-NYC", g => g.Symbol("globe"))
            .UpdateGroup("LON-LON", g => g.Symbol("globe"))
            .UpdateGroup("FRA-FRA", g => g.Symbol("globe"))
            .UpdateGroup("SFO-SFO", g => g.Symbol("globe"))
            .UpdateGroup("SIN-SIN", g => g.Symbol("globe"));

        foreach (var node in chart.Nodes) chart.UpdateNode(node.Id, n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null));
        foreach (var node in chart.Nodes.Where(node => string.Equals(node.GroupId, "HQ-NYC", StringComparison.Ordinal))) chart.UpdateNode(node.Id, n => n.Color(EmeaColor));
        foreach (var node in chart.Nodes.Where(node => string.Equals(node.GroupId, "LON-LON", StringComparison.Ordinal))) chart.UpdateNode(node.Id, n => n.Color(ApacColor));
        foreach (var node in chart.Nodes.Where(node => string.Equals(node.GroupId, "FRA-FRA", StringComparison.Ordinal))) chart.UpdateNode(node.Id, n => n.Color(ChartColor.FromHex("#F97316")));
        foreach (var node in chart.Nodes.Where(node => string.Equals(node.GroupId, "SFO-SFO", StringComparison.Ordinal))) chart.UpdateNode(node.Id, n => n.Color(ChartColor.FromHex("#0891B2")));
        foreach (var node in chart.Nodes.Where(node => string.Equals(node.GroupId, "SIN-SIN", StringComparison.Ordinal))) chart.UpdateNode(node.Id, n => n.Color(ApacColor));
        foreach (var edge in chart.Edges) {
            edge.Metrics["lag"] = edge.Label ?? string.Empty;
            edge.Metrics["queue"] = edge.SecondaryLabel ?? string.Empty;
        }

        chart
            .Scenario("client-request-europe", "Europe request", scenario => scenario
                .Color("#2563EB")
                .Description("Nominal client request from Frankfurt through London to New York.")
                .Metadata("request.type", "client")
                .Metadata("origin.region", "EMEA")
                .NodeStep("fra-dc1", "Origin")
                .EdgeStep("fra-lon", "Route", configure: step => step.Metadata("transport", "WAN"))
                .NodeStep("lon-dc2", "Policy")
                .EdgeStep("lon-local", "Site handoff", configure: step => step.Metadata("transport", "LAN"))
                .NodeStep("lon-dc1", "Directory source")
                .EdgeStep("lon-nyc", "Directory", configure: step => step.Metadata("transport", "Directory replication"))
                .NodeStep("nyc-dc1", "Lookup"))
            .Scenario("apac-failover", "APAC failover", scenario => scenario
                .Color("#EF4444")
                .Description("Critical APAC failover path through Singapore and San Francisco.")
                .Metadata("request.type", "failover")
                .Metadata("origin.region", "APAC")
                .NodeStep("fra-dc2", "Origin")
                .EdgeStep("fra-sin", "Degraded", configure: step => step.Metadata("risk", "critical"))
                .NodeStep("sin-dc1", "Fallback")
                .EdgeStep("sin-sfo", "Recovery", configure: step => step.Metadata("risk", "recovery"))
                .NodeStep("sfo-dc2", "Target"));

        return chart;
    }

    private static TopologyChart BuildReplicationHealthHub() {
        var chart = new TopologyChart()
            .Id("visual-replication-health-hub")
            .Title("Replication Health")
            .Subtitle("Compact hub view with dense site markers and critical replication paths.")
            .Viewport(new TopologyViewport(1240, 610, 28))
            .Legend(new TopologyLegend("Connection Health")
                .EdgeKind("Healthy", TopologyEdgeKind.Replication, ChartColor.FromHex("#16A34A"))
                .EdgeKind("Warning", TopologyEdgeKind.Replication, ChartColor.FromHex("#F97316"))
                .EdgeKind("Critical", TopologyEdgeKind.Replication, ChartColor.FromHex("#EF4444"))
                .EdgeKind("Unknown", TopologyEdgeKind.Replication, ChartColor.FromHex("#64748B")))
            .Node("cloud", "Inter-Forest", 594, 286, node => node.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(56).Height(56).Symbol("CL"))
            .UpdateNode("cloud", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .UpdateNode("cloud", n => n.Color(ChartColor.FromHex("#60A5FA")))
            .Group("HQ", "HQ-NYC (32 DCs)", 430, 92, 356, 128, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Group("LON", "LON-London (12 DCs)", 72, 260, 314, 128, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Group("SFO", "SFO-SanFrancisco (11 DCs)", 838, 260, 330, 128, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Group("AMS", "AMS-Amsterdam (9 DCs)", 128, 436, 314, 128, node => node.Status(TopologyHealthStatus.Warning).Symbol("globe"))
            .Group("FRA", "FRA-Frankfurt (10 DCs)", 462, 456, 314, 128, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Group("SIN", "SIN-Singapore (8 DCs)", 798, 436, 314, 128, node => node.Status(TopologyHealthStatus.Critical).Symbol("globe"));

        AddSiteDots(chart, "HQ", 470, 156, 10, TopologyHealthStatus.Healthy);
        AddSiteDots(chart, "LON", 112, 326, 8, TopologyHealthStatus.Healthy);
        AddSiteDots(chart, "SFO", 878, 326, 8, TopologyHealthStatus.Healthy);
        AddSiteDots(chart, "AMS", 168, 502, 7, TopologyHealthStatus.Warning);
        AddSiteDots(chart, "FRA", 502, 522, 8, TopologyHealthStatus.Healthy);
        AddSiteDots(chart, "SIN", 838, 502, 7, TopologyHealthStatus.Critical);
        AddSiteAnchors(chart, "HQ-bottom", 536, 220, 42, 0, 4);
        AddSiteAnchors(chart, "LON-right", 386, 310, 0, 24, 3);
        AddSiteAnchors(chart, "SFO-left", 838, 310, 0, 24, 3);
        AddSiteAnchor(chart, "AMS-top", 304, 436);
        AddSiteAnchor(chart, "FRA-top", 620, 456);
        AddSiteAnchor(chart, "SIN-left", 798, 490);
        AddReplicationFan(chart, "cloud", "HQ-bottom", 1, 4, TopologyHealthStatus.Healthy, TopologyEdgePort.Top, TopologyEdgePort.Bottom);
        AddReplicationFan(chart, "cloud", "LON-right", 1, 3, TopologyHealthStatus.Healthy, TopologyEdgePort.Left, TopologyEdgePort.Right);
        AddReplicationFan(chart, "cloud", "SFO-left", 1, 3, TopologyHealthStatus.Healthy, TopologyEdgePort.Right, TopologyEdgePort.Left);
        chart
            .Edge("cloud-ams", "cloud", "AMS-top", "warning", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .Edge("cloud-fra", "cloud", "FRA-top", "healthy", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .Edge("cloud-sin", "cloud", "SIN-left", "critical", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("cloud-fra", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("cloud-sin", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("cloud-ams", e => e.SourcePort(TopologyEdgePort.Left).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("cloud-fra", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("cloud-sin", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .EdgeWaypoints("cloud-ams", new ChartPoint(430, 390), new ChartPoint(304.5, 408))
            .EdgeWaypoints("cloud-fra", new ChartPoint(702, 418), new ChartPoint(702, 428), new ChartPoint(620.5, 428))
            .EdgeWaypoints("cloud-sin", new ChartPoint(744, 408), new ChartPoint(784, 456), new ChartPoint(784, 490.5));
        return chart;
    }
}
