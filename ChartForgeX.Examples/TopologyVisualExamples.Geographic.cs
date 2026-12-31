using ChartForgeX.Themes;
using ChartForgeX.Core;
using ChartForgeX.Topology;

internal static partial class TopologyVisualExamples {
    private static TopologyChart BuildGeographicTopologyMap() {
        var chart = new TopologyChart()
            .Id("visual-geographic-topology-map")
            .Title("Geographic Topology View")
            .Subtitle("Topology-native region and site projection with route arcs, health, and host-ready metadata.")
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Viewport(new TopologyViewport(1280, 720, 28))
            .Theme(VisualTheme.Graphite())
            .Legend(TopologyLegend.Default()
                .NodeKind("Region hub", TopologyNodeKind.Hub, symbol: "H")
                .NodeKind("Site", TopologyNodeKind.Branch, symbol: "S")
                .NodeKind("Bridgehead DC", TopologyNodeKind.Server, symbol: "DC")
                .EdgeKind("WAN link", TopologyEdgeKind.Connectivity))
            .Group("AMER", "AMER", 0, 0, 0, 0, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Symbol("region").Color(AmerColor).Href("/geo/regions/amer"))
            .Group("EMEA", "EMEA", 0, 0, 0, 0, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Healthy).Subtitle("56 sites").Symbol("region").Color(EmeaColor).Href("/geo/regions/emea"))
            .Group("APAC", "APAC", 0, 0, 0, 0, nodeOptions => nodeOptions.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Symbol("region").Color(ApacColor).Href("/geo/regions/apac"))
            .Node("amer-hub", "AMER", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("47 sites").Width(104).Height(52).Symbol("H").Color(AmerColor).Href("/geo/regions/amer"))
            .Node("emea-hub", "EMEA", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("56 sites").Width(104).Height(52).Symbol("H").Color(EmeaColor).Href("/geo/regions/emea"))
            .Node("apac-hub", "APAC", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("39 sites").Width(104).Height(52).Symbol("H").Color(ApacColor).Href("/geo/regions/apac"))
            .Node("nyc", "NYC DC", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("Healthy").Width(58).Height(38).Symbol("DC").Color(AmerColor).Href("/geo/sites/nyc"))
            .Node("chi", "CHI DC", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("AMER").Subtitle("Packet loss").Width(58).Height(38).Symbol("DC").Color(AmerColor).Href("/geo/sites/chi"))
            .Node("sfo", "SFO Branch", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("AMER").Subtitle("Down").Width(58).Height(38).Symbol("S").Color(AmerColor).Href("/geo/sites/sfo"))
            .Node("lon", "UK DC", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("Healthy").Width(58).Height(38).Symbol("DC").Color(EmeaColor).Href("/geo/sites/lon"))
            .Node("fra", "DE Branch", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("172 ms").Width(58).Height(38).Symbol("S").Color(EmeaColor).Href("/geo/sites/fra"))
            .Node("ams", "AMS DC", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("Healthy").Width(58).Height(38).Symbol("DC").Color(EmeaColor).Href("/geo/sites/ams"))
            .Node("sin", "APAC Hub", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("Healthy").Width(58).Height(38).Symbol("DC").Color(ApacColor).Href("/geo/sites/sin"))
            .Node("syd", "ANZ", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Critical").Width(58).Height(38).Symbol("S").Color(ApacColor).Href("/geo/sites/syd"))
            .Node("bom", "IN Branch", 0, 0, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("APAC").Subtitle("185 ms").Width(58).Height(38).Symbol("S").Color(ApacColor).Href("/geo/sites/bom"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "68 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("WAN").Href("/geo/links/amer-emea"))
            .Edge("emea-apac", "emea-hub", "apac-hub", "92 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("WAN").Href("/geo/links/emea-apac"))
            .Edge("amer-apac", "amer-hub", "apac-hub", "142 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("backup").Href("/geo/links/amer-apac"))
            .Edge("amer-nyc", "amer-hub", "nyc", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.Curved))
            .Edge("amer-chi", "amer-hub", "chi", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Routing(TopologyEdgeRouting.Curved))
            .Edge("amer-sfo", "amer-hub", "sfo", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Routing(TopologyEdgeRouting.Curved))
            .Edge("emea-lon", "emea-hub", "lon", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.Curved))
            .Edge("emea-fra", "emea-hub", "fra", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Routing(TopologyEdgeRouting.Curved))
            .Edge("emea-ams", "emea-hub", "ams", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.Curved))
            .Edge("apac-sin", "apac-hub", "sin", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.Curved))
            .Edge("apac-syd", "apac-hub", "syd", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Routing(TopologyEdgeRouting.Curved))
            .Edge("apac-bom", "apac-hub", "bom", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Routing(TopologyEdgeRouting.Curved))
            .UpdateGroup("AMER", g => g.Longitude(-98.5795).Latitude(39.8283))
            .UpdateGroup("EMEA", g => g.Longitude(12.4964).Latitude(41.9028))
            .UpdateGroup("APAC", g => g.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("amer-hub", n => n.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("emea-hub", n => n.Longitude(12.4964).Latitude(41.9028))
            .UpdateNode("apac-hub", n => n.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("nyc", n => n.Longitude(-74.006).Latitude(40.7128))
            .UpdateNode("chi", n => n.Longitude(-87.6298).Latitude(41.8781))
            .UpdateNode("sfo", n => n.Longitude(-122.4194).Latitude(37.7749))
            .UpdateNode("lon", n => n.Longitude(-0.1276).Latitude(51.5072))
            .UpdateNode("fra", n => n.Longitude(8.6821).Latitude(50.1109))
            .UpdateNode("ams", n => n.Longitude(4.9041).Latitude(52.3676))
            .UpdateNode("sin", n => n.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("syd", n => n.Longitude(151.2093).Latitude(-33.8688))
            .UpdateNode("bom", n => n.Longitude(72.8777).Latitude(19.0760))
            .UpdateEdge("amer-apac", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("amer-chi", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("apac-bom", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdges(TopologyEdgeKind.Dependency, e => e.LineStyle(TopologyEdgeLineStyle.Dashed).Emphasis(TopologyEdgeEmphasis.Subtle));

        foreach (var node in chart.Nodes) {
            if (node.Kind == TopologyNodeKind.Hub) {
                node.DisplayMode = TopologyNodeDisplayMode.Pill;
                continue;
            }

            node.DisplayMode = TopologyNodeDisplayMode.Dot;
            node.Badge = node.Symbol;
        }

        chart.Groups[0].Metadata["calloutSubtitle"] = "47 sites / 1 down";
        chart.Groups[1].Metadata["calloutSubtitle"] = "56 sites / 1 warning";
        chart.Groups[2].Metadata["calloutSubtitle"] = "39 sites / critical";
        return chart;
    }
}
