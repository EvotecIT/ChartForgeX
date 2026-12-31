using ChartForgeX.Core;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

/// <summary>Authors an Active Directory style site map with grouped domain controllers and annotated site links.</summary>
/// <remarks>Shows sibling grouping, striped transports, value chips, uplink markers and assumed links in one diagram.</remarks>
public static class TopologySiteLinksRecipe {
    /// <summary>Creates the site map in either theme mode.</summary>
    public static TopologyChart Create(string variant = "sites", ThemeMode mode = ThemeMode.Light) {
        // "wide" is the shared recipe registry default; this example has a single wide site map.
        if (variant is not ("sites" or "wide")) throw new ArgumentOutOfRangeException(nameof(variant));
        var chart = new TopologyChart().Id("ad-site-links").Title("Contoso replication sites")
            .Subtitle("Domain controllers grouped per site; links show transports, cost and evidence")
            .Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(1360, 720, 24))
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom)
            .SiblingGrouping(new TopologySiblingGrouping { TitleFormatter = (kind, members) => "Domain controllers" });
        chart.DefaultRenderOptions(new TopologyRenderOptions { FitContentToViewport = true, NodeDisplayMode = TopologyNodeDisplayMode.Card });
        chart.Legend(new TopologyLegend("Legend")
            .Status("Healthy", TopologyHealthStatus.Healthy).Status("Warning", TopologyHealthStatus.Warning)
            .EdgeKind("Site link", TopologyEdgeKind.Replication));

        chart.Node("hub", "London", n => n.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy).Subtitle("Hub site"));
        chart.Nodes[0].Metadata["layer"] = "0";
        AddControllers(chart, "hub", "LON", "10.10.0.", 6, "1");
        chart.Nodes.Single(node => node.Id == "hub-dc1").Badge = "PDC";
        chart.Nodes.Single(node => node.Id == "hub-dc2").Badge = "GC";
        chart.Nodes.Single(node => node.Id == "hub-dc5").Status = TopologyHealthStatus.Warning;

        Site(chart, "par", "Paris", 3, "10.20.0.");
        Site(chart, "ber", "Berlin", 1, "10.30.0.");
        Site(chart, "nyc", "New York", 2, "10.40.0.");
        Site(chart, "tyo", "Tokyo", 1, "10.50.0.");

        chart.Edge("hub-par", "hub", "par", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy))
            .EdgeStripe("hub-par", ChartColor.FromHex("#2563EB"), "IP").EdgeStripe("hub-par", ChartColor.FromHex("#F97316"), "SMTP")
            .EdgeChip("hub-par", "cost 100").UpdateEdge("hub-par", e => e.Evidence(TopologyEdgeEvidence.Confirmed).EvidenceText("Site link object DEFAULTIPSITELINK"));
        chart.Edge("hub-ber", "hub", "ber", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy))
            .EdgeChip("hub-ber", "cost 200").UpdateEdge("hub-ber", e => e.Evidence(TopologyEdgeEvidence.Confirmed).EvidenceText(null));
        chart.Edge("hub-nyc", "hub", "nyc", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning))
            .EdgeStripe("hub-nyc", ChartColor.FromHex("#2563EB"), "IP").EdgeStripe("hub-nyc", ChartColor.FromHex("#F97316"), "SMTP")
            .EdgeChip("hub-nyc", "cost 300").EdgeChip("hub-nyc", "lag 47m", Tone.Warning)
            .UpdateEdge("hub-nyc", e => e.Evidence(TopologyEdgeEvidence.Confirmed).EvidenceText(null));
        chart.Edge("hub-tyo", "hub", "tyo", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy))
            .EdgeChip("hub-tyo", "cost 500")
            .UpdateEdge("hub-tyo", e => e.Evidence(TopologyEdgeEvidence.Assumed).EvidenceText("Inferred from KCC-generated connection objects"));
        // The branch end names its bridgehead; the uplink marker points back to the hub.
        foreach (var (site, bridgehead) in new[] { ("par", "PAR-DC01"), ("ber", "BER-DC01"), ("nyc", "NEW-DC01"), ("tyo", "TOK-DC01") })
            chart.UpdateEdge("hub-" + site, e => e.SourceLabel(null).TargetLabel(bridgehead)).UpdateEdge("hub-" + site, e => e.UplinkEnd(TopologyEdgeEnd.Target));
        return chart;
    }

    private static void Site(TopologyChart chart, string id, string name, int controllers, string subnet) {
        chart.Node(id, name, n => n.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy).Subtitle("Branch site"));
        chart.Nodes[chart.Nodes.Count - 1].Metadata["layer"] = "1";
        AddControllers(chart, id, name.Substring(0, 3).ToUpperInvariant(), subnet, controllers, "2");
    }

    private static void AddControllers(TopologyChart chart, string site, string prefix, string subnet, int count, string layer) {
        for (var index = 1; index <= count; index++) {
            var id = site + "-dc" + index;
            chart.Node(id, prefix + "-DC0" + index, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle(subnet + (10 + index)).Symbol("DC"));
            chart.Nodes[chart.Nodes.Count - 1].Metadata["layer"] = layer;
            chart.Edge(site + "-" + id, site, id, n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy));
        }
    }
}
