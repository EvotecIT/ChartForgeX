using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.Themes;

/// <summary>Composes desktop-sized examples from generic canvas layers and native topology output.</summary>
public static class WallpaperOwnerExamples {
    /// <summary>Creates one example layout; the layout names describe consumer policy, not engine presets.</summary>
    public static VisualCanvas Create(string layout, int width, int height) {
        var theme = VisualTheme.Graphite();
        var colors = theme.Resolve(ThemeMode.Dark);
        var canvas = new VisualCanvas(width, height).Title("System overview").Theme(theme).ThemeMode(ThemeMode.Dark)
            .BackdropStyle(VisualCanvasBackdropStyle.Plain).BackgroundTop(colors.Background).BackgroundBottom(colors.Background);
        var accent = colors.Accent;
        if (layout == "CenterRight") {
            canvas.InfoTile(VisualCanvasPlacement.At(VisualCanvasAnchor.MiddleRight, 34, -140), 560, 132,
                "PC", "HOST", "DEV-WKS-01", detail: "Windows workstation", accent: accent);
            canvas.InfoTile(VisualCanvasPlacement.At(VisualCanvasAnchor.MiddleRight, 34, 12), 560, 132,
                "CPU", "PROCESSOR", "42%", accent: accent, progress: .42,
                miniChartKind: VisualCanvasInfoTileMiniChartKind.Sparkline, miniChartValues: new[] { 18d, 28d, 24d, 42d }, miniChartMaximum: 100);
        } else if (layout == "ContrastBox") {
            var panel = ImageComposition.Create(620, 320, ChartColor.Transparent)
                .FillRoundedRectangle(0, 0, 620, 320, 18, ChartColor.FromRgba(0, 0, 0, 220)).ToRgbaImage();
            var bounds = canvas.ResolvePlacement(VisualCanvasPlacement.At(VisualCanvasAnchor.MiddleRight, 34, -60), 620, 320);
            canvas.Image(panel, bounds.X, bounds.Y, 620, 320);
            canvas.InfoTile(bounds.X + 24, bounds.Y + 24, 572, 120, "IP", "NETWORK", "10.0.0.42", "192.168.1.42", accent,
                surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Outline);
            canvas.InfoTile(bounds.X + 24, bounds.Y + 176, 572, 120, "RAM", "MEMORY", "32 GB", accent: accent,
                miniChartKind: VisualCanvasInfoTileMiniChartKind.Area, miniChartValues: new[] { 18d, 24d, 22d, 28d }, miniChartMaximum: 100);
        } else if (layout == "RaisedSections") {
            canvas.InfoTile(VisualCanvasPlacement.At(VisualCanvasAnchor.TopRight, 34, 34), 620, 140,
                "PC", "SYSTEM", "DEV-WKS-01", "Windows workstation", accent, surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised);
            canvas.InfoTile(VisualCanvasPlacement.At(VisualCanvasAnchor.TopRight, 34, 198), 620, 140,
                "CPU", "PROCESSOR", "42%", accent: accent, progress: .42, surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised,
                miniChartKind: VisualCanvasInfoTileMiniChartKind.Bars, miniChartValues: new[] { 18d, 28d, 24d, 42d }, miniChartMaximum: 100);
            canvas.InfoTile(VisualCanvasPlacement.At(VisualCanvasAnchor.TopRight, 34, 362), 620, 140,
                "RAM", "MEMORY", "32 GB", accent: accent, surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised);
        } else throw new ArgumentException("Unknown example layout.", nameof(layout));
        return canvas.Topology(VisualCanvasPlacement.At(VisualCanvasAnchor.BottomRight, 34, 34), 560, 310,
            CreateTopology(), new TopologyRenderOptions { IncludeLegend = false, IncludeTitle = false, FitContentToViewport = true, RasterSupersampling = 1 }, VisualCanvasImageFit.Contain);
    }

    /// <summary>Creates a transparent fixed-viewport topology suitable for a wallpaper overlay.</summary>
    public static TopologyChart CreateTopology() => new TopologyChart().Id("wallpaper-topology").Viewport(new TopologyViewport(560, 310, 20))
        .Legend((TopologyLegend?)null).Theme(OverlayTheme()).ThemeMode(ThemeMode.Dark)
        .Node("workstation", "Workstation", 34, 110, n => n.Width(140).Height(70))
        .Node("gateway", "Gateway", 330, 110, n => n.Kind(TopologyNodeKind.Gateway).Width(140).Height(70))
        .Edge("network", "workstation", "gateway", "Network", n => n.Routing(TopologyEdgeRouting.Straight));

    private static VisualTheme OverlayTheme() => VisualTheme.Graphite().Configure(builder =>
        builder.Dark.Background = ChartColor.Transparent);

    internal static void Write(string output) {
        foreach (var size in new[] { (Width: 2560, Height: 1080), (Width: 3840, Height: 2160) }) {
            foreach (var layout in new[] { "CenterRight", "ContrastBox", "RaisedSections" }) {
                var canvas = Create(layout, size.Width, size.Height);
                var name = "wallpaper-" + layout.ToLowerInvariant() + "-" + size.Width + "x" + size.Height;
                canvas.Save(Path.Combine(output, name + ".svg"));
                canvas.Save(Path.Combine(output, name + ".png"));
                canvas.Save(Path.Combine(output, name + ".html"));
            }
        }
    }
}
