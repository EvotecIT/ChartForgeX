using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// What a dense report chart may drop and what it must keep: decimation is deterministic, retains exact source points
/// in source order with their endpoints and fixture extremes. SVG and interactive HTML preserve source indices and
/// observation IDs. Repeated SVG and PNG renders produce the same output.
/// </summary>
public sealed class DenseSeriesDecimationContractTests {
    private const int Source = 10_000;

    [Theory]
    [InlineData(ChartDecimationMode.LargestTriangleThreeBuckets)]
    [InlineData(ChartDecimationMode.MinMax)]
    public void DecimationIsDeterministicAndRetainsExactSourcePointsInOrder(ChartDecimationMode mode) {
        var points = DenseSeriesScaleFixtures.Signal(Source);
        var first = ChartDecimator.Decimate(points, 2_400, mode);
        var second = ChartDecimator.Decimate(points.ToArray(), 2_400, mode);

        Assert.Equal(first.SourceIndices, second.SourceIndices);
        Assert.InRange(first.Points.Count, 3, 2_400);
        Assert.Equal(Source, first.SourcePointCount);
        Assert.Equal(0, first.SourceIndices[0]);
        Assert.Equal(Source - 1, first.SourceIndices[first.SourceIndices.Count - 1]);
        for (var index = 0; index < first.Points.Count; index++) {
            Assert.Equal(points[first.SourceIndices[index]], first.Points[index]);
            if (index > 0) Assert.True(first.SourceIndices[index] > first.SourceIndices[index - 1], "Retained source indices must be strictly ascending.");
        }
    }

    [Theory]
    [InlineData(ChartDecimationMode.LargestTriangleThreeBuckets)]
    [InlineData(ChartDecimationMode.MinMax)]
    public void DecimationKeepsTheSeriesExtremes(ChartDecimationMode mode) {
        var points = DenseSeriesScaleFixtures.Signal(Source);
        var result = ChartDecimator.Decimate(points, 2_400, mode);
        Assert.Contains(Source * 3 / 7, result.SourceIndices);
        Assert.Contains(Source * 5 / 7, result.SourceIndices);
        Assert.Equal(points.Max(point => point.Y), result.Points.Max(point => point.Y));
        Assert.Equal(points.Min(point => point.Y), result.Points.Min(point => point.Y));
    }

    [Fact]
    public void MinMaxKeepsEveryBucketsLowAndHigh() {
        var points = DenseSeriesScaleFixtures.Signal(Source);
        const int budget = 202;
        var retained = ChartDecimator.Decimate(points, budget, ChartDecimationMode.MinMax).SourceIndices.ToHashSet();
        var pairs = (budget - 2) / 2;
        for (var bucket = 0; bucket < pairs; bucket++) {
            var start = 1 + (int)Math.Floor(bucket * (Source - 2) / (double)pairs);
            var end = 1 + (int)Math.Floor((bucket + 1) * (Source - 2) / (double)pairs);
            var slice = Enumerable.Range(start, end - start).ToArray();
            Assert.Contains(slice.First(index => points[index].Y == slice.Min(item => points[item].Y)), retained);
            Assert.Contains(slice.First(index => points[index].Y == slice.Max(item => points[item].Y)), retained);
        }
    }

    [Fact]
    public void DecimationKeepsEveryDisconnectedSegmentAndItsBreak() {
        var points = DenseSeriesScaleFixtures.Signal(Source).Select((point, index) => index == 4_000 ? new ChartPoint(point.X, point.Y, true) : point).ToArray();
        foreach (var mode in new[] { ChartDecimationMode.LargestTriangleThreeBuckets, ChartDecimationMode.MinMax }) {
            var result = ChartDecimator.Decimate(points, 600, mode);
            Assert.Contains(3_999, result.SourceIndices);
            Assert.Contains(4_000, result.SourceIndices);
            Assert.True(result.Points[result.SourceIndices.ToList().IndexOf(4_000)].BreakBefore, "The retained segment start must keep its break.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedPointsKeepSourceIndicesAndObservationIdsAcrossOutputs(bool scatter) {
        var family = scatter ? DenseSeriesScaleFixtures.Family.Scatter : DenseSeriesScaleFixtures.Family.Line;
        var chart = IdentifiedChart(family);
        var series = chart.Series[0];
        Assert.True(series.IsDecimated);
        Assert.Equal(Source, series.SourcePointCount);

        var svg = chart.ToSvg();
        Assert.Equal(svg, IdentifiedChart(family).ToSvg());
        var retained = PointIdentities(svg);
        Assert.Equal(series.SourcePointIndices, retained.Select(item => item.SourceIndex));
        Assert.All(retained, item => Assert.Equal("obs-" + item.SourceIndex, item.ObservationId));
        Assert.Contains(retained, item => item.SourceIndex == Source * 3 / 7);
        Assert.Contains(retained, item => item.SourceIndex == Source * 5 / 7);

        var html = PackedMarks.Expand(chart.ToInteractiveHtmlFragment());
        var svgStart = html.IndexOf("<svg", StringComparison.Ordinal);
        var svgEnd = html.IndexOf("</svg>", svgStart, StringComparison.Ordinal) + "</svg>".Length;
        Assert.Equal(retained, PointIdentities(html[svgStart..svgEnd]));

        var png = chart.ToPng();
        Assert.Equal(png, IdentifiedChart(family).ToPng());
    }

    private static (int SourceIndex, string? ObservationId)[] PointIdentities(string svg) =>
        XDocument.Parse(svg).Descendants()
            .Where(element => (string?)element.Attribute("data-cfx-role") == "point")
            .Select(element => ((int)element.Attribute("data-cfx-source-point")!, (string?)element.Attribute("data-cfx-observation-id")))
            .ToArray();

    private static Chart IdentifiedChart(DenseSeriesScaleFixtures.Family family) {
        var chart = DenseSeriesScaleFixtures.Create(family, DenseSeriesScaleFixtures.Path.Decimated, Source);
        chart.Series[0].ObservationIds(Enumerable.Range(0, Source).Select(index => new ChartObservationId("obs-" + index)));
        return chart;
    }

    [Fact]
    public void MinMaxKeepsExtremesWhenPointsTimesBudgetExceedsAnInteger() {
        var points = Enumerable.Range(0, 100_000).Select(index => new ChartPoint(index, index == 90_001 ? 5 : index % 2)).ToArray();
        var result = ChartDecimator.Decimate(points, 50_000, ChartDecimationMode.MinMax);
        Assert.InRange(result.Points.Count, 49_000, 50_000);
        Assert.Contains(90_001, result.SourceIndices);
    }

    [Theory]
    [InlineData(1e-200)]
    [InlineData(1e200)]
    public void TheSameShapeKeepsTheSamePointsAtAnyMagnitude(double magnitude) {
        var points = DenseSeriesScaleFixtures.Signal(1_000).ToArray();
        var scaled = points.Select(point => new ChartPoint(point.X * magnitude, point.Y * magnitude)).ToArray();
        foreach (var budget in new[] { 3, 60 })
            foreach (var mode in new[] { ChartDecimationMode.LargestTriangleThreeBuckets, ChartDecimationMode.MinMax })
                Assert.Equal(ChartDecimator.Decimate(points, budget, mode).SourceIndices, ChartDecimator.Decimate(scaled, budget, mode).SourceIndices);
    }
}
