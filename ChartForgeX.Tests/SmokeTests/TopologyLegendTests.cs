using System;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyNodesCanBeStyledByKindAndReflectedInLegends() {
        var chart = new TopologyChart()
            .Id("styled-node-kind-map")
            .Viewport(new TopologyViewport(560, 340, 24))
            .Node("cert-a", "Certificate A", 90, 120, node => node.Kind(TopologyNodeKind.Certificate).Status(TopologyHealthStatus.Healthy).Symbol("TLS"))
            .Node("cert-b", "Certificate B", 300, 120, node => node.Kind(TopologyNodeKind.Certificate).Status(TopologyHealthStatus.Warning).Symbol("TLS"))
            .Node("risk", "Risk", 300, 220, node => node.Kind(TopologyNodeKind.Process).Status(TopologyHealthStatus.Critical).Symbol("!"))
            .Edge("cert-risk", "cert-a", "risk", "flags", node => node.Kind(TopologyEdgeKind.Mapping).Status(TopologyHealthStatus.Critical).Direction(VisualLinkDirection.Forward))
            .UpdateNodes(TopologyNodeKind.Certificate, n => n.Color(ChartColor.FromHex("#2563EB")).BackgroundColor(ChartColor.FromHex("#EFF6FF")));

        var svg = chart.ToSvg(new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto });
        Assert(svg.Contains("data-node-color=\"#2563EB\"", StringComparison.Ordinal), "Bulk node-kind styling should apply reusable node accent colors.");
        Assert(svg.Contains("data-node-background-color=\"#EFF6FF\"", StringComparison.Ordinal), "Bulk node-kind styling should apply reusable node backgrounds.");
        var legend = TopologyLegendMarkup(svg);
        Assert(TopologyRenderPrimitives.LegendColumnCount(TopologyLegend.Infer(chart), 512) == 2, "Topology legends should reduce column count when the available width would crowd markers and labels.");
        Assert(TopologyRenderPrimitives.LegendColumnWidth(TopologyRenderPrimitives.LegendMaxWidth, TopologyRenderPrimitives.LegendColumns) >= 200, "Wide topology legends should keep enough room between icon markers and neighboring labels.");
        Assert(SvgHasAttributes(legend, "data-cfx-role=\"topology-legend-node\" width=\"10\" height=\"10\""), "Topology node legend markers should fit the common measured swatch.");
        Assert(legend.Contains(">TLS Certificate<", StringComparison.Ordinal), "Topology auto legend should include the styled node symbol and kind.");
        Assert(legend.Contains("stroke=\"#2563EB\"", StringComparison.Ordinal), "Topology auto legend should reuse a shared node-kind accent color.");
        Assert(legend.Contains("fill=\"#EFF6FF\"", StringComparison.Ordinal), "Topology auto legend should reuse a shared node-kind background color.");
        Assert(chart.ToPng(new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto }).Length > 64, "Styled node-kind legends should render as PNG.");
    }

    private static void TopologyInferredLegendsUseSharedEdgeKindStyling() {
        var chart = new TopologyChart()
            .Id("styled-relationship-map")
            .Title("Styled Relationship Map")
            .Viewport(new TopologyViewport(560, 340, 24))
            .Node("app", "Application", 80, 110, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Healthy).Symbol("APP"))
            .Node("db", "Database", 300, 90, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).Symbol("SQL"))
            .Node("queue", "Queue", 300, 180, n => n.Kind(TopologyNodeKind.Service).Status(TopologyHealthStatus.Warning).Symbol("Q"))
            .Edge("app-db", "app", "db", "reads", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .Edge("app-queue", "app", "queue", "publishes", n => n.Kind(TopologyEdgeKind.Dependency).Status(TopologyHealthStatus.Warning).Direction(VisualLinkDirection.Forward))
            .UpdateEdges(TopologyEdgeKind.Dependency, e => e.LineStyle(TopologyEdgeLineStyle.Dotted).Color(ChartColor.FromHex("#64748B")));

        var svg = chart.ToSvg(new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto });
        var legend = TopologyLegendMarkup(svg);
        Assert(legend.Contains(">Dependency<", StringComparison.Ordinal), "Topology auto legend should include the styled edge kind.");
        Assert(legend.Contains("stroke=\"#64748B\"", StringComparison.Ordinal), "Topology auto legend should reuse a shared edge-kind color.");
        Assert(legend.Contains("stroke-dasharray=\"2 5\"", StringComparison.Ordinal), "Topology auto legend should reuse a shared edge-kind line style.");
        Assert(chart.ToPng(new TopologyRenderOptions { LegendMode = TopologyLegendMode.Auto }).Length > 64, "Styled inferred topology legends should render as PNG.");
    }

    private static void TopologyMergedLegendsEnrichExplicitItems() {
        var catalog = TopologyIconCatalog.Default();
        var chart = new TopologyChart()
            .Id("merged-legend-style")
            .Viewport(new TopologyViewport(560, 340, 24))
            .Legend(new TopologyLegend("Focused Legend")
                .NodeKind("Certificates", TopologyNodeKind.Certificate)
                .EdgeKind("Ownership path", TopologyEdgeKind.Ownership)
                .EdgeKind("Observed path", TopologyEdgeKind.Mapping))
            .Node("cert-a", "Certificate A", 90, 120, node => node.Kind(TopologyNodeKind.Certificate).Status(TopologyHealthStatus.Healthy))
            .Node("cert-b", "Certificate B", 300, 120, node => node.Kind(TopologyNodeKind.Certificate).Status(TopologyHealthStatus.Warning))
            .Node("owner", "Owner", 300, 220, node => node.Kind(TopologyNodeKind.Person).Status(TopologyHealthStatus.Healthy))
            .Edge("cert-owner", "cert-a", "owner", "owned by", node => node.Kind(TopologyEdgeKind.Ownership).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward))
            .UpdateNodes(TopologyNodeKind.Certificate, n => n.Color(ChartColor.FromHex("#2563EB")).BackgroundColor(ChartColor.FromHex("#EFF6FF")))
            .NodesOfKindIcon(TopologyNodeKind.Certificate, "common:certificate", catalog)
            .UpdateEdges(TopologyEdgeKind.Ownership, e => e.LineStyle(TopologyEdgeLineStyle.Dashed).Color(ChartColor.FromHex("#7C3AED")));

        var svg = chart.ToSvg(new TopologyRenderOptions { IconCatalog = catalog, LegendMode = TopologyLegendMode.Merge });
        var legend = TopologyLegendMarkup(svg);
        Assert(legend.Contains(">Focused Legend<", StringComparison.Ordinal), "Topology merged legends should preserve explicit titles.");
        Assert(legend.Contains(">Certificates<", StringComparison.Ordinal), "Topology merged legends should preserve explicit node labels.");
        Assert(legend.Contains("data-legend-icon-id=\"common:certificate\"", StringComparison.Ordinal), "Topology merged legends should enrich explicit node items with inferred icons.");
        Assert(legend.Contains("fill=\"#EFF6FF\"", StringComparison.Ordinal), "Topology merged legends should enrich explicit node items with inferred backgrounds.");
        Assert(legend.Contains(">Ownership path<", StringComparison.Ordinal), "Topology merged legends should preserve explicit edge labels.");
        Assert(legend.Contains("stroke=\"#7C3AED\"", StringComparison.Ordinal), "Topology merged legends should enrich explicit edge items with inferred colors.");
        Assert(legend.Contains("stroke-dasharray=\"8 5\"", StringComparison.Ordinal), "Topology merged legends should enrich explicit edge items with inferred line styles.");
        Assert(CountOccurrences(legend, ">Certificates<") == 1, "Topology merged legends should not duplicate enriched explicit node items.");
        var focusedSvg = chart.ToSvg(new TopologyRenderOptions { IconCatalog = catalog, LegendMode = TopologyLegendMode.Enrich });
        var focusedLegend = TopologyLegendMarkup(focusedSvg);
        Assert(focusedLegend.Contains("data-legend-icon-id=\"common:certificate\"", StringComparison.Ordinal), "Topology enriched legends should fill explicit marker details.");
        Assert(focusedLegend.Contains("stroke=\"#7C3AED\"", StringComparison.Ordinal), "Topology enriched legends should fill explicit edge details.");
        Assert(focusedLegend.Contains(">Observed path<", StringComparison.Ordinal), "Topology focused legends should retain caller-authored edge-kind labels even when no matching edge is present.");
        Assert(!focusedLegend.Contains(">Person<", StringComparison.Ordinal), "Topology enriched legends should not add unrelated inferred items to focused legends.");
        Assert(chart.ToPng(new TopologyRenderOptions { IconCatalog = catalog, LegendMode = TopologyLegendMode.Merge }).Length > 64, "Enriched merged topology legends should render as PNG.");
    }
}
