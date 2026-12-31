using System;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyRelationshipOverviewSupportsMultilineLabels() {
        var chart = new TopologyChart()
            .Id("relationship-overview")
            .Viewport(new TopologyViewport(1000, 300, 20))
            .Legend(new TopologyLegend("Links")
                .NodeKind("Certificate", TopologyNodeKind.Certificate, ChartColor.FromHex("#2563EB"), "TLS")
                .EdgeKind("Verified", TopologyEdgeKind.CertificateChain, ChartColor.FromHex("#16A34A"), TopologyEdgeLineStyle.Solid)
                .EdgeKind("Risk", TopologyEdgeKind.Mapping, ChartColor.FromHex("#EF4444"), TopologyEdgeLineStyle.Dotted))
            .Node("domain", "ad.evotec.xyz\nPrimary Domain", 380, 96, n => n.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Healthy).Subtitle("Confidence 92%\n24 linked records").Width(240).Height(86).Symbol("D").IconId("chartforgex-identity-directory:domain"))
            .Node("cert", "CN: ad.evotec.xyz\nLet's Encrypt R3", 40, 64, n => n.Kind(TopologyNodeKind.Certificate).Status(TopologyHealthStatus.Healthy).Subtitle("Valid\n62 days left").Width(260).Height(88).Symbol("TLS").IconId("chartforgex-identity-directory:certificate"))
            .Node("finding", "Finding Bundle\n3 Critical + 4 High", 730, 64, n => n.Kind(TopologyNodeKind.Process).Status(TopologyHealthStatus.Critical).Subtitle("TLSv1.0 observed\nEvidence linked").Width(230).Height(88).Symbol("!").Color(ChartColor.FromHex("#EF4444")))
            .Edge("cert-domain", "cert", "domain", "Certificate", n => n.Kind(TopologyEdgeKind.CertificateChain).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("SAN match"))
            .Edge("domain-finding", "domain", "finding", "Observed", n => n.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal).SecondaryLabel("3 sources"))
            .UpdateEdge("cert-domain", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("domain-finding", e => e.LineStyle(TopologyEdgeLineStyle.Dotted))
            .UpdateEdge("domain-finding", e => e.Color(ChartColor.FromHex("#DC2626")));

        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview).SelectedNodeId("domain");
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-canvas-surface-style=\"PanelGrid\"", StringComparison.Ordinal), "Relationship overview topology should render a dashboard-style canvas surface.");
        Assert(svg.Contains("data-node-surface-style=\"AccentBand\"", StringComparison.Ordinal), "Relationship overview topology should render premium tinted node surfaces.");
        Assert(svg.Contains("data-cfx-role=\"topology-node-accent\"", StringComparison.Ordinal), "Relationship overview topology should render native node accent bands.");
        Assert(chart.Prepare(options).ToInterchangeEnvelope().Edges.Any(edge => edge.ResolvedRoute.Count > 4), "Relationship overview topology should retain sampled rounded orthogonal bends in the common scene and semantic geometry.");
        var markers = TopologyEntity(svg, "edge", "domain-finding").Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-marker").ToArray();
        Assert(markers.Length == 1 && (string?)markers[0].Attribute("fill") == "none" && markers[0].Attribute("d")!.Value.Count(character => character == 'L') == 2, "Relationship overview topology should use a native open chevron with two stroked arms.");
        Assert(svg.Contains("data-edge-color=\"#DC2626\"", StringComparison.Ordinal), "Relationship overview topology should support explicit relationship colors independent from health status.");
        Assert(TopologyEdgeLine(svg, "domain-finding").RenderedColor("stroke").ToHex() == "#DC2626", "Relationship overview edge colors should be used by the route renderer while retaining highlight opacity.");
        Assert(markers[0].RenderedColor("stroke").ToHex() == "#DC2626", "Native direction markers should use the explicit relationship color.");
        Assert(svg.Contains(">Links<", StringComparison.Ordinal), "Relationship overview topology should preserve caller-shaped legends.");
        Assert(TopologyRoleTexts(svg, "legend-label").Length == 3, "The common legend should render all caller-shaped relationship entries.");
        Assert(svg.Contains("stroke-dasharray=\"2 5\"", StringComparison.Ordinal), "Relationship overview legends should render caller-specified dotted line styles.");
        Assert(!svg.Contains("data-legend-kind=\"status\"", StringComparison.Ordinal), "Relationship overview legends should not auto-merge every inferred status when the caller supplied a focused legend.");
        Assert(svg.Contains("data-node-icon-id=\"chartforgex-identity-directory:certificate\"", StringComparison.Ordinal), "Relationship overview topology should keep reusable icon ids in SVG metadata.");
        var certificateLabels = TopologyRoleTexts(TopologyEntity(svg, "node", "cert").ToString(), "topology-node-label").Select(text => text.Value).ToArray();
        Assert(certificateLabels.SequenceEqual(new[] { "CN: ad.evotec.xyz", "Let's Encrypt R3" }), "Roomy topology cards should paint both explicit label lines.");
        var domainSubtitles = TopologyRoleTexts(TopologyEntity(svg, "node", "domain").ToString(), "topology-node-subtitle").Select(text => text.Value).ToArray();
        Assert(domainSubtitles.SequenceEqual(new[] { "Confidence 92%", "24 linked records" }), "Roomy topology cards should paint both explicit subtitle lines.");
        Assert(svg.Contains("data-edge-line-style=\"Dotted\"", StringComparison.Ordinal), "Relationship overview topology should keep typed dotted relationship links.");
        var selectedDomain = TopologyEntity(svg, "node", "domain");
        Assert((string?)selectedDomain.Attribute("data-cfx-selected") == "true"
            && selectedDomain.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-node-surface" && (double?)element.Attribute("stroke-width") > 2),
            "Relationship overview preset should expose selected records and paint a stronger selection outline.");
        Assert(chart.ToPng(options).Length > 64, "Relationship overview topology should render multiline cards as PNG.");
    }

    private static void TopologyRelationshipOverviewLabelLeadersPointBackToEdges() {
        var chart = new TopologyChart()
            .Id("relationship-label-leaders")
            .Viewport(new TopologyViewport(460, 240, 20))
            .Node("source", "Source", 52, 92, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(112).Height(62))
            .Node("target", "Target", 292, 92, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(112).Height(62))
            .Edge("source-target", "source", "target", "publishes", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("exports"))
            .UpdateEdge("source-target", e => e.LabelOffsetX(0).LabelOffsetY(-78))
            .UpdateEdge("source-target", e => e.Color(ChartColor.FromHex("#2563EB")));

        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview);
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-cfx-role=\"topology-edge-label-leader\"", StringComparison.Ordinal), "Displaced relationship overview edge labels should point back to their edge route.");
        Assert(svg.Contains("data-label-leader=\"true\"", StringComparison.Ordinal), "SVG edge label metadata should expose when a leader was rendered.");
        Assert(svg.Contains("data-label-anchor-x=\"", StringComparison.Ordinal) && svg.Contains("data-label-anchor-y=\"", StringComparison.Ordinal), "SVG edge label metadata should expose the edge anchor used by label leaders.");
        Assert(!chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false }).Contains("topology-edge-label-leader", StringComparison.Ordinal), "Default topology render options should not add extra label leaders unless requested by a preset or caller.");
        Assert(chart.ToPng(options).Length > 64, "PNG topology output should render displaced label leaders.");
    }

    private static void TopologyRelationshipOverviewLabelLeadersSupportAnnotationAnchors() {
        var chart = new TopologyChart()
            .Id("relationship-label-anchor-node")
            .Viewport(new TopologyViewport(520, 260, 20))
            .Node("source", "Source", 54, 92, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(122).Height(64))
            .Node("target", "Target", 330, 92, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(122).Height(64))
            .Edge("source-target", "source", "target", "publishes", n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel("exports"))
            .UpdateEdge("source-target", e => e.LabelOffsetX(0).LabelOffsetY(-86))
            .UpdateEdge("source-target", edge => edge.LabelAnchorNodeId("target"));

        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview);
        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-label-anchor-node-id=\"target\"", StringComparison.Ordinal), "Displaced edge labels should be able to anchor leader lines to a node boundary.");
        Assert(svg.Contains("data-label-leader=\"true\"", StringComparison.Ordinal), "Node-anchored displaced labels should render leader lines in relationship overview mode.");
        Assert(chart.ToPng(options).Length > 64, "PNG topology output should render node-anchored label leaders.");

        chart.UpdateEdge("source-target", edge => edge.LabelAnchorNodeId(null).LabelAnchor(new ChartPoint(270, 120)));
        svg = chart.ToSvg(options);
        Assert(svg.Contains("data-label-anchor-override=\"true\"", StringComparison.Ordinal), "Displaced edge labels should expose explicit point anchors for annotation-style placement.");
        Assert(svg.Contains("data-label-anchor-x=\"270\"", StringComparison.Ordinal), "Explicit point anchors should drive SVG label-leader metadata.");

        chart.UpdateEdge("source-target", edge => edge.LabelAnchor(null).LabelAnchorNodeId(null));
        svg = chart.ToSvg(options);
        Assert(svg.Contains("data-label-anchor-override=\"false\"", StringComparison.Ordinal), "Clearing a label anchor should restore route-based leader placement.");
        Assert(!svg.Contains("data-label-anchor-node-id=\"target\"", StringComparison.Ordinal), "Clearing a label anchor should remove the node anchor metadata.");
    }

    private static void TopologyRelationshipOverviewLabelAnchorsFollowLayoutTransforms() {
        var shifted = new TopologyChart()
            .Id("relationship-label-anchor-shift")
            .Title("Shifted Anchor")
            .Viewport(new TopologyViewport(360, 230, 20))
            .Node("source", "Source", 0, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(92).Height(54))
            .Node("target", "Target", 180, 0, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Width(92).Height(54))
            .Edge("source-target", "source", "target", "observes", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight))
            .UpdateEdge("source-target", e => e.LabelOffsetX(0).LabelOffsetY(-64))
            .UpdateEdge("source-target", edge => edge.LabelAnchor(new ChartPoint(100, 30)));

        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview);
        var shiftedSvg = shifted.ToSvg(options);
        var shiftedAnchorY = GetAttribute(shiftedSvg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"source-target\"", "data-label-anchor-y");
        Assert(shiftedAnchorY > 90, "Explicit edge-label anchors should shift with normalized chart content.");

        var mirrored = new TopologyChart()
            .Id("relationship-label-anchor-mirror")
            .Viewport(new TopologyViewport(420, 260, 20))
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.RightToLeft)
            .Node("source", "Source", n => n.Kind(TopologyNodeKind.Namespace).Status(TopologyHealthStatus.Healthy).Width(92).Height(54))
            .Node("target", "Target", n => n.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).Width(92).Height(54))
            .Edge("source-target", "source", "target", "observes", n => n.Kind(TopologyEdgeKind.Link).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal))
            .UpdateEdge("source-target", e => e.LabelOffsetX(0).LabelOffsetY(-64))
            .UpdateEdge("source-target", edge => edge.LabelAnchor(new ChartPoint(90, 120)));
        mirrored.Nodes[0].Metadata["layer"] = "0";
        mirrored.Nodes[1].Metadata["layer"] = "1";

        var mirroredSvg = mirrored.ToSvg(options);
        var mirroredAnchorX = GetAttribute(mirroredSvg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"source-target\"", "data-label-anchor-x");
        var rightSource = mirrored.Prepare(options).Analyze().Nodes.Single(node => node.Id == "source").Bounds;
        mirrored.LayoutDirection = TopologyLayoutDirection.LeftToRight;
        var leftSvg = mirrored.ToSvg(options);
        var leftAnchor = GetAttribute(leftSvg, "data-cfx-role=\"topology-edge-label\" data-edge-id=\"source-target\"", "data-label-anchor-x");
        var leftSource = mirrored.Prepare(options).Analyze().Nodes.Single(node => node.Id == "source").Bounds;
        Assert(Math.Abs(mirroredAnchorX - rightSource.X - rightSource.Width / 2 + leftAnchor - leftSource.X - leftSource.Width / 2) < .001,
            "Explicit edge-label anchors should mirror relative to their nodes in naturally framed layouts.");
    }
}
