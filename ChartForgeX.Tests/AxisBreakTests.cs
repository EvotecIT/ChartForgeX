using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A cut range leaves the axis, its marks, ticks and inverse mapping together, and always stays visible.</summary>
public sealed class AxisBreakTests {
    [Theory]
    [InlineData(ChartScaleKind.Linear, false)]
    [InlineData(ChartScaleKind.Linear, true)]
    [InlineData(ChartScaleKind.Logarithmic, false)]
    [InlineData(ChartScaleKind.SymmetricLogarithmic, true)]
    [InlineData(ChartScaleKind.Time, false)]
    public void ProjectionAndInverseAgreeOutsideTheBreakAndMeetItsEndsInside(ChartScaleKind scale, bool reversed) {
        var from = scale == ChartScaleKind.Time ? 45010d : 20; var to = scale == ChartScaleKind.Time ? 45100d : 5000;
        var low = scale == ChartScaleKind.Time ? 45000d : 1; var high = scale == ChartScaleKind.Time ? 45120d : 9000;
        var chart = Chart.Create().Size(800, 460).AddLine("Values", new[] { new ChartPoint(low, 1), new ChartPoint(from, 4), new ChartPoint(to, 2), new ChartPoint(high, 3) })
            .XAxis(axis => axis.Scale(scale).Bounds(low, high).Break(from, to).Reversed(reversed));
        var axis = Prepare(chart).XProjection!;
        Assert.Equal(new[] { (from, to) }, axis.Breaks.Select(item => (item.From, item.To)));
        var previous = double.NaN;
        foreach (var value in new[] { low, (low + from) / 2, from, to, (to + high) / 2, high }) {
            var position = axis.Project(value);
            if (!double.IsNaN(previous)) Assert.True(reversed ? position < previous : position > previous);
            previous = position;
            Assert.Equal(value, axis.Unproject(position), 6);
        }
        var start = axis.Project(from); var end = axis.Project(to);
        Assert.Equal(12, Math.Abs(end - start), 6);
        Assert.Equal(from, axis.Unproject(start + (end - start) * .4)); Assert.Equal(to, axis.Unproject(start + (end - start) * .6));
    }

    [Fact]
    public void TicksKeepOneStepAndSkipTheCutRange() {
        var ticks = Ticks(Prepare(Spike().YAxis(axis => axis.Break(120, 1100))), "axis-y-label");
        Assert.True(ticks.Count(tick => tick <= 120) >= 2 && ticks.Count(tick => tick >= 1100) >= 2);
        Assert.DoesNotContain(ticks, tick => tick > 120 && tick < 1100);
        Assert.Single(ticks.Where(tick => tick >= 1100).Zip(ticks.Where(tick => tick >= 1100).Skip(1), (a, b) => b - a).Distinct());
        var authored = Ticks(Prepare(Spike().YAxis(axis => axis.Break(120, 1100).TickValues(0, 100, 600, 1200))), "axis-y-label");
        Assert.Equal(new double[] { 0, 100, 1200 }, authored);
    }

    [Fact]
    public void EveryMarkStaysOnTheSharedMapAndTheGapIsPaintedOverThem() {
        var prepared = Prepare(Spike().YAxis(axis => axis.Break(120, 1100)));
        var axis = prepared.YProjection!;
        var bars = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(mark => mark.Role == "bar").ToArray();
        var values = new double[] { 42, 88, 1240 };
        for (var index = 0; index < values.Length; index++) Assert.Equal(axis.Project(values[index]), bars[index].Bounds.Top, 6);
        var nodes = prepared.Scene.Nodes.ToList();
        Assert.True(nodes.FindIndex(node => node.Role == "axis-break-gap") > nodes.FindLastIndex(node => node.Role == "bar"));
        Assert.Equal(2, nodes.Count(node => node.Role == "axis-break-edge"));
    }

    [Fact]
    public void TheBreakIsNamedForReadersInTheDescriptionAndOnItsMark() {
        var chart = Spike().YAxis(axis => axis.Break(120, 1100));
        var svg = chart.ToSvg();
        Assert.Contains("Axis breaks: Y axis from 120 to 1100.", svg, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Axis break: Y axis from 120 to 1100\"", svg, StringComparison.Ordinal);
        Assert.Contains("data-cfx-break-from=\"120\"", svg, StringComparison.Ordinal);
        // A break beyond the visible domain cuts nothing, so nothing is drawn or announced.
        var outside = Spike().YAxis(axis => axis.Break(5000, 6000)).ToSvg();
        Assert.Equal(Spike().ToSvg(), outside);
    }

