using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class AuthoredBoundTests {
    private static readonly ChartPoint[] Points = { new(1, 1), new(2, 2), new(3, 3) };

    [Fact]
    public void AMaximumBelowTheDataStaysTheUpperEnd() {
        var chart = new Chart().Line("Series", Points);
        chart.Options.XAxis.Max = -5; chart.Options.YAxis.Max = -7;
        var range = ChartRange.FromChart(chart);
        Assert.Equal(-5, range.MaxX); Assert.True(range.MinX < -5);
        Assert.Equal(-7, range.MaxY); Assert.True(range.MinY < -7);
    }

    [Fact]
    public void ALogarithmicMaximumBelowTheDataStaysTheUpperEnd() {
        var chart = new Chart().Line("Series", Points).YAxis(axis => axis.Scale(ChartScaleKind.Logarithmic));
        chart.Options.YAxis.Max = .001;
        var range = ChartRange.FromChart(chart);
        Assert.Equal(.001, range.MaxY); Assert.InRange(range.MinY, double.Epsilon, .00099);
        Assert.Contains("<svg", chart.ToSvg());
    }
}
