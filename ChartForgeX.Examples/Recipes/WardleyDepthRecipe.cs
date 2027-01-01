/// <summary>Ordinary dependency-free Wardley composition with native numbered annotations and sourcing paint.</summary>
public static class WardleyDepthRecipe {
    /// <summary>Creates the same source-ordered map for wide or compact native output.</summary>
    public static WardleyMapBlock Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "compact")) throw new ArgumentOutOfRangeException(nameof(variant));
        var block = new WardleyMapBlock().Title("Delivery strategy").Size(variant == "compact" ? 390 : 1100, 600)
            .Padding(30).Theme(VisualTheme.Graphite()).ThemeMode(mode).AnnotationsBox(.18, 0);
        block.ShowGrid = true;
        block.Stages(new[] { "New / Idea", "Custom", "Product", "Commodity" }).StageBoundaries(new[] { .30, .55, .78, 1d });
        block.Node("User", "User", .94, .20, WardleyMapNodeKind.Anchor);
        var build = block.Node("Build", "Build", .78, .12); build.Strategy = "build";
        var buy = block.Node("Buy", "Buy", .64, .29); buy.Strategy = "buy"; buy.Inertia = true;
        var service = block.Node("Service", "Service", .50, .30); service.Strategy = "outsource";
        var market = block.Node("Market", "Market", .76, .65); market.Strategy = "market";
        foreach (var node in new[] { build, buy, service, market }) { node.LabelOffsetX = 14; node.LabelOffsetY = -14; }
        service.LabelOffsetY = -30;
        block.Link("User", "Build"); block.Link("Build", "Buy"); block.Link("Buy", "Service");
        var pipeline = block.Pipeline("Service"); pipeline.Outline = new ChartForgeX.Core.ChartStrokeStyle(dash: Array.Empty<double>()); pipeline.ShowEvolutionLinks = true;
        var small = pipeline.Component("Service_Small", "Small", .18); small.LabelOffsetX = -12; small.LabelOffsetY = 16;
        var scale = pipeline.Component("Service_Scale", "Scale", .48); scale.LabelOffsetX = -8; scale.LabelOffsetY = 30;
        block.Link("Service_Scale", "Market"); block.Evolution("Service_Scale", .62);
        block.Marker("Standards", .36, .05, WardleyMapMarkerKind.Accelerator);
        block.Marker("Regulation", .36, .65, WardleyMapMarkerKind.Deaccelerator);
        block.Annotation(2, "Prefer a portable service contract", .70, .50);
        block.Annotation(1, "Keep the user need visible", .88, .40);
        return block;
    }
}
