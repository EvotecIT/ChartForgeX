using ChartForgeX.Themes;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;

internal static class TopologyExamples {
    public static void Write(string output) {
        var target = Path.Combine(output, "topology-demo");
        Directory.CreateDirectory(target);
        WriteAll(target);
        CopyGeneratedArtifactsToRoot(target, output);
    }

    private static void CopyGeneratedArtifactsToRoot(string source, string output) {
        foreach (var file in Directory.EnumerateFiles(source, "*.*", SearchOption.TopDirectoryOnly)) {
            var fileName = Path.GetFileName(file);
            var extension = Path.GetExtension(file);
            if (extension is not ".html" and not ".svg" and not ".png" and not ".gif" and not ".apng" and not ".txt") continue;
            var targetName = string.Equals(fileName, "index.html", StringComparison.OrdinalIgnoreCase) ? "topology-demo.html" : fileName;
            File.Copy(file, Path.Combine(output, targetName), overwrite: true);
        }
    }

    private static void WriteAll(string target) {
        TopologyTypographyExamples.Write(target);
        AuthoredHandoffExamples.Write(target);
        var iconCatalog = BuildDemoIconCatalog();
        var demos = new[] {
            ("site-topology", BuildSiteTopologyChart()),
            ("replication-mesh", BuildReplicationMeshChart()),
            ("subnets-site-links", BuildSubnetsSiteLinksChart()),
            ("geographic-topology", BuildGeographicTopologyChart()),
            ("dc-connectivity", BuildDcConnectivityChart()),
            ("service-dependency", BuildServiceDependencyChart()),
            ("icon-palette", iconCatalog.ToPaletteChart(new TopologyIconPaletteOptions {
                Title = "Topology Icon Palette",
                Subtitle = "Built-in stencil models plus sample artwork-backed vendor icons.",
                PacksPerRow = 3,
                ColumnsPerPack = 4
            }))
        };

        foreach (var demo in demos) {
            var options = DemoRenderOptions(demo.Item1, iconCatalog);
            demo.Item2.Save(Path.Combine(target, demo.Item1 + ".svg"), options);
            if (options?.Html.Interactions == true) demo.Item2.SaveInteractiveHtml(Path.Combine(target, demo.Item1 + ".html"), options);
            else demo.Item2.Save(Path.Combine(target, demo.Item1 + ".html"), options);
            demo.Item2.Save(Path.Combine(target, demo.Item1 + ".png"), options);
        }

        AdvancedTopologyExample.Write(target);

        WriteView(demos[0].Item2, Path.Combine(target, "site-topology-emea-view"), new TopologyView { Id = "emea-view", Title = "Site Topology - EMEA View", Subtitle = "Focused view rendered from the same reusable topology model.", GroupIds = { "EMEA" } });
        WriteView(demos[1].Item2, Path.Combine(target, "replication-mesh-critical-view"), new TopologyView { Id = "critical-view", Title = "Replication Mesh - Critical Paths", Subtitle = "Focused view using explicit node ids and connected critical paths.", NodeIds = { "fra-dc1", "fra-dc2", "sin-dc1", "sin-dc2", "sfo-dc2" } });
        WriteRenderedView(demos[1].Item2, Path.Combine(target, "replication-mesh-dc-view"), new TopologyRenderOptions { IncludeGroups = false, IncludeGroupLabels = false, EdgeLabelMetricKey = "lag", EdgeSecondaryLabelMetricKey = "queue" });
        WriteRenderedView(demos[1].Item2, Path.Combine(target, "replication-mesh-offenders-view"), new TopologyRenderOptions { EdgeLabelMetricKey = "lag", EdgeSecondaryLabelMetricKey = "lastSuccess", HighlightStatuses = { TopologyHealthStatus.Warning, TopologyHealthStatus.Critical } });
        var serviceCompact = TopologyRenderOptions.FromPreset(TopologyViewPreset.Compact);
        serviceCompact.LegendMode = TopologyLegendMode.Auto;
        WriteRenderedView(demos[5].Item2, Path.Combine(target, "service-dependency-compact-view"), serviceCompact);
        WriteRenderedView(demos[5].Item2, Path.Combine(target, "service-dependency-api-neighbors-view"), new TopologyRenderOptions {
            View = TopologyView.AroundNode("api", 1),
            LegendMode = TopologyLegendMode.Auto
        });
        WriteRenderedView(demos[5].Item2, Path.Combine(target, "service-dependency-critical-dependencies-view"), new TopologyRenderOptions {
            View = new TopologyView {
                Id = "critical-dependencies",
                Title = "Service Dependency - Critical Dependencies",
                Subtitle = "Filtered view using generic edge kind and health selectors.",
                EdgeKinds = { TopologyEdgeKind.Dependency },
                HealthStatuses = { TopologyHealthStatus.Critical }
            },
            LegendMode = TopologyLegendMode.Auto
        });

        TopologyVisualExamples.Write(target);
        File.WriteAllText(Path.Combine(target, "icon-stencil-browser.html"), iconCatalog.ToStencilBrowserHtmlPage(new TopologyIconStencilBrowserOptions {
            Title = "Topology Stencil Browser",
            Subtitle = "Search and choose built-in, directory, cloud, people, and sample vendor icons from one reusable catalog.",
            PacksPerRow = 3,
            ColumnsPerPack = 4
        }), Encoding.UTF8);
        File.WriteAllText(Path.Combine(target, "index.html"), ExampleTypography.EmbedInHost(BuildIndex(demos, iconCatalog)), Encoding.UTF8);
    }

