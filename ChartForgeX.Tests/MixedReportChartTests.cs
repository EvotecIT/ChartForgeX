using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Latency, volume, threshold and event-overlay combinations used by monitoring reports.</summary>
public sealed class MixedReportChartTests {
    private static readonly DateTime Start = new(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);

    public static IEnumerable<object[]> Shapes() {
        foreach (var shape in MixedReportRecipe.Shapes)
            foreach (var width in new[] { 900, 390 })
                foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) yield return new object[] { shape, width, mode };
    }

    [Fact]
    public void CatalogDefaultCreatesTheLatencyAndVolumeReport() {
        var chart = Assert.IsType<Chart>(ExampleRecipes.Named("mixed-report").Create());
        Assert.Equal(new[] { "Requests", "Latency" }, chart.Series.Select(series => series.Name));
        Assert.Equal(4, chart.Annotations.Count);
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ReportShapeExportsMatchingSvgAndPngWithReadableOverlayLabels(string shape, int width, ThemeMode mode) {
        var chart = MixedReportRecipe.Create(shape, mode).Size(width, 460).Theme(VisualTheme.Graphite()).ThemeMode(mode);
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        Assert.DoesNotContain(prepared.Diagnostics, diagnostic => diagnostic.Code == "cartesian.annotation-label-overflow");

        var plates = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(node => node.Role == "annotation-label-backplate").Select(node => node.Bounds).ToArray();
        Assert.Equal(chart.Annotations.Count(annotation => annotation.Label.Length > 0), plates.Length);
        var axisText = prepared.Scene.Nodes.OfType<VisualSceneText>()
            .Where(node => node.Role is "axis-y-label" or "axis-secondary-y-label" or "axis-x-label" or "axis-y-title" or "axis-secondary-y-title")
            .Select(Bounds).ToArray();
        for (var index = 0; index < plates.Length; index++) {
            Assert.True(plates[index].Left >= 0 && plates[index].Right <= prepared.Size.Width, "An overlay caption leaves the chart.");
            for (var other = index + 1; other < plates.Length; other++) Assert.False(Overlaps(plates[index], plates[other]), "Overlay captions overlap.");
            Assert.All(axisText, text => Assert.False(Overlaps(plates[index], text), "An overlay caption covers an axis caption."));
        }

        var svg = XDocument.Parse(prepared.ToSvg());
        var annotations = svg.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "annotation").ToArray();
        Assert.Equal(chart.Annotations.Count, annotations.Length);
        Assert.Equal(chart.Annotations.Count(annotation => annotation.ValueAxis == ChartAxisSide.Secondary),
            annotations.Count(node => (string?)node.Attribute("data-cfx-value-axis") == "Secondary"));
        var png = RasterImageDecoder.Decode(prepared.ToPng());
        Assert.Equal((int)Math.Ceiling(prepared.Size.Width), png.Width);
        Assert.Equal((int)Math.Ceiling(prepared.Size.Height), png.Height);
    }

    [Fact]
    public void SecondaryThresholdsUseTheSecondaryScaleInSvgAndPng() {
        var chart = VolumeAndLatency().YAxis(y => y.Bounds(0, 2000)).SecondaryYAxis(y => y.Bounds(0, 200))
            .AddHorizontalLine(1000, "Half volume").AddHorizontalLine(100, ChartAxisSide.Secondary, "Warning 100 ms")
            .AddHorizontalBand(1500, 2000, "High volume").AddHorizontalBand(150, 200, ChartAxisSide.Secondary, "Critical");
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var lines = prepared.Scene.Nodes.OfType<VisualScenePath>().Where(node => node.Role == "annotation-line").ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Equal(lines[0].Commands[0].Y, lines[1].Commands[0].Y, 6);
        var bands = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(node => node.Role == "annotation-band").ToArray();
        Assert.Equal(2, bands.Length);
        Assert.Equal(bands[0].Bounds.Top, bands[1].Bounds.Top, 6);
        Assert.Equal(bands[0].Bounds.Height, bands[1].Bounds.Height, 6);
        Assert.Contains(prepared.Regions, region => region.Role == "annotation" && region.Label!.StartsWith("HorizontalLine (secondary axis): 100", StringComparison.Ordinal));
        Assert.NotEmpty(prepared.ToPng(new VisualRenderOptions(supersampling: 1)));
    }

    [Fact]
    public void SecondaryThresholdsWidenOnlyTheSecondaryDomain() {
        var plain = VolumeAndLatency();
        var before = plain.Prepare(VisualExportRequest.ForChart(plain).Context);
        const double threshold = 4000; // Larger than observations on either axis.
        plain.AddHorizontalLine(threshold, ChartAxisSide.Secondary, "Timeout");
        var after = plain.Prepare(VisualExportRequest.ForChart(plain).Context);
        Assert.Equal(before.YProjection!.Maximum, after.YProjection!.Maximum);
        Assert.True(before.SecondaryYProjection!.Maximum < threshold);
        Assert.True(after.SecondaryYProjection!.Maximum > threshold);
    }

    [Fact]
    public void ASecondaryThresholdPreservesTheOnlyValueAxisReadout() {
        var chart = Chart.Create().SecondaryYAxis(y => y.Bounds(0, 200))
            .AddLine("Latency", new[] { new ChartPoint(1, 20), new ChartPoint(2, 150) });
        chart.Series[0].SecondaryAxis();
        chart.AddHorizontalBand(100, 120, ChartAxisSide.Secondary, "Warning");

        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var value = Assert.IsType<ChartDataAxisProjection>(prepared.Scene.DataProjection?.Y);
        Assert.Equal(200, value.Maximum);
    }

    [Theory]
    [InlineData("Deploy 2026.11.2", false)]
    [InlineData("Deploy 2026.11.2\nUpdate 337\nFleet notice\nLong adoption window", true)]
    public void EventCaptionMovesAboveAFullPlotInsteadOfBeingDropped(string caption, bool shortened) {
        var chart = Chart.Create().Size(800, 420).XAxis(x => x.TimeScale(timeZone: TimeZoneInfo.Utc))
            .YAxis(y => y.Title("Requests per hour").Bounds(0, 100)).SecondaryYAxis(y => y.Title("Latency (ms)"))
            .AddBar("Requests", Hourly(_ => 100)).AddLine("Latency", Hourly(i => 40 + i));
        chart.Series[1].SecondaryAxis();
        chart.AddVerticalLine(Start.AddHours(20), caption);
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        Assert.Equal(shortened, prepared.Diagnostics.Any(diagnostic => diagnostic.Code == "cartesian.annotation-label-overflow"));
        var plot = prepared.Regions.Single(region => region.Role == "cartesian-plot").Bounds;
        var plate = Assert.Single(prepared.Scene.Nodes.OfType<VisualSceneRectangle>(), node => node.Role == "annotation-label-backplate").Bounds;
        var guide = Assert.Single(prepared.Scene.Nodes.OfType<VisualScenePath>(), node => node.Role == "annotation-line").Commands[0].X;
        Assert.True(plate.Bottom <= plot.Top + .001, "The caption should use the strip above the plot.");
        Assert.True(Math.Abs(plate.Left - guide) < 20 || Math.Abs(plate.Right - guide) < 20, "The caption should stay beside its guide.");
        Assert.All(prepared.Scene.Nodes.OfType<VisualSceneText>().Where(node => node.Role is "axis-y-title" or "axis-secondary-y-title"),
            title => Assert.False(Overlaps(plate, Bounds(title))));
    }

    [Fact]
    public void VisibleCategoryFitOmitsSecondaryThresholdsOutsideTheFittedScale() {
        var chart = VolumeAndLatency().AddHorizontalLine(100, ChartAxisSide.Secondary, "Warning")
            .AddHorizontalBand(120, 150, ChartAxisSide.Secondary, "Critical");
        var view = new ChartCartesianViewport(x: new ChartAxisWindow(Start.ToOADate(), Start.AddHours(10).ToOADate()),
            valueDomain: ChartValueDomain.VisibleCategories);
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context, view);

        Assert.True(prepared.SecondaryYProjection!.Maximum < 100);
        Assert.DoesNotContain(prepared.Scene.Nodes, node => node.Role is "annotation-line" or "annotation-band" or "annotation-label");
    }

    [Fact]
    public void DateTimeEventOverlaysMatchTheirNumericInstants() {
        var local = DateTime.SpecifyKind(Start.AddHours(12), DateTimeKind.Unspecified);
        var byDate = VolumeAndLatency().AddVerticalLine(local, "Deploy").AddVerticalBand(Start.AddHours(30), Start.AddHours(34), "Outage");
        var byNumber = VolumeAndLatency().AddVerticalLine(Start.AddHours(12).ToOADate(), "Deploy")
            .AddVerticalBand(Start.AddHours(30).ToOADate(), Start.AddHours(34).ToOADate(), "Outage");
        Assert.Equal(byNumber.ToSvg(), byDate.ToSvg());
    }

    [Fact]
    public void UnsupportedThresholdCombinationsAreRejectedInsteadOfDrawnOnTheWrongScale() {
        var primaryOnly = Chart.Create().AddLine("Latency", Hourly(i => 40 + i)).AddHorizontalLine(100, ChartAxisSide.Secondary, "Warning");
        Assert.Contains("requires a series owning that axis", Assert.Throws<InvalidOperationException>(() => primaryOnly.ToSvg()).Message);

        var additional = Chart.Create().AddLine("Latency", Hourly(i => 40 + i)).AddLine("Errors", Hourly(i => i));
        additional.Series[1].ValueAxis(additional.AddValueAxis(ChartAxisPlacement.End, "Errors"));
        additional.AddHorizontalBand(5, 10, ChartAxisSide.Secondary, "Error budget");
        Assert.Throws<InvalidOperationException>(() => additional.ToPng());

        var horizontal = Chart.Create().AddHorizontalBar("Requests", new[] { new ChartPoint(1, 28), new ChartPoint(2, 34) })
            .AddLine("Latency", new[] { new ChartPoint(1, 120), new ChartPoint(2, 95) });
        horizontal.Options.Lines.Orientation = ChartOrientation.Horizontal;
        horizontal.Series[1].SecondaryAxis();
        horizontal.AddHorizontalLine(100, ChartAxisSide.Secondary, "Warning");
        Assert.Contains("vertical Cartesian", Assert.Throws<NotSupportedException>(() => horizontal.ToSvg()).Message);

        var pie = Chart.Create().AddPie("Share", new[] { new ChartPoint(1, 2), new ChartPoint(2, 3) });
        pie.AddAnnotation(new ChartAnnotation(ChartAnnotationKind.HorizontalLine, 1, null, "Limit", ChartColor.FromHex("#B91C1C"), 1) { ValueAxis = ChartAxisSide.Secondary });
        Assert.Throws<NotSupportedException>(() => pie.ToSvg());

        var vertical = new ChartAnnotation(ChartAnnotationKind.VerticalLine, 1, null, "Deploy", ChartColor.FromHex("#B91C1C"), 1);
        Assert.Throws<NotSupportedException>(() => vertical.ValueAxis = ChartAxisSide.Secondary);
        Assert.Equal(ChartAxisSide.Primary, vertical.ValueAxis);
    }

    [Fact]
    public void SavedAndConnectedHtmlKeepSecondaryThresholdsAndClipEventOverlaysToTheWindow() {
        var chart = MixedReportRecipe.Create("secondary-thresholds").Size(900, 460).SecondaryYAxis(y => y.Bounds(0, 300));
        var page = chart.ToInteractiveHtmlPage();
        Assert.Contains("data-cfx-value-axis=\"Secondary\"", page, StringComparison.Ordinal);

        var renderer = new HtmlInteractiveChartRenderer();
        var full = renderer.PrepareSection(chart);
        // The window starts inside the outage band, as a connected host's zoom request would.
        var window = renderer.PrepareSection(chart, new ChartCartesianViewport(x: new ChartAxisWindow(Start.AddHours(32).ToOADate(), Start.AddHours(44).ToOADate())));
        Assert.Contains("data-cfx-value-axis=\"Secondary\"", window.Html, StringComparison.Ordinal);
        double Threshold(PreparedVisual prepared) => prepared.Scene.Nodes.OfType<VisualScenePath>().First(node => node.Role == "annotation-line").Commands[0].Y;
        Assert.Equal(Threshold(full.PreparedVisual), Threshold(window.PreparedVisual), 6);
        var plot = window.PreparedVisual.Regions.Single(region => region.Role == "cartesian-plot").Bounds;
        Assert.All(window.PreparedVisual.Scene.Nodes.OfType<VisualSceneRectangle>().Where(node => node.Role == "annotation-band"), band => {
            Assert.True(band.Bounds.Left >= plot.Left - .001 && band.Bounds.Right <= plot.Right + .001, "An event range leaves the plot.");
        });
        Assert.NotEmpty(window.PreparedVisual.ToPng(new VisualRenderOptions(supersampling: 1)));
    }

    private static Chart VolumeAndLatency() {
        var chart = Chart.Create().Size(800, 420).XAxis(x => x.TimeScale(timeZone: TimeZoneInfo.Utc))
            .AddSeries(ChartSeries.CreateBar(new ChartSeriesId("requests"), "Requests", Hourly(i => 1200 + 400 * Math.Cos(i / 7.0))))
            .AddSeries(ChartSeries.CreateLine(new ChartSeriesId("latency"), "Latency", Hourly(i => 40 + 30 * Math.Sin(i / 5.0))));
        chart.Series[1].SecondaryAxis();
        return chart;
    }

    private static ChartPoint[] Hourly(Func<int, double> value) => Enumerable.Range(0, 48).Select(i => new ChartPoint(Start.AddHours(i), value(i))).ToArray();

    private static ChartRect Bounds(VisualSceneText text) {
        var left = text.Text.Lines.Min(text.LineLeft);
        var right = text.Text.Lines.Max(line => text.LineLeft(line) + line.Width);
        return new ChartRect(left, text.Baseline - text.Text.Ascent, right - left, text.Text.Metrics.Height);
    }

    private static bool Overlaps(ChartRect first, ChartRect second) => first.Left < second.Right - .001 && first.Right > second.Left + .001
        && first.Top < second.Bottom - .001 && first.Bottom > second.Top + .001;
}
