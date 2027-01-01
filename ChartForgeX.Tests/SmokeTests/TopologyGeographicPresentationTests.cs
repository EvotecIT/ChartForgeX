using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyMonitoringStyleUsesSoftWorldMapSilhouette() {
        var chart = new TopologyChart()
            .Id("monitoring-map")
            .Viewport(new TopologyViewport(720, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Node("amer", "AMER", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(56).Height(44).Symbol("H"))
            .Node("emea", "EMEA", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(56).Height(44).Symbol("H"))
            .Node("apac", "APAC", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).Width(56).Height(44).Symbol("H"))
            .UpdateNode("amer", n => n.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("emea", n => n.Longitude(10).Latitude(50))
            .UpdateNode("apac", n => n.Longitude(103.8198).Latitude(1.3521))
            .Edge("amer-emea", "amer", "emea", "68 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .Edge("emea-apac", "emea", "apac", "92 ms", node => node.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-visual-style=\"MonitoringDashboard\"", StringComparison.Ordinal), "Monitoring style should be emitted as reusable SVG metadata.");
        Assert(svg.Contains("data-cfx-map-background-style=\"SoftSilhouette\"", StringComparison.Ordinal), "Monitoring geographic topology should use soft silhouettes by default.");
        Assert(svg.Contains("data-cfx-role=\"topology-map-boundary\"", StringComparison.Ordinal), "World geographic topology should render reusable land silhouettes.");
        Assert(svg.Contains("data-cfx-role=\"topology-map-surface\"", StringComparison.Ordinal), "Monitoring geographic topology should render a native map surface beneath its silhouettes.");
        Assert(!svg.Contains("data-cfx-role=\"topology-map-land\"", StringComparison.Ordinal), "Soft silhouette map style should not fall back to dotted land when world boundaries are available.");
        Assert(chart.ToPng(options).Length > 64, "Soft silhouette geographic topology should render as PNG.");
    }

    private static void TopologyGeographicCalloutsPrioritizeSelectedGroupsAndMapEdges() {
        var chart = new TopologyChart()
            .Id("monitoring-map-callouts")
            .Viewport(new TopologyViewport(720, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("AMER", "AMER", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites"))
            .Group("EMEA", "EMEA", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Warning).Subtitle("56 sites"))
            .Group("APAC", "APAC", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Critical).Subtitle("39 sites"))
            .UpdateGroup("AMER", g => g.Longitude(-98.5795).Latitude(39.8283))
            .UpdateGroup("EMEA", g => g.Longitude(10).Latitude(50))
            .UpdateGroup("APAC", g => g.Longitude(103.8198).Latitude(1.3521))
            .Node("amer-hub", "AMER Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Width(56).Height(44).Symbol("H"))
            .Node("emea-hub", "EMEA Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Width(56).Height(44).Symbol("H"))
            .Node("apac-hub", "APAC Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("APAC").Width(56).Height(44).Symbol("H"))
            .UpdateNode("amer-hub", n => n.Longitude(-74.006).Latitude(40.7128))
            .UpdateNode("emea-hub", n => n.Longitude(0.1276).Latitude(51.5072))
            .UpdateNode("apac-hub", n => n.Longitude(103.8198).Latitude(1.3521));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true, CalloutMaxItems = 2 } }
            .MonitoringDashboardStyle()
            .SelectedGroupId("APAC");
        var svg = chart.ToSvg(options);
        var callouts = System.Xml.Linq.XDocument.Parse(svg).Descendants().Where(element => (string?)element.Attribute("data-cfx-visual-role") == "topology-geographic-callout").ToArray();
        Assert(callouts.Length == 2 && callouts.Any(element => (string?)element.Attribute("data-group-id") == "APAC"), "Selected geographic groups should be prioritized when callout count is capped.");
        Assert(svg.Contains("data-callout-placement=\"right", StringComparison.Ordinal), "Monitoring geographic callouts should prefer dashboard-style map-edge placements.");
        Assert(callouts.All(element => (string?)element.Attribute("data-group-id") != "EMEA"), "Non-selected middle groups should yield to selected groups when callout count is capped.");
        Assert(chart.ToPng(options).Length > 64, "Corner-prioritized geographic callouts should render as PNG.");
    }

    private static void TopologyGeographicCalloutsUseDashboardSlots() {
        var chart = new TopologyChart()
            .Id("monitoring-map-callout-slots")
            .Viewport(new TopologyViewport(960, 520, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("AMER", "AMER", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites"))
            .Group("EMEA", "EMEA", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Warning).Subtitle("56 sites"))
            .Group("APAC", "APAC", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Critical).Subtitle("39 sites"))
            .UpdateGroup("AMER", g => g.Longitude(-98.5795).Latitude(39.8283))
            .UpdateGroup("EMEA", g => g.Longitude(10).Latitude(50))
            .UpdateGroup("APAC", g => g.Longitude(103.8198).Latitude(1.3521))
            .Node("amer-hub", "AMER Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Width(56).Height(44).Symbol("H"))
            .Node("emea-hub", "EMEA Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("EMEA").Width(56).Height(44).Symbol("H"))
            .Node("apac-hub", "APAC Hub", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("APAC").Width(56).Height(44).Symbol("H"))
            .UpdateNode("amer-hub", n => n.Longitude(-74.006).Latitude(40.7128))
            .UpdateNode("emea-hub", n => n.Longitude(0.1276).Latitude(51.5072))
            .UpdateNode("apac-hub", n => n.Longitude(103.8198).Latitude(1.3521));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true, CalloutMaxItems = 3 } }.MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-callout-placement=\"left-corner\"", StringComparison.Ordinal), "Dashboard geographic callouts should place the western region in the left edge slot.");
        Assert(svg.Contains("data-callout-placement=\"top\"", StringComparison.Ordinal), "Dashboard geographic callouts should place middle regions in the top context slot.");
        Assert(svg.Contains("data-callout-placement=\"right-corner\"", StringComparison.Ordinal), "Dashboard geographic callouts should place the eastern region in the right edge slot.");
        Assert(svg.Contains("data-cfx-role=\"topology-callout-preview-node\"", StringComparison.Ordinal), "Dashboard geographic callouts should include a compact topology preview.");
        Assert(chart.ToPng(options).Length > 64, "Dashboard geographic callout slots should render as PNG.");
    }

    private static void TopologyGeographicCalloutsAvoidRouteObstacles() {
        var chart = new TopologyChart()
            .Id("monitoring-map-callout-routes")
            .Viewport(new TopologyViewport(820, 440, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("AMER", "AMER", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Healthy))
            .Group("EMEA", "EMEA", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Healthy))
            .Group("APAC", "APAC", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Critical))
            .UpdateGroup("AMER", g => g.Longitude(-98.5795).Latitude(39.8283))
            .UpdateGroup("EMEA", g => g.Longitude(10).Latitude(50))
            .UpdateGroup("APAC", g => g.Longitude(103.8198).Latitude(1.3521))
            .Node("amer-hub", "AMER", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("AMER").Width(64).Height(44).Symbol("H"))
            .Node("emea-hub", "EMEA", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("EMEA").Width(64).Height(44).Symbol("H"))
            .Node("apac-hub", "APAC", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Critical).GroupId("APAC").Width(64).Height(44).Symbol("H"))
            .UpdateNode("amer-hub", n => n.Longitude(-98.5795).Latitude(39.8283))
            .UpdateNode("emea-hub", n => n.Longitude(10).Latitude(50))
            .UpdateNode("apac-hub", n => n.Longitude(103.8198).Latitude(1.3521))
            .Edge("wan", "amer-hub", "apac-hub", "142 ms", node => node.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.Curved).SecondaryLabel("backup"))
            .UpdateEdge("wan", e => e.LabelOffsetX(120).LabelOffsetY(58));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true, CalloutMaxItems = 3 }, IncludeEdgeLabelBackplates = false }.MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-visual-role=\"topology-geographic-callout\"", StringComparison.Ordinal), "Route-aware geographic maps should still render dashboard callouts.");
        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-text\"", StringComparison.Ordinal), "Route-aware callout placement should account for rendered edge label boxes.");
        var routeHalos = System.Xml.Linq.XDocument.Parse(svg).Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-route-halo").ToArray();
        Assert(routeHalos.Length > 0, "Monitoring geographic route arcs should render a clean underlay for dashboard map layering.");
        var background = chart.Theme.Resolve(chart.ThemeMode).Background;
        Assert(routeHalos.All(element => (string?)element.Attribute("fill") == "none" && element.RenderedColor("stroke").WithAlpha(255).Equals(background.WithAlpha(255))), "Geographic route halos should disable path fill and use the selected theme's background, keeping open map arcs clear.");
        Assert(svg.Contains("data-cfx-role=\"topology-geographic-callout-leader-halo\"", StringComparison.Ordinal), "Monitoring geographic callout leaders should render a clean underlay above map routes and silhouettes.");
        Assert(svg.Contains("data-cfx-role=\"topology-geographic-callout-leader\"", StringComparison.Ordinal), "Monitoring geographic callouts should use routed leaders instead of raw diagonal connector lines.");
        Assert(chart.ToPng(options).Length > 64, "Route-aware geographic callouts should render as PNG.");
    }

    private static void TopologyMonitoringRegionHullsUseTighterDefaults() {
        var chart = new TopologyChart()
            .Id("monitoring-region-hulls")
            .Viewport(new TopologyViewport(720, 420, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Geographic)
            .MapViewport(ChartMapViewport.World())
            .Group("APAC", "APAC", 0, 0, 100, 80, node => node.Status(TopologyHealthStatus.Critical))
            .UpdateGroup("APAC", g => g.Longitude(103.8198).Latitude(1.3521))
            .Node("sin", "Singapore", 0, 0, node => node.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("APAC").Width(52).Height(40).Symbol("H"))
            .Node("syd", "Sydney", 0, 0, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("APAC").Width(52).Height(40).Symbol("S"))
            .UpdateNode("sin", n => n.Longitude(103.8198).Latitude(1.3521))
            .UpdateNode("syd", n => n.Longitude(151.2093).Latitude(-33.8688));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroups = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        var radius = GetAttribute(svg, "data-cfx-role=\"topology-geographic-hull\"", "rx");

        Assert(radius <= 82, "Monitoring geographic region hulls should use a tighter max radius than generic report maps.");
        Assert(svg.Contains("data-hull-padding=\"16\"", StringComparison.Ordinal), "Region hull padding should be exposed as reusable SVG metadata.");
        Assert(chart.ToPng(options).Length > 64, "Tighter monitoring region hulls should render as PNG.");
    }

}
