using ChartForgeX.Core;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A surface ring separates neighbouring markers; in a crowd it would erase the observations under it.</summary>
public sealed class CrowdedScatterMarkerTests {
    private const string Ring = "marker-ring";
    private static readonly ChartColor Ink = ChartColor.FromRgb(20, 90, 200);

    [Fact]
    public void CrowdedScatterDropsRingsAndKeepsItsInkInSvgAndPng() {
        var chart = Scatter(Cloud(6_000));
        Assert.DoesNotContain(Ring, chart.ToSvg(), StringComparison.Ordinal);

        // Surface-coloured rings would paint over markers, so an explicit ring-like outline shows what the rule prevents.
        var ringed = Scatter(Cloud(6_000));
        ringed.Series[0].Markers.Stroke = ChartColor.White; ringed.Series[0].Markers.StrokeWidth = 4;
        Assert.True(InkPixels(chart) > InkPixels(ringed) * 1.5, $"{InkPixels(chart)} against {InkPixels(ringed)}");
    }

    [Fact]
    public void SpreadOutScatterKeepsItsRings() {
        var points = Enumerable.Range(0, 200).Select(i => new ChartPoint(i % 20, i / 20));
        Assert.Contains(Ring, Scatter(points).ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void SmallClusterKeepsItsRings() =>
        Assert.Contains(Ring, Scatter(Enumerable.Range(0, 12).Select(i => new ChartPoint(5 + i * .001, 5)).Append(new ChartPoint(10, 10))).ToSvg(), StringComparison.Ordinal);

    [Fact]
    public void CrowdedScatterDropsTheRingsOfEverySeriesTogether() {
        var chart = Scatter(Cloud(3_000)).AddScatter("Few", new[] { new ChartPoint(50, 50), new ChartPoint(52, 51) });
        Assert.DoesNotContain(Ring, chart.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void AuthoredOutlineSurvivesTheCrowd() {
        var chart = Scatter(Cloud(3_000));
        chart.Series[0].Markers.Stroke = ChartColor.FromRgb(1, 2, 3); chart.Series[0].Markers.StrokeWidth = 1;
        Assert.Contains("#010203", chart.ToSvg(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PointRadiiDecideLikeTheSameSeriesRadius() {
        var chart = Scatter(Enumerable.Repeat(new ChartPoint(5, 5), 100));
        chart.Series[0].Markers.Radius = 0;
        for (var i = 0; i < 100; i++) chart.Series[0].PointMarkers(i, markers => markers.Radius = 4);
        Assert.DoesNotContain(Ring, chart.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void InvisiblePointsDoNotCountTowardsACrowd() {
        var chart = Scatter(Enumerable.Repeat(new ChartPoint(5, 5), 100));
        for (var i = 1; i < 100; i++) chart.Series[0].PointMarkers(i, markers => markers.Radius = 0);
        Assert.Contains(Ring, chart.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void AMarkerOutsideThePlotDoesNotDecide() {
        var chart = Scatter(Enumerable.Range(0, 100).Select(i => new ChartPoint(i % 10 + .5, i / 10 + .5)).Append(new ChartPoint(100, 100)));
        chart.Options.XAxis.Bounds(0, 10); chart.Options.YAxis.Bounds(0, 10); chart.Options.ClipMarksToPlot = true;
        chart.Series[0].PointMarkers(100, markers => markers.Radius = 1_000);
        Assert.Contains(Ring, chart.ToSvg(), StringComparison.Ordinal);
    }

    private static Chart Scatter(IEnumerable<ChartPoint> points) => Chart.Create().Size(600, 400).AddScatter("Samples", points, Ink);

    private static IEnumerable<ChartPoint> Cloud(int count) {
        var random = new Random(7);
        for (var i = 0; i < count; i++) yield return new ChartPoint(random.NextDouble() * 100, random.NextDouble() * 100);
    }

    private static int InkPixels(Chart chart) {
        var image = chart.ToRgbaImage(); var ink = 0;
        for (var i = 0; i < image.Pixels.Length; i += 4)
            if (image.Pixels[i] == Ink.R && image.Pixels[i + 1] == Ink.G && image.Pixels[i + 2] == Ink.B) ink++;
        return ink;
    }
}
