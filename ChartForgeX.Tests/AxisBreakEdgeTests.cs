using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Breaks beside unusual domains, ticks and overlays keep the same promises as ordinary ones.</summary>
public sealed class AxisBreakEdgeTests {
    [Theory]
    [InlineData(ChartHistogramEncoding.Probability)]
    [InlineData(ChartHistogramEncoding.Density)]
    [InlineData(ChartHistogramEncoding.ProbabilityDensity)]
    public void AHistogramIsCheckedByItsDrawnHeight(ChartHistogramEncoding encoding) {
        Chart Histogram() => Chart.Create().Size(640, 360).AddHistogram("Load", new double[] { 0, 6, 7, 10 }, 2, encoding);
        var top = Prepare(Histogram()); var axis = top.YProjection!;
        var heights = top.Scene.Nodes.OfType<VisualSceneRectangle>().Where(node => node.Role == "bar").Select(bar => axis.Unproject(bar.Bounds.Top)).OrderBy(value => value).ToArray();
        Assert.Equal(2, heights.Length);
        var error = Assert.Throws<InvalidOperationException>(() => Prepare(Histogram().YAxis(y => y.Break(heights[0] * .9, heights[0] * 1.1))));
        Assert.Contains("cuts out", error.Message, StringComparison.Ordinal);
        Prepare(Histogram().YAxis(y => y.Break(heights[0] * 1.2, heights[1] * .9)));
    }

    [Fact]
    public void ACountOutsideTheDrawnScaleDoesNotRefuseAProbabilityHistogram() =>
        Prepare(Chart.Create().Size(640, 360).AddHistogram("Load", new double[] { 0, 6, 7, 10 }, 2, ChartHistogramEncoding.Probability).YAxis(y => y.Break(2.5, 3.5)));

