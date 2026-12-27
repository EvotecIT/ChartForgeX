using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The direct PNG path skips facts only a browser reads and reuses its buffers. Neither may change a pixel.</summary>
public sealed class PngRenderPathTests {
    [Theory]
    [InlineData("line")]
    [InlineData("line-states")]
    [InlineData("dense-line")]
    [InlineData("scatter-states")]
    [InlineData("scatter-color-scale")]
    [InlineData("crowded-scatter")]
    [InlineData("stacked-bars")]
    [InlineData("histogram")]
    [InlineData("box-plot")]
    [InlineData("gantt")]
    [InlineData("pie")]
    public void DirectPngMatchesThePreparedVisualWithAllItsMetadata(string name) {
        var chart = Create(name);
        var request = VisualExportRequest.ForChart(chart);
        var complete = chart.Prepare(request.Context);

        Assert.Equal(complete.ToPng(request.RasterOptions), chart.ToPng());
        Assert.Equal(complete.ToRgbaImage(request.RasterOptions).Pixels, chart.ToRgbaImage().Pixels);
    }

    [Fact]
    public void DirectGridPngMatchesThePreparedVisualWithAllItsMetadata() {
        var grid = ChartGrid.Create().Columns(2).Title("Panels").Add(Create("box-plot")).Add(Create("scatter-states"));
        var request = VisualExportRequest.ForGrid(grid);
        Assert.Equal(grid.Prepare(request.Context).ToPng(request.RasterOptions), grid.ToPng());
    }

    [Fact]
    public void PublicPreparationStillDescribesEveryPoint() {
        var chart = Create("line");
        _ = chart.ToPng();
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        Assert.All(prepared.Regions.Where(region => region.Role == "point"), region => Assert.False(string.IsNullOrWhiteSpace(region.Label)));
        Assert.Contains("data-cfx-formatted-value=", prepared.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void ReusedBuffersNeverCarryPixelsFromAnotherExport() {
        // Transparent corners show leftovers: the exporter writes nothing there.
        var first = Create("line").TransparentBackground();
        var second = Create("pie").TransparentBackground();
        var firstPng = first.ToPng(); var secondPng = second.ToPng();
        var kept = first.ToRgbaImage(); var keptPixels = (byte[])kept.Pixels.Clone();

        Parallel.For(0, 24, index => Assert.Equal(index % 2 == 0 ? firstPng : secondPng, (index % 2 == 0 ? first : second).ToPng()));
        Assert.Equal(keptPixels, kept.Pixels);
    }

    [Fact]
    public void RentedBufferHasTheExactLengthAndIsClearedOnRequest() {
        const int length = RasterBufferPool.MinimumLength + 7;
        var buffer = RasterBufferPool.Rent(length, clear: true);
        for (var i = 0; i < buffer.Length; i++) buffer[i] = 255;
        RasterBufferPool.Return(buffer);
        var next = RasterBufferPool.Rent(length, clear: true);
        Assert.Equal(length, next.Length);
        Assert.All(next, value => Assert.Equal(0, value));
    }

    private static Chart Create(string name) {
        var chart = Chart.Create().Size(480, 300).Title("Requests");
        var points = Enumerable.Range(0, 24).Select(i => new ChartPoint(i, 20 + i * 7 % 13)).ToArray();
        switch (name) {
            case "line":
                return chart.AddLine("First", points).AddLine("Second", points.Select(point => new ChartPoint(point.X, 40 - point.Y)));
            case "line-states":
                points[3] = points[3].WithMarkOptions(new ChartMarkOptions(selected: true));
                chart.AddLine("Marked", points);
                chart.Series[0].PointColor(5, ChartColor.FromRgb(200, 30, 30));
                return chart;
            case "dense-line":
                return chart.AddLine("Dense", Enumerable.Range(0, 9_000).Select(i => new ChartPoint(i, 20 + i * 7 % 13)));
            case "scatter-states":
                points[3] = points[3].WithMarkOptions(new ChartMarkOptions(selected: true));
                points[9] = points[9].WithMarkOptions(new ChartMarkOptions(current: true, href: "https://example.com/"));
                chart.AddScatter("Samples", points);
                chart.Series[0].PointColor(5, ChartColor.FromRgb(200, 30, 30));
                return chart;
            case "scatter-color-scale":
                chart.AddScatter("Samples", points.Select(point => point.X == 4 ? point : point.WithColorValue(point.Y)));
                chart.Series[0].ColorScale(ChartColorScale.Sequential(ChartColor.FromRgb(220, 230, 250), ChartColor.FromRgb(20, 40, 120)));
                return chart;
            case "crowded-scatter":
                return chart.AddScatter("Dense", Crowd(400));
            case "stacked-bars":
                return chart.AddBar("First", points).AddBar("Other", points).Bars(bars => bars.Mode(ChartBarMode.Stacked));
            case "histogram":
                return chart.AddHistogram("Latency", points.Select(point => point.Y), 5);
            case "box-plot":
                return chart.AddBoxPlot("Groups", new[] {
                    new ChartBoxPlotSampleGroup(1, new[] { 8d, 9, 10, 11, 12, 13, 14, 15, 16, 80 }), new ChartBoxPlotSampleGroup(2, new[] { 1d, 4, 7, 10 }) });
            case "gantt":
                return chart.AddGanttTask("Plan", 1, 4, .5).AddGanttTask("Build", 3, 9);
            default:
                return chart.AddPie("Share", points.Take(5));
        }
    }

    internal static IEnumerable<ChartPoint> Crowd(int count) {
        for (var i = 0; i < count; i++) yield return new ChartPoint(50 + Math.Sin(i * 12.9898) * 6, 50 + Math.Sin(i * 78.233) * 6);
    }
}
