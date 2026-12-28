using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Stories;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

/// <summary>Theme effects in use: one theme change restyles a chart, a diagram, a canvas and a story.</summary>
public static class VisualEffectsExamples {
    /// <summary>The Graphite theme with one of the shipped presets.</summary>
    public static VisualTheme CreateTheme(string preset) => VisualTheme.Graphite().WithEffects(preset switch {
        "elevated" => VisualThemeEffects.Elevated,
        "luminous" => VisualThemeEffects.Luminous,
        "frosted" => VisualThemeEffects.Frosted,
        _ => throw new ArgumentException("Unknown effect preset.", nameof(preset))
    });

    /// <summary>A desktop status wallpaper: frosted tiles over a perspective grid and light streaks.</summary>
    public static VisualCanvas CreateHud(ThemeMode mode, int width = 2560, int height = 1440) {
        var dark = mode == ThemeMode.Dark;
        var theme = CreateTheme("frosted");
        var colors = theme.Resolve(mode);
        var accent = colors.Accent;
        var canvas = VisualCanvas.Create(width, height).Title("Operations overview").Theme(theme).ThemeMode(mode).RasterScale(1)
            .Style(style => style.TileTextScale = 1.6)
            .BackdropStyle(VisualCanvasBackdropStyle.Plain)
            .BackgroundTop(ChartColor.FromHex(dark ? "#1B4A78" : "#EEF3FA")).BackgroundBottom(ChartColor.FromHex(dark ? "#081423" : "#C9DBF0"));
        AddPerspectiveGrid(canvas, width, height, accent.WithOpacity(dark ? .55 : .4));
        canvas.AddLightStreak(width * .30, height * .60, width * 1.02, height * .22, 14, accent.WithOpacity(dark ? .85 : .5))
            .AddLightStreak(width * .42, height * .70, width * 1.02, height * .34, 6, colors.SecondaryAccent.WithOpacity(dark ? .8 : .45))
            .AddLightStreak(width * .36, height * .50, width * .96, height * .16, 3, colors.Foreground.WithOpacity(dark ? .6 : .3));
        canvas.AddText(120, 110, 1200, "Operations overview", 68, emphasized: true)
            .AddText(120, 204, 1200, "Contoso build farm, 14 October 2026, 09:30", 28, colors.MutedForeground);
        canvas.AddKeyValueBlock(120, 300, 760, new[] {
            new VisualCanvasKeyValueItem("Region", "West Europe"), new VisualCanvasKeyValueItem("On call", "Platform team"),
            new VisualCanvasKeyValueItem("Next window", "Thursday 22:00")
        }, 26, 26, rowGap: 12);
        double x = width - 120 - 640, y = 110;
        canvas.AddInfoTile(x, y, 640, 170, "PC", "Agents online", "46 of 48", "Two agents are draining", accent, icon: VisualCanvasIcons.Computer)
            .AddInfoTile(x, y + 200, 640, 170, "CPU", "Processor load", "42%", "Average over 15 minutes", accent, progress: .42, icon: VisualCanvasIcons.Cpu)
            .AddInfoTile(x, y + 400, 640, 170, "RAM", "Memory in use", "118 GB", "Of 192 GB", accent, icon: VisualCanvasIcons.Memory,
                miniChartKind: VisualCanvasInfoTileMiniChartKind.Area, miniChartValues: new[] { 74d, 82, 80, 96, 104, 99, 118 }, miniChartMaximum: 192)
            .AddInfoTile(x, y + 600, 640, 170, "NET", "Queue", "12 jobs", "Longest wait 3 minutes", accent, icon: VisualCanvasIcons.Network,
                miniChartKind: VisualCanvasInfoTileMiniChartKind.Bars, miniChartValues: new[] { 6d, 9, 14, 11, 8, 12 }, miniChartMaximum: 16);
        return canvas;
    }

    // Lines that run from a horizon to the bottom edge and fade with distance; the tapered stroke is all this needs.
    private static void AddPerspectiveGrid(VisualCanvas canvas, double width, double height, ChartColor color) {
        double horizon = height * .66, middle = width / 2;
        for (var index = -14; index <= 14; index++)
            canvas.AddTaperedStroke(new[] { new ChartPoint(middle + index * width * .13, height), new ChartPoint(middle + index * width * .022, horizon) },
                3, .5, color, color.WithAlpha(0));
        for (var index = 1; index <= 9; index++) {
            var y = horizon + (height - horizon) * Math.Pow(index / 9d, 2.2);
            canvas.AddLightStreak(0, y, width, y, .5 + index * .25, color.WithOpacity(color.A / 255d * index / 9));
        }
    }

