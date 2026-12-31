using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

/// <summary>Regions, semantic health rings and labelled trees, using the same native scene in static and interactive output.</summary>
public static class TopologyHierarchyExamples {
    /// <summary>Writes neutral examples and one illustrative directory-shaped mapping at desktop and compact sizes.</summary>
    public static void Write(string output) {
        Directory.CreateDirectory(output);
        ExampleTypography.Register();
        foreach (var (width, dark) in new[] { (1440, false), (1440, true), (390, true) }) {
            WriteChart(output, "service-regions", CreateTopology(width, dark), dark);
            WriteChart(output, "directory-topology", CreateDirectoryExample(width, dark), dark);
            if (width == 390 || !dark) WriteChart(output, "timing-hierarchy", CreateHierarchy(width, dark), dark);
        }
    }

    /// <summary>Creates a neutral service topology with automatically packed regions and typed relationships.</summary>
    public static TopologyChart CreateTopology(int width, bool dark) {
        TopologyRegionTypography.Register();
        var chart = Frame("service-regions", "Service topology", "Two regions · five services · six links", width, dark)
            .Theme(RegionTheme()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Viewport(new TopologyViewport(width - 48, 500, 20)).LayoutMode(TopologyLayoutMode.Regions)
            .Group("north", "North region", n => n.Status(TopologyHealthStatus.Healthy).Subtitle("Primary processing · zone A"))
            .Group("south", "South region", n => n.Status(TopologyHealthStatus.Warning).Subtitle("Recovery processing · zone B"))
            .Node("gateway", "GATE", n => n.Status(TopologyHealthStatus.Healthy).GroupId("north").Subtitle("Primary gateway"))
            .Node("worker", "WORK", n => n.Status(TopologyHealthStatus.Warning).GroupId("north").Subtitle("Queue growing"))
            .Node("replica", "REPL", n => n.Status(TopologyHealthStatus.Healthy).GroupId("south").Subtitle("Recovery leader"))
            .Node("archive", "ARCH", n => n.Status(TopologyHealthStatus.Critical).GroupId("south").Subtitle("Archive unavailable"))
            .Node("cache", "MEM", n => n.Status(TopologyHealthStatus.Healthy).GroupId("south").Subtitle("Read cache"))
            .Edge("process", "gateway", "worker", n => n.Status(TopologyHealthStatus.Healthy))
            .Edge("mirror", "gateway", "replica", "Scheduled · 47 min", n => n.Status(TopologyHealthStatus.Warning))
            .Edge("recovery", "worker", "replica", "4 min", n => n.Status(TopologyHealthStatus.Healthy))
            .Edge("checkpoint", "replica", "archive", "Failing 6 h", n => n.Status(TopologyHealthStatus.Critical))
            .Edge("cache-feed", "replica", "cache", n => n.Status(TopologyHealthStatus.Healthy))
            .Edge("overlay", "gateway", "replica", "Shared control plane", n => n.Direction(VisualLinkDirection.Bidirectional))
            .UpdateEdge("mirror", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .Legend(new TopologyLegend().Status("Current < 15 min", TopologyHealthStatus.Healthy)
                .Status("Scheduled, 15–60 min", TopologyHealthStatus.Warning).Status("Failing", TopologyHealthStatus.Critical));
        chart.Nodes.Single(node => node.Id == "gateway").Weight = TopologyNodeWeight.Primary;
        chart.Groups[1].StatusText = "Attention";
        chart.Nodes.Single(node => node.Id == "replica").Weight = TopologyNodeWeight.Primary;
        chart.Nodes.Single(node => node.Id == "gateway").Badge(new TopologyNodeBadge("crown", "Primary role"));
        chart.Nodes.Single(node => node.Id == "cache").Weight = TopologyNodeWeight.Minor;
        chart.Edges.Single(edge => edge.Id == "overlay").IsOverlay = true;
        chart.Edges.Single(edge => edge.Id == "mirror").Metadata["schedule"] = "Every 15 minutes";
        foreach (var node in chart.Nodes) node.ShowHealthRing = true;
        return chart;
    }

    /// <summary>Creates a timing tree whose incoming edge labels are ordinary caller-supplied strings.</summary>
    public static TopologyChart CreateHierarchy(int width, bool dark) =>
        Frame("timing-hierarchy", "Timing hierarchy", "Reference → coordinator → regional clocks · illustrative offsets", width, dark)
            .Legend(new TopologyLegend("Health")
                .Status("Healthy", TopologyHealthStatus.Healthy)
                .Status("Needs attention", TopologyHealthStatus.Warning))
            .Viewport(new TopologyViewport(width - 48, width < 640 ? 820 : 580, 24))
            .Hierarchy(new[] {
                new TopologyHierarchyItem("reference", "Reference clock") { Subtitle = "Independent source", Badge = "REF", Status = TopologyHealthStatus.Healthy },
                new TopologyHierarchyItem("coordinator", "Coordinator", "reference") { Subtitle = "Level 2 · last sync 15 s", ParentEdgeLabel = "+0.2 ms", Status = TopologyHealthStatus.Healthy },
                new TopologyHierarchyItem("north-clock", "North clock", "coordinator") { Subtitle = "Level 3 · last sync 21 s", ParentEdgeLabel = "+0.7 ms", Status = TopologyHealthStatus.Healthy },
                new TopologyHierarchyItem("south-clock", "South clock", "coordinator") { Subtitle = "Level 3 · last sync 8 min", ParentEdgeLabel = "+84 ms", ParentEdgeStatus = TopologyHealthStatus.Warning, Status = TopologyHealthStatus.Warning }
            }, new TopologyHierarchyOptions { NodeWidth = width < 640 ? 132 : 200, NodeHeight = 80,
                EdgeStatus = TopologyHealthStatus.Healthy, EdgeKind = TopologyEdgeKind.Dependency });

    private static TopologyChart Frame(string id, string title, string subtitle, int width, bool dark) =>
        new TopologyChart().Id(id).Title(title).Subtitle(subtitle)
            .Theme(VisualTheme.Graphite().WithFontFamily(ExampleTypography.FontFamily)).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Legend(new TopologyLegend("Health and relationships")
                .Status("Healthy", TopologyHealthStatus.Healthy)
                .Status("Needs attention", TopologyHealthStatus.Warning)
                .EdgeKind("Scheduled", TopologyEdgeKind.DataFlow, lineStyle: TopologyEdgeLineStyle.Dashed));

    // All directory vocabulary and mapping stays in the example, outside the rendering library.
    private static TopologyChart CreateDirectoryExample(int width, bool dark) {
        var chart = CreateTopology(width, dark).Id("directory-topology")
            .Title("Directory topology — illustrative")
            .Subtitle("Example mapping only · synthetic sites and controllers · no directory access");
        chart.Groups[0].Label = "HQ site";
        chart.Groups[0].Subtitle = "10.20.0.0/24 · two controllers";
        chart.Groups[1].Label = "Branch site";
        chart.Groups[1].Subtitle = "10.30.0.0/24 · three controllers";
        chart.Groups[1].StatusText = null;
        var labels = new[] { "AD0", "AD1", "AD2", "RODC", "PL1" };
        for (var index = 0; index < chart.Nodes.Count; index++) {
            chart.Nodes[index].Label = labels[index];
            chart.Nodes[index].Subtitle = index == 0 ? "5 roles" : index == 1 ? "site SRV missing" : index == 2 ? "bridgehead" : index == 3 ? "read only" : "global catalog";
            chart.Nodes[index].Symbol = "DC";
        }
        chart.Edges[1].Label = "Inter-site · 47 min";
        chart.Edges[5].Label = "example.net ⇄ example.org · parent–child";
        return chart;
    }

    private static void WriteChart(string output, string name, TopologyChart chart, bool dark) {
        var options = new TopologyRenderOptions { IncludeTileSubtitles = true, IncludeIconLabels = true, WrapNodeLabels = true, IncludeEdgeLabelLeaders = true, ReadableDenseLayout = true, NodeSurfaceStyle = TopologyNodeSurfaceStyle.Card, Html = { ViewportControls = true, ExportControls = true, NarrowMinimumHeight = 0 }, IncludeRegionDetails = true };
        var stem = name + "-" + (int)(chart.Viewport.Width + 48) + (dark ? "-dark" : "-light");
        var prepared = chart.Prepare(options);
        ExampleArtifactWriter.WriteText(Path.Combine(output, stem + ".svg"), prepared.ToSvg());
        File.WriteAllBytes(Path.Combine(output, stem + ".png"), prepared.ToPng());
        var html = new HtmlInteractiveTopologyRenderer().RenderPage(chart, options);
        var typography = chart.LayoutMode == TopologyLayoutMode.Regions ? TopologyRegionTypography.EmbeddedStyle : ExampleTypography.EmbeddedStyle;
        ExampleArtifactWriter.WriteText(Path.Combine(output, stem + ".html"), html.Replace("</head>", typography + "</head>", StringComparison.Ordinal));
        if (chart.LayoutMode == TopologyLayoutMode.Regions && !dark) {
            options.RegionPrint = true;
            ExampleArtifactWriter.WriteText(Path.Combine(output, name + "-print.svg"), chart.ToSvg(options));
            File.WriteAllBytes(Path.Combine(output, name + "-print.png"), chart.ToPng(options));
            var printPage = new TopologyHtmlRenderer().RenderPage(chart, options);
            ExampleArtifactWriter.WriteText(Path.Combine(output, name + "-print.html"), printPage.Replace("</head>", typography + "</head>", StringComparison.Ordinal));
        }
    }

    private static VisualTheme RegionTheme() => VisualTheme.Graphite().WithFontFamily(TopologyRegionTypography.Family).Configure(builder => {
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var c = builder.Colors(mode); var dark = mode == ThemeMode.Dark;
            ChartColor Color(string light, string night) => ChartColor.FromHex(dark ? night : light);
            c.Background = Color("#f6f8f9", "#0f161b"); c.Surface = Color("#eef2f4", "#1b2730"); c.ElevatedSurface = Color("#ffffff", "#151f26");
            c.Border = Color("#d6dde1", "#2a3943"); c.Foreground = Color("#14202a", "#e3eaef"); c.MutedForeground = Color("#5b6b76", "#93a4af");
            c.Accent = Color("#0f7c76", "#4fc7bd"); c.Info = Color("#2f6fb5", "#6aa8ef");
            c.Status.Pass = new VisualTokenColor(Color("#1f8a4c", "#4cc38a"), Color("#1f8a4c", "#4cc38a"));
            c.Status.Medium = new VisualTokenColor(Color("#b7791f", "#e2b34c"), Color("#b7791f", "#e2b34c"));
            c.Status.Critical = new VisualTokenColor(Color("#c2413a", "#f0716a"), Color("#c2413a", "#f0716a"));
            c.Warning = c.Status.Medium.Fill;
        }
    });
}