    [Fact]
    public void AFixedCalendarStepWalksOnlyTheKeptRanges() {
        var start = new DateTime(2016, 3, 1, 0, 0, 0, DateTimeKind.Utc); var end = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var points = Enumerable.Range(0, 5).Select(day => new ChartPoint(start.AddDays(day), day)).Concat(Enumerable.Range(0, 5).Select(day => new ChartPoint(end.AddDays(day), day))).ToArray();
        var chart = Chart.Create().Size(900, 360).AddLine("Inlet", points)
            .XAxis(axis => axis.Break(start.AddDays(4), end).TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Day)));
        var ticks = Prepare(chart).Scene.Nodes.Count(node => node.Role == "axis-x-label");
        Assert.InRange(ticks, 2, 10);
    }

    [Fact]
    public void GroupedCategoriesInsideTheBreakAreLeftOut() {
        var chart = Chart.Create().Size(900, 360).AddLine("Load", new[] { new ChartPoint(1, 4), new ChartPoint(2, 6), new ChartPoint(8, 5), new ChartPoint(9, 7) });
        chart.Options.XAxis.Labels.AddRange(Enumerable.Range(1, 9).Select(value => new ChartAxisLabel(value, "C" + value, value < 5 ? "First" : "Second")));
        chart.XAxis(axis => axis.Break(2, 8).LabelDensity(ChartLabelDensity.All));
        var svg = chart.ToSvg();
        foreach (var value in new[] { 1, 2, 8, 9 }) Assert.Contains(">C" + value + "<", svg, StringComparison.Ordinal);
        foreach (var value in new[] { 3, 4, 5, 6, 7 }) Assert.DoesNotContain(">C" + value + "<", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void VeryLargeValuesStillGetABoundedTickList() {
        var ticks = ChartAxisTickPolicy.Linear(1e16, 1e16 + 2, .5, inside: true);
        Assert.InRange(ticks.Count, 1, 5); Assert.Equal(ticks.Distinct(), ticks);
        var axis = new ChartAxis().Break(-2, -1);
        Assert.InRange(ChartTicks.GenerateInside(axis, 1e16, 1e16 + 2).Count, 1, 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MinorTicksSurviveAKeptRangeWithOneMajorTick(bool automatic) {
        var axis = new ChartAxis { MinorTickCount = 9 }.Break(15, 85);
        if (!automatic) axis.TickStep(100); else axis.PreparedValueTickStep = 100;
        Assert.Equal(new double[] { 10, 90 }, ChartAxisTickPolicy.Minor(axis, new double[] { 0, 100 }, 0, 100));
        // A kept range without any major tick still belongs to the authored step.
        if (!automatic) Assert.Equal(new double[] { 10, 40, 50, 60, 90 }, ChartAxisTickPolicy.Minor(new ChartAxis { MinorTickCount = 9 }.TickStep(100).Break(15, 35).Break(65, 85), new double[] { 0, 100 }, 0, 100));
    }

    [Theory]
    [InlineData(10, 100, 100, 200, 100)]
    [InlineData(200, 300, 100, 200, 200)]
    public void ABreakThatOnlyTouchesTheVisibleRangeDoesNotMoveItsEnds(double from, double to, double minimum, double maximum, double end) {
        var chart = Chart.Create().Size(640, 360).AddLine("Load", new[] { new ChartPoint(minimum, 1), new ChartPoint(maximum, 2) }).XAxis(axis => axis.Bounds(minimum, maximum).Break(from, to));
        var projection = Prepare(chart).XProjection!;
        Assert.Equal(end, projection.Unproject(projection.Project(end)), 9);
    }

    [Fact]
    public void AFarBreakBelowTheVisibleRangeKeepsTheAxisResolution() {
        var projection = Prepare(Chart.Create().Size(640, 360).AddLine("Load", new[] { new ChartPoint(0, 1), new ChartPoint(10, 2) }).XAxis(axis => axis.Bounds(0, 10).Break(-1e18, -1))).XProjection!;
        Assert.Equal((projection.Project(0) + projection.Project(10)) / 2, projection.Project(5), 6);
        Assert.True(projection.Project(10) > projection.Project(0));
    }

    [Fact]
    public void AWindowBesideABreakReadsItsOwnEndAndDescribesOnlyDrawnBreaks() {
        var chart = Chart.Create().Size(800, 460).AddLine("Load", Enumerable.Range(0, 21).Concat(Enumerable.Range(400, 21)).Select(x => new ChartPoint(x, x % 7)).ToArray()).XAxis(axis => axis.Break(20, 400));
        var context = VisualExportRequest.ForChart(chart).Context;
        var right = chart.Prepare(context, new ChartCartesianViewport(x: new ChartAxisWindow(400, 420)));
        Assert.Equal(400, right.XProjection!.Unproject(right.XProjection.Project(400)));
        Assert.DoesNotContain("Axis breaks", right.Accessibility.Description, StringComparison.Ordinal);
        var left = chart.Prepare(context, new ChartCartesianViewport(x: new ChartAxisWindow(5, 200)));
        Assert.Equal(20, left.XProjection!.Unproject(left.XProjection.Project(20)));
        Assert.DoesNotContain("Axis breaks", left.Accessibility.Description, StringComparison.Ordinal);
        Assert.Contains("Axis breaks", chart.Prepare(context).Accessibility.Description, StringComparison.Ordinal);
        // Moving a window past an off-screen break crosses its closed gap, not its full width.
        Assert.True(right.XProjection.Project(400) - right.XProjection.Project(20) < 30);
    }

    [Fact]
    public void AnEmptySeriesStillNamesTheDrawnBreak() {
        var chart = Chart.Create().Size(640, 360).AddLine("Load", Array.Empty<ChartPoint>()).YAxis(axis => axis.Bounds(0, 1300).Break(120, 1100)).AddHorizontalLine(1200, "Limit");
        Assert.Contains("120 to 1100", Prepare(chart).Accessibility.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void AHugeAxisKeepsAFiniteGap() {
        var axis = new ChartAxis().Break(20, 30); ChartAxisBreakMap.Prepare(axis, 0, 1e308, 600);
        Assert.False(double.IsInfinity(ChartScaleTransform.Forward(1e308, axis)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuideAcrossTheGapStopsAtTheMark(bool crossing) {
        var chart = Chart.Create().Size(640, 360).AddLine("Load", new[] { new ChartPoint(0, 20), new ChartPoint(4, 40), new ChartPoint(10, 1240) }).YAxis(axis => axis.Break(120, 1100));
        if (crossing) chart.YAxis(axis => axis.CrossAt = 2);
        else chart.AddVerticalLine(2, "Deploy", ChartColor.FromRgb(200, 0, 0));
        var axis = Prepare(chart).YProjection!; var x = Prepare(chart).XProjection!.Project(2);
        var image = PngReader.Decode(chart.ToPng()); var scale = image.Width / (double)chart.Options.Size.Width;
        (byte, byte, byte) At(double px, double py) { var at = ((int)(py * scale) * image.Width + (int)(px * scale)) * 4; return (image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2]); }
        var gap = (axis.Project(120) + axis.Project(1100)) / 2;
        for (var column = -2; column <= 2; column++) Assert.Equal(At(x + 40, gap), At(x + column, gap));
        // SVG paints the same scene in order, so the gap has to follow the guide.
        var nodes = Prepare(chart).Scene.Nodes.ToList();
        Assert.True(nodes.FindIndex(node => node.Role == "axis-break-gap") > nodes.FindLastIndex(node => node.Role == (crossing ? "axis-y" : "annotation-line")));
        // The guide itself is still drawn on both sides of the gap.
        Assert.Contains(Enumerable.Range(0, 60), step => At(x, axis.Project(1100) - 6 - step) != At(x + 40, axis.Project(1100) - 6 - step));
        Assert.Contains(Enumerable.Range(0, 30), step => At(x, axis.Project(120) + 6 + step) != At(x + 40, axis.Project(120) + 6 + step));
    }

    [Fact]
    public void TheGapShowsTheSurfacePaintedBehindThePlot() {
        var theme = VisualTheme.Graphite(); var chart = Chart.Create().Size(640, 360).Theme(theme).AddBar("Load", new[] { new ChartPoint(1, 42), new ChartPoint(2, 1240) })
            .YAxis(axis => axis.Break(120, 1100)).MarkBackdrop(ChartMarkBackdrop.Background);
        var context = VisualExportRequest.ForChart(chart).Context;
        context = new VisualRenderContext(context.Layout, theme.Configure(builder => { builder.Light.Background = ChartColor.FromRgb(255, 0, 0); builder.Light.Surface = ChartColor.FromRgb(0, 0, 255); }), ThemeMode.Light, new VisualFrame(showSurface: true));
        var gap = Assert.Single(chart.Prepare(context).Scene.Nodes.OfType<VisualScenePath>(), node => node.Role == "axis-break-gap");
        Assert.Equal(ChartColor.FromRgb(0, 0, 255), gap.Fill);
    }

    [Theory]
    [InlineData(ChartSeriesKind.Bar, false)]
    [InlineData(ChartSeriesKind.Bar, true)]
    [InlineData(ChartSeriesKind.HorizontalBar, false)]
    [InlineData(ChartSeriesKind.HorizontalBar, true)]
    [InlineData(ChartSeriesKind.StackedArea, false)]
    [InlineData(ChartSeriesKind.StackedArea, true)]
    public void AStackIsReadAtItsDrawnBoundaries(ChartSeriesKind kind, bool normalized) {
        // Plain: 0, 100, 160. Normalized to 100: 0, 25, 100. The own values 60 and 50 are never drawn as heights.
        var values = normalized ? new[] { 50d, 150d } : new[] { 100d, 60d };
        Chart Stack(double from, double to) {
            var chart = Chart.Create().Size(640, 360).DataLabels();
            foreach (var value in values) {
                chart.AddBar("S" + value, new[] { new ChartPoint(1, value), new ChartPoint(2, value) });
                chart.Series[chart.Series.Count - 1].Kind = kind;
            }
            if (kind != ChartSeriesKind.StackedArea) chart.Options.Bars.Mode = ChartBarMode.Stacked;
            if (normalized) foreach (var series in chart.Series) series.NormalizedTo = 100;
            return kind == ChartSeriesKind.HorizontalBar ? chart.XAxis(axis => axis.Break(from, to)) : chart.YAxis(axis => axis.Break(from, to));
        }
        var (start, end) = normalized ? (40d, 60d) : (50d, 70d); var boundary = normalized ? 25d : 100d;
        var prepared = Prepare(Stack(start, end)); var horizontal = kind == ChartSeriesKind.HorizontalBar;
        var axis = horizontal ? prepared.XProjection! : prepared.YProjection!;
        var low = Math.Min(axis.Project(start), axis.Project(end)); var high = Math.Max(axis.Project(start), axis.Project(end));
        if (kind != ChartSeriesKind.StackedArea) {
            var ends = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(mark => mark.Role is "bar" or "horizontal-bar").Select(mark => horizontal ? mark.Bounds.Right : mark.Bounds.Top).ToArray();
            // Stacked segments leave half a unit each for the line between them.
            Assert.Contains(ends, position => Math.Abs(position - axis.Project(boundary)) < .51);
        }
        Assert.DoesNotContain(prepared.Regions.Where(region => region.Role is "data-label" or "point"), region =>
            (horizontal ? region.Bounds.Left + region.Bounds.Width / 2 : region.Bounds.Top + region.Bounds.Height / 2) is var center && center > low && center < high);
        var refused = Assert.Throws<InvalidOperationException>(() => Prepare(Stack(boundary - 5, boundary + 5)));
        Assert.Contains("of the stacked point", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 1e18 + 1024, 20, 1e18)]
    [InlineData(-1.5e308, 1.5e308, -1e308, 1e308)]
    [InlineData(1e-9, 5e15 + 1, 1, 5e15)]
    public void AnEnormousBreakKeepsTheDistancesBesideIt(double minimum, double maximum, double from, double to) {
        var chart = Chart.Create().Size(640, 360).AddLine("Load", new[] { new ChartPoint(minimum, 1), new ChartPoint(maximum, 2) }).XAxis(axis => axis.Bounds(minimum, maximum).TickValues(minimum, maximum).Break(from, to));
        var projection = Prepare(chart).XProjection!;
        var places = new[] { minimum, from, to, maximum }.Select(projection.Project).ToArray();
        Assert.True(places[0] < places[1] && places[2] < places[3], string.Join(", ", places));
        Assert.Equal(12, places[2] - places[1], 4);
        Assert.Equal(from, projection.Unproject(places[1]), 9); Assert.Equal(to, projection.Unproject(places[2]), 9);
    }

    [Fact]
    public void AWindowBesideAnEnormousBreakStaysEven() {
        var points = new[] { new ChartPoint(-1e18, 1), new ChartPoint(0, 1), new ChartPoint(5, 2), new ChartPoint(10, 3) };
        var chart = Chart.Create().Size(640, 360).AddLine("Load", points).XAxis(axis => axis.Bounds(-1e18, 10).Break(-1e18, -1));
        var x = chart.Prepare(VisualExportRequest.ForChart(chart).Context, new ChartCartesianViewport(x: new ChartAxisWindow(0, 10))).XProjection!;
        Assert.True(x.Project(0) < x.Project(10)); Assert.Equal((x.Project(0) + x.Project(10)) / 2, x.Project(5), 6);
    }

    [Fact]
    public void AFixedLogarithmicStepWalksOnlyTheKeptRanges() {
        var axis = new ChartAxis { Scale = ChartScaleKind.Logarithmic, LogarithmBase = 2 }.TickStep(1).Break(Math.Pow(2, -999), Math.Pow(2, 999));
        var expected = new[] { -1000, -999, 999, 1000 }.Select(power => Math.Pow(2, power)).ToArray();
        Assert.All(ChartTicks.GenerateInside(axis, expected[0], expected[3]), tick => Assert.Contains(tick, expected));
        Assert.True(ChartTicks.GenerateInside(axis, expected[0], expected[3]).Count >= 2);
    }

    [Fact]
    public void ABreakOutsideTheDomainLeavesTheTicksAlone() {
        Chart Line() => Chart.Create().Size(640, 360).AddLine("Load", new[] { new ChartPoint(1.1, 1), new ChartPoint(2.1, 2) }).XAxis(axis => { axis.Bounds(1.1, 2.1); axis.TickCount = 2; });
        Assert.Equal(Line().ToSvg(), Line().XAxis(axis => axis.Break(3, 4)).ToSvg());
    }

    private static PreparedVisual Prepare(Chart chart) => chart.Prepare(VisualExportRequest.ForChart(chart).Context);
}