    [Fact]
    public void PngPaintsTheSameGapAsSvg() {
        var chart = Spike().YAxis(axis => axis.Break(120, 1100));
        var prepared = Prepare(chart); var axis = prepared.YProjection!;
        var bar = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(mark => mark.Role == "bar").ElementAt(2).Bounds;
        var image = PngReader.Decode(chart.ToPng()); var scale = image.Width / (double)chart.Options.Size.Width;
        (byte R, byte G, byte B) At(double value) {
            var x = (int)((bar.Left + bar.Width / 2) * scale); var y = (int)((axis.Project(value)) * scale);
            var offset = (y * image.Width + x) * 4; return (image.Pixels[offset], image.Pixels[offset + 1], image.Pixels[offset + 2]);
        }
        var middle = (axis.Project(120) + axis.Project(1100)) / 2;
        var row = (int)(middle * scale); var column = (int)((bar.Left + bar.Width / 2) * scale); var at = (row * image.Width + column) * 4;
        Assert.Equal(At(60), At(1200)); Assert.NotEqual(At(60), (image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2]));
        Assert.True(image.Pixels[at] > 240 && image.Pixels[at + 1] > 240 && image.Pixels[at + 2] > 240);
    }

    [Fact]
    public void ACondensedLineKeepsBothSidesOfTheBreak() {
        // Two dense halves on either side of a time gap, each with spikes beyond the value break.
        var points = Enumerable.Range(0, DensePolyline.MinimumPoints * 12).Select(i => new ChartPoint(i < DensePolyline.MinimumPoints * 6 ? i : i + 100000, i % 1000 == 500 ? 9000 + i % 7 : i % 40)).ToArray();
        var chart = Chart.Create().Size(800, 460).AddLine("Load", points).XAxis(x => x.Break(25000, 124000)).YAxis(y => y.Break(60, 8900));
        var axis = Prepare(chart).YProjection!;
        var line = Assert.Single(chart.PrepareDrawing().Scene.Nodes.OfType<VisualScenePath>(), path => path.Role == "line");
        Assert.True(line.Commands.Zip(line.Commands.Skip(1), (left, right) => right.X - left.X).All(step => step >= 0 && step < 40));
        var ys = line.Commands.Select(command => command.Y).ToArray();
        Assert.InRange(ys.Length, 100, points.Length - 1);
        Assert.Equal(axis.Project(points.Max(point => point.Y)), ys.Min(), 1);
        Assert.Equal(axis.Project(0), ys.Max(), 1);
    }

    [Fact]
    public void AWindowAcrossTheBreakKeepsItsGapAndOneEndingInsideStopsAtTheKeptSide() {
        var chart = Chart.Create().Size(800, 460).AddLine("Load", Enumerable.Range(0, 21).Concat(Enumerable.Range(400, 21)).Select(x => new ChartPoint(x, x % 7)).ToArray()).XAxis(axis => axis.Break(20, 400));
        var context = VisualExportRequest.ForChart(chart).Context;
        var across = chart.Prepare(context, new ChartCartesianViewport(x: new ChartAxisWindow(10, 410)));
        Assert.Equal(12, across.XProjection!.Project(400) - across.XProjection.Project(20), 6);
        Assert.Equal(2, across.Scene.Nodes.Count(node => node.Role == "axis-break-edge"));
        var inside = chart.Prepare(context, new ChartCartesianViewport(x: new ChartAxisWindow(5, 200)));
        Assert.Equal(20, inside.XProjection!.Maximum); Assert.DoesNotContain(inside.Scene.Nodes, node => node.Role == "axis-break-edge");
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.Prepare(context, new ChartCartesianViewport(x: new ChartAxisWindow(100, 200))));
    }

    public static TheoryData<string, Action<Chart>> Refused() => new() {
        { "zero baseline", chart => chart.YAxis(axis => axis.Break(-5, 20)) },
        { "point 2", chart => chart.YAxis(axis => axis.Break(60, 100)) },
        { "annotation 'Limit'", chart => chart.YAxis(axis => axis.Break(120, 1100)).AddHorizontalLine(500, "Limit") },
        { "axis maximum", chart => chart.YAxis(axis => axis.Break(1300, 1500).Bounds(0, 1400)) },
        { "have a width", chart => chart.XAxis(axis => axis.Break(1.2, 1.8)) },
        { "time spacing", chart => chart.XAxis(axis => axis.TimeScale().Break(5, 6).TimeSpacing(ChartTimeSpacing.Ordinal)) },
        { "too narrow", chart => chart.XAxis(axis => axis.Scale = ChartScaleKind.Logarithmic).XAxis(axis => axis.Break(1e18, 1e18 + 128)).Series[0].Kind = ChartSeriesKind.Line },
        { "every series uses the secondary one", chart => chart.YAxis(axis => axis.Break(120, 1100)).Series[0].ValueAxis = ChartAxisSide.Secondary },
        { "sparkline", chart => chart.YAxis(axis => axis.Break(120, 1100)).Sparkline() },
        { "every series", chart => chart.YAxis(axis => axis.Break(120, 1100)).AddLine("Rate", new[] { new ChartPoint(1, 2), new ChartPoint(2, 3) }).Series[1].ValueAxis = ChartAxisSide.Secondary }
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void ABreakThatWouldHideAValueIsRefused(string reason, Action<Chart> configure) {
        var chart = Spike(); configure(chart);
        var error = Record.Exception(() => chart.ToSvg());
        Assert.True(error is InvalidOperationException or NotSupportedException, error?.ToString());
        Assert.Contains(reason, error!.Message, StringComparison.OrdinalIgnoreCase);
    }

    public static TheoryData<string, Func<Chart, Chart>> MultiValueMarks() => new() {
        { "error bar", chart => chart.AddErrorBar("A", new[] { new ChartErrorBar(1, 90, yBounds: new ChartErrorBounds(80, 500)) }) },
        { "range band", chart => chart.AddRangeBand("A", new[] { new ChartRangeBand(1, 20, 500), new ChartRangeBand(2, 20, 90) }) },
        { "range bar", chart => chart.AddRangeBar("A", new[] { new ChartInterval(1, 20, 500) }) },
        { "candlestick", chart => chart.AddCandlestick("A", new[] { new ChartCandlestick(1, 90, 500, 80, 95) }) },
        { "box plot", chart => chart.AddBoxPlot("A", new[] { new ChartBoxPlot(1, 20, 40, 60, 90, 500) }) },
        { "sampled box plot", chart => chart.AddBoxPlot("A", 1, new double[] { 20, 30, 40, 50, 60, 500 }) },
        { "dumbbell", chart => chart.AddDumbbell("A", new[] { new ChartDumbbell(1, 20, 500) }) },
        { "waterfall total", chart => chart.AddWaterfall("A", new[] { new ChartPoint(1, 90), new ChartPoint(2, 60) }) }
    };

    [Theory]
    [MemberData(nameof(MultiValueMarks))]
    public void EveryValueOfAMarkIsCheckedAgainstTheBreak(string family, Func<Chart, Chart> add) {
        var error = Record.Exception(() => add(Chart.Create().Size(640, 360).YAxis(axis => axis.Break(120, 1100))).ToSvg());
        Assert.True(error is InvalidOperationException, family + ": " + error);
        Assert.Contains("cuts out", error!.Message, StringComparison.Ordinal);
        Assert.Null(Record.Exception(() => add(Chart.Create().Size(640, 360)).ToSvg()));
    }

    [Fact]
    public void AStackBoundaryInsideTheBreakIsRefusedEvenWhenItsValuesAreNot() {
        var chart = Chart.Create().Size(640, 360).Bars(bars => bars.Mode(ChartBarMode.Stacked)).AddBar("A", new[] { new ChartPoint(1, 80) }).AddBar("B", new[] { new ChartPoint(1, 70) }).AddBar("C", new[] { new ChartPoint(1, 900) })
            .YAxis(axis => axis.Break(100, 400));
        Assert.Contains("stacked point", Assert.Throws<InvalidOperationException>(() => chart.ToSvg()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BreaksRejectOverlapAndClearRestoresTheContinuousAxis() {
        var chart = Spike().YAxis(axis => axis.Break(120, 600));
        Assert.Throws<ArgumentException>(() => chart.YAxis(axis => axis.Break(500, 1100)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxisBreak(5, 5));
        Assert.Equal(Spike().ToSvg(), chart.YAxis(axis => axis.ClearBreaks()).ToSvg());
    }

    [Fact]
    public void ScriptedDataFormRefusesAndASavedPageStatesWhyItCannotZoom() {
        var points = Enumerable.Range(0, 30).Select(i => new ChartPoint(i, i == 12 ? 900 : 10 + i % 5)).ToArray();
        Chart Line() => Chart.Create().Size(640, 360).AddLine("Load", points);
        Assert.True(new HtmlChartRenderer().TryRenderData(Line(), new HtmlWidthSetOptions(), "chart", out _));
        Assert.False(new HtmlChartRenderer().TryRenderData(Line().YAxis(axis => axis.Break(40, 860)), new HtmlWidthSetOptions(), "chart", out _));
        Assert.Contains(HtmlChartXNavigationSupport.DiagnoseStandalone(Line().YAxis(axis => axis.Break(40, 860))), issue => issue.Issue == HtmlChartXNavigationIssue.AxisBreaks);
    }

    private static Chart Spike() => Chart.Create().Size(640, 360).AddBar("Requests", new[] { new ChartPoint(1, 42), new ChartPoint(2, 88), new ChartPoint(3, 1240) });
    private static PreparedVisual Prepare(Chart chart) => chart.Prepare(VisualExportRequest.ForChart(chart).Context);
    private static double[] Ticks(PreparedVisual prepared, string role) => prepared.Regions.Where(region => region.Role == role)
        .Select(region => double.Parse(region.Label!.Substring(region.Label.LastIndexOf('(') + 1).TrimEnd(')'), CultureInfo.InvariantCulture)).OrderBy(value => value).ToArray();
}
