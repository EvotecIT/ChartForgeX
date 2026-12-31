using ChartForgeX.Core;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class StatisticalOverlayTests {
    [Theory]
    [InlineData(new[] { 1e16, 1, -1e16 }, 1d / 3)]
    [InlineData(new[] { 1e308, 1e308 }, 1e308)]
    [InlineData(new[] { 2d, 4, 9 }, 5)]
    public void MeanKeepsSmallValuesAndDoesNotOverflow(double[] values, double expected) {
        var line = Assert.Single(new Chart().MeanLine("Mean", Points(values)).Annotations);
        Assert.Equal(1, line.Value / expected, 12);
    }

    [Fact]
    public void MedianOfHugeValuesIsTheirMidpoint() =>
        Assert.Equal(1e308, Assert.Single(new Chart().MedianLine("Median", Points(1e308, 1e308)).Annotations).Value);

    [Theory]
    [InlineData(7d)] [InlineData(.1)] [InlineData(0d)] [InlineData(1e308)]
    public void EqualValuesDrawALineInsteadOfABand(double value) {
        var chart = new Chart().Line("Flat", Points(value, value, value)).StandardDeviationBand("Spread", Points(value, value, value));
        var line = Assert.Single(chart.Annotations);
        Assert.Equal(ChartAnnotationKind.HorizontalLine, line.Kind); Assert.Equal(value, line.Value);
        if (value < 1e300) Assert.Contains("Spread", chart.ToSvg());
    }

    [Theory]
    [InlineData(1e200)] [InlineData(1e-200)] [InlineData(3d)]
    public void SpreadHasNoIntermediateOverflowOrUnderflow(double value) {
        var band = Assert.Single(new Chart().StandardDeviationBand("Spread", Points(-value, value)).Annotations);
        Assert.Equal(-1, band.Value / value, 12); Assert.Equal(1, band.EndValue!.Value / value, 12);
    }

    private static ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index, value)).ToArray();
}
