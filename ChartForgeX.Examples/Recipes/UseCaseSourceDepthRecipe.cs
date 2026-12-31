/// <summary>Authors native actors, use cases, visible stereotypes, notes and independently styled associations.</summary>
/// <remarks>The separately shared Mermaid fixture proves source parsing; this Core recipe uses only native public APIs.</remarks>
public static class UseCaseSourceDepthRecipe {
    /// <summary>Creates the complete native example in wide/compact and light/dark variants.</summary>
    public static TopologyChart Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "compact")) throw new ArgumentOutOfRangeException(nameof(variant));
        var compact = variant == "compact";
        var chart = new TopologyChart().Id("native-usecase-depth").Title("Publish prepared documents")
            .Subtitle("Actors, stereotypes, approval notes and named associations")
            .Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(compact ? 390 : 900, compact ? 620 : 520, 28))
            .LayoutMode(TopologyLayoutMode.Swimlane).LayoutDirection(compact ? TopologyLayoutDirection.TopToBottom : TopologyLayoutDirection.LeftToRight);
        chart.DefaultRenderOptions = new TopologyRenderOptions { FitContentToViewport = true,
            MaxNodeLabelLines = 8, MaxNodeSubtitleLines = 8, WrapNodeLabels = true, AllowMultilineNodeLabels = true };
        chart.Group("Service", "Publication service");
        chart.Node("Operator", "Release coordinator", n => n.Width(190).Height(110));
        chart.Node("Publish", "Publish prepared documents", n => n.GroupId("Service").Width(200).Height(92));
        chart.Node("Validate", "Validate request", n => n.GroupId("Service").Width(180).Height(76));
        foreach (var node in chart.Nodes) {
            node.Kind = TopologyNodeKind.Generic; node.Shape = node.Id == "Operator" ? TopologyNodeShape.Actor : TopologyNodeShape.Ellipse;
            node.DisplayMode = TopologyNodeDisplayMode.Card; node.PreserveDisplayModeSize = true; node.ShowStatusBadge = false;
            node.FitLabelToContent = node.Shape != TopologyNodeShape.Actor; node.MaximumTextWidth = 150;
            if (node.Shape != TopologyNodeShape.Actor) node.TextStyle = new ChartForgeX.Typography.TextStyleOverride { FontSize = 13, FontWeight = 400 };
        }
        chart.Nodes[0].Subtitle = "«primary»";
        chart.Nodes[0].TextStyle = new ChartForgeX.Typography.TextStyleOverride { FontSize = 14, FontWeight = 500 };
        chart.Nodes[1].Subtitle = "«business action»";
        chart.Edge("request", "Operator", "Publish", "requests", n => n.Kind(TopologyEdgeKind.Dependency).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));
        var request = chart.Edges[0]; request.Color = ChartColor.FromHex("#2563EB"); request.LabelColor = ChartColor.FromHex("#0F766E");
        request.StrokeWidth = 2.5; request.Opacity = .8; request.LineStyle = TopologyEdgeLineStyle.Solid;
        request.DashPattern.AddRange(new[] { 6d, 3, 2, 6, 3, 2 });
        chart.Edge("include-validation", "Publish", "Validate", "<<include>>", n => n.Kind(TopologyEdgeKind.Dependency).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Straight));
        chart.Edges[1].LineStyle = TopologyEdgeLineStyle.Dotted; chart.Edges[1].MinimumRankSpan = 2;
        chart.Annotations.Add(new TopologyAnnotation("approval", "Approval required before delivery", "Publish"));
        chart.Accessibility.Name = "Document publication use cases";
        return chart;
    }
}