    /// <summary>Two measured series and a dashed plan; only solid lines take the theme glow.</summary>
    public static Chart CreateChart(string preset, ThemeMode mode) => Chart.Create().Size(800, 440).Theme(CreateTheme(preset)).ThemeMode(mode)
        .Title("Build duration").Subtitle("Median minutes per week").XLabels("W36", "W37", "W38", "W39", "W40", "W41", "W42")
        .AddLine("Main branch", Points(18.2, 17.4, 17.9, 15.1, 14.6, 13.2, 12.8)).AddLine("Pull requests", Points(12.1, 12.6, 11.4, 11.8, 10.2, 9.9, 9.1));

    private static IEnumerable<ChartPoint> Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value));

    /// <summary>A small service map with one highlighted route.</summary>
    public static TopologyChart CreateTopology(string preset, ThemeMode mode) => TopologyChart.Create().Id("effects-topology-" + preset)
        .Title("Release path").Theme(CreateTheme(preset)).ThemeMode(mode).Viewport(new TopologyViewport(800, 360, 24)).Legend((TopologyLegend?)null)
        .AddNode("build", "Build", 50, 150, width: 150, height: 74).AddNode("stage", "Staging", 320, 90, width: 150, height: 74)
        .AddNode("audit", "Audit", 320, 220, width: 150, height: 74).AddNode("live", "Production", 590, 150, width: 150, height: 74)
        .AddEdge("a", "build", "stage", routing: TopologyEdgeRouting.Straight).AddEdge("b", "build", "audit", routing: TopologyEdgeRouting.Straight)
        .AddEdge("c", "stage", "live", routing: TopologyEdgeRouting.Straight).AddEdge("d", "audit", "live", routing: TopologyEdgeRouting.Straight);

    /// <summary>A story whose panels and titles read the same theme slots.</summary>
    public static VisualStory CreateStory(string preset, ThemeMode mode) {
        var story = VisualStory.Create("Build duration is falling").Description("Seven weeks of the same pipeline.").Size(800, 450)
            .Theme(CreateTheme(preset)).ThemeMode(mode);
        var chart = CreateChart(preset, mode).Theme(VisualTheme.Graphite()).Size(700, 300);
        story.Scene("result", "Thirty percent faster since week 36", 3)
            .Panel("chart", new VisualStoryMediaSurface(chart.ToPng(), "Median build time falls from 18 to 13 minutes.", chart.ToSvg()), "Result");
        story.Outcome("faster", "Builds take less time", "chart");
        return story;
    }

    internal static void Write(string output) {
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var suffix = "-" + mode.ToString().ToLowerInvariant();
            var hud = CreateHud(mode);
            hud.SaveSvg(Path.Combine(output, "effects-hud-wallpaper" + suffix + ".svg"));
            hud.SavePng(Path.Combine(output, "effects-hud-wallpaper" + suffix + ".png"));
            hud.SaveHtml(Path.Combine(output, "effects-hud-wallpaper" + suffix + ".html"));
            foreach (var preset in new[] { "elevated", "luminous" }) {
                var chart = CreateChart(preset, mode);
                var name = Path.Combine(output, "effects-" + preset + "-chart" + suffix);
                chart.SaveSvg(name + ".svg"); chart.SavePng(name + ".png"); chart.SaveHtml(name + ".html");
                var topology = CreateTopology(preset, mode);
                name = Path.Combine(output, "effects-" + preset + "-topology" + suffix);
                var options = new TopologyRenderOptions { IncludeLegend = false, HighlightConnectedEdges = false };
                options.HighlightEdgeIds.AddRange(new[] { "a", "c" });
                options.HighlightNodeIds.AddRange(new[] { "build", "stage", "live" });
                topology.SaveSvg(name + ".svg", options); topology.SavePng(name + ".png", options); topology.SaveHtml(name + ".html", options);
            }
            var story = CreateStory("frosted", mode);
            File.WriteAllText(Path.Combine(output, "effects-frosted-story" + suffix + ".svg"), story.ToSvg());
            File.WriteAllBytes(Path.Combine(output, "effects-frosted-story" + suffix + ".png"), story.ToPng());
            File.WriteAllText(Path.Combine(output, "effects-frosted-story" + suffix + ".html"), story.ToHtmlPage());
        }
    }
}
