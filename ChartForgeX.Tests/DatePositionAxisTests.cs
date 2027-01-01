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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NamedRowsOfAHorizontalChartStayCategories(bool onCategoryAxis) {
        Chart Bars(ChartPoint[] points) {
            var chart = new Chart().Size(600, 320).HorizontalBar("Orders", points);
            if (onCategoryAxis) chart.Options.YAxis.Labels.AddRange(Dates().Select(point => new ChartAxisLabel(point.X, "Week " + point.Y)));
            else chart.XDateLabels(Enumerable.Range(0, 5).Select(week => First.AddDays(week * 7)));
            return chart;
        }
        // First at the top, as for the same positions written as numbers; a saved page zooms linear categories.
        Assert.Equal(ChartScaleKind.Linear, Bars(Dates()).Options.YAxis.Scale);
        Assert.Equal(Bars(Dates().Select(point => new ChartPoint(point.X, point.Y)).ToArray()).ToSvg(), Bars(Dates()).ToSvg());
        // Rows nobody named would show day numbers, so they keep the dates.
        Assert.Equal(ChartScaleKind.Time, new Chart().HorizontalBar("Orders", Dates()).Options.YAxis.Scale);
    }

    [Fact]
    public void AnObservationMadeFromADateEqualsTheOneMadeFromItsNumber() {
        var x = First.ToOADate();
        foreach (var (dated, numeric, other) in new (object, object, object)[] {
            (new ChartPoint(First, 3), new ChartPoint(x, 3), new ChartPoint(x, 4)),
            (new ChartBubble(First, 3, 2), new ChartBubble(x, 3, 2), new ChartBubble(x, 3, 2).WithColorValue(1)),
            (new ChartRangeBand(First, 1, 3), new ChartRangeBand(x, 1, 3), new ChartRangeBand(x, 1, 3, true)),
            (new ChartInterval(First, 1, 3), new ChartInterval(x, 1, 3), new ChartInterval(x, 1, 4)),
            (new ChartBoxPlot(First, 1, 2, 3, 4, 5), new ChartBoxPlot(x, 1, 2, 3, 4, 5), new ChartBoxPlot(x, 1, 2, 3, 4, 6)),
            (new ChartErrorBar(First, 3, yBounds: new ChartErrorBounds(1, 5)), new ChartErrorBar(x, 3, yBounds: new ChartErrorBounds(1, 5)), new ChartErrorBar(x, 3, yBounds: new ChartErrorBounds(1, 6))),
            (new ChartDumbbell(First, 1, 3), new ChartDumbbell(x, 1, 3), new ChartDumbbell(x, 1, 4)),
            (new ChartCandlestick(First, 2, 5, 1, 3), new ChartCandlestick(x, 2, 5, 1, 3), new ChartCandlestick(x, 2, 5, 1, 4)) }) {
            Assert.Equal(2, new System.Collections.Generic.HashSet<object> { dated, numeric, other }.Count);
            Assert.Equal(numeric, dated);
        }
    }
}
