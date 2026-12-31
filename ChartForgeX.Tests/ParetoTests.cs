using ChartForgeX.Core;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ParetoTests {
    [Fact]
    public void ASecondParetoStandsOnTheCategoriesOfTheFirst() {
        var chart = new Chart().Pareto("P", new[] { new ChartParetoItem("A", 3), new ChartParetoItem("B", 1) })
            .Pareto("Q", new[] { new ChartParetoItem("A", 1), new ChartParetoItem("B", 3) });
        Assert.Equal(new[] { "A", "B" }, chart.Options.XAxis.Labels.Select(label => label.Text));
        Assert.Equal(new[] { 75d, 25d }, chart.Series[0].Points.Select(point => point.Y));
        Assert.Equal(new[] { 25d, 75d }, chart.Series[2].Points.Select(point => point.Y));
        Assert.Equal(new[] { 1d, 2d }, chart.Series[2].Points.Select(point => point.X));
        Assert.Equal(new[] { 25d, 100d }, chart.Series[3].Points.Select(point => point.Y));
    }

    [Fact]
    public void EachCumulativeLineHasItsOwnColour() {
        var chart = new Chart().Pareto("P", new[] { new ChartParetoItem("A", 3), new ChartParetoItem("B", 1) })
            .Pareto("Q", new[] { new ChartParetoItem("A", 1), new ChartParetoItem("B", 3) })
            .Pareto("R", new[] { new ChartParetoItem("A", 2), new ChartParetoItem("B", 3) });
        var colors = chart.Options.Theme.Resolve(chart.Options.ThemeMode);
        var drawn = Enumerable.Range(0, chart.Series.Count).Select(index => ChartForgeX.Rendering.ChartSeriesColours.Resolve(chart, index, colors)).ToArray();
        Assert.Equal(drawn.Length, drawn.Distinct().Count());
    }

    [Fact]
    public void AParetoWithOtherCategoriesIsRefusedBeforeTheChartChanges() {
        var chart = new Chart().Pareto("P", new[] { new ChartParetoItem("A", 3), new ChartParetoItem("B", 1) });
        Assert.Throws<ArgumentException>(() => chart.Pareto("Q", new[] { new ChartParetoItem("C", 1), new ChartParetoItem("B", 3) }));
        Assert.Equal(new[] { "A", "B" }, chart.Options.XAxis.Labels.Select(label => label.Text));
        Assert.Equal(2, chart.Series.Count);
    }

    [Fact]
    public void SharesSurviveATotalBeyondDouble() {
        var chart = new Chart().Pareto("Huge", new[] { new ChartParetoItem("A", 1e308), new ChartParetoItem("B", 1e308) });
        Assert.Equal(new[] { 50d, 50d }, chart.Series[0].Points.Select(point => point.Y));
        Assert.Equal(new[] { 50d, 100d }, chart.Series[1].Points.Select(point => point.Y));
    }
}
