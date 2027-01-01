using System;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

/// <summary>A native crossing handoff with unchanged logical relationships and editable paint policy.</summary>
public static class TopologyCrossingPaintRecipe {
    /// <summary>Creates compact or wide Arc, Gap or ordinary native paint in either theme.</summary>
    public static TopologyChart Create(string variant = "wide-arc", ThemeMode mode = ThemeMode.Light) {
        variant = variant == "wide" ? "wide-arc" : variant == "compact" ? "compact-arc" : variant;
        if (variant is not ("wide-arc" or "compact-arc" or "wide-gap" or "compact-gap" or "wide-none" or "compact-none")) throw new ArgumentOutOfRangeException(nameof(variant));
        var chart = new TopologyChart().Id("native-crossing-handoff").Title("Independent handoffs")
            .Viewport(new TopologyViewport(variant.StartsWith("compact", StringComparison.Ordinal) ? 390 : 760, 460, 24)).LayoutMode(TopologyLayoutMode.Manual)
            .Theme(VisualTheme.Graphite()).ThemeMode(mode).Legend((TopologyLegend?)null);
        chart.Node("receive", "Receive", 60, 200, n => n.Width(110).Height(50)).Node("send", "Send", 590, 200, n => n.Width(110).Height(50))
            .Node("check", "Check", 330, 50, n => n.Width(110).Height(50)).Node("finish", "Finish", 330, 350, n => n.Width(110).Height(50));
        foreach (var node in chart.Nodes) { node.Kind = TopologyNodeKind.Generic; node.ShowStatusBadge = false; }
        chart.Edge("dispatch", "receive", "send", n => n.Direction(VisualLinkDirection.Forward))
            .Edge("approval", "check", "finish", n => n.Direction(VisualLinkDirection.Forward));
        chart.Edges[0].PathGeometry = new TopologyPathGeometry("M 170 225 L 590 225");
        chart.Edges[1].PathGeometry = new TopologyPathGeometry("M 385 100 L 385 350");
        foreach (var edge in chart.Edges) { edge.StrokeWidth = 3; edge.TargetMarkerStyle = new TopologyMarkerStyle { Scale = .8, StrokeWidth = 1 }; }
        chart.Edges[0].Color = mode == ThemeMode.Dark ? ChartColor.FromHex("#38bdf8") : ChartColor.FromHex("#0369a1");
        chart.Edges[1].Color = mode == ThemeMode.Dark ? ChartColor.FromHex("#fbbf24") : ChartColor.FromHex("#92400e");
        if (!variant.EndsWith("none", StringComparison.Ordinal)) chart.CrossingPaint = new TopologyCrossingPaint(variant.EndsWith("gap", StringComparison.Ordinal) ? TopologyCrossingPaintStyle.Gap : TopologyCrossingPaintStyle.Arc);
        chart.DefaultRenderOptions(new TopologyRenderOptions { IncludeLegend = false, FitContentToViewport = variant.StartsWith("compact", StringComparison.Ordinal) });
        return chart;
    }
}
