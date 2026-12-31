using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DatePositionAxisTests {
    private static readonly DateTime First = new(2026, 1, 1);
    private static ChartPoint[] Dates(int count = 5) => Enumerable.Range(0, count).Select(day => new ChartPoint(First.AddDays(day * 7), 10 + day)).ToArray();

    [Fact]
    public void AnAxisNobodyConfiguredShowsDates() {
        var line = Chart.Line("Orders", c => c.Series("Orders", Dates()));
        Assert.Equal(ChartScaleKind.Time, line.Options.XAxis.Scale);
        Assert.Equal(new Chart().Line("Orders", Dates()).XAxis(axis => axis.TimeScale()).ToSvg(), new Chart().Line("Orders", Dates()).ToSvg());
        // Typed observations carry their dates too.
        var bubbles = new Chart().Bubble("Sites", Dates().Select(point => new ChartBubble(First.AddDays(point.Y), point.Y, 3)));
        Assert.Equal(ChartScaleKind.Time, bubbles.Options.XAxis.Scale);
        Assert.Equal(ChartScaleKind.Linear, bubbles.Options.YAxis.Scale);
    }

    [Fact]
    public void OneNumericPositionKeepsTheAxisNumeric() {
        var chart = new Chart().Line("Orders", Dates());
        Assert.Equal(ChartScaleKind.Time, chart.Options.XAxis.Scale);
        chart.Line("Plan", new[] { new ChartPoint(46040, 3), new ChartPoint(46050, 4) });
        Assert.Equal(ChartScaleKind.Linear, chart.Options.XAxis.Scale);
        // The same date written as its number is a number.
        Assert.Equal(ChartScaleKind.Linear, new Chart().Line("Orders", Dates().Select(point => new ChartPoint(point.X, point.Y))).Options.XAxis.Scale);
    }

    [Fact]
    public void AnAxisWithItsOwnScaleOrLabelsKeepsThem() {
        Assert.Equal(ChartScaleKind.Linear, new Chart().Line("Orders", Dates()).XAxis(axis => axis.Scale(ChartScaleKind.Linear)).Options.XAxis.Scale);
        var labeled = new Chart().Line("Orders", Dates());
        labeled.Options.XAxis.Labels.Add(new ChartAxisLabel(First.ToOADate(), "Start"));
        Assert.Equal(ChartScaleKind.Linear, labeled.Options.XAxis.Scale);
    }
}