    private static TopologyRenderOptions? DemoRenderOptions(string name, TopologyIconCatalog iconCatalog) {
        if (name == "service-dependency") return new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto };
        if (name == "icon-palette") {
            return new TopologyRenderOptions { IconCatalog = iconCatalog, IncludeLegend = false, Html = { Interactions = true } };
        }

        return null;
    }

    private static TopologyIconCatalog BuildDemoIconCatalog() {
        return TopologyIconCatalog.Default()
            .Pack(new TopologyIconPack("azure-example", "Azure Example Icons", vendor: "Microsoft", version: "sample")
                .Metadata("licensing", "Sample artwork; hosts can replace these with approved official vendor assets.")
                .Tags("azure", "cloud", "vendor", "sample")
                .Icon(new TopologyIconDefinition("azure-example", "data-factory", "Data Factory", TopologyNodeKind.Process, TopologyIconShape.Application) {
                    Symbol = "ADF",
                    Color = ChartColor.FromHex("#0078D4"),
                    Category = "Azure",
                    DisplayMode = TopologyNodeDisplayMode.Tile,
                    Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"7\" y=\"10\" width=\"13\" height=\"28\" rx=\"2\" fill=\"#0078D4\"/><rect x=\"28\" y=\"6\" width=\"13\" height=\"32\" rx=\"2\" fill=\"#50E6FF\"/><path d=\"M20 17 H28 M20 31 H28\" stroke=\"#243A5E\" stroke-width=\"3\" stroke-linecap=\"round\"/><circle cx=\"13.5\" cy=\"17\" r=\"2.6\" fill=\"#FFFFFF\"/><circle cx=\"34.5\" cy=\"17\" r=\"2.6\" fill=\"#FFFFFF\"/><circle cx=\"34.5\" cy=\"29\" r=\"2.6\" fill=\"#FFFFFF\"/>", "0 0 48 48")
                }.Tags("data-factory", "pipeline", "etl"))
                .Icon(new TopologyIconDefinition("azure-example", "key-vault", "Key Vault", TopologyNodeKind.Certificate, TopologyIconShape.Certificate) {
                    Symbol = "KV",
                    Color = ChartColor.FromHex("#0078D4"),
                    Category = "Security",
                    DisplayMode = TopologyNodeDisplayMode.Tile,
                    Artwork = TopologyIconArtwork.InlineSvg("<circle cx=\"24\" cy=\"16\" r=\"9\" fill=\"#50E6FF\"/><rect x=\"13\" y=\"21\" width=\"22\" height=\"18\" rx=\"3\" fill=\"#0078D4\"/><path d=\"M20 21 v-5 a4 4 0 0 1 8 0 v5\" fill=\"none\" stroke=\"#243A5E\" stroke-width=\"3\" stroke-linecap=\"round\"/><circle cx=\"24\" cy=\"30\" r=\"3\" fill=\"#FFFFFF\"/><path d=\"M24 33 v4\" stroke=\"#FFFFFF\" stroke-width=\"2.5\" stroke-linecap=\"round\"/>", "0 0 48 48")
                }.Tags("key-vault", "secret", "certificate"))
                .Icon(new TopologyIconDefinition("azure-example", "resource-group", "Resource Group", TopologyNodeKind.Group, TopologyIconShape.Network) {
                    Symbol = "RG",
                    Color = ChartColor.FromHex("#0078D4"),
                    Category = "Azure",
                    DisplayMode = TopologyNodeDisplayMode.Tile,
                    Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"7\" y=\"8\" width=\"13\" height=\"13\" rx=\"2\" fill=\"#0078D4\"/><rect x=\"28\" y=\"8\" width=\"13\" height=\"13\" rx=\"2\" fill=\"#50E6FF\"/><rect x=\"17\" y=\"27\" width=\"14\" height=\"13\" rx=\"2\" fill=\"#7FBA00\"/><path d=\"M20 14.5 H28 M24 21 V27\" stroke=\"#243A5E\" stroke-width=\"2.6\" stroke-linecap=\"round\"/>", "0 0 48 48")
                }.Tags("resource-group", "group", "azure")));
    }

    private static void WriteView(TopologyChart chart, string pathWithoutExtension, TopologyView view) {
        var options = new TopologyRenderOptions { View = view };
        WriteRenderedView(chart, pathWithoutExtension, options);
    }

    private static void WriteRenderedView(TopologyChart chart, string pathWithoutExtension, TopologyRenderOptions options) {
        chart.Save(pathWithoutExtension + ".svg", options);
        chart.Save(pathWithoutExtension + ".html", options);
        chart.Save(pathWithoutExtension + ".png", options);
    }

    private static string BuildIndex((string Name, TopologyChart Chart)[] demos, TopologyIconCatalog iconCatalog) {
        var sb = new StringBuilder();
        sb.AppendLine("<!doctype html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"utf-8\">");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.AppendLine("<title>ChartForgeX Topology Demos</title>");
        sb.AppendLine("<style>:root{--bg:#f8fafc;--panel:#fff;--line:#dbe3ef;--text:#0f172a;--muted:#475569;--accent:#2563eb}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);padding:24px}h1{max-width:1240px;margin:0 auto 8px;font-size:26px;line-height:1.12}.lead{max-width:1240px;margin:0 auto 20px;color:var(--muted);font-size:14px}.demo{margin:0 auto 24px;max-width:1240px;background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:16px;box-shadow:0 12px 28px rgba(15,23,42,.06)}.demo h2{font-size:16px;margin:0 0 12px}.demo p{margin:0 0 12px;color:var(--muted);font-size:13px;line-height:1.42}.demo svg{width:100%;height:auto;display:block}.links{display:flex;flex-wrap:wrap;gap:8px;margin:12px 0 0}.links a{color:var(--accent);text-decoration:none;font-size:12px;font-weight:800;border:1px solid rgba(37,99,235,.28);border-radius:6px;padding:7px 9px}.links a:hover{background:#eff6ff}.featured{padding:0;overflow:hidden}.featured-head{padding:16px;border-bottom:1px solid var(--line)}.featured-frame{width:100%;height:min(78vh,820px);border:0;display:block;background:white}@media(max-width:720px){body{padding:16px}.featured-frame{height:640px}}</style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<h1>ChartForgeX Topology Demos</h1>");
        sb.AppendLine("<p class=\"lead\">Topology examples live separately from the regular chart gallery because they exercise richer diagram layouts, host metadata, views, and optional HTML interaction.</p>");
        sb.AppendLine("<section class=\"demo featured\" aria-label=\"Featured topology interaction demo\"><div class=\"featured-head\"><h2>Scenario Route Explorer</h2><p>Interactive replication topology with scenario switching, ordered route steps, scoped URL state, and host-ready events.</p><div class=\"links\"><a href=\"visual-replication-mesh-explorer.html\">Open demo</a><a href=\"visual-replication-mesh-explorer.html?scenario=client-request-europe\">Europe request</a><a href=\"visual-replication-mesh-explorer.html?scenario=apac-failover\">APAC failover</a><a href=\"visual-replication-mesh-explorer.html?scenario=client-request-europe&amp;scenarioStep=4\">Europe step 4</a></div></div><iframe class=\"featured-frame\" loading=\"lazy\" src=\"visual-replication-mesh-explorer.html\" title=\"Replication Mesh Explorer interactive scenario demo\"></iframe></section>");
        sb.AppendLine("<nav class=\"demo\" aria-label=\"Topology extras\"><h2>Topology extras</h2><p>Use the stencil browser and visual coverage gallery for topology breadth checks.</p><div class=\"links\"><a href=\"icon-stencil-browser.html\">Open stencil browser</a><a href=\"visual-coverage.html\">Open visual coverage gallery</a></div></nav>");
        foreach (var demo in demos) {
            sb.AppendLine("<section class=\"demo\">");
            sb.AppendLine("<h2>" + Escape(demo.Chart.Title ?? demo.Name) + "</h2>");
            var options = DemoRenderOptions(demo.Name, iconCatalog);
            sb.AppendLine(demo.Chart.ToSvg(options));
            sb.AppendLine("</section>");
        }

        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }

    private static TopologyChart BuildSiteTopologyChart() {
        return new TopologyChart()
            .Id("site-topology")
            .Title("Site Topology")
            .Subtitle("Sample regional site topology with hubs, branches, bridgeheads, and site-link health.")
            .Viewport(new TopologyViewport(1200, 680, 28))
            .Theme(VisualTheme.Graphite())
            .Legend(TopologyLegend.Default()
                .NodeKind("Hub site", TopologyNodeKind.Hub, symbol: "H")
                .NodeKind("Branch site", TopologyNodeKind.Branch, symbol: "B")
                .NodeKind("Bridgehead", TopologyNodeKind.Server, symbol: "BH")
                .EdgeKind("Site link", TopologyEdgeKind.Link))
            .Group("AMER", "AMER", 60, 110, 310, 330, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Href("/topology/regions/amer").Tooltip("AMER topology group"))
            .Group("EMEA", "EMEA", 435, 110, 330, 330, n => n.Status(TopologyHealthStatus.Warning).Subtitle("56 sites").Href("/topology/regions/emea").Tooltip("EMEA topology group"))
            .Group("APAC", "APAC", 835, 110, 310, 330, n => n.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Href("/topology/regions/apac").Tooltip("APAC topology group"))
            .Node("amer-hub", "AMER Hub", 160, 170, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("Hub site").Width(128).Height(62).Href("/topology/sites/amer-hub").Tooltip("AMER Hub (Healthy)"))
            .Node("nva-east", "NVA East", 95, 275, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("Branch").Width(128).Height(62).Href("/topology/sites/nva-east"))
            .Node("chi-dc", "CHI DC", 230, 275, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("AMER").Subtitle("Bridgehead").Width(128).Height(62).Symbol("BH").Href("/topology/sites/chi-dc"))
            .Node("lon-hub", "EMEA Hub", 540, 170, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("Hub site").Width(128).Height(62).Href("/topology/sites/lon-hub"))
            .Node("eu-west", "EU West", 465, 275, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("Branch").Width(128).Height(62).Href("/topology/sites/eu-west"))
            .Node("tr-branch", "TR Branch", 615, 275, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("High latency").Width(128).Height(62).Href("/topology/sites/tr-branch"))
            .Node("apac-hub", "APAC Hub", 930, 170, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("Hub site").Width(128).Height(62).Href("/topology/sites/apac-hub"))
            .Node("anz", "ANZ", 875, 275, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Critical").Width(128).Height(62).Href("/topology/sites/anz"))
            .Node("in-india", "IN India", 1010, 275, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Unknown).GroupId("APAC").Subtitle("Unknown").Width(128).Height(62).Href("/topology/sites/in-india"))
            .Node("bh-1", "Bridgehead DC 1", 415, 510, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Healthy").Width(128).Height(62).Symbol("BH").Href("/topology/bridgeheads/bh-1"))
            .Node("bh-2", "Bridgehead DC 2", 650, 510, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Subtitle("Degraded").Width(128).Height(62).Symbol("BH").Href("/topology/bridgeheads/bh-2"))
            .Edge("amer-emea", "amer-hub", "lon-hub", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).Href("/topology/links/amer-emea"))
            .Edge("emea-apac", "lon-hub", "apac-hub", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).Href("/topology/links/emea-apac"))
            .Edge("apac-anz", "apac-hub", "anz", "142 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).Href("/topology/links/apac-anz"))
            .Edge("amer-bh", "nva-east", "bh-1", "32 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("bridgehead").Href("/topology/links/amer-bh"))
            .Edge("bh-path", "bh-1", "bh-2", "68 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("queue 44").Href("/topology/links/bh-path"));
    }

    private static TopologyChart BuildReplicationMeshChart() {
        var chart = new TopologyChart()
            .Id("replication-mesh")
            .Title("Replication Mesh")
            .Subtitle("Sample deterministic replication paths with lag, queue, and last-success labels.")
            .Viewport(new TopologyViewport(1200, 680, 28))
            .Legend(TopologyLegend.Default().NodeKind("Domain controller", TopologyNodeKind.Server, symbol: "DC").EdgeKind("Replication", TopologyEdgeKind.Replication))
            .Group("HQ-NYC", "HQ-NYC", 55, 120, 205, 135, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs").Href("/replication/sites/hq-nyc"))
            .Group("LON-LON", "LON-LON", 350, 120, 205, 135, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs").Href("/replication/sites/lon-lon"))
            .Group("FRA-FRA", "FRA-FRA", 645, 120, 205, 135, n => n.Status(TopologyHealthStatus.Warning).Subtitle("2 DCs").Href("/replication/sites/fra-fra"))
            .Group("SFO-SFO", "SFO-SFO", 180, 410, 225, 135, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("2 DCs").Href("/replication/sites/sfo-sfo"))
            .Group("SIN-SIN", "SIN-SIN", 650, 410, 225, 135, n => n.Status(TopologyHealthStatus.Critical).Subtitle("2 DCs").Href("/replication/sites/sin-sin"))
            .Node("nyc-dc1", "NYC-DC1", 83, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("HQ-NYC").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/nyc-dc1"))
            .Node("nyc-dc2", "NYC-DC2", 171, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("HQ-NYC").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/nyc-dc2"))
            .Node("lon-dc1", "LON-DC1", 378, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("LON-LON").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/lon-dc1"))
            .Node("lon-dc2", "LON-DC2", 466, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("LON-LON").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/lon-dc2"))
            .Node("fra-dc1", "FRA-DC1", 673, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("FRA-FRA").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/fra-dc1"))
            .Node("fra-dc2", "FRA-DC2", 761, 178, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("FRA-FRA").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/fra-dc2"))
            .Node("sfo-dc1", "SFO-DC1", 215, 468, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SFO-SFO").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/sfo-dc1"))
            .Node("sfo-dc2", "SFO-DC2", 303, 468, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SFO-SFO").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/sfo-dc2"))
            .Node("sin-dc1", "SIN-DC1", 685, 468, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SIN-SIN").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/sin-dc1"))
            .Node("sin-dc2", "SIN-DC2", 773, 468, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("SIN-SIN").Subtitle("DC").Width(128).Height(62).Symbol("DC").Href("/replication/nodes/sin-dc2"))
            .Edge("nyc-lon", "nyc-dc1", "lon-dc1", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:312; 12m ago").Href("/replication/paths/nyc-lon"))
            .Edge("lon-fra", "lon-dc2", "fra-dc1", "156 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:842; 3m ago").Href("/replication/paths/lon-fra"))
            .Edge("fra-sin", "fra-dc2", "sin-dc1", "238 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:1124; 2m ago").Href("/replication/paths/fra-sin"))
            .Edge("sfo-sin", "sfo-dc2", "sin-dc1", "214 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:1552; 1m ago").Href("/replication/paths/sfo-sin"))
            .Edge("lon-sfo", "lon-dc1", "sfo-dc1", "118 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("Q:301; 10m ago").Href("/replication/paths/lon-sfo"));
        AddReplicationMetrics(chart);
        chart
            .UpdateEdge("nyc-lon", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("lon-fra", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("fra-sin", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("fra-sin", edge => edge.RouteLane(24))
            .UpdateEdge("sfo-sin", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("lon-sfo", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("lon-sfo", edge => edge.RouteLane(-24));
        foreach (var node in chart.Nodes.Where(node => node.Kind == TopologyNodeKind.Server)) {
            node.DisplayMode = TopologyNodeDisplayMode.Icon;
            node.Badge = node.Id.EndsWith("dc1", StringComparison.Ordinal) ? "1" : "2";
        }

        return chart;
    }

    private static TopologyChart BuildSubnetsSiteLinksChart() {
        return new TopologyChart()
            .Id("subnets-site-links")
            .Title("Subnets and Site Links")
            .Subtitle("Sample mapping of sites, subnet groups, bridgeheads, costs, transport, and mapping issues.")
            .Viewport(new TopologyViewport(1200, 680, 28))
            .Legend(TopologyLegend.Default().NodeKind("Subnet", TopologyNodeKind.NetworkSegment, symbol: "NET").NodeKind("Subnet group", TopologyNodeKind.Network, symbol: "NW").EdgeKind("Subnet mapping", TopologyEdgeKind.Mapping))
            .Group("AMER", "AMER", 55, 120, 315, 335, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Href("/subnets/regions/amer"))
            .Group("EMEA", "EMEA", 435, 120, 315, 335, n => n.Status(TopologyHealthStatus.Warning).Subtitle("56 sites").Href("/subnets/regions/emea"))
            .Group("APAC", "APAC", 815, 120, 315, 335, n => n.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Href("/subnets/regions/apac"))
            .Node("amer-hub", "AMER Hub", 145, 175, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("10.0.0.0/16").Width(128).Height(62).Href("/subnets/sites/amer-hub"))
            .Node("na-west", "NA-West", 90, 290, n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Subtitle("10.1.0.0/24").Width(128).Height(62).Href("/subnets/10.1.0.0-24"))
            .Node("emea-hub", "EMEA Hub", 525, 175, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Subtitle("10.10.0.0/16").Width(128).Height(62).Href("/subnets/sites/emea-hub"))
            .Node("eu-east", "EU East", 605, 290, n => n.Kind(TopologyNodeKind.Network).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Subtitle("10.10.3.0/24").Width(128).Height(62).Href("/subnets/10.10.3.0-24"))
            .Node("apac-hub", "APAC Hub", 905, 175, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Subtitle("10.20.0.0/16").Width(128).Height(62).Href("/subnets/sites/apac-hub"))
            .Node("anz-subnet", "10.20.2.0/24", 855, 290, n => n.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Critical).GroupId("APAC").Subtitle("Overlapping").Width(128).Height(62).Href("/subnets/10.20.2.0-24"))
            .Node("orphan", "172.31.50.0/24", 515, 520, n => n.Kind(TopologyNodeKind.NetworkSegment).Status(TopologyHealthStatus.Warning).Subtitle("Orphaned").Width(128).Height(62).Href("/subnets/172.31.50.0-24"))
            .Node("bridgehead", "Bridgehead DC", 745, 520, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("172.16.0.0/16").Width(128).Height(62).Symbol("BH").Href("/subnets/bridgeheads/1"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "MPLS $1.20", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("24 ms").Href("/subnets/links/amer-emea"))
            .Edge("emea-apac", "emea-hub", "apac-hub", "MPLS $1.35", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("82 ms").Href("/subnets/links/emea-apac"))
            .Edge("apac-anz", "apac-hub", "anz-subnet", "MPLS $1.10", n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("62 ms").Href("/subnets/links/apac-anz"))
            .Edge("orphan-bh", "orphan", "bridgehead", "unmapped", n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("needs owner").Href("/subnets/issues/orphan-bh"))
            .UpdateEdge("amer-emea", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("apac-anz", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("apac-anz", edge => edge.RouteLane(18));
    }

    private static TopologyChart BuildGeographicTopologyChart() {
        var chart = new TopologyChart()
            .Id("geographic-topology")
            .Title("Geographic Topology")
            .Subtitle("Abstract region placement with clustered child sites and WAN latency labels.")
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Viewport(new TopologyViewport(1200, 680, 28))
            .Legend(TopologyLegend.Default().NodeKind("Region", TopologyNodeKind.Location, symbol: "R").EdgeKind("Connectivity", TopologyEdgeKind.Connectivity))
            .Node("amer", "AMER", 180, 270, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Width(128).Height(62).Href("/geo/regions/amer"))
            .Node("emea", "EMEA", 520, 210, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy).Subtitle("56 sites").Width(128).Height(62).Href("/geo/regions/emea"))
            .Node("apac", "APAC", 860, 330, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Width(128).Height(62).Href("/geo/regions/apac"))
            .Node("nva", "NVA East", 120, 410, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Subtitle("Healthy").Width(128).Height(62).Href("/geo/sites/nva"))
            .Node("chi", "CHI DC", 250, 415, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Subtitle("Warning").Width(128).Height(62).Symbol("DC").Href("/geo/sites/chi"))
            .Node("uk", "UK DC", 490, 360, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Healthy").Width(128).Height(62).Symbol("DC").Href("/geo/sites/uk"))
            .Node("de", "DE Branch", 625, 355, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).Subtitle("Warning").Width(128).Height(62).Href("/geo/sites/de"))
            .Node("sg", "SG DC", 815, 485, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("Healthy").Width(128).Height(62).Symbol("DC").Href("/geo/sites/sg"))
            .Node("anz", "ANZ", 960, 485, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).Subtitle("Down").Width(128).Height(62).Href("/geo/sites/anz"))
            .Edge("amer-emea", "amer", "emea", "68 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("WAN").Href("/geo/links/amer-emea"))
            .Edge("emea-apac", "emea", "apac", "92 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("WAN").Href("/geo/links/emea-apac"))
            .Edge("amer-apac", "amer", "apac", "142 ms", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("backup").Href("/geo/links/amer-apac"))
            .Edge("amer-nva", "amer", "nva", "local", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Routing(TopologyEdgeRouting.Curved).Href("/geo/links/amer-nva"))
            .Edge("apac-anz", "apac", "anz", "down", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Routing(TopologyEdgeRouting.Curved).Href("/geo/links/apac-anz"))
            .UpdateNode("amer", n => n.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("emea", n => n.Longitude(12.4964).Latitude(41.9028))
            .UpdateNode("apac", n => n.Longitude(105).Latitude(18))
            .UpdateNode("nva", n => n.Longitude(-74.006).Latitude(40.7128))
            .UpdateNode("chi", n => n.Longitude(-87.6298).Latitude(41.8781))
            .UpdateNode("uk", n => n.Longitude(-0.1276).Latitude(51.5072))
            .UpdateNode("de", n => n.Longitude(8.6821).Latitude(50.1109))
            .UpdateNode("sg", n => n.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("anz", n => n.Longitude(151.2093).Latitude(-33.8688));
        foreach (var node in chart.Nodes.Where(node => node.Kind is TopologyNodeKind.Branch or TopologyNodeKind.Server)) {
            node.DisplayMode = TopologyNodeDisplayMode.Dot;
            node.Badge = node.Symbol ?? node.Label.Split(' ')[0];
        }

        return chart;
    }

    private static TopologyChart BuildDcConnectivityChart() {
        return new TopologyChart()
            .Id("dc-connectivity")
            .Title("Domain Controller Connectivity")
            .Subtitle("Sample selected-domain-controller connectivity, connection objects, and service health.")
            .LayoutMode(TopologyLayoutMode.HubAndSpoke)
            .Viewport(new TopologyViewport(1200, 620, 28))
            .Legend(TopologyLegend.Default()
                .NodeKind("Domain controller", TopologyNodeKind.Server, symbol: "DC")
                .NodeKind("Global catalog", TopologyNodeKind.Server, symbol: "GC")
                .NodeKind("RODC", TopologyNodeKind.Server, symbol: "RO")
                .EdgeKind("Connection object", TopologyEdgeKind.Connectivity)
                .EdgeKind("Authentication path", TopologyEdgeKind.AuthenticationPath))
            .Group("selected", "Selected DC", 455, 160, 290, 250, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("NA-DC01").Href("/directory/dcs/na-dc01"))
            .Group("partners", "Connection Partners", 70, 120, 1060, 330, n => n.Status(TopologyHealthStatus.Warning).Subtitle("Inbound and outbound"))
            .Node("na-dc01", "NA-DC01", 540, 250, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("selected").Subtitle("PDC, RID").Width(136).Symbol("GC").Href("/directory/dcs/na-dc01"))
            .Node("na-dc02", "NA-DC02", 150, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("partners").Subtitle("Inbound").Symbol("DC").Href("/directory/dcs/na-dc02"))
            .Node("na-rodc01", "NA-RODC01", 150, 270, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Unknown).GroupId("partners").Subtitle("Branch").Symbol("RO").Href("/directory/dcs/na-rodc01"))
            .Node("eu-dc01", "EU-DC01", 905, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("partners").Subtitle("Schema Master").Symbol("GC").Href("/directory/dcs/eu-dc01"))
            .Node("ap-dc01", "AP-DC01", 905, 270, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("partners").Subtitle("High lag").Symbol("DC").Href("/directory/dcs/ap-dc01"))
            .Node("na-dc04", "NA-DC04", 560, 395, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("partners").Subtitle("LDAP down").Symbol("DC").Href("/directory/dcs/na-dc04"))
            .Edge("na-dc02-na-dc01", "na-dc02", "na-dc01", "LDAP OK", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Kerberos OK").Href("/directory/connections/na-dc02-na-dc01"))
            .Edge("na-rodc01-na-dc01", "na-rodc01", "na-dc01", "RODC", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("No recent bind").Href("/directory/connections/na-rodc01-na-dc01"))
            .Edge("na-dc01-eu-dc01", "na-dc01", "eu-dc01", "72 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("RPC").Href("/directory/connections/na-dc01-eu-dc01"))
            .Edge("na-dc01-ap-dc01", "na-dc01", "ap-dc01", "168 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Queue 18").Href("/directory/connections/na-dc01-ap-dc01"))
            .Edge("na-dc01-na-dc04", "na-dc01", "na-dc04", "LDAP fail", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("DNS OK").Href("/directory/connections/na-dc01-na-dc04"));
    }

    private static void AddReplicationMetrics(TopologyChart chart) {
        AddMetrics(chart, "nyc-lon", "105 ms", "Q:312", "12m ago", "15m + 2m", "7 / 7");
        AddMetrics(chart, "lon-fra", "156 ms", "Q:842", "3m ago", "15m + 5m", "7 / 7");
        AddMetrics(chart, "fra-sin", "238 ms", "Q:1124", "2m ago", "15m + 10m", "6 / 7");
        AddMetrics(chart, "sfo-sin", "214 ms", "Q:1552", "1m ago", "15m + 10m", "6 / 7");
        AddMetrics(chart, "lon-sfo", "118 ms", "Q:301", "10m ago", "15m + 5m", "7 / 7");
    }

    private static void AddMetrics(TopologyChart chart, string edgeId, string lag, string queue, string lastSuccess, string schedule, string namingContexts) {
        var edge = chart.Edges.First(edge => edge.Id == edgeId);
        edge.Metrics["lag"] = lag;
        edge.Metrics["queue"] = queue;
        edge.Metrics["lastSuccess"] = lastSuccess;
        edge.Metrics["schedule"] = schedule;
        edge.Metrics["namingContexts"] = namingContexts;
    }

    private static TopologyChart BuildServiceDependencyChart() {
        return new TopologyChart()
            .Id("service-dependency")
            .Title("Service Dependency")
            .Subtitle("Generic service, database, queue, and team ownership topology using product-neutral node kinds.")
            .LayoutMode(TopologyLayoutMode.Layered)
            .Viewport(new TopologyViewport(1200, 640, 28))
            .Legend((TopologyLegend?)null)
            .Group("edge", "Edge Tier", 55, 120, 250, 300, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("Gateways"))
            .Group("app", "Application Tier", 365, 120, 310, 300, n => n.Status(TopologyHealthStatus.Warning).Subtitle("Services"))
            .Group("data", "Data Tier", 735, 120, 330, 300, n => n.Status(TopologyHealthStatus.Critical).Subtitle("Stores"))
            .Node("gateway", "Public Gateway", 110, 190, n => n.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Healthy).GroupId("edge").Subtitle("TLS 1.3").Symbol("GW").Href("/services/gateway"))
            .Node("api", "Orders API", 430, 160, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("app").Subtitle("API").Symbol("API").Href("/services/orders-api"))
            .Node("worker", "Billing Worker", 430, 285, n => n.Kind(TopologyNodeKind.Process).Status(TopologyHealthStatus.Warning).GroupId("app").Subtitle("Queue lag").Symbol("JOB").Href("/services/billing-worker"))
            .Node("queue", "Orders Queue", 775, 145, n => n.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Warning).GroupId("data").Subtitle("1,284 pending").Symbol("Q").Href("/services/orders-queue"))
            .Node("sql", "Orders SQL", 820, 285, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Critical).GroupId("data").Subtitle("P95 412 ms").Symbol("SQL").Href("/services/orders-sql"))
            .Node("team", "Payments Team", 500, 500, n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).Subtitle("Owner").Symbol("TM").Href("/teams/payments"))
            .Edge("gateway-api", "gateway", "api", "18 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("HTTPS").Href("/service-map/gateway-api"))
            .Edge("api-queue", "api", "queue", "34 ms", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("publish").Href("/service-map/api-queue"))
            .Edge("worker-queue", "worker", "queue", "lag 9m", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("consume").Href("/service-map/worker-queue"))
            .Edge("worker-sql", "worker", "sql", "412 ms", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("P95").Href("/service-map/worker-sql"))
            .Edge("team-api", "team", "api", "owns", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved).Href("/service-map/team-api"))
            .Edge("team-worker", "team", "worker", "owns", n => n.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved).Href("/service-map/team-worker"));
    }

    private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
