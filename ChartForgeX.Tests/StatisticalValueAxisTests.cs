using ChartForgeX.Core;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class StatisticalValueAxisTests {
    private static readonly ChartPoint[] Share = { new(1, .2), new(2, .4), new(3, .9) };

    private static Chart Mixed() {
        var chart = Chart.Create().Size(640, 360).YAxis(y => y.Bounds(0, 1000)).SecondaryYAxis(y => y.Bounds(0, 1))
            .AddBar("Requests", new[] { new ChartPoint(1, 300), new ChartPoint(2, 700), new ChartPoint(3, 500) })
            .AddLine("Error share", Share);
        chart.Series[1].ValueAxis = ChartAxisSide.Secondary;
        return chart;
    }

    [Fact]
    public void StatisticsUseTheUnitsOfTheAxisTheirSeriesUses() {
        var chart = Mixed();
        chart.AddMeanLine("Mean", Share, ChartAxisSide.Secondary).AddMedianLine("Median", Share, ChartAxisSide.Secondary)
            .AddStandardDeviationBand("Spread", Share, ChartAxisSide.Secondary);
        Assert.All(chart.Annotations, annotation => Assert.Equal(ChartAxisSide.Secondary, annotation.ValueAxis));
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var lines = prepared.Scene.Nodes.OfType<VisualScenePath>().Where(node => node.Role == "annotation-line").Select(node => node.Commands[0].Y).ToArray();
        var points = prepared.Regions.Where(region => region.Role == "point" && region.Id.StartsWith("series-1", StringComparison.Ordinal))
            .Select(region => region.Bounds.Y + region.Bounds.Height / 2).ToArray();
        // The median is the middle reading and the mean, 0.5, sits a fifth of the way from it to the highest.
        Assert.Equal(points[1], lines[1], 1);
        Assert.Equal(points[1] + (points[2] - points[1]) * .2, lines[0], 1);
        // Read on the primary axis, the same values would sit on the baseline.
        var primary = Mixed().AddMeanLine("Mean", Share);
        Assert.Equal(ChartAxisSide.Primary, primary.Annotations[0].ValueAxis);
        Assert.NotEqual(primary.ToPng(), Mixed().AddMeanLine("Mean", Share, ChartAxisSide.Secondary).ToPng());
    }
}
