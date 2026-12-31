using System.Globalization;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

/// <summary>
/// Builds deterministic Active Directory-style replication topologies: regional hub sites with many domain controllers,
/// branch sites with a few, intra-site replication rings, hub-and-spoke site links, and an inter-hub site-link ring.
/// </summary>
internal static class ReplicationTopologyFixture {
    private static readonly string[] Regions = { "AMER", "EMEA", "APAC", "LATAM" };

    /// <summary>Creates a fixture with the given branch sites per region and domain controllers per hub site.</summary>
    public static TopologyChart Create(int branchSitesPerRegion, int hubDomainControllers, double width = 1600, double height = 1000) {
        var chart = new TopologyChart()
            .Id("replication-" + branchSitesPerRegion.ToString(CultureInfo.InvariantCulture) + "-" + hubDomainControllers.ToString(CultureInfo.InvariantCulture))
            .Title("Replication topology")
            .Viewport(new TopologyViewport(width, height, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight);
        for (var regionIndex = 0; regionIndex < Regions.Length; regionIndex++) {
            var region = Regions[regionIndex];
            var hubSite = SiteId(region, 0);
            AddSite(chart, hubSite, region + " Hub", hubDomainControllers, regionIndex);
            for (var branch = 1; branch <= branchSitesPerRegion; branch++) {
                var site = SiteId(region, branch);
                var controllers = 2 + (branch + regionIndex) % 3;
                AddSite(chart, site, region + " Branch " + branch.ToString(CultureInfo.InvariantCulture), controllers, regionIndex);
                var status = (branch * 7 + regionIndex) % 11 == 0 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
                chart.Edge(site + "-link", DcId(site, 0), DcId(hubSite, 0), "cost 100", n => n.Kind(TopologyEdgeKind.Link).Status(status).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
                chart.Edge(site + "-inbound", DcId(hubSite, 1), DcId(site, 0), n => n.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
            }
        }

        for (var regionIndex = 0; regionIndex < Regions.Length; regionIndex++) {
            var from = SiteId(Regions[regionIndex], 0);
            var to = SiteId(Regions[(regionIndex + 1) % Regions.Length], 0);
            chart.Edge(from + "-core-link", DcId(from, 0), DcId(to, 0), "cost 20", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        }

        return chart;
    }

    /// <summary>Counts the domain controllers a fixture creates.</summary>
    public static int DomainControllerCount(int branchSitesPerRegion, int hubDomainControllers) {
        var total = 0;
        for (var regionIndex = 0; regionIndex < Regions.Length; regionIndex++) {
            total += hubDomainControllers;
            for (var branch = 1; branch <= branchSitesPerRegion; branch++) total += 2 + (branch + regionIndex) % 3;
        }

        return total;
    }

    /// <summary>
    /// Counts (edge, foreign node) pairs where the edge's route passes through the card of a node other than its own
    /// endpoints. Each pair counts once, however many route segments or bends fall inside the card.
    /// </summary>
    public static int NodeCardCrossings(TopologyLayoutDiagnosticReport report) =>
        report.RouteCrossings.Count(crossing => crossing.Kind == TopologyLayoutRouteCrossingKind.Node);

    /// <summary>
    /// Measures the rendered edge labels: how many overlap a node card or its caption, and how many label pairs overlap.
    /// </summary>
    public static (int CardOverlaps, int LabelOverlaps) EdgeLabelQuality(TopologyChart chart, TopologyRenderOptions options) {
        var prepared = TopologyLayoutEngine.Prepare(chart, options: options);
        var labels = TopologyRenderPrimitives.EdgeLabelLayouts(prepared, options);
        var cardOverlaps = 0;
        foreach (var label in labels) {
            foreach (var node in prepared.Nodes) {
                var caption = TopologyNodeFootprint.Caption(prepared, node);
                var center = node.X + node.Width / 2;
                var left = Math.Min(node.X, center - caption.Width / 2);
                var right = Math.Max(node.X + node.Width, center + caption.Width / 2);
                if (Overlaps(label.CenterX, label.CenterY, label.Width, label.Height, (left + right) / 2, node.Y + (node.Height + caption.Height) / 2, right - left, node.Height + caption.Height)) cardOverlaps++;
            }
        }

        var labelOverlaps = 0;
        for (var i = 0; i < labels.Count; i++) {
            for (var j = i + 1; j < labels.Count; j++) {
                if (Overlaps(labels[i].CenterX, labels[i].CenterY, labels[i].Width, labels[i].Height, labels[j].CenterX, labels[j].CenterY, labels[j].Width, labels[j].Height)) labelOverlaps++;
            }
        }

        return (cardOverlaps, labelOverlaps);
    }

    private static bool Overlaps(double ax, double ay, double aw, double ah, double bx, double by, double bw, double bh) =>
        Math.Abs(ax - bx) * 2 < aw + bw && Math.Abs(ay - by) * 2 < ah + bh;

    private static void AddSite(TopologyChart chart, string site, string label, int controllers, int regionIndex) {
        chart.Group(site, label, n => n.Status(TopologyHealthStatus.Healthy).Subtitle(controllers.ToString(CultureInfo.InvariantCulture) + " DCs").Symbol("site"));
        for (var i = 0; i < controllers; i++) {
            var status = (i * 5 + regionIndex + controllers) % 17 == 0 ? TopologyHealthStatus.Critical : TopologyHealthStatus.Healthy;
            chart.Node(DcId(site, i), site.ToUpperInvariant() + "-DC" + (i + 1).ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(status).GroupId(site).Width(88).Height(40).Symbol("DC"));
        }

        for (var i = 0; controllers > 1 && i < controllers; i++) {
            var next = (i + 1) % controllers;
            if (controllers == 2 && i == 1) break;
            chart.Edge(DcId(site, i) + "-repl", DcId(site, i), DcId(site, next), n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        }
    }

    private static string SiteId(string region, int index) => region.ToLowerInvariant() + "-" + (index == 0 ? "hub" : "b" + index.ToString("00", CultureInfo.InvariantCulture));

    private static string DcId(string site, int index) => site + "-dc" + (index + 1).ToString("00", CultureInfo.InvariantCulture);
}
