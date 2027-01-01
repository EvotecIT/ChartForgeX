using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Data;
using ChartForgeX.Themes;

internal static class FoundationExamples {
    internal static void Write(string output, ChartRasterScale pngOutputScale) {
        LabelPlacementExamples.Write(output);
        foreach (var dark in new[] { false, true }) {
            var clipped = new Chart().Title("Series at the plot boundary")
                .Subtitle("Out-of-domain geometry is clipped; edge markers remain visible")
                .Size(600, 375).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
                .XAxis(x => x.Bounds(0, 10)).YAxis(y => y.Bounds(0, 10)).Legend(false)
                .Area("Range", new[] { new ChartForgeX.Primitives.ChartPoint(-4, -4), new ChartForgeX.Primitives.ChartPoint(5, 16), new ChartForgeX.Primitives.ChartPoint(14, -4) })
                .Scatter("Edge", new[] { new ChartForgeX.Primitives.ChartPoint(0, 5), new ChartForgeX.Primitives.ChartPoint(10, 5) });
            SaveChart(clipped, output, "foundation-plot-clipping-" + (dark ? "dark" : "light"), pngOutputScale);
            var histogram = new Chart().Title("Aligned histogram intervals")
                .Size(600, 375).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
                .DataLabels().Histogram("Measurements", new[] { 28d, 32d, 45d, 52d, 73d, 80d, 98d }, 3);
            SaveChart(histogram, output, "foundation-histogram-rounding-" + (dark ? "dark" : "light"), pngOutputScale);
            var map = new Chart().Title("Map typography").Size(600, 375)
                .Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light).Legend(false).DataLabels()
                .Map(m => m.Viewport(ChartMapViewport.Europe()))
                .DottedMap("Places", new[] { new ChartMapPoint("Madrid", -3.7, 40.4), new ChartMapPoint("Warsaw", 21, 52.2) })
                .MapConnectorBetweenPoints("Madrid to Warsaw", "Madrid", "Warsaw");
            SaveChart(map, output, "foundation-map-typography-" + (dark ? "dark" : "light"), pngOutputScale);
            var typographyGrid = new ChartGrid().Title("Dashboard typography").Columns(2)
                .RasterScale((int)pngOutputScale).Add(map).Add(histogram);
            var gridName = "foundation-dashboard-typography-" + (dark ? "dark" : "light");
            typographyGrid.Save(Path.Combine(output, gridName + ".svg"));
            typographyGrid.Save(Path.Combine(output, gridName + ".png"));
            typographyGrid.Save(Path.Combine(output, gridName + ".html"));
        }
        var samples = ChartDataset<FoundationSample>.From(new[] {
            new FoundationSample("Warsaw", 1, 18),
            new FoundationSample("Warsaw", 2, 42),
            new FoundationSample("Warsaw", 3, 126),
            new FoundationSample("Warsaw", 4, 640),
            new FoundationSample("London", 1, 12),
            new FoundationSample("London", 2, 31),
            new FoundationSample("London", 3, 88),
            new FoundationSample("London", 4, 390)
        });

        var tokens = VisualDesignTokens.Dark();
        tokens.Accent = ChartColor.FromHex("#A78BFA");
        tokens.SecondaryAccent = ChartColor.FromHex("#22D3EE");
        tokens.Palette = new[] {
            ChartColor.FromHex("#A78BFA"),
            ChartColor.FromHex("#22D3EE"),
            ChartColor.FromHex("#34D399")
        };

        var logScale = new Chart()
            .Title("Typed Throughput Growth")
            .Subtitle("One dataset, shared design tokens, and a logarithmic scale")
            .Size(800, 470)
            .Theme(new VisualTheme(tokens, tokens))
            .XAxis(x => x.Title("Sample"))
            .YAxis(y => y.Title("Requests per second"))
            .YAxis(axis => {
                axis.Scale(ChartScaleKind.Logarithmic).Bounds(10, 1000);
                axis.TickCount = 5;
            })
            .Accessibility(accessibility => accessibility.TextAlternative(
                "Typed throughput growth",
                "Requests per second increase for Warsaw and London across four samples.",
                "en"))
            .Line("Warsaw", samples.Filter(sample => sample.Site == "Warsaw"), sample => sample.Index, sample => sample.Value)
            .Line("London", samples.Filter(sample => sample.Site == "London"), sample => sample.Index, sample => sample.Value);
        SaveChart(logScale, output, "foundation-typed-log-scale", pngOutputScale);

        var rampTokens = new VisualDesignTokens();
        rampTokens.SequentialRamp = new[] {
            ChartColor.FromHex("#9AB8DC"), ChartColor.FromHex("#5598E7"),
            ChartColor.FromHex("#2A78D6"), ChartColor.FromHex("#1C5CAB"),
            ChartColor.FromHex("#104281")
        };
        var rampHeatmap = new Chart()
            .Title("Sequential Design Token Ramp")
            .Subtitle("Count intensity uses the token ramp, from the weakest to strongest shade")
            .Size(800, 365)
            .Theme(new VisualTheme(rampTokens, rampTokens))
            .Legend(false)
            .XAxis(x => x.Title("Weekday"))
            .YAxis(y => y.Title("Service"))
            .XLabels("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun")
            .HeatmapRow("API", new[] { 4d, 12d, 27d, 53d, 82d, 46d, 9d })
            .HeatmapRow("Worker", new[] { 1d, 7d, 21d, 39d, 68d, 97d, 18d })
            .HeatmapRow("Queue", new[] { 14d, 33d, 56d, 74d, 100d, 61d, 24d });
        rampHeatmap.Options.Heatmap.RelativeScale = true;
        SaveChart(rampHeatmap, output, "foundation-sequential-ramp-heatmap", pngOutputScale);

        var facets = ChartGrid.FromFacets(
                samples,
                sample => sample.Site,
                (site, rows) => new Chart()
                    .Title(site)
                    .Size(600, 447)
                    .Theme(new VisualTheme(tokens, tokens))
                    .YAxis(y => y.Title("Requests/s"))
                    .YAxis(axis => axis.Bounds(0, 700))
                    .Area("Throughput", rows, sample => sample.Index, sample => sample.Value),
                columns: 2)
            .Title("Typed Facet Grid")
            .Subtitle("Deterministic small multiples from product-owned records")
            .PanelSize(600, 447);
        facets.RasterScale((int)pngOutputScale);
        facets.Save(Path.Combine(output, "foundation-typed-facets.svg"));
        facets.Save(Path.Combine(output, "foundation-typed-facets.png"));
        facets.Save(Path.Combine(output, "foundation-typed-facets.html"));
    }

    private static void SaveChart(Chart chart, string output, string name, ChartRasterScale pngOutputScale) {
        chart.Raster(p => p.OutputScale((int)pngOutputScale));
        chart.Save(Path.Combine(output, name + ".svg"));
        chart.Save(Path.Combine(output, name + ".png"));
        chart.Save(Path.Combine(output, name + ".html"));
    }

    private sealed record FoundationSample(string Site, double Index, double Value);
}
