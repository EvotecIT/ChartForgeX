using System.Globalization;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

/// <summary>
/// Readable dense topologies shaped like a directory report at its largest scale tier: privileged-group membership
/// across five domains, a 60-site replication overview and a 200-controller detail view. The report draws each one
/// at a 1,360 px content width and shows the SVG at that width or narrower.
/// </summary>
internal static class DirectoryScaleTopologyFixture {
    internal const double ReportWidth = 1360;
    private static readonly string[] RootGroups = { "Domain Admins", "Group Policy Creator Owners", "Administrators", "Account Operators" };

    /// <summary>Five domain panels, each with four privileged groups, one nested group each and three users per nested group.</summary>
    public static TopologyChart CriticalGroups(int domains = 5) {
        var nodes = domains * 20;
        var chart = Create("critical-groups", "Critical group membership", Height(260, nodes + domains * 2, 420, 1400));
        chart.DefaultRenderOptions(new TopologyRenderOptions {
            ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true,
            IncludeEdgeLabels = false, IncludeStatusBadges = false
        });
        var edge = 0;
        for (var d = 0; d < domains; d++) {
            var domain = "domain-" + d.ToString(CultureInfo.InvariantCulture);
            chart.Group(domain, "ad" + d.ToString(CultureInfo.InvariantCulture) + ".contoso.example");
            for (var r = 0; r < RootGroups.Length; r++) {
                var root = domain + "-root-" + r.ToString(CultureInfo.InvariantCulture);
                var nested = root + "-nested";
                chart.Node(root, RootGroups[r], n => n.Kind(TopologyNodeKind.Group).Status(TopologyHealthStatus.Unknown).GroupId(domain).Subtitle("Security group").Width(120).Height(40).Symbol("G"));
                chart.Node(nested, "Tier " + r.ToString(CultureInfo.InvariantCulture) + " operators", n => n.Kind(TopologyNodeKind.Group).Status(TopologyHealthStatus.Unknown).GroupId(domain).Subtitle("Security group").Width(120).Height(40).Symbol("G"));
                chart.Edge("membership-" + (edge++).ToString(CultureInfo.InvariantCulture), root, nested, n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
                for (var u = 0; u < 3; u++) {
                    var user = nested + "-user-" + u.ToString(CultureInfo.InvariantCulture);
                    chart.Node(user, "adm.user" + (r * 3 + u).ToString(CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Unknown).GroupId(domain).Subtitle("User").Width(120).Height(40));
                    chart.Edge("membership-" + (edge++).ToString(CultureInfo.InvariantCulture), nested, user, n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
                }
            }
        }
        return chart;
    }

    /// <summary>60 sites in three regions with 170 aggregated site links; a handful are delayed or failing.</summary>
    public static TopologyChart SiteOverview(int sites = 60, int links = 170) {
        if (links > (long)sites * (sites - 1) / 2) throw new ArgumentOutOfRangeException(nameof(links), "More links than distinct site pairs.");
        var regions = new[] { "AMER", "APAC", "EMEA" };
        var chart = Create("site-overview", "Replication topology", Height(300, sites + regions.Length * 2, 520, 1800));
        chart.DefaultRenderOptions(new TopologyRenderOptions {
            ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeEdgeLabels = false
        });
        chart.Legend(new TopologyLegend("Legend")
            .Status("Healthy", TopologyHealthStatus.Healthy).Status("Delayed", TopologyHealthStatus.Warning)
            .Status("Failing", TopologyHealthStatus.Critical).Status("Not observed", TopologyHealthStatus.Unknown)
            .NodeKind("Site", TopologyNodeKind.Location).EdgeKind("Replication", TopologyEdgeKind.Replication));
        for (var r = 0; r < regions.Length; r++)
            chart.Group("region-" + r.ToString(CultureInfo.InvariantCulture), regions[r], n => n.Subtitle((sites / regions.Length).ToString(CultureInfo.InvariantCulture)));
        for (var s = 0; s < sites; s++) {
            var status = s % 23 == 7 ? TopologyHealthStatus.Critical : s % 17 == 3 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            chart.Node(Site(s), regions[s * regions.Length / sites] + "-Site" + s.ToString("00", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Location).Status(status).GroupId("region-" + (s * regions.Length / sites).ToString(CultureInfo.InvariantCulture)).Subtitle((2 + s % 4).ToString(CultureInfo.InvariantCulture) + " domain controllers").Width(132).Height(48));
        }
        var random = new Random(60170);
        var seen = new HashSet<(int, int)>();
        // A ring per region keeps every site connected; the rest are random pairs, mostly within a region.
        for (var s = 0; s < sites && seen.Count < links; s++) {
            var next = s % (sites / regions.Length) == sites / regions.Length - 1 ? s - (sites / regions.Length - 1) : s + 1;
            Link(Math.Min(s, next), Math.Max(s, next));
        }
        while (seen.Count < links) {
            var a = random.Next(sites);
            var b = random.Next(10) < 7 ? a / (sites / regions.Length) * (sites / regions.Length) + random.Next(sites / regions.Length) : random.Next(sites);
            if (a != b) Link(Math.Min(a, b), Math.Max(a, b));
        }
        return chart;

        void Link(int a, int b) {
            if (!seen.Add((a, b))) return;
            var index = seen.Count - 1;
            var status = index % 29 == 11 ? TopologyHealthStatus.Critical : index % 19 == 5 ? TopologyHealthStatus.Warning : index % 37 == 2 ? TopologyHealthStatus.Unknown : TopologyHealthStatus.Healthy;
            var label = "Links: " + (1 + index % 4).ToString(CultureInfo.InvariantCulture);
            chart.Edge("link-" + index.ToString(CultureInfo.InvariantCulture), Site(a), Site(b), label, n => n.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).Tooltip(label));
        }
    }

    /// <summary>200 domain controllers in 60 site panels; each domain's controllers form a replication ring.</summary>
    public static TopologyChart ControllerDetail(int controllers = 200, int sites = 60) {
        // Two forest-wide domains and one per region; regional domains place their extra controllers in their own region.
        var domains = new[] { ("CORP", -1), ("EMEA", 2), ("AMER", 0), ("APAC", 1), ("LAB", -1) };
        var regions = new[] { "AMER", "APAC", "EMEA" };
        var chart = Create("controller-detail", "Replication topology", Height(300, controllers + sites * 2, 520, 1800));
        chart.DefaultRenderOptions(new TopologyRenderOptions {
            ReadableDenseLayout = true, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeEdgeLabels = false
        });
        var random = new Random(200);
        var domainOf = Enumerable.Range(0, controllers).Select(c => c % domains.Length).ToArray();
        // Every site gets one controller first; the rest land on random sites, so a few sites hold many controllers.
        var siteOf = Enumerable.Range(0, controllers).Select(c => {
            if (c < sites) return c;
            var region = domains[domainOf[c]].Item2;
            return region < 0 ? random.Next(sites) : region * (sites / regions.Length) + random.Next(sites / regions.Length);
        }).ToArray();
        for (var s = 0; s < sites; s++) {
            var count = siteOf.Count(site => site == s);
            chart.Group(Site(s), regions[s * regions.Length / sites] + "-Site" + s.ToString("00", CultureInfo.InvariantCulture), n => n.Status(TopologyHealthStatus.Healthy).Subtitle(count.ToString(CultureInfo.InvariantCulture) + " domain controllers"));
        }
        var serial = new int[domains.Length];
        for (var c = 0; c < controllers; c++) {
            var status = c % 41 == 9 ? TopologyHealthStatus.Critical : c % 31 == 4 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
            var domain = domains[domainOf[c]].Item1;
            chart.Node(Controller(c), domain + "-DC" + (++serial[domainOf[c]]).ToString("000", CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(status).GroupId(Site(siteOf[c])).Subtitle(domain.ToLowerInvariant() + ".contoso.example").Width(108).Height(40).Symbol("DC"));
        }
        var edge = 0;
        for (var d = 0; d < domains.Length; d++) {
            var members = Enumerable.Range(0, controllers).Where(c => domainOf[c] == d).ToArray();
            for (var i = 0; i < members.Length; i++) {
                var a = members[i]; var b = members[(i + 1) % members.Length];
                var status = edge % 23 == 4 ? TopologyHealthStatus.Critical : edge % 17 == 9 ? TopologyHealthStatus.Warning : TopologyHealthStatus.Healthy;
                chart.Edge("replication-" + (edge++).ToString(CultureInfo.InvariantCulture), Controller(a), Controller(b), n => n.Kind(TopologyEdgeKind.Replication).Status(status).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
            }
        }
        return chart;
    }

    private static TopologyChart Create(string id, string title, double height) => new TopologyChart().Id("directory-scale-" + id).Title(title)
        .Viewport(new TopologyViewport(ReportWidth, height, 24)).LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight);

    private static double Height(double baseHeight, int items, double minimum, double maximum) =>
        Math.Max(minimum, Math.Min(maximum, baseHeight + Math.Ceiling(Math.Sqrt(items)) * 90));

    private static string Site(int index) => "site-" + index.ToString(CultureInfo.InvariantCulture);
    private static string Controller(int index) => "dc-" + index.ToString(CultureInfo.InvariantCulture);
}
