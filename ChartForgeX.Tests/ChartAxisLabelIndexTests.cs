using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ChartAxisLabelIndexTests {
    [Fact]
    public void FindsWhatReadingEveryLabelFinds() {
        var random = new Random(11);
        var labels = Enumerable.Range(0, 400).Select(index => new ChartAxisLabel(random.Next(60) + random.Next(-15, 16) * 1e-7, "L" + index)).ToArray();
        var lookup = new ChartAxisLabelIndex(labels);
        var values = labels.Select(label => label.Value).Concat(Enumerable.Range(0, 2_000).Select(_ => random.Next(-1, 62) + random.Next(-40, 41) * 1e-7));
        Assert.All(values, value => Assert.Equal(ChartAxisValueFormatter.FindExplicitLabel(labels, value), lookup.Find(value)));
        Assert.Null(new ChartAxisLabelIndex(Array.Empty<ChartAxisLabel>()).Find(1));
    }

    [Fact]
    public void ALongLineWithALabelPerValueIsWrittenAsData() {
        var chart = Chart.Create().XLabels(Enumerable.Range(0, 100_000).Select(index => "P" + index).ToArray()).AddLine("Load", ChartPoints.FromValues(new double[100_000]));
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, new HtmlWidthSetOptions(), "chart", out var html));
        Assert.Contains("P99999", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGroupedCoordinateBetweenLabelsOfDifferentMeaningIsRejectedWithAndWithoutAnIndex(bool prepared) {
        var near = new[] { new ChartAxisLabel(1 + 4e-7, "Paris", "France"), new ChartAxisLabel(1 - 4e-7, "Paris", "France") };
        var mixed = near.Append(new ChartAxisLabel(1 + 2e-7, "Paris", "Texas")).ToArray();
        IReadOnlyList<ChartAxisLabel> List(ChartAxisLabel[] labels) => prepared ? new ChartPreparedAxisLabels(labels) : labels;
        Assert.Equal(near[0], ChartAxisValueFormatter.FindExplicitMapping(List(near), 1, rejectAmbiguous: true));
        Assert.Throws<InvalidOperationException>(() => ChartAxisValueFormatter.FindExplicitMapping(List(mixed), 1, rejectAmbiguous: true));
    }

    // Without the index these took over a minute each; now a few seconds. The bound only separates those two.
    [Theory]
    [Trait("Category", "Performance")]
    [InlineData(ChartSeriesKind.Line, 40_000)]
    [InlineData(ChartSeriesKind.Pie, 2_000)]
    public void AChartWithALabelPerValueIsDrawnWithoutReadingEveryLabelForEveryPoint(ChartSeriesKind kind, int count) {
        var chart = Chart.Create().XLabels(Enumerable.Range(0, count).Select(index => "P" + index).ToArray())
            .AddSeries(new ChartSeries(new ChartSeriesId("load"), "Load", kind, ChartPoints.FromValues(Enumerable.Range(0, count).Select(index => 1d + index % 7).ToArray())));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotEmpty(chart.ToSvg());
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 30);
    }

    [Fact]
    public void DrawingReadsAuthoredLabelsThroughTheIndex() {
        var chart = Chart.Create().XLabels("North", "South").AddLine("Load", ChartPoints.FromValues(new[] { 1d, 2 }));
        Assert.IsType<ChartPreparedAxisLabels>(chart.Options.PresentationView(new VisualRenderContext()).XAxis.Labels);
    }
}
