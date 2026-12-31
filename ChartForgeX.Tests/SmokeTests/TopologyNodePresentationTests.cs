using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyTextFitsIconRowsAndCards() {
        var chart = new TopologyChart()
            .Id("text-fit")
            .Viewport(new TopologyViewport(420, 240, 20))
            .Legend((TopologyLegend?)null)
            .Group("app", "Application Tier", 48, 70, 190, 120, n => n.Status(TopologyHealthStatus.Warning).Subtitle("Services").Symbol("service"))
            .Node("team", "Payments Team With Extra Label", 92, 126, n => n.Kind(TopologyNodeKind.Team).Status(TopologyHealthStatus.Healthy).GroupId("app").Subtitle("Owner").Width(120).Height(58).Symbol("TM"));

        var options = new TopologyRenderOptions { IncludeLegend = false };
        var svg = chart.ToSvg(options);
        var groupTitle = TopologyRoleTexts(svg, "topology-group-label").Single();
        Assert(((string?)groupTitle.Attribute("text-anchor") ?? "start") == "start", "Group icon/title rows should use left-aligned measured text.");
        Assert(!svg.Contains(">Payments Team With Extra Label<", StringComparison.Ordinal), "Node card titles should trim to the available card width.");
        Assert(svg.Contains("Pay", StringComparison.Ordinal), "Trimmed node labels should keep their useful prefix.");
        Assert(chart.ToPng(options).Length > 64, "Icon row and fitted-card text should render as PNG.");

        var wrapped = new TopologyChart()
            .Id("wrapped-text-fit")
            .Viewport(new TopologyViewport(320, 200, 20))
            .Legend((TopologyLegend?)null)
            .Node("wrapped", "Authentication Relationship Service", 84, 96, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(180).Height(64).Symbol("S"));
        var wrappedSvg = wrapped.ToSvg(new TopologyRenderOptions { IncludeLegend = false, WrapNodeLabels = true, MaxNodeLabelLines = 2 });
        var wrappedLabels = TopologyRoleTexts(wrappedSvg, "topology-node-label");
        Assert(wrappedLabels.Length == 2 && wrappedLabels.All(label => (double?)label.Attribute("font-size") == 11),
            "Wrapped node labels should use the common typography size and fit across two measured lines.");
    }

    private static void TopologyIconLabelsRemainReusableAndFitted() {
        var chart = new TopologyChart()
            .Id("icon-labels")
            .Viewport(new TopologyViewport(220, 150, 20))
            .Legend((TopologyLegend?)null)
            .Node("dc1", "NYC-DC1", 60, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(46).Height(42).Symbol("DC"))
            .Node("dc2", "LON-DC2-VeryLongName", 140, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(46).Height(42).Symbol("DC"))
            .Edge("rep", "dc1", "dc2", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeIconLabels = true,
            NodeDisplayMode = TopologyNodeDisplayMode.Icon
        };
        var svg = chart.ToSvg(options);
        Assert(svg.Contains(">NYC-DC1<", StringComparison.Ordinal), "Icon-mode labels should render when enabled.");
        Assert(svg.Contains("data-cfx-role=\"topology-node-icon-label\"", StringComparison.Ordinal), "Icon-mode labels should render with a readable label plate.");
        Assert(!svg.Contains(">LON-DC2-VeryLongName<", StringComparison.Ordinal), "Icon-mode labels should fit to their compact visual width.");
        Assert(chart.ToPng(options).Length > 64, "Icon-mode labels should render as PNG.");
    }

    private static void TopologyMonitoringStyleSupportsNeutralGroupSurfaces() {
        var chart = new TopologyChart()
            .Id("neutral-groups")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("site", "HQ-NYC (32 DCs)", 64, 72, 220, 92, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Node("dc1", "DC 1", 96, 118, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(14).Height(14))
            .UpdateNode("dc1", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot }
            .MonitoringDashboardStyle()
            .GroupSurfaceStyle(global::ChartForgeX.Topology.TopologyGroupSurfaceStyle.Neutral);
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-visual-style=\"MonitoringDashboard\"", StringComparison.Ordinal), "Neutral group surfaces should compose with monitoring style.");
        Assert(svg.Contains("data-group-symbol=\"globe\"", StringComparison.Ordinal), "Neutral group surfaces should keep reusable group symbols.");
        Assert(svg.Contains("data-cfx-role=\"topology-group-status\"", StringComparison.Ordinal), "Monitoring group headers should expose compact reusable status dots.");
        var surface = System.Xml.Linq.XDocument.Parse(svg).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-group-surface");
        var colors = chart.Theme.Resolve(chart.ThemeMode);
        Assert(surface.RenderedColor("fill").Equals(colors.Surface) && surface.RenderedColor("stroke").WithAlpha(255).Equals(colors.Status.Pass.Fill.WithAlpha(255)),
            "Neutral group surfaces should use the selected theme's main surface and health status border.");
        Assert(surface.RenderedColor("stroke").A == (byte)Math.Round(255 * .5), "Neutral group borders should retain their translucent status treatment.");
        Assert(chart.ToPng(options).Length > 64, "Neutral group surfaces should render as PNG.");
    }

    private static void TopologyGroupStatusDotsUseHealthStatusColor() {
        var chart = new TopologyChart()
            .Id("group-status-color")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("site", "Blue Warning Site", 64, 72, 220, 92, node => node.Status(TopologyHealthStatus.Warning).Symbol("globe").Color(ChartColor.FromHex("#2563EB")))
            .Node("dc1", "DC 1", 96, 118, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(14).Height(14))
            .UpdateNode("dc1", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot }
            .MonitoringDashboardStyle()
            .GroupSurfaceStyle(global::ChartForgeX.Topology.TopologyGroupSurfaceStyle.Neutral);
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-group-status\"", StringComparison.Ordinal), "Monitoring group headers should expose a reusable status dot.");
        Assert(svg.Contains("data-cfx-status=\"Warning\"", StringComparison.Ordinal), "The compact group status dot should preserve health state metadata.");
        var statusDot = System.Xml.Linq.XDocument.Parse(svg).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-group-status");
        Assert(statusDot.RenderedColor("fill").Equals(chart.Theme.Resolve(chart.ThemeMode).Status.Medium.Fill), "Group status dots should use the selected theme's health status color independently of the group accent.");
        Assert(chart.ToPng(options).Length > 64, "Group status dots should render as PNG.");
    }

    private static void TopologyGroupHeadersReserveIconAndStatusSpace() {
        const string longTitle = "Application Tier With Extremely Long Service Owner Title";
        var chart = new TopologyChart()
            .Id("group-header-fit")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("app", longTitle, 52, 72, 260, 92, n => n.Status(TopologyHealthStatus.Critical).Subtitle("Services").Symbol("application").Color(ChartColor.FromHex("#F97316")))
            .Node("svc", "Payments Team", 112, 126, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).GroupId("app").Width(76).Height(44).Symbol("TM"));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle()
            .GroupSurfaceStyle(global::ChartForgeX.Topology.TopologyGroupSurfaceStyle.Neutral);
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-group-status\"", StringComparison.Ordinal), "Monitoring group headers should keep the right-side status marker.");
        Assert(!svg.Contains($">{longTitle}<", StringComparison.Ordinal), "Group header labels should be fitted before they can collide with the symbol or status marker.");
        Assert(svg.Contains("Application", StringComparison.Ordinal), "Fitted group headers should keep the meaningful start of the label.");
        Assert(chart.ToPng(options).Length > 64, "Fitted group headers should render as PNG.");
    }

    private static void TopologyGroupHeadersFitMediumTitlesBeforeTrimming() {
        const string mediumTitle = "SFO-SanFrancisco (11 DCs)";
        var chart = new TopologyChart()
            .Id("group-header-medium-fit")
            .Viewport(new TopologyViewport(520, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("sfo", mediumTitle, 72, 72, 330, 100, node => node.Status(TopologyHealthStatus.Healthy).Symbol("globe"))
            .Node("dc1", "DC 1", 112, 124, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("sfo").Width(18).Height(18))
            .UpdateNode("dc1", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot }
            .MonitoringDashboardStyle()
            .GroupSurfaceStyle(global::ChartForgeX.Topology.TopologyGroupSurfaceStyle.Neutral);
        var svg = chart.ToSvg(options);

        Assert(svg.Contains($">{mediumTitle}<", StringComparison.Ordinal), "Medium-length monitoring group titles should fit by reducing font size before trimming.");
        Assert(chart.ToPng(options).Length > 64, "Medium fitted group headers should render as PNG.");
    }

    private static void TopologyMonitoringDotNodesRenderCompactSymbols() {
        var chart = new TopologyChart()
            .Id("dot-symbols")
            .Viewport(new TopologyViewport(240, 160, 20))
            .Legend((TopologyLegend?)null)
            .Node("dc1", "DC 1", 90, 70, node => node.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(18).Height(18).Symbol("DC"))
            .UpdateNode("dc1", n => n.DisplayMode(TopologyNodeDisplayMode.Dot).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Dot }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-node-symbol\"", StringComparison.Ordinal), "Monitoring dot nodes should render compact reusable symbols when a node has a symbol.");
        Assert(chart.ToPng(options).Length > 64, "Monitoring dot node symbols should render as PNG.");
    }

    private static void TopologyHiddenNodesWorkAsReusableEdgeAnchors() {
        var chart = new TopologyChart()
            .Id("hidden-anchors")
            .Viewport(new TopologyViewport(320, 160, 20))
            .Legend((TopologyLegend?)null)
            .Node("source", "Source", 42, 64, node => node.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("CL"))
            .Node("anchor", "Group Edge Anchor", 238, 84, node => node.Kind(TopologyNodeKind.Generic).Status(TopologyHealthStatus.Unknown).Width(1).Height(1))
            .Edge("source-anchor", "source", "anchor", node => node.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateNode("source", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .UpdateNode("anchor", n => n.DisplayMode(TopologyNodeDisplayMode.Hidden).Badge((string?)null));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-edge-id=\"source-anchor\"", StringComparison.Ordinal), "Hidden anchors should still be usable by edges.");
        Assert(!svg.Contains("data-node-id=\"anchor\"", StringComparison.Ordinal), "Hidden anchors should not render visible node markup.");
        Assert(chart.ToPng(options).Length > 64, "Hidden edge anchors should render as PNG without visible node artifacts.");
    }

}
