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
}
