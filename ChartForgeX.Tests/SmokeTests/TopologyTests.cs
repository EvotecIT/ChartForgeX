using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyRendersDemoSvg() {
        var svg = CreateSampleTopologyChart().ToSvg();
        Assert(!string.IsNullOrWhiteSpace(svg), "Topology SVG output should not be empty.");
        Assert(svg.Contains("<svg", StringComparison.Ordinal), "Topology renderer should emit complete SVG.");
        Assert(svg.Contains("data-cfx-role=\"topology\"", StringComparison.Ordinal), "Topology SVG should expose a topology role.");
        Assert(svg.Contains("AMER Hub", StringComparison.Ordinal), "Topology SVG should contain expected node labels.");
        Assert(svg.Contains("24 ms", StringComparison.Ordinal), "Topology SVG should contain expected edge labels.");
        Assert(svg.Contains("AMER", StringComparison.Ordinal), "Topology SVG should contain expected group labels.");
        Assert(svg.Contains("href=\"/topology/sites/amer-hub\"", StringComparison.Ordinal), "Topology SVG should emit safe href links.");
        Assert(svg.Contains("<title>AMER Hub (Healthy)</title>", StringComparison.Ordinal), "Topology SVG should emit native SVG tooltips.");
        Assert(svg.Contains("data-node-kind=\"Hub\"", StringComparison.Ordinal), "Topology SVG should expose generic node kinds.");
        Assert(svg.Contains("data-cfx-status=\"Critical\"", StringComparison.Ordinal), "Topology SVG should expose health status metadata.");
        Assert(svg.Contains("data-cfx-role=\"legend-entry\"", StringComparison.Ordinal), "Topology SVG should render the legend.");
        var png = CreateSampleTopologyChart().ToPng();
        Assert(png.Length > 64 && png[0] == 137 && png[1] == 80 && png[2] == 78 && png[3] == 71, "Topology renderer should emit a valid PNG image.");
    }

    private static void TopologyDefaultLegendIsProductNeutral() {
        var legend = TopologyLegend.Default();
        Assert(legend.Items.Any(item => item.Status == TopologyHealthStatus.Healthy), "Default topology legend should include generic health statuses.");
        Assert(legend.Items.All(item => item.NodeKind == null), "Default topology legend should not hardcode node-kind entries.");
        Assert(legend.Items.All(item => item.EdgeKind == null), "Default topology legend should not hardcode edge-kind entries.");

        legend.NodeKind("API", TopologyNodeKind.Service, symbol: "API").EdgeKind("Dependency", TopologyEdgeKind.Dependency);
        Assert(legend.Items.Any(item => item.NodeKind == TopologyNodeKind.Service && item.Symbol == "API"), "Topology callers should be able to add caller-specific node legend symbols explicitly.");
        Assert(legend.Items.Any(item => item.EdgeKind == TopologyEdgeKind.Dependency), "Topology callers should be able to add caller-specific edge kinds explicitly.");
    }

    private static void TopologyLegendGrowsForDomainSpecificItems() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(420, 500, 20)).Title("Legend rows")
            .Node("one", "One", 40, 80);
        chart.Legend = TopologyLegend.Default()
            .NodeKind("Hub site", TopologyNodeKind.Hub, symbol: "H")
            .NodeKind("Branch site", TopologyNodeKind.Branch, symbol: "B")
            .NodeKind("Bridgehead", TopologyNodeKind.Server, symbol: "BH")
            .EdgeKind("Site link", TopologyEdgeKind.Link);

        var svg = chart.ToSvg();
        Assert(svg.Contains("data-legend-kind=\"node\"", StringComparison.Ordinal), "Topology legend should render explicit node-kind items.");
        Assert(svg.Contains("data-legend-kind=\"edge\"", StringComparison.Ordinal), "Topology legend should render explicit edge-kind items.");
        var legendLabels = TopologyRoleTexts(svg, "legend-label");
        Assert(legendLabels.Length == chart.Legend.Items.Count && legendLabels.Select(element => (string?)element.Attribute("y")).Distinct().Count() > 1,
            "Topology legend should wrap caller-added items into multiple measured rows without dropping their labels.");
        Assert(chart.ToPng().Length > 64, "Topology PNG legend should render caller-added legend items.");
    }

    private static void TopologyNormalizesOverlappingManualContent() {
        var chart = new TopologyChart()
            .Id("overlap-demo")
            .Title("Overlap Demo")
            .Viewport(new TopologyViewport(360, 260, 20))
            .Legend(TopologyLegend.Default().NodeKind("Server", TopologyNodeKind.Server, symbol: "S"))
            .Group("g", "Group", 40, 70, 205, 130, n => n.Status(TopologyHealthStatus.Healthy))
            .Node("a", "NODE-A", 70, 125, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("g").Width(128))
            .Node("b", "NODE-B", 150, 125, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("g").Width(128))
            .Edge("a-b", "a", "b", "12 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy));

        var svg = chart.ToSvg();
        Assert(!svg.Contains("viewBox=\"0 0 360 260\"", StringComparison.Ordinal), "Topology renderer should expand the viewport when the legend would overlap content.");
        Assert(svg.Contains("x=\"194\"", StringComparison.Ordinal), "Topology renderer should deterministically separate overlapping sibling nodes.");
        Assert(svg.Contains("width=\"108\"", StringComparison.Ordinal), "Topology renderer should compact sibling nodes when a cluster cannot fit their requested width.");
    }

    private static void TopologyFitsManualContentIntoViewport() {
        var chart = new TopologyChart()
            .Id("fit-demo")
            .Title("Fit Demo")
            .Viewport(new TopologyViewport(260, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", -40, 20, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 300, 20, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("left-right", "left", "right", "42 ms", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("viewBox=\"0 0 500 183\"", StringComparison.Ordinal), "Topology renderer should expand the viewport for manual content and its resolved responsive title.");
        var left = TopologySurfaceBounds(svg, "node", "left"); var right = TopologySurfaceBounds(svg, "node", "right");
        Assert(left.X == 20 && left.Y > 20 && left.Width == 120 && left.Height == 64, "Topology renderer should shift negative or title-overlapping manual content into the shared frame content area.");
        Assert(right.X - left.X == 340 && right.Y == left.Y && right.Width == left.Width, "Topology renderer should preserve deterministic spacing while fitting wide manual content.");
        Assert(chart.Nodes[0].X == -40 && chart.Nodes[0].Y == 20, "Convenience export must preserve authored coordinates.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should use the same fitted topology layout.");
    }

    private static void TopologyReservesGroupHeaderSpace() {
        var chart = new TopologyChart()
            .Id("header-safe-demo")
            .Viewport(new TopologyViewport(360, 260, 20))
            .Legend((TopologyLegend?)null)
            .Group("g", "Data Tier", 40, 70, 240, 130, n => n.Status(TopologyHealthStatus.Warning).Subtitle("Storage"))
            .Node("inside", "Orders Queue", 60, 94, n => n.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Warning).GroupId("g").Symbol("Q"));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("data-node-id=\"inside\"", StringComparison.Ordinal), "Topology renderer should keep header-colliding nodes visible.");
        Assert(svg.Contains("y=\"156\"", StringComparison.Ordinal), "Topology normalizer should move nodes out of the group label header band.");
        Assert(svg.Contains("height=\"174\"", StringComparison.Ordinal), "Topology normalizer should expand groups when header avoidance moves nodes downward.");
    }

    private static void TopologyRendersDeterministicLayouts() {
        foreach (var chart in new[] {
            CreateSampleTopologyChart(TopologyLayoutMode.Manual),
            CreateSampleTopologyChart(TopologyLayoutMode.GroupGrid),
            CreateSampleTopologyChart(TopologyLayoutMode.HubAndSpoke),
            CreateSampleTopologyChart(TopologyLayoutMode.Layered),
            CreateSampleTopologyChart(TopologyLayoutMode.Matrix),
            CreateSampleTopologyChart(TopologyLayoutMode.DenseGrouped),
            CreateSampleTopologyChart(TopologyLayoutMode.ForceDirected),
            CreateSampleTopologyChart(TopologyLayoutMode.Geographic)
        }) {
            var svg = chart.ToSvg();
            Assert(svg.Contains("data-cfx-role=\"topology-node\"", StringComparison.Ordinal), "Topology layout should render nodes: " + chart.LayoutMode + ".");
            Assert(svg.Contains("data-cfx-role=\"topology-edge\"", StringComparison.Ordinal), "Topology layout should render edges: " + chart.LayoutMode + ".");
            Assert(svg.Contains("data-cfx-role=\"topology-edge-label\"", StringComparison.Ordinal), "Topology layout should render edge labels: " + chart.LayoutMode + ".");
        }
    }

    private static void TopologyLayeredLayoutsCanFlowLeftToRight() {
        var chart = new TopologyChart()
            .Id("layer-flow")
            .Viewport(new TopologyViewport(600, 320, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Node("namespace", "Tenant", 0, 0, n => n.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Healthy).Symbol("T"))
            .Node("service", "API", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).Symbol("API"))
            .Node("database", "SQL", 0, 0, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Symbol("SQL"))
            .Edge("tenant-api", "namespace", "service", "auth", n => n.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .Edge("api-sql", "service", "database", "queries", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("data-layout-direction=\"LeftToRight\"", StringComparison.Ordinal), "Topology SVG should expose layout direction for host adapters.");
        Assert(TopologyEntity(svg, "node", "namespace").Descendants().Any(), "Layered left-to-right topology should render the first layer.");
        Assert(TopologyEntity(svg, "node", "service").Descendants().Any(), "Layered left-to-right topology should render the middle layer.");
        Assert(TopologyEntity(svg, "node", "database").Descendants().Any(), "Layered left-to-right topology should render the last layer.");
        Assert(svg.Contains("x=\"24\"", StringComparison.Ordinal), "Layered left-to-right topology should start inside the left viewport padding.");
        var document = System.Xml.Linq.XDocument.Parse(svg);
        var outputWidth = double.Parse(document.Root!.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        var right = document.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-node-surface" && element.Name.LocalName == "rect")
            .Max(element => double.Parse(element.Attribute("x")!.Value, CultureInfo.InvariantCulture) + double.Parse(element.Attribute("width")!.Value, CultureInfo.InvariantCulture));
        Assert(outputWidth - right >= chart.Viewport.Padding - 1 && outputWidth - right <= chart.Viewport.Padding * 2,
            "The final layered node should retain right viewport padding when measured edge captions widen the ranks.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Layered left-to-right topology should render as PNG.");
    }

    private static void TopologyDenseGroupedLayoutPacksGroupsAndNodes() {
        var chart = new TopologyChart()
            .Id("dense-grouped")
            .Viewport(new TopologyViewport(760, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("amer", "AMER", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("4 sites").Symbol("region"))
            .Group("emea", "EMEA", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Warning).Subtitle("4 sites").Symbol("region"))
            .Group("apac", "APAC", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Critical).Subtitle("4 sites").Symbol("region"))
            .Node("amer-hub", "AMER Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("amer").Width(92).Height(52))
            .Node("amer-east", "East", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Width(72).Height(46))
            .Node("amer-west", "West", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("amer").Width(72).Height(46))
            .Node("emea-hub", "EMEA Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("emea").Width(92).Height(52))
            .Node("emea-lon", "London", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("emea").Width(72).Height(46))
            .Node("emea-fra", "Frankfurt", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("emea").Width(82).Height(46))
            .Node("apac-hub", "APAC Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("apac").Width(92).Height(52))
            .Node("apac-sin", "Singapore", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("apac").Width(82).Height(46))
            .Node("apac-syd", "Sydney", 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("apac").Width(72).Height(46))
            .Edge("amer-emea", "amer-hub", "emea-hub", "68 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("emea-apac", "emea-hub", "apac-hub", "92 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("amer-emea", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("emea-apac", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile };
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-layout-mode=\"DenseGrouped\"", StringComparison.Ordinal), "Dense grouped topology should expose the layout mode for host adapters.");
        Assert(TopologyEntity(svg, "group", "amer").Descendants().Any(), "Dense grouped topology should render the first group panel.");
        Assert(TopologyEntity(svg, "group", "emea").Descendants().Any(), "Dense grouped topology should render the middle group panel.");
        Assert(TopologyEntity(svg, "group", "apac").Descendants().Any(), "Dense grouped topology should render the final group panel.");
        Assert(svg.Contains("data-group-layout-policy=\"Auto\"", StringComparison.Ordinal), "Dense grouped topology should expose the group layout policy for host adapters.");
        Assert(svg.Contains("data-group-applied-layout-policy=\"HubAndBranch\"", StringComparison.Ordinal), "Dense grouped topology should expose the applied auto-resolved group layout policy.");
        Assert(chart.Groups.All(group => { var bounds = TopologySurfaceBounds(svg, "group", group.Id); return bounds.X > 0 && bounds.Y > 0; }), "Dense grouped layout should move each unset group away from the origin.");
        Assert(svg.Contains("data-route-fallback-reason=\"none\"", StringComparison.Ordinal), "Dense grouped site-link routes should have a clear route in the packed layout.");
        Assert(chart.ToPng(options).Length > 64, "Dense grouped topology should render as PNG.");
    }

    private static void TopologyDenseGroupedLayoutSupportsGroupPolicies() {
        var chart = new TopologyChart()
            .Id("dense-policies")
            .Viewport(new TopologyViewport(760, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("pair", "Pair Rows", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("dots", "Collapsed", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Warning))
            .Group("mesh", "Mini Mesh", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Node("pair-a", "DC-A", 0, 0, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("pair").Width(72).Height(42))
            .Node("pair-b", "DC-B", 0, 0, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("pair").Width(72).Height(42))
            .Node("pair-c", "DC-C", 0, 0, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).GroupId("pair").Width(72).Height(42))
            .Node("pair-d", "DC-D", 0, 0, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).GroupId("pair").Width(72).Height(42))
            .UpdateGroup("pair", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.PairRows))
            .UpdateGroup("dots", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.CollapsedDots))
            .UpdateGroup("mesh", g => g.LayoutPolicy(TopologyGroupLayoutPolicy.MiniMesh));
        for (var i = 0; i < 12; i++) {
            chart.Node("dot-" + i.ToString(CultureInfo.InvariantCulture), "N" + i.ToString(CultureInfo.InvariantCulture), 0, 0, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("dots").Width(54).Height(36));
        }
        for (var i = 0; i < 5; i++) {
            chart.Node("mesh-" + i.ToString(CultureInfo.InvariantCulture), "DC" + i.ToString(CultureInfo.InvariantCulture), 0, 0, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("mesh").Width(54).Height(36));
        }

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile });
        Assert(SvgHasAttributes(svg, "data-group-id=\"pair\" data-group-layout-policy=\"PairRows\" data-group-applied-layout-policy=\"PairRows\""), "Dense grouped layout should expose pair-row group policies.");
        Assert(SvgHasAttributes(svg, "data-group-id=\"dots\" data-group-layout-policy=\"CollapsedDots\" data-group-applied-layout-policy=\"CollapsedDots\""), "Dense grouped layout should expose collapsed-dot group policies.");
        Assert(SvgHasAttributes(svg, "data-group-id=\"mesh\" data-group-layout-policy=\"MiniMesh\" data-group-applied-layout-policy=\"MiniMesh\""), "Dense grouped layout should expose mini-mesh group policies.");
        Assert(SvgHasAttributes(svg, "data-node-id=\"dot-0\" data-node-kind=\"Branch\" data-node-display-mode=\"Dot\""), "Collapsed dense groups should force compact dot nodes.");
        Assert(SvgHasAttributes(svg, "data-node-id=\"mesh-0\" data-node-kind=\"Server\" data-node-display-mode=\"Tile\""), "Mini-mesh dense groups should preserve tile rendering while changing placement.");
        Assert(TopologyHasDot(svg), "Collapsed dense groups should render dot glyphs.");
        Assert(chart.Groups.All(group => { var bounds = TopologySurfaceBounds(svg, "group", group.Id); return bounds.X > 0 && bounds.Y > 0; }), "Dense group policy layout should move each unset group away from the origin.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }).Length > 64, "Dense grouped policies should render as PNG.");
    }

    private static void TopologyDenseGroupedLayoutAssignsInterGroupEdgeDefaults() {
        var chart = new TopologyChart()
            .Id("dense-edge-defaults")
            .Viewport(new TopologyViewport(580, 260, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("left", "Left", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("right", "Right", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Node("left-hub", "Left Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("left").Width(72).Height(42))
            .Node("right-hub", "Right Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("right").Width(72).Height(42))
            .Edge("a-link", "left-hub", "right-hub", "primary", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("b-link", "left-hub", "right-hub", "backup", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile });
        Assert(SvgHasAttributes(svg, "data-source-port=\"Right\" data-target-port=\"Left\" data-route-lane=\"-9\""), "Dense grouped layout should assign outside-facing ports and a negative lane to the first repeated inter-group edge.");
        Assert(SvgHasAttributes(svg, "data-source-port=\"Right\" data-target-port=\"Left\" data-route-lane=\"9\""), "Dense grouped layout should assign outside-facing ports and a positive lane to the second repeated inter-group edge.");
        Assert(SvgHasAttributes(svg, "data-source-group-id=\"left\" data-target-group-id=\"right\""), "Dense grouped SVG edges should expose source and target group ids for host inspectors.");
        Assert(svg.Contains("data-edge-layout-inference=\"source-port target-port route-lane\"", StringComparison.Ordinal), "Dense grouped layout should expose inferred ports and route lanes separately from caller supplied values.");
        Assert(svg.Contains("data-route-candidate-count=\"", StringComparison.Ordinal), "Dense grouped inter-group routes should still expose obstacle-aware diagnostics.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }).Length > 64, "Dense grouped inter-group edge defaults should render as PNG.");

        var explicitChart = new TopologyChart()
            .Id("dense-explicit-edge")
            .Viewport(new TopologyViewport(580, 260, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped)
            .Group("top", "Top", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Group("bottom", "Bottom", 0, 0, 0, 0, n => n.Status(TopologyHealthStatus.Healthy))
            .Node("top-hub", "Top Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("top").Width(72).Height(42))
            .Node("bottom-hub", "Bottom Hub", 0, 0, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("bottom").Width(72).Height(42))
            .Edge("explicit", "top-hub", "bottom-hub", "manual", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("explicit", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("explicit", edge => edge.RouteLane(42));
        var explicitSvg = explicitChart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile });
        Assert(explicitSvg.Contains("data-edge-layout-inference=\"none\"", StringComparison.Ordinal), "Dense grouped layout should not mark caller supplied ports or route lanes as inferred.");
        Assert(SvgHasAttributes(explicitSvg, "data-source-port=\"Bottom\" data-target-port=\"Top\" data-route-lane=\"42\""), "Dense grouped layout should preserve caller supplied inter-group edge ports and lanes.");
    }

    private static void TopologyEscapesTextAndSkipsUnsafeHref() {
        var chart = new TopologyChart {
            Id = "escape-demo",
            Title = "Unsafe <Topology>",
            Viewport = new TopologyViewport { Width = 420, Height = 240, Padding = 20 }
        };
        chart.Nodes.Add(new TopologyNode { Id = "a", Label = "A < B & C", X = 40, Y = 80, Href = "javascript:alert(1)", Tooltip = "Tooltip <unsafe>" });
        chart.Nodes.Add(new TopologyNode { Id = "b", Label = "B", X = 240, Y = 80, Href = "/safe?x=1&y=2" });
        chart.Edges.Add(new TopologyEdge { Id = "a-b", SourceNodeId = "a", TargetNodeId = "b", Label = "5 < 8 & ok", Href = "data:text/html,fail" });

        var svg = chart.ToSvg();
        Assert(svg.Contains("A &lt; B &amp; C", StringComparison.Ordinal), "Topology labels should be XML-escaped.");
        Assert(svg.Contains("5 &lt; 8 &amp; ok", StringComparison.Ordinal), "Topology edge labels should be XML-escaped.");
        Assert(svg.Contains("href=\"/safe?x=1&amp;y=2\"", StringComparison.Ordinal), "Safe topology hrefs should be escaped and emitted.");
        Assert(!svg.Contains("javascript:", StringComparison.OrdinalIgnoreCase), "Unsafe javascript hrefs should not be emitted.");
        Assert(!svg.Contains("data:text/html", StringComparison.OrdinalIgnoreCase), "Unsafe data hrefs should not be emitted.");
    }

    private static void TopologyEmitsSafeCssAndDataHooks() {
        var chart = new TopologyChart()
            .Id("hooks")
            .Viewport(new TopologyViewport(520, 300, 20))
            .Legend((TopologyLegend?)null)
            .Group("tier", "Tier", 30, 70, 420, 160, node => node.Status(TopologyHealthStatus.Healthy).CssClass("tier-primary tier.primary"))
            .Node("api", "API", 70, 130, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("tier").CssClass("is-primary bad\"class"))
            .Node("sql", "SQL", 270, 130, node => node.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).GroupId("tier"))
            .Edge("api-sql", "api", "sql", "42 ms", node => node.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).TertiaryLabel("p95").CssClass("critical:path odd$class"))
            .UpdateGroup("tier", g => g.Symbol("region"))
            .UpdateGroup("tier", g => g.Color(ChartColor.FromHex("#7C3AED")))
            .UpdateNode("sql", n => n.Color(ChartColor.FromHex("#2563EB")))
            .UpdateEdge("api-sql", e => e.LineStyle(TopologyEdgeLineStyle.Dotted))
            .UpdateEdge("api-sql", e => e.Muted());

        chart.Groups[0].Metadata["region/name"] = "EU & US";
        chart.Nodes[0].Metadata["role type"] = "public <api>";
        chart.Nodes[0].Metrics["latency.p95"] = "42 ms";
        chart.Edges[0].Metadata["transport"] = "https";
        chart.Edges[0].Metrics["queue depth"] = "7";

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains(" tier-primary\"", StringComparison.Ordinal), "Topology SVG should emit sanitized caller CSS class hooks.");
        Assert(svg.Contains(" is-primary bad-class", StringComparison.Ordinal), "Topology SVG should sanitize unsafe node CSS class tokens.");
        Assert(svg.Contains(" critical:path odd-class", StringComparison.Ordinal), "Topology SVG should preserve safe CSS namespace separators and sanitize unsafe characters.");
        Assert(svg.Contains("data-group-symbol=\"region\"", StringComparison.Ordinal), "Topology SVG should expose group symbol hooks.");
        Assert(svg.Contains("data-group-color=\"#7C3AED\"", StringComparison.Ordinal), "Topology SVG should expose explicit group accent color hooks.");
        Assert(svg.Contains("data-node-color=\"#2563EB\"", StringComparison.Ordinal), "Topology SVG should expose explicit node accent color hooks.");
        Assert(svg.Contains("data-edge-line-style=\"Dotted\"", StringComparison.Ordinal), "Topology SVG should expose explicit edge line style hooks.");
        Assert(svg.Contains(">p95</text>", StringComparison.Ordinal), "Topology SVG should render tertiary edge labels.");
        Assert(svg.Contains("data-edge-muted=\"true\"", StringComparison.Ordinal), "Topology SVG should expose muted structural edge hooks.");
        Assert(TopologyEntity(svg, "edge", "api-sql").Attribute("class")!.Value.Contains("cfx-topology__edge--muted", StringComparison.Ordinal), "Topology SVG should emit muted edge CSS hooks on the muted relationship.");
        Assert(svg.Contains("data-cfx-meta-region-name=\"EU &amp; US\"", StringComparison.Ordinal), "Topology SVG should emit escaped group metadata attributes.");
        Assert(svg.Contains("data-cfx-meta-role-type=\"public &lt;api&gt;\"", StringComparison.Ordinal), "Topology SVG should emit escaped node metadata attributes.");
        Assert(svg.Contains("data-cfx-metric-latency-p95=\"42 ms\"", StringComparison.Ordinal), "Topology SVG should emit node metric attributes.");
        Assert(svg.Contains("data-cfx-metric-queue-depth=\"7\"", StringComparison.Ordinal), "Topology SVG should emit edge metric attributes.");

        var withoutData = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, IncludeDataAttributes = false });
        Assert(!withoutData.Contains("data-cfx-meta-role-type", StringComparison.Ordinal), "Topology render options should allow metadata attributes to be omitted.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should ignore SVG-only hooks while still rendering.");
    }

    private static void TopologyValidatorReportsActionableErrors() {
        var chart = new TopologyChart {
            Id = "bad",
            Viewport = new TopologyViewport { Width = 400, Height = 240, Padding = 12 }
        };
        chart.Groups.Add(new TopologyGroup { Id = "g", Label = "Group", X = 10, Y = 10, Width = 100, Height = 80 });
        chart.Groups.Add(new TopologyGroup { Id = "g", Label = "Duplicate", X = 130, Y = 10, Width = 100, Height = 80 });
        chart.Nodes.Add(new TopologyNode { Id = "n", Label = "Node", GroupId = "missing", X = 40, Y = 80, Width = 120, Height = 64 });
        chart.Nodes.Add(new TopologyNode { Id = "n", Label = "Duplicate", X = 220, Y = 80, Width = 120, Height = 64 });
        chart.Edges.Add(new TopologyEdge { Id = "e", SourceNodeId = "n", TargetNodeId = "missing", Label = "bad" });
        var result = new TopologyChartValidator().Validate(chart);
        Assert(!result.IsValid, "Invalid topology charts should report validation errors.");
        Assert(result.Errors.Any(error => error.Code == "duplicate-node-id"), "Topology validator should detect duplicate node ids.");
        Assert(result.Errors.Any(error => error.Code == "duplicate-group-id"), "Topology validator should detect duplicate group ids.");
        Assert(result.Errors.Any(error => error.Code == "missing-node-group"), "Topology validator should detect nodes referencing missing groups.");
        Assert(result.Errors.Any(error => error.Code == "missing-edge-target"), "Topology validator should detect edges referencing missing target nodes.");
        AssertThrows<TopologyValidationException>(() => chart.ToSvg(), "Topology renderer should throw a clear validation exception for invalid data.");
        AssertThrows<TopologyValidationException>(() => chart.Motion(TopologyMotionOptions.RoutePulseForEdges("e"), new TopologyRenderOptions()).ToGif(), "Topology GIF export should preserve renderer validation errors for invalid data.");
    }

    private static void TopologyValidatorRejectsInvalidDimensions() {
        var chart = new TopologyChart();
        chart.Groups.Add(new TopologyGroup { Id = "g", Label = "Group" });
        var result = new TopologyChartValidator().Validate(chart);
        Assert(result.Errors.Any(error => error.Code == "group-width"), "Topology validator should reject invalid group dimensions.");
        Assert(result.Errors.Any(error => error.Code == "group-height"), "Topology validator should reject invalid group dimensions.");

        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyViewport { Width = 0 }, "Topology viewport models should reject invalid widths close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart { LayoutMode = (TopologyLayoutMode)999 }, "Topology chart models should reject undefined layout modes close to the caller.");
        AssertThrows<ArgumentNullException>(() => new TopologyChart { Viewport = null! }, "Topology chart models should reject null viewports close to the caller.");
        AssertThrows<ArgumentNullException>(() => new TopologyGroup { Id = null! }, "Topology group models should reject null ids close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyGroup { X = double.NaN }, "Topology group models should reject non-finite coordinates close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyGroup { Width = -1 }, "Topology group models should reject negative dimensions close to the caller while preserving auto-sized zero dimensions.");
        AssertThrows<ArgumentNullException>(() => new TopologyNode { Label = null! }, "Topology node models should reject null labels close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyNode { Kind = (TopologyNodeKind)999 }, "Topology node models should reject undefined kind values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyNode { DisplayMode = (TopologyNodeDisplayMode)999 }, "Topology node models should reject undefined display modes close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyNode { Width = 0 }, "Topology node models should reject non-positive dimensions close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyNode { Longitude = 181 }, "Topology node models should reject out-of-range longitudes close to the caller.");
        AssertThrows<ArgumentNullException>(() => new TopologyEdge { SourceNodeId = null! }, "Topology edge models should reject null endpoint ids close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyEdge { Direction = (VisualLinkDirection)999 }, "Topology edge models should reject undefined directions close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyEdge { SourcePort = (TopologyEdgePort)999 }, "Topology edge models should reject undefined ports close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyEdge { RouteLane = double.NaN }, "Topology edge models should reject non-finite route lanes close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyEdge { LayoutInference = (TopologyEdgeLayoutInference)16 }, "Topology edge models should reject undefined layout-inference flag bits close to the caller.");
        var inferred = new TopologyEdge { LayoutInference = TopologyEdgeLayoutInference.SourcePort | TopologyEdgeLayoutInference.TargetPort };
        Assert(inferred.LayoutInference == (TopologyEdgeLayoutInference.SourcePort | TopologyEdgeLayoutInference.TargetPort), "Topology edge models should allow defined layout-inference flag combinations.");
    }

    private static void TopologyFluentApisRejectInvalidInputs() {
        AssertThrows<ArgumentException>(() => new TopologyChart().Id(" "), "Topology chart ids should reject empty values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Viewport(new TopologyViewport(0, 400)), "Topology viewport widths should reject non-positive values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().LayoutMode((TopologyLayoutMode)999), "Topology layout modes should reject undefined enum values close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Group(" ", "Group", 0, 0, 100, 80), "Topology groups should reject empty ids close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Group("g", " ", 0, 0, 100, 80), "Topology groups should reject empty labels close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Group("g", "Group", double.NaN, 0, 100, 80), "Topology groups should reject non-finite coordinates close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Group("g", "Group", 0, 0, -1, 80), "Topology groups should reject negative dimensions close to the caller while preserving auto-sized layout groups.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Node(" ", "Node", 0, 0), "Topology nodes should reject empty ids close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Node("n", "Node", 0, 0, node => node.Kind((TopologyNodeKind)999)), "Topology nodes should reject undefined kind values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Node("n", "Node", 0, 0, node => node.Width(double.PositiveInfinity)), "Topology nodes should reject non-finite dimensions close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Edge(" ", "a", "b"), "Topology edges should reject empty ids close to the caller.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Edge("e", " ", "b"), "Topology edges should reject empty source node ids close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => new TopologyChart().Edge("e", "a", "b", node => node.Kind((TopologyEdgeKind)999)), "Topology edges should reject undefined kind values close to the caller.");
        var chart = new TopologyChart()
            .Group("g", "Group", 0, 0, 120, 90)
            .Node("a", "A", 20, 20)
            .Node("b", "B", 160, 20)
            .Edge("a-b", "a", "b");

        AssertThrows<ArgumentOutOfRangeException>(() => chart.UpdateNode("a", n => n.DisplayMode((TopologyNodeDisplayMode)999).Badge((string?)null)), "Topology node display APIs should reject undefined display modes close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => chart.UpdateGroup("g", g => g.LayoutPolicy((TopologyGroupLayoutPolicy)999)), "Topology group layout APIs should reject undefined policies close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => chart.UpdateEdge("a-b", e => e.SourcePort((TopologyEdgePort)999).TargetPort(TopologyEdgePort.Auto)), "Topology edge port APIs should reject undefined ports close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => chart.UpdateEdge("a-b", edge => edge.RouteLane(double.NaN)), "Topology edge route lane APIs should reject non-finite values close to the caller.");
        AssertThrows<ArgumentOutOfRangeException>(() => chart.UpdateEdge("a-b", e => e.LineStyle((TopologyEdgeLineStyle)999)), "Topology edge line style APIs should reject undefined values close to the caller.");
    }

    private static void TopologyViewsRenderFocusedSubsets() {
        var chart = CreateSampleTopologyChart();
        var svg = chart.ToSvg(new TopologyRenderOptions {
            View = new TopologyView { Id = "emea", Title = "EMEA only", GroupIds = { "EMEA" } }
        });

        Assert(svg.Contains("data-chart-id=\"site-topology-emea\"", StringComparison.Ordinal), "Topology views should scope chart ids predictably.");
        Assert(svg.Contains("EMEA only", StringComparison.Ordinal), "Topology views should support title overrides.");
        Assert(svg.Contains("EMEA Hub", StringComparison.Ordinal), "Topology views should keep nodes in selected groups.");
        Assert(!svg.Contains("AMER Hub", StringComparison.Ordinal), "Topology views should omit nodes outside selected groups.");
        Assert(!svg.Contains("APAC Hub", StringComparison.Ordinal), "Topology views should omit unrelated selected-group nodes.");
        Assert(chart.ToPng(new TopologyRenderOptions { View = new TopologyView { GroupIds = { "EMEA" } } }).Length > 64, "Focused topology views should render as PNG.");
    }

    private static void TopologyViewsFilterByKindStatusAndNeighbors() {
        var chart = new TopologyChart()
            .Id("service-view")
            .Title("Service View")
            .Viewport(new TopologyViewport(640, 360, 20))
            .Node("gateway", "Gateway", 60, 140, n => n.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Healthy).Symbol("GW"))
            .Node("api", "API", 230, 140, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("API"))
            .Node("queue", "Queue", 400, 70, n => n.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Warning).Symbol("Q"))
            .Node("sql", "SQL", 400, 210, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Symbol("SQL"))
            .Edge("gateway-api", "gateway", "api", "18 ms", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .Edge("api-queue", "api", "queue", "lag 9m", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .Edge("api-sql", "api", "sql", "412 ms", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward));

        var neighbor = chart.ToSvg(new TopologyRenderOptions {
            View = TopologyView.AroundNode("api", 1),
            IncludeLegend = false
        });
        Assert(neighbor.Contains("data-node-id=\"gateway\"", StringComparison.Ordinal), "Topology neighbor views should include incoming neighbors by default.");
        Assert(neighbor.Contains("data-node-id=\"queue\"", StringComparison.Ordinal), "Topology neighbor views should include outgoing neighbors by default.");
        Assert(neighbor.Contains("data-edge-id=\"api-sql\"", StringComparison.Ordinal), "Topology neighbor views should include connected edges within the requested depth.");

        var outbound = chart.ToSvg(new TopologyRenderOptions {
            View = new TopologyView { FocusNodeIds = { "api" }, NeighborDepth = 1, IncludeIncomingEdges = false },
            IncludeLegend = false
        });
        Assert(!outbound.Contains("data-node-id=\"gateway\"", StringComparison.Ordinal), "Topology neighbor views should honor incoming-edge traversal toggles.");
        Assert(outbound.Contains("data-node-id=\"queue\"", StringComparison.Ordinal), "Topology outbound neighbor views should keep downstream nodes.");

        var criticalDependencies = chart.ToSvg(new TopologyRenderOptions {
            View = new TopologyView { EdgeKinds = { TopologyEdgeKind.Dependency }, HealthStatuses = { TopologyHealthStatus.Critical } },
            IncludeLegend = false
        });
        Assert(criticalDependencies.Contains("data-node-id=\"api\"", StringComparison.Ordinal), "Topology status-filtered edge views should include matching edge endpoints.");
        Assert(criticalDependencies.Contains("data-node-id=\"sql\"", StringComparison.Ordinal), "Topology status-filtered edge views should include healthy endpoints of matching critical edges.");
        Assert(criticalDependencies.Contains("data-edge-id=\"api-sql\"", StringComparison.Ordinal), "Topology edge-kind views should include matching edges.");
        Assert(!criticalDependencies.Contains("data-edge-id=\"api-queue\"", StringComparison.Ordinal), "Topology edge-kind views should exclude non-matching edge kinds.");

        Assert(chart.ToPng(new TopologyRenderOptions { View = TopologyView.AroundNode("api", 1), IncludeLegend = false }).Length > 64, "Topology neighbor views should render as PNG.");
    }

    private static void TopologyEdgeLabelsAvoidNodes() {
        var chart = new TopologyChart()
            .Id("edge-label-avoidance")
            .Viewport(new TopologyViewport(520, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 120, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("middle", "Middle", 180, 120, n => n.Kind(TopologyNodeKind.Queue).Status(TopologyHealthStatus.Warning))
            .Node("right", "Right", 320, 120, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy))
            .Edge("left-right", "left", "right", "blocked", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(SvgHasAttributes(svg, "data-edge-id=\"left-right\" data-label-x=\"240\" data-label-y=\"92\""), "Topology edge labels should move away from node boxes when their midpoint overlaps a node.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should use the same edge-label placement planner.");
    }

    private static void TopologyEdgeLabelsAvoidUnrelatedEdges() {
        var chart = new TopologyChart()
            .Id("edge-label-edge-avoidance")
            .Viewport(new TopologyViewport(560, 340, 20))
            .Legend((TopologyLegend?)null)
            .Node("top", "Top", 200, 40, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("bottom", "Bottom", 200, 240, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("left", "Left", 40, 140, n => n.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 420, 140, n => n.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy))
            .Edge("vertical", "top", "bottom", "latency", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("horizontal", "left", "right", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        var envelope = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false }).ToInterchangeEnvelope();
        var label = envelope.Edges.Single(edge => edge.Id == "vertical").ResolvedLabelBounds!.Value;
        var foreignRoute = envelope.Edges.Single(edge => edge.Id == "horizontal").ResolvedRoute;
        Assert(foreignRoute.All(point => point.Y == foreignRoute[0].Y) && (label.Bottom < foreignRoute[0].Y || label.Top > foreignRoute[0].Y), "Topology edge labels should avoid the complete unrelated horizontal route.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should share edge-aware topology label placement.");
    }

    private static void TopologyParallelEdgesRouteWithDeterministicOffsets() {
        var chart = new TopologyChart()
            .Id("parallel-routes")
            .Viewport(new TopologyViewport(560, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 80, 130, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 340, 130, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("left-right", "left", "right", "send", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("right-left", "right", "left", "ack", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("data-edge-id=\"left-right\"", StringComparison.Ordinal), "Topology parallel edge test should render the forward path.");
        Assert(svg.Contains("data-edge-id=\"right-left\"", StringComparison.Ordinal), "Topology parallel edge test should render the reverse path.");
        Assert(svg.Contains("data-route-offset=\"-13\"", StringComparison.Ordinal), "Topology parallel edges should expose deterministic negative route offsets.");
        Assert(svg.Contains("data-route-offset=\"13\"", StringComparison.Ordinal), "Topology parallel edges should expose deterministic positive route offsets.");
        var edges = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false }).ToInterchangeEnvelope().Edges;
        var forward = edges.Single(edge => edge.Id == "left-right"); var reverse = edges.Single(edge => edge.Id == "right-left");
        var forwardLabel = forward.ResolvedLabelBounds!.Value; var reverseLabel = reverse.ResolvedLabelBounds!.Value;
        Assert(forwardLabel.Bottom <= reverseLabel.Top || reverseLabel.Bottom <= forwardLabel.Top || forwardLabel.Right <= reverseLabel.Left || reverseLabel.Right <= forwardLabel.Left, "Parallel relationship labels should remain separate.");
        Assert(Math.Abs(forwardLabel.Y + forwardLabel.Height / 2 - forward.ResolvedRoute[0].Y) <= 30 && Math.Abs(reverseLabel.Y + reverseLabel.Height / 2 - reverse.ResolvedRoute[0].Y) <= 30, "Each parallel label should remain associated with its own offset route.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should use the same deterministic parallel edge offsets.");
    }

    private static void TopologyEdgesSupportManualWaypoints() {
        var chart = new TopologyChart()
            .Id("waypoint-routes")
            .Viewport(new TopologyViewport(560, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 40, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 360, 40, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("left-right", "left", "right", "via route", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .EdgeWaypoints("left-right", new ChartForgeX.Primitives.ChartPoint(200, 180), new ChartForgeX.Primitives.ChartPoint(300, 180));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("L 200 180 L 300 180", StringComparison.Ordinal), "Topology SVG should honor explicit edge waypoints as deterministic route bends.");
        Assert(svg.Contains("data-route-strategy=\"ManualWaypoints\"", StringComparison.Ordinal), "Topology SVG should expose manual waypoints as an explicit route strategy.");
        Assert(svg.Contains("data-route-corridor=\"manual-waypoints\"", StringComparison.Ordinal), "Topology SVG should expose manual waypoints as the selected route corridor.");
        Assert(svg.Contains("data-route-fallback-reason=\"manual-waypoints\"", StringComparison.Ordinal), "Topology SVG should report manual waypoints as a host-selected route override.");
        Assert(svg.Contains("data-waypoint-count=\"2\"", StringComparison.Ordinal), "Topology SVG should expose waypoint counts as host interactivity hooks.");
        Assert(Math.Abs(GetAttribute(svg, "data-edge-id=\"left-right\"", "data-label-y") - 180) < .001, "Topology edge labels should use the waypoint route midpoint when it is clear of other topology elements.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should render explicit edge waypoints.");

    }

    private static void TopologyEdgesSupportPortsAndRouteLanes() {
        var straight = new TopologyChart()
            .Id("ported-straight")
            .Viewport(new TopologyViewport(540, 260, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 80, 120, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("right", "Right", 340, 120, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("left-right", "left", "right", "port", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("left-right", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("left-right", e => e.LineStyle(TopologyEdgeLineStyle.Dashed));

        var straightSvg = straight.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(SvgHasAttributes(straightSvg, "data-source-port=\"Right\" data-target-port=\"Left\" data-route-lane=\"0\""), "Topology SVG should expose explicit edge ports and lanes for host adapters.");
        Assert(straightSvg.Contains("data-edge-line-style=\"Dashed\"", StringComparison.Ordinal), "Topology SVG should expose explicit edge line style metadata.");
        Assert(straightSvg.Contains("stroke-dasharray=\"8 5\"", StringComparison.Ordinal), "Explicit edge line style should override health-derived dash behavior.");
        Assert(straightSvg.Contains("d=\"M 200 152 L 340 152\"", StringComparison.Ordinal), "Straight topology edges should attach to the requested source and target ports.");

        var lane = new TopologyChart()
            .Id("ported-lane")
            .Viewport(new TopologyViewport(620, 360, 20))
            .Legend((TopologyLegend?)null)
            .Node("source", "Source", 80, 80, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy))
            .Node("target", "Target", 320, 240, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning))
            .Edge("source-target", "source", "target", "lane", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("source-target", e => e.SourcePort(TopologyEdgePort.Bottom).TargetPort(TopologyEdgePort.Top))
            .UpdateEdge("source-target", edge => edge.RouteLane(24));
        var laneSvg = lane.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(SvgHasAttributes(laneSvg, "data-source-port=\"Bottom\" data-target-port=\"Top\" data-route-lane=\"24\""), "Topology SVG should expose non-zero route lanes.");
        Assert(laneSvg.Contains("d=\"M 140 144 L 140 216 L 380 216 L 380 240\"", StringComparison.Ordinal), "Orthogonal topology edges should use requested ports and deterministic route lanes.");
        Assert(lane.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should render ported orthogonal route lanes.");
        var obstacleAware = new TopologyChart()
            .Id("ported-obstacle-aware")
            .Viewport(new TopologyViewport(720, 360, 20))
            .Legend((TopologyLegend?)null)
            .Node("source", "Source", 270, 210, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(150).Height(70))
            .Node("target", "Target", 480, 70, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).Width(150).Height(70))
            .Edge("source-target", "source", "target", "ported", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal)).UpdateEdge("source-target", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        var obstacleAwareSvg = obstacleAware.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(obstacleAwareSvg.Contains("data-route-corridor=\"", StringComparison.Ordinal), "Obstacle-aware topology routing should expose the selected route corridor.");
        var obstacleAwarePoints = ParseSvgPathPoints(ExtractEdgePathData(obstacleAwareSvg, "source-target"));
        Assert(obstacleAwarePoints.Count >= 4, "Obstacle-aware ported routes should keep orthogonal terminal approach points.");
        Assert(Math.Abs(obstacleAwarePoints[0].Y - obstacleAwarePoints[1].Y) < 0.001 && obstacleAwarePoints[1].X > obstacleAwarePoints[0].X &&
            Math.Abs(obstacleAwarePoints[obstacleAwarePoints.Count - 2].Y - obstacleAwarePoints[obstacleAwarePoints.Count - 1].Y) < 0.001 && obstacleAwarePoints[obstacleAwarePoints.Count - 1].X > obstacleAwarePoints[obstacleAwarePoints.Count - 2].X,
            "Obstacle-aware routes should exit and enter requested side ports horizontally.");
    }
    private static void TopologyEdgesCanAvoidNodeObstacles() {
        var chart = new TopologyChart()
            .Id("obstacle-route")
            .Viewport(new TopologyViewport(560, 300, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 120, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(100).Height(60))
            .Node("blocker", "Blocker", 210, 120, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).Width(100).Height(60))
            .Node("right", "Right", 360, 120, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Width(100).Height(60))
            .Edge("left-right", "left", "right", "avoid", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateEdge("left-right", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        chart.Edges[0].Metadata["owner"] = "routing";
        chart.Edges[0].Metrics["lag"] = "64";

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(svg.Contains("data-route-strategy=\"ObstacleAvoidingOrthogonal\"", StringComparison.Ordinal), "Topology SVG should expose the obstacle-aware route strategy.");
        Assert(svg.Contains("data-route-corridor=\"", StringComparison.Ordinal), "Topology SVG should expose the selected route corridor for host diagnostics.");
        Assert(svg.Contains("data-route-candidate-count=\"", StringComparison.Ordinal), "Topology SVG should expose obstacle-aware route candidate counts for host diagnostics.");
        Assert(svg.Contains("data-route-fallback-reason=\"none\"", StringComparison.Ordinal), "Topology SVG should expose clean obstacle-aware routes without a fallback reason.");
        Assert(svg.Contains("data-route-obstacle-hits=\"0\"", StringComparison.Ordinal), "Obstacle-aware topology routes should expose zero node obstacle hits when a clear lane is available.");
        Assert(svg.Contains("data-route-label-obstacle-hits=\"0\"", StringComparison.Ordinal), "Obstacle-aware topology routes should expose zero label obstacle hits when a clear label lane is available.");
        Assert(svg.Contains("data-cfx-meta-owner=\"routing\"", StringComparison.Ordinal) && svg.Contains("data-cfx-metric-lag=\"64\"", StringComparison.Ordinal), "Topology SVG edge rendering should preserve host metadata and metrics when using the SVG element engine.");
        var path = ExtractEdgePathData(svg, "left-right");
        var points = ParseSvgPathPoints(path);
        Assert(points.Count >= 4, "Obstacle-aware topology routes should keep the route deterministic and orthogonal for a single blocker.");
        Assert(path.StartsWith("M 140 150 ", StringComparison.Ordinal) && path.EndsWith(" L 360 150", StringComparison.Ordinal), "Obstacle-aware topology routes should attach to the requested source and target ports.");
        Assert(points.Any(point => point.Y < 110 || point.Y > 190), "Obstacle-aware topology routes should choose a lane outside the expanded blocking node bounds.");
        Assert(!PathIntersectsBox(points, left: 200, top: 110, right: 320, bottom: 190), "Obstacle-aware topology routes should avoid the expanded blocking node bounds.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should render obstacle-aware route points.");
    }

    private static void TopologyRenderOptionsSupportDashboardPerspectives() {
        var chart = CreateSampleTopologyChart();
        chart.Edges[0].Metrics["queue"] = "Q:12";
        chart.Edges[0].Metrics["transport"] = "MPLS";
        chart.Edges[1].Metrics["queue"] = "Q:44";

        var options = new TopologyRenderOptions {
            IncludeGroups = false,
            IncludeNodeLabels = false,
            IncludeDirectionMarkers = false,
            HighlightStatuses = { TopologyHealthStatus.Critical }
        }
        .IncludeEdgeLabels().EdgeLabelMetricKey("queue").EdgeSecondaryLabelMetricKey(null).EdgeTertiaryLabelMetricKey("transport")
        .SelectedNodeId("tr-branch")
        .SelectedEdgeId("emea-tr");

        var svg = chart.ToSvg(options);

        Assert(!svg.Contains("data-cfx-role=\"topology-groups\"", StringComparison.Ordinal), "Topology render options should support ungrouped views.");
        Assert(!svg.Contains("marker-end=", StringComparison.Ordinal), "Topology render options should support direction-marker toggles.");
        Assert(!svg.Contains(">AMER Hub<", StringComparison.Ordinal), "Topology render options should support node label toggles.");
        Assert(svg.Contains("Q:44", StringComparison.Ordinal), "Topology render options should support metric-driven edge labels.");
        Assert(svg.Contains(">MPLS</text>", StringComparison.Ordinal), "Topology render options should allow metric-driven tertiary edge labels.");
        Assert(!svg.Contains(">142 ms<", StringComparison.Ordinal), "Metric-driven edge labels should replace the default edge label.");
        Assert(svg.Contains("cfx-topology--highlighted", StringComparison.Ordinal), "Topology render options should mark highlighted offenders.");
        Assert(svg.Contains("cfx-topology--dimmed", StringComparison.Ordinal), "Topology render options should dim non-highlighted elements.");
        Assert(!svg.Contains("filter=", StringComparison.Ordinal), "Native highlight and selection paint should not add oversized shadows to routes.");
        Assert(SvgHasAttributes(svg, "data-node-id=\"tr-branch\" data-node-kind=\"Branch\" data-node-display-mode=\"Card\" data-cfx-status=\"Critical\" data-cfx-selected=\"true\""), "Topology render options should mark selected nodes without filtering the chart.");
        Assert(svg.Contains("data-edge-id=\"emea-tr\"", StringComparison.Ordinal) && svg.Contains("data-cfx-selected=\"true\"", StringComparison.Ordinal), "Topology render options should mark selected edges without filtering the chart.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeGroups = false, IncludeNodeLabels = false, EdgeLabelMetricKey = "queue", HighlightStatuses = { TopologyHealthStatus.Critical } }).Length > 64, "Topology PNG should support dashboard perspective options.");

        var groupHighlight = chart.ToSvg(new TopologyRenderOptions { HighlightGroupIds = { "EMEA" } });
        var highlightedEdge = System.Xml.Linq.XDocument.Parse(groupHighlight).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-edge" && (string?)element.Attribute("data-edge-id") == "emea-tr");
        Assert(((string?)highlightedEdge.Attribute("class"))!.Contains("--highlighted", StringComparison.Ordinal), "Topology group highlighting should keep connected edges visible.");

        var nakedEdgeLabels = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false });
        var nakedLabel = System.Xml.Linq.XDocument.Parse(nakedEdgeLabels).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-label" && (string?)element.Attribute("data-edge-id") == "amer-emea");
        Assert(nakedLabel.Descendants().Any(element => element.Name.LocalName == "text"), "Topology render options should still render naked edge-label text.");
        Assert(!nakedLabel.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-label-surface"), "Topology render options should allow screenshot-style route labels without label backplates.");
    }

    private static void TopologyPresetsAndNodeDisplayModesRenderDenseViews() {
        var chart = CreateSampleTopologyChart();
        var compact = chart.ToSvg(TopologyRenderOptions.FromPreset(TopologyViewPreset.Compact));
        Assert(compact.Contains("data-node-display-mode=\"CompactCard\"", StringComparison.Ordinal), "Topology presets should set node display modes.");
        Assert(compact.Contains("width=\"108\"", StringComparison.Ordinal), "Compact topology nodes should use deterministic compact dimensions.");

        var offenders = chart.ToSvg(TopologyRenderOptions.FromPreset(TopologyViewPreset.Offenders));
        Assert(offenders.Contains("cfx-topology--highlighted", StringComparison.Ordinal), "Offender preset should highlight warning and critical elements.");
        Assert(offenders.Contains("cfx-topology--dimmed", StringComparison.Ordinal), "Offender preset should dim unrelated elements.");

        var dots = chart.ToSvg(new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Dot, IncludeNodeLabels = false, IncludeLegend = false });
        Assert(dots.Contains("data-node-display-mode=\"Dot\"", StringComparison.Ordinal), "Topology dot mode should expose display-mode metadata.");
        Assert(TopologyHasDot(dots), "Topology dot mode should render dot nodes.");
        Assert(!dots.Contains("<rect class=\"cfx-topology__node-card\"", StringComparison.Ordinal), "Topology dot mode should avoid full node cards.");
        var tile = chart.ToSvg(new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeLegend = false });
        Assert(tile.Contains("data-node-display-mode=\"Tile\"", StringComparison.Ordinal), "Topology tile mode should expose display-mode metadata.");
        Assert(SvgHasAttributes(tile, "width=\"64\" height=\"46\""), "Topology tile mode should render compact icon tiles.");
        Assert(!tile.Contains("topology-node-subtitle", StringComparison.Ordinal), "Topology tile subtitles should be opt-in for dense diagrams.");
        var tileSubtitles = chart.ToSvg(new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeTileSubtitles = true, IncludeLegend = false });
        Assert(tileSubtitles.Contains("data-cfx-role=\"topology-node-subtitle\"", StringComparison.Ordinal), "Topology tile mode should optionally render compact subtitle chips.");
        var cardSubtitleChips = chart.ToSvg(new TopologyRenderOptions { CardSubtitleMode = TopologyCardSubtitleMode.Chip, IncludeLegend = false });
        Assert(cardSubtitleChips.Contains("data-cfx-role=\"topology-node-card-subtitle\"", StringComparison.Ordinal), "Topology card mode should optionally render compact subtitle chips.");
        Assert(chart.ToPng(new TopologyRenderOptions { NodeDisplayMode = TopologyNodeDisplayMode.Pill, IncludeLegend = false }).Length > 64, "Topology PNG should render pill node display mode.");
        Assert(chart.ToPng(new TopologyRenderOptions { CardSubtitleMode = TopologyCardSubtitleMode.Chip, IncludeLegend = false }).Length > 64, "Topology PNG should render card subtitle chips.");
    }

    private static void TopologyNodesCanOverrideDisplayModeAndBadges() {
        var chart = new TopologyChart()
            .Id("mixed-node-display")
            .Viewport(new TopologyViewport(520, 300, 20))
            .Legend((TopologyLegend?)null)
            .Group("site", "Site", 40, 70, 380, 170, node => node.Status(TopologyHealthStatus.Healthy))
            .Node("hub", "Hub", 95, 135, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("site").Symbol("H"))
            .Node("cluster", "Worker Pool", 270, 132, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).GroupId("site").Symbol("API"))
            .Node("queue", "Queue", 335, 134, node => node.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("site").Symbol("Q"))
            .Edge("hub-cluster", "hub", "cluster", "18 ms", node => node.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .UpdateNodes(TopologyNodeKind.Service, n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge("+"))
            .UpdateNode("cluster", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge("+12"));

        var svg = chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(SvgHasAttributes(svg, "data-node-id=\"hub\" data-node-kind=\"Hub\" data-node-display-mode=\"Card\""), "Topology nodes without overrides should use the render-option display mode.");
        Assert(SvgHasAttributes(svg, "data-node-id=\"cluster\" data-node-kind=\"Service\" data-node-display-mode=\"Dot\""), "Topology nodes should be able to override display mode individually.");
        Assert(SvgHasAttributes(svg, "data-node-id=\"queue\" data-node-kind=\"Service\" data-node-display-mode=\"Dot\""), "Topology nodes should be able to override display mode by node kind.");
        Assert(svg.Contains("data-node-badge=\"+12\"", StringComparison.Ordinal), "Topology nodes should emit safe badge metadata.");
        Assert(svg.Contains("data-node-badge=\"+\"", StringComparison.Ordinal), "Kind-based node display overrides should optionally apply a shared badge.");
        Assert(svg.Contains("data-cfx-role=\"topology-node-badge\"", StringComparison.Ordinal), "Topology SVG should render node badge overlays.");
        Assert(TopologyHasDot(svg), "Per-node dot display should render a compact marker without switching the whole chart to dots.");
        Assert(chart.ToPng(new TopologyRenderOptions { IncludeLegend = false }).Length > 64, "Topology PNG should render mixed node display modes and badges.");
    }

    private static void TopologyInferredLegendsAreGenericAndDataDriven() {
        var chart = new TopologyChart()
            .Id("service-map")
            .Title("Service Map")
            .Viewport(new TopologyViewport(520, 320, 20))
            .Node("api", "API", 80, 120, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("API"))
            .Node("sql", "SQL", 300, 120, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Warning).Symbol("SQL"))
            .Edge("api-sql", "api", "sql", "14 ms", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward));

        var svg = chart.ToSvg(new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto });
        Assert(svg.Contains("data-cfx-role=\"legend-entry\"", StringComparison.Ordinal), "Topology auto legend should render when requested.");
        Assert(svg.Contains(">API Service<", StringComparison.Ordinal), "Topology auto legend should include node symbols from chart data.");
        Assert(svg.Contains(">SQL Database<", StringComparison.Ordinal), "Topology auto legend should include database symbols from chart data.");
        Assert(svg.Contains(">Dependency<", StringComparison.Ordinal), "Topology auto legend should include used edge kinds.");
        Assert(!svg.Contains("Domain controller", StringComparison.Ordinal), "Topology auto legend should stay product neutral.");
    }

    private static string ExtractEdgePathData(string svg, string edgeId) {
        var edgeStart = svg.IndexOf("data-edge-id=\"" + edgeId + "\"", StringComparison.Ordinal);
        Assert(edgeStart >= 0, "Topology SVG should contain the requested edge wrapper.");
        var pathStart = svg.IndexOf("<path", edgeStart, StringComparison.Ordinal);
        Assert(pathStart >= 0, "Topology SVG edge wrapper should contain an edge path.");
        var dataStart = svg.IndexOf(" d=\"", pathStart, StringComparison.Ordinal);
        Assert(dataStart >= 0, "Topology SVG edge path should contain path data.");
        dataStart += 4;
        var dataEnd = svg.IndexOf('"', dataStart);
        Assert(dataEnd > dataStart, "Topology SVG edge path data should be quoted.");
        return svg.Substring(dataStart, dataEnd - dataStart);
    }

    private static List<(double X, double Y)> ParseSvgPathPoints(string pathData) {
        var tokens = pathData
            .Replace("M ", string.Empty, StringComparison.Ordinal)
            .Replace(" L ", " ", StringComparison.Ordinal)
            .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        Assert(tokens.Length % 2 == 0, "Topology SVG route path data should contain point pairs.");
        var points = new List<(double X, double Y)>();
        for (var i = 0; i < tokens.Length; i += 2) {
            points.Add((double.Parse(tokens[i], CultureInfo.InvariantCulture), double.Parse(tokens[i + 1], CultureInfo.InvariantCulture)));
        }

        return points;
    }

    private static bool PathIntersectsBox(IReadOnlyList<(double X, double Y)> points, double left, double top, double right, double bottom) {
        for (var i = 0; i < points.Count - 1; i++) {
            if (SegmentIntersectsBox(points[i], points[i + 1], left, top, right, bottom)) return true;
        }

        return false;
    }

    private static bool SegmentIntersectsBox((double X, double Y) a, (double X, double Y) b, double left, double top, double right, double bottom) {
        const double epsilon = 0.0001;
        if (Math.Abs(a.X - b.X) < epsilon) {
            return a.X > left && a.X < right && RangesOverlap(a.Y, b.Y, top, bottom);
        }

        if (Math.Abs(a.Y - b.Y) < epsilon) {
            return a.Y > top && a.Y < bottom && RangesOverlap(a.X, b.X, left, right);
        }

        return false;
    }

    private static bool RangesOverlap(double firstA, double firstB, double secondA, double secondB) {
        return Math.Max(Math.Min(firstA, firstB), Math.Min(secondA, secondB)) < Math.Min(Math.Max(firstA, firstB), Math.Max(secondA, secondB));
    }

    private static TopologyChart CreateSampleTopologyChart(TopologyLayoutMode layoutMode = TopologyLayoutMode.Manual) {
        var chart = new TopologyChart {
            Id = "site-topology",
            Title = "Site Topology",
            Subtitle = "Reusable topology model built from groups, nodes, and edges.",
            LayoutMode = layoutMode,
            Viewport = new TopologyViewport { Width = 720, Height = 460, Padding = 24 },
            Legend = TopologyLegend.Default()
        };

        chart.Groups.Add(new TopologyGroup { Id = "AMER", Label = "AMER", Subtitle = "47 sites", Status = TopologyHealthStatus.Healthy, X = 40, Y = 90, Width = 250, Height = 210, Href = "/topology/regions/amer", Tooltip = "AMER topology group" });
        chart.Groups.Add(new TopologyGroup { Id = "EMEA", Label = "EMEA", Subtitle = "56 sites", Status = TopologyHealthStatus.Warning, X = 390, Y = 90, Width = 250, Height = 210, Href = "/topology/regions/emea", Tooltip = "EMEA topology group" });
        chart.Nodes.Add(new TopologyNode { Id = "amer-hub", Label = "AMER Hub", Subtitle = "Hub site", Kind = TopologyNodeKind.Hub, Status = TopologyHealthStatus.Healthy, GroupId = "AMER", X = 95, Y = 160, Href = "/topology/sites/amer-hub", Tooltip = "AMER Hub (Healthy)" });
        chart.Nodes.Add(new TopologyNode { Id = "nva-east", Label = "NVA East", Subtitle = "Branch", Kind = TopologyNodeKind.Branch, Status = TopologyHealthStatus.Healthy, GroupId = "AMER", X = 95, Y = 245, Href = "/topology/sites/nva-east" });
        chart.Nodes.Add(new TopologyNode { Id = "emea-hub", Label = "EMEA Hub", Subtitle = "Hub site", Kind = TopologyNodeKind.Hub, Status = TopologyHealthStatus.Healthy, GroupId = "EMEA", X = 445, Y = 160, Href = "/topology/sites/emea-hub" });
        chart.Nodes.Add(new TopologyNode { Id = "tr-branch", Label = "TR Branch", Subtitle = "Critical", Kind = TopologyNodeKind.Branch, Status = TopologyHealthStatus.Critical, GroupId = "EMEA", X = 445, Y = 245, Href = "/topology/sites/tr-branch" });
        chart.Edges.Add(new TopologyEdge { Id = "amer-emea", SourceNodeId = "amer-hub", TargetNodeId = "emea-hub", Kind = TopologyEdgeKind.Link, Status = TopologyHealthStatus.Healthy, Direction = VisualLinkDirection.Bidirectional, Routing = TopologyEdgeRouting.Straight, Label = "24 ms", Href = "/topology/links/amer-emea" });
        chart.Edges.Add(new TopologyEdge { Id = "emea-tr", SourceNodeId = "emea-hub", TargetNodeId = "tr-branch", Kind = TopologyEdgeKind.Replication, Status = TopologyHealthStatus.Critical, Direction = VisualLinkDirection.Forward, Routing = TopologyEdgeRouting.Orthogonal, Label = "142 ms", SecondaryLabel = "queue 44" });
        return chart;
    }
}
