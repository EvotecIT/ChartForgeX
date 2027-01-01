using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.Interactivity.Html;

internal static class TopologyTypographyExamples {
    public static void Write(string output) {
        Directory.CreateDirectory(output);
        foreach (var (name, family) in new[] { ("sans", "Arial, sans-serif"), ("mono", "monospace") }) {
            var theme = VisualTheme.Graphite();
            theme = theme.WithFontFamily(family);
            var chart = new TopologyChart().Theme(theme).Viewport(new TopologyViewport(1000, 420))
                .Title("Measured labels across cards, compact cards, and tiles")
                .Node("card", "Wide WWW characters\nSecond title line", 55, 150, n => n.Subtitle("Service ownership").Width(260).Height(150))
                .Node("compact", "Compact WWW label", 430, 170, n => n.Subtitle("WWWWWWWWWWWW").Width(108).Height(52))
                .Node("tile", "Tile WWW label", 750, 170, n => n.Subtitle("WWWWWWWWWWWW").Width(64).Height(46))
                .Edge("first", "card", "compact", "WWWWWWWWWWWW")
                .Edge("second", "compact", "tile", "serves");
            chart.Nodes[0].DisplayMode = TopologyNodeDisplayMode.Card;
            chart.Nodes[0].Details.Add(new TopologyNodeDetail { Label = "Owner", Value = "Operations" });
            chart.Nodes[1].DisplayMode = TopologyNodeDisplayMode.CompactCard;
            chart.Nodes[2].DisplayMode = TopologyNodeDisplayMode.Tile;
            var options = new TopologyRenderOptions {
                TextMeasurementMode = TextMeasurementMode.InstalledFonts,
                HeaderStyle = TopologyHeaderStyle.CenterBanner,
                IncludeLegend = false,
                IncludeTileSubtitles = true,
                CardSubtitleMode = TopologyCardSubtitleMode.Chip
            };
            var path = Path.Combine(output, "topology-measured-typography-" + name);
            File.WriteAllText(path + ".html", chart.ToInteractiveHtml(options));
            File.WriteAllText(path + ".svg", chart.ToSvg(options));
            File.WriteAllBytes(path + ".png", chart.ToPng(options));
            Console.WriteLine($"{name}: {chart.GetRasterFontInfo().ResolvedFaceName}");
        }
    }
}
