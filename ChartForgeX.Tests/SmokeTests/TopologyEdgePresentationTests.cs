using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyMonitoringStyleCompactsHierarchyEdges() {
        var chart = new TopologyChart()
            .Id("monitoring-edges")
            .Viewport(new TopologyViewport(360, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("hub", "Hub", 60, 64, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(58).Height(46).Symbol("H"))
            .Node("branch", "Branch", 230, 64, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Healthy).Width(58).Height(46).Symbol("S"))
            .Edge("hierarchy", "hub", "branch", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("hierarchy", e => e.Muted());

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        Assert(TopologyEdgeLine(svg, "hierarchy").RenderedColor("stroke").WithAlpha(255).ToHex() == "#CBD5E1", "Monitoring style should use a lighter hierarchy edge color.");
        Assert(svg.Contains("stroke-width=\"1.05\"", StringComparison.Ordinal), "Monitoring style should render muted hierarchy edges thinner than primary paths.");
        Assert(chart.ToPng(options).Length > 64, "Compact monitoring hierarchy edges should render as PNG.");
    }

    private static void TopologySubtleEdgesPreserveStatusColor() {
        var chart = new TopologyChart()
            .Id("subtle-edge")
            .Viewport(new TopologyViewport(300, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 60, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "B", 200, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Edge("fan", "a", "b", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("fan", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("fan", e => e.Emphasis(TopologyEdgeEmphasis.Subtle));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabels = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-edge-emphasis=\"Subtle\"", StringComparison.Ordinal), "Subtle edges should expose reusable emphasis metadata.");
        Assert(TopologyEdgeLine(svg, "fan").RenderedColor("stroke").WithAlpha(255).Equals(chart.Theme.Resolve(chart.ThemeMode).Status.Pass.Fill.WithAlpha(255)), "Subtle edges should preserve the selected theme's health status color.");
        Assert(svg.Contains("stroke-width=\"1.05\"", StringComparison.Ordinal), "Subtle monitoring edges should render with a lower visual weight.");
        Assert(TopologyEdgeLine(svg, "fan").RenderedColor("stroke").A == (byte)Math.Round(255 * .48), "Subtle monitoring edges should render below normal opacity.");
        Assert(chart.ToPng(options).Length > 64, "Subtle status-preserving edges should render as PNG.");
    }

    private static void TopologyEdgesCanBeStyledByKind() {
        var chart = new TopologyChart()
            .Id("kind-edge-style")
            .Viewport(new TopologyViewport(360, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("hub", "Hub", 60, 64, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(58).Height(46).Symbol("H"))
            .Node("site", "Site", 230, 64, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).Width(58).Height(46).Symbol("S"))
            .Edge("dependency", "hub", "site", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Curved))
            .UpdateEdges(TopologyEdgeKind.Dependency, e => e.LineStyle(TopologyEdgeLineStyle.Dashed).Emphasis(TopologyEdgeEmphasis.Subtle).Color(ChartColor.FromHex("#64748B")));

        var options = new TopologyRenderOptions { IncludeLegend = false, NodeDisplayMode = TopologyNodeDisplayMode.Tile }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-edge-line-style=\"Dashed\"", StringComparison.Ordinal), "Bulk edge-kind styling should apply reusable line style metadata.");
        Assert(svg.Contains("data-edge-emphasis=\"Subtle\"", StringComparison.Ordinal), "Bulk edge-kind styling should apply reusable edge emphasis metadata.");
        Assert(svg.Contains("data-edge-color=\"#64748B\"", StringComparison.Ordinal), "Bulk edge-kind styling should apply reusable relationship colors.");
        Assert(TopologyEdgeLine(svg, "dependency").RenderedColor("stroke").ToHex() == "#64748B", "Bulk edge-kind colors should drive SVG route color.");
        Assert(chart.ToPng(options).Length > 64, "Bulk edge-kind styling should render as PNG.");

        chart.Edges[0].IsMuted = true;
        var mutedSvg = chart.ToSvg(options);
        Assert(TopologyEdgeLine(mutedSvg, "dependency").RenderedColor("stroke").WithAlpha(255).ToHex() == "#CBD5E1", "Muted monitoring edges should render neutral even when the caller supplied an explicit edge color.");
        Assert(TopologyEntity(mutedSvg, "edge", "dependency").Attribute("data-edge-color")!.Value == "#64748B", "Authored color metadata should remain available when the visual muted state overrides its paint.");
    }

    private static void TopologyEdgesRenderByVisualPriority() {
        var chart = new TopologyChart()
            .Id("edge-render-priority")
            .Viewport(new TopologyViewport(360, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 70, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(58).Height(46).Symbol("H"))
            .Node("b", "B", 230, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(58).Height(46).Symbol("H"))
            .Edge("selected-healthy", "a", "b", "selected", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .Edge("dependency-context", "a", "b", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Curved))
            .Edge("critical-route", "a", "b", "critical", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Curved))
            .UpdateEdges(TopologyEdgeKind.Dependency, e => e.Emphasis(TopologyEdgeEmphasis.Subtle));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle()
            .SelectedEdgeId("selected-healthy");
        var svg = chart.ToSvg(options);
        var dependencyIndex = svg.IndexOf("data-edge-id=\"dependency-context\"", StringComparison.Ordinal);
        var criticalIndex = svg.IndexOf("data-edge-id=\"critical-route\"", StringComparison.Ordinal);
        var selectedIndex = svg.IndexOf("data-edge-id=\"selected-healthy\"", StringComparison.Ordinal);

        Assert(dependencyIndex >= 0 && criticalIndex >= 0 && selectedIndex >= 0, "Priority render test should include all routes.");
        Assert(dependencyIndex < criticalIndex, "Subtle dependency context should render below critical routes.");
        Assert(criticalIndex < selectedIndex, "Selected routes should render above critical routes even when declared first.");
        Assert(svg.Contains("data-edge-render-order=\"2\"", StringComparison.Ordinal), "SVG should expose route render order metadata for host validation.");
        var criticalLabelIndex = svg.IndexOf("data-edge-id=\"critical-route\"", selectedIndex + 1, StringComparison.Ordinal);
        var selectedLabelIndex = svg.LastIndexOf("data-edge-id=\"selected-healthy\"", StringComparison.Ordinal);
        Assert(criticalLabelIndex >= 0 && selectedLabelIndex >= 0 && criticalLabelIndex < selectedLabelIndex, "Edge labels should render in the same priority order as routes.");
        Assert(svg.Contains("data-edge-label-render-order=\"2\"", StringComparison.Ordinal), "SVG should expose edge-label render order metadata for host validation.");
        Assert(chart.ToPng(options).Length > 64, "Priority-ordered edges should render as PNG.");
    }

    private static void TopologyEdgeLabelsPlaceByVisualPriority() {
        var chart = new TopologyChart()
            .Id("edge-label-placement-priority")
            .Viewport(new TopologyViewport(420, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 60, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(52).Height(42).Symbol("H"))
            .Node("b", "B", 310, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(52).Height(42).Symbol("H"))
            .Edge("context", "a", "b", "context", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.None).Routing(TopologyEdgeRouting.Straight))
            .Edge("critical", "a", "b", "critical", n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdges(TopologyEdgeKind.Dependency, e => e.Emphasis(TopologyEdgeEmphasis.Subtle));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = true }
            .MonitoringDashboardStyle();
        options.IncludeEdgeLabelBackplates = true;
        var svg = chart.ToSvg(options);
        var criticalY = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"critical\"", "data-label-y");
        var contextY = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"context\"", "data-label-y");

        Assert(Math.Abs(criticalY - contextY) > 20, "Priority-placed labels should keep critical and subtle context labels on separate readable lanes.");
        Assert(svg.IndexOf("data-edge-id=\"context\"", StringComparison.Ordinal) < svg.LastIndexOf("data-edge-id=\"critical\"", StringComparison.Ordinal), "Critical edge labels should render after subtle context labels.");
        Assert(chart.ToPng(options).Length > 64, "Priority-placed edge labels should render as PNG.");
    }

    private static void TopologyEdgeLabelsSupportReusableOffsets() {
        var chart = new TopologyChart()
            .Id("label-offsets")
            .Viewport(new TopologyViewport(360, 200, 20))
            .Legend((TopologyLegend?)null)
            .Node("source", "Source", 56, 80, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(62).Height(46).Symbol("H"))
            .Node("target", "Target", 242, 80, n => n.Kind(TopologyNodeKind.Branch).Status(TopologyHealthStatus.Warning).Width(62).Height(46).Symbol("S"))
            .Edge("link", "source", "target", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS"))
            .UpdateEdge("link", e => e.LabelOffsetX(24).LabelOffsetY(-18));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-label-offset-x=\"24\"", StringComparison.Ordinal), "Edge label offsets should be emitted for host validation.");
        Assert(svg.Contains("data-label-offset-y=\"-18\"", StringComparison.Ordinal), "Edge label offsets should support vertical placement control.");
        Assert(svg.Contains(">82 ms<", StringComparison.Ordinal), "Offset edge labels should still render their primary text.");
        Assert(chart.ToPng(options).Length > 64, "Offset edge labels should render as PNG.");
    }

    private static void TopologyEdgeLabelsAvoidGroupHeaders() {
        var chart = new TopologyChart()
            .Id("label-group-headers")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("site", "HQ-NYC", 50, 48, 250, 140, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("32 DCs"))
            .Node("dc1", "DC1", 82, 72, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(46).Height(40).Symbol("DC"))
            .Node("dc2", "DC2", 220, 72, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).GroupId("site").Width(46).Height(40).Symbol("DC"))
            .Edge("rep", "dc1", "dc2", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:312").TertiaryLabel("7m ago"));

        var prepared = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }.MonitoringDashboardStyle());
        ScatterBubbleColorRenderingTests.Capture(prepared.Visual, "topology-edge-label-painted-headers");
        var badge = prepared.Visual.Scene.Regions.Single(region => region.Id == "rep-label").Bounds;
        var headers = prepared.Visual.Scene.Nodes.OfType<VisualSceneText>().Where(text => text.Role is "topology-group-label" or "topology-group-subtitle").ToArray();
        Assert(headers.Length == 2, "The fixture must paint both the site title and subtitle.");
        foreach (var header in headers) {
            var bounds = PaintedBounds(header);
            Assert(bounds.Width > 0 && bounds.Height > 0, "The group-header fixture must contain measured visible captions.");
            Assert(!Overlaps(badge, bounds), "The complete edge-label badge must avoid the measured site title and subtitle.");
        }
        var labels = prepared.Visual.Scene.Nodes.OfType<VisualSceneText>().Where(text => text.Role == "topology-edge-label-text").ToArray();
        Assert(labels.Length == 3, "Header-aware edge labels must retain all three authored lines.");
        foreach (var label in labels) {
            var bounds = PaintedBounds(label);
            Assert(bounds.Left >= badge.Left && bounds.Right <= badge.Right && bounds.Top >= badge.Top && bounds.Bottom <= badge.Bottom,
                "The reserved label badge must contain its actual painted text.");
        }
        var svg = prepared.ToSvg();
        Assert(Math.Abs(GetAttribute(svg, "data-cfx-source-id=\"rep-label\"", "data-label-x") - (badge.Left + badge.Width / 2)) < .001 &&
            Math.Abs(GetAttribute(svg, "data-cfx-source-id=\"rep-label\"", "data-label-y") - (badge.Top + badge.Height / 2)) < .001,
            "SVG must expose the same prepared badge bounds used for header avoidance.");
        Assert(prepared.ToPng().Length > 64, "The same prepared header-aware label layout should render as PNG.");

        static ChartRect PaintedBounds(VisualSceneText text) => new(text.LineLeft(text.Text.Lines[0]),
            text.Baseline - text.Text.Ascent, text.Text.Metrics.Width, text.Text.Metrics.Height);
        static bool Overlaps(ChartRect a, ChartRect b) => a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;
    }

    private static void TopologyMultilineEdgeLabelsAvoidOwnRoute() {
        var chart = new TopologyChart()
            .Id("label-own-route")
            .Viewport(new TopologyViewport(420, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 42, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("right", "Right", 320, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Edge("rep", "left", "right", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:312").TertiaryLabel("7m ago"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        var y = GetAttribute(svg, "data-edge-id=\"rep\"", "data-label-y");

        Assert(Math.Abs(y - 92) > 30, "Monitoring multi-line edge labels should reserve enough clearance from their own route instead of sitting directly on the line.");
        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-clearance\"", StringComparison.Ordinal), "No-plate stacked monitoring labels should still mask routes behind the text block.");
        Assert(chart.ToPng(options).Length > 64, "Own-route-aware multi-line labels should render as PNG.");
    }

    private static void TopologyTwoLineEdgeLabelsReserveRouteClearance() {
        var chart = new TopologyChart()
            .Id("label-two-line-route")
            .Viewport(new TopologyViewport(420, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 42, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("H"))
            .Node("right", "Right", 320, 70, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("H"))
            .Edge("wan", "left", "right", "142 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);
        var y = GetAttribute(svg, "data-edge-id=\"wan\"", "data-label-y");

        Assert(Math.Abs(y - 92) > 30, "Two-line monitoring labels should not allow the route to pass between the primary and secondary text.");
        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-clearance\"", StringComparison.Ordinal), "Two-line no-plate monitoring labels should reserve a subtle route clearance mask.");
        Assert(chart.ToPng(options).Length > 64, "Two-line route-clearance labels should render as PNG.");
    }

    private static void TopologyEdgeLabelClearanceUsesGroupSurface() {
        var chart = new TopologyChart()
            .Id("label-clearance-surface")
            .Viewport(new TopologyViewport(420, 220, 20))
            .Legend((TopologyLegend?)null)
            .Group("region", "Region", 50, 44, 320, 130, n => n.Status(TopologyHealthStatus.Healthy).Subtitle("2 sites").Symbol("region"))
            .Node("left", "Left", 92, 92, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).GroupId("region").Width(44).Height(44).Symbol("H"))
            .Node("right", "Right", 278, 92, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).GroupId("region").Width(44).Height(44).Symbol("H"))
            .Edge("wan", "left", "right", "142 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-clearance\"", StringComparison.Ordinal), "Grouped stacked labels should still render route clearance.");
        Assert(svg.Contains("data-clearance-surface=\"group\"", StringComparison.Ordinal), "Route clearance masks inside a group should use the group surface instead of a white page patch.");
        Assert(svg.Contains("data-clearance-group-id=\"region\"", StringComparison.Ordinal), "Route clearance masks should expose the matched group for host validation.");
        Assert(chart.ToPng(options).Length > 64, "Group-surface route clearance should render as PNG.");
    }

    private static void TopologyMonitoringEdgeLabelBackplatesAreVisible() {
        var chart = new TopologyChart()
            .Id("label-plates")
            .Viewport(new TopologyViewport(420, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("left", "Left", 42, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("right", "Right", 320, 70, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Edge("rep", "left", "right", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("Q:312").TertiaryLabel("7m ago"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = true }
            .MonitoringDashboardStyle();
        options.IncludeEdgeLabelBackplates = true;
        var svg = chart.ToSvg(options);

        var plate = System.Xml.Linq.XDocument.Parse(svg).Descendants().Single(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-label-surface");
        Assert(plate.RenderedColor("stroke").A == (byte)Math.Round(255 * TopologyRenderPrimitives.EdgeLabelBackplateMonitoringStrokeOpacity),
            "Monitoring edge label backplates should retain their visible lightweight border opacity.");
        Assert(chart.ToPng(options).Length > 64, "Visible monitoring edge label backplates should render as PNG.");
    }

    private static void TopologyMonitoringEdgeLabelsUseTextHalos() {
        var chart = new TopologyChart()
            .Id("label-halos")
            .Viewport(new TopologyViewport(360, 180, 20))
            .Legend((TopologyLegend?)null)
            .Node("amer", "AMER Hub", 54, 72, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Healthy).Width(66).Height(48).Symbol("H"))
            .Node("emea", "EMEA Hub", 240, 72, n => n.Kind(TopologyNodeKind.Hub).Status(TopologyHealthStatus.Warning).Width(66).Height(48).Symbol("H"))
            .Edge("wan", "amer", "emea", "82 ms", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight).SecondaryLabel("MPLS"));

        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-text\"", StringComparison.Ordinal), "Monitoring edge labels should expose reusable text roles.");
        var labelText = System.Xml.Linq.XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text" && element.AncestorsAndSelf().Any(owner => (string?)owner.Attribute("data-cfx-role") == "topology-edge-label-text")).ToArray();
        Assert(labelText.Length > 0 && labelText.All(element => element.Attribute("stroke") != null && (double?)element.Attribute("stroke-width") > 0), "Monitoring labels without backplates should render a halo for readability over links.");
        Assert(svg.Contains("paint-order=\"stroke\"", StringComparison.Ordinal), "SVG label halos should use stroke paint order instead of opaque cards.");
        Assert(chart.ToPng(options).Length > 64, "Monitoring halo edge labels should render as PNG.");
    }

    private static void TopologyMonitoringRoutesUseHalosForCrossingPaths() {
        var chart = new TopologyChart()
            .Id("route-halos")
            .Viewport(new TopologyViewport(360, 220, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 70, 60, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Node("b", "B", 246, 60, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(44).Height(44).Symbol("DC"))
            .Node("c", "C", 70, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Critical).Width(44).Height(44).Symbol("DC"))
            .Node("d", "D", 246, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(44).Height(44).Symbol("DC"))
            .Edge("a-d", "a", "d", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("c-b", "c", "b", "238 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        Assert(svg.Contains("data-cfx-role=\"topology-edge-route-halo\"", StringComparison.Ordinal), "Monitoring topology routes should render route halos so crossing paths remain separated.");
        Assert(svg.Contains("data-cfx-role=\"topology-edge-line-ambient-halo\"", StringComparison.Ordinal) && svg.Contains("data-cfx-role=\"topology-edge-line-highlight\"", StringComparison.Ordinal), "Monitoring topology routes should render shared premium edge layers in addition to clearance halos.");
        Assert(chart.ToPng(options).Length > 64, "Monitoring route halos should render as PNG.");
    }

    private static void TopologyMonitoringEdgeLabelsReserveReadableGaps() {
        var chart = new TopologyChart()
            .Id("label-gaps")
            .Viewport(new TopologyViewport(360, 240, 20))
            .Legend((TopologyLegend?)null)
            .Node("a", "A", 64, 62, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(40).Height(40).Symbol("DC"))
            .Node("b", "B", 256, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Width(40).Height(40).Symbol("DC"))
            .Node("c", "C", 64, 150, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(40).Height(40).Symbol("DC"))
            .Node("d", "D", 256, 62, n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Warning).Width(40).Height(40).Symbol("DC"))
            .Edge("first", "a", "b", "105 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .Edge("second", "c", "d", "107 ms", n => n.Kind(TopologyEdgeKind.Replication).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));

        var options = new TopologyRenderOptions { IncludeLegend = false }
            .MonitoringDashboardStyle();
        var svg = chart.ToSvg(options);

        var firstX = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"first\"", "data-label-x");
        var firstY = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"first\"", "data-label-y");
        var secondX = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"second\"", "data-label-x");
        var secondY = GetAttribute(svg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"second\"", "data-label-y");
        var distance = Math.Sqrt(Math.Pow(firstX - secondX, 2) + Math.Pow(firstY - secondY, 2));
        Assert(distance >= 28, "Monitoring edge labels with the same natural midpoint should reserve a readable gap instead of stacking on top of each other.");
        Assert(chart.ToPng(options).Length > 64, "Monitoring edge label gap placement should render as PNG.");
    }

}
