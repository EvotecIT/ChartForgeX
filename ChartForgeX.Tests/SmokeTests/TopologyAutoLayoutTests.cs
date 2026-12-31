using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyFitsRenderedTileAdornmentsIntoViewport() {
        var chart = new TopologyChart()
            .Id("tile-fit")
            .Viewport(new TopologyViewport(280, 180, 20))
            .Legend(TopologyLegend.Default())
            .Node("site", "Long Site Name", 108, 120, node => node.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).Subtitle("10.20.2.0/24").Width(64).Height(46).Symbol("S"))
            .UpdateNode("site", n => n.Badge("WAN"));

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeTileSubtitles = true,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile
        };
        var svg = chart.ToSvg(options);
        Assert(!svg.Contains("viewBox=\"0 0 280 180\"", StringComparison.Ordinal), "Topology normalization should expand the viewport for tile labels, subtitle chips, and badges.");
        Assert(svg.Contains("data-cfx-role=\"topology-node-subtitle\"", StringComparison.Ordinal), "Tile subtitle chips should render after viewport fitting.");
        Assert(svg.Contains("data-node-badge=\"WAN\"", StringComparison.Ordinal), "Node badges should still be present after viewport fitting.");
        Assert(!svg.Contains("data-cfx-role=\"legend-entry\"", StringComparison.Ordinal), "Hidden legends should not reserve layout space or render.");
        Assert(chart.ToPng(options).Length > 64, "Viewport-expanded tile adornments should render as PNG.");
    }

    private static void TopologyCanFitDenseContentIntoFixedViewport() {
        var chart = new TopologyChart()
            .Id("fixed-fit")
            .Viewport(new TopologyViewport(320, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("region", "Very Wide Region", 40, 90, 620, 180, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("many sites").Symbol("region"))
            .Node("a", "Left Branch", 80, 156, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("region").Width(92).Height(52).Symbol("S"))
            .Node("b", "Middle Branch", 304, 156, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("region").Width(92).Height(52).Symbol("S"))
            .Node("c", "Right Branch", 528, 156, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("region").Width(92).Height(52).Symbol("S"))
            .Edge("a-c", "a", "c", "188 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("MPLS"));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle()
            .FitContentToViewport();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("width=\"320\"", StringComparison.Ordinal), "Fit-to-viewport topology should preserve the requested SVG width.");
        Assert(svg.Contains("height=\"220\"", StringComparison.Ordinal), "Fit-to-viewport topology should preserve the requested SVG height.");
        Assert(svg.Contains("viewBox=\"0 0 320 220\"", StringComparison.Ordinal), "Fitted SVG and PNG should share the exact authored logical viewport.");
        var envelope = chart.Prepare(options).ToInterchangeEnvelope();
        Assert(envelope.Nodes.All(node => node.X >= 20 && node.Y >= 20 && node.X + node.Width <= 300 && node.Y + node.Height <= 200), "Every fitted node should remain inside the common content padding.");
        var scale = envelope.Nodes[0].Width!.Value / chart.Nodes[0].Width;
        Assert(scale > 0 && scale < 1 && envelope.Nodes.All(node => Math.Abs(node.Width!.Value / chart.Nodes.Single(source => source.Id == node.Id).Width - scale) < .0001), "Fitting should uniformly scale every resolved node.");
        var label = XDocument.Parse(svg).Descendants().First(element => element.Name.LocalName == "text" && element.Ancestors().Any(parent => (string?)parent.Attribute("data-cfx-role") == "topology-node-label"));
        Assert((double?)label.Attribute("font-size") < 11, "Native fitted text should scale together with geometry.");
        Assert(svg.Contains("data-fit-content-to-viewport=\"true\"", StringComparison.Ordinal), "Fit-to-viewport mode should be visible to host validation.");
        var png = chart.ToPng(options);
        ReadPngRgba(png, out var pngWidth, out var pngHeight);
        Assert(pngWidth == 320 && pngHeight == 220, "Fit-to-viewport topology PNG should preserve the requested raster dimensions.");
    }

    private static void TopologyAutoPlacementHelpersBuildReusableRegionalLayouts() {
        var chart = new TopologyChart()
            .Id("auto-regional")
            .Viewport(new TopologyViewport(820, 360, 24))
            .Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.DenseGrouped).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .Group("amer", "AMER", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("47 sites").Symbol("region").Color(ChartColor.FromHex("#16A34A")))
            .Group("emea", "EMEA", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("56 sites").Symbol("region").Color(ChartColor.FromHex("#2563EB")))
            .Group("apac", "APAC", n => n.Status(TopologyHealthStatus.Critical).Subtitle("39 sites").Symbol("region").Color(ChartColor.FromHex("#8B5CF6")))
            .Node("amer-hub", "AMER Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.0.0.0/16").Symbol("H"))
            .Node("amer-west", "NAM West", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).GroupId("amer").Subtitle("10.1.0.0/24").Symbol("S"))
            .Node("emea-hub", "EMEA Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("emea").Subtitle("10.10.0.0/16").Symbol("H"))
            .Node("emea-east", "EU East", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).GroupId("emea").Subtitle("10.10.3.0/24").Symbol("S"))
            .Node("apac-hub", "APAC Hub", n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("apac").Subtitle("10.20.0.0/16").Symbol("H"))
            .Node("anz", "ANZ", n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Critical).GroupId("apac").Subtitle("10.20.2.0/24").Symbol("S"))
            .Edge("amer-emea", "amer-hub", "emea-hub", "24 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("emea-apac", "emea-hub", "apac-hub", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Bidirectional).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));

        var options = new TopologyRenderOptions {
            IncludeLegend = false,
            IncludeTileSubtitles = true,
            NodeDisplayMode = TopologyNodeDisplayMode.Tile,
            IncludeEdgeLabelBackplates = false
        };
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-layout-mode=\"DenseGrouped\"", StringComparison.Ordinal), "Auto-placed regional builders should still use the requested deterministic layout.");
        Assert(svg.Contains("data-group-id=\"amer\"", StringComparison.Ordinal), "Auto-placed regional layouts should render the first group.");
        Assert(svg.Contains("data-node-id=\"amer-hub\"", StringComparison.Ordinal), "Auto-placed regional layouts should render grouped hub nodes.");
        Assert(svg.Contains("data-node-id=\"anz\"", StringComparison.Ordinal), "Auto-placed regional layouts should render grouped branch nodes.");
        Assert(svg.Contains("data-edge-layout-inference=\"source-port target-port\"", StringComparison.Ordinal), "Dense grouped auto placement should infer outside-facing ports for inter-group links.");
        Assert(chart.ToPng(options).Length > 64, "Auto-placed regional layouts should render as PNG.");
    }

}
