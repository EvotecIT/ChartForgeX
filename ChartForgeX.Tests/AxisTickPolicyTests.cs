using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Authored tick steps, explicit values, spacing bounds, minor ticks and per-axis grids at the tick-generation boundary.</summary>
public sealed class AxisTickPolicyTests {
    [Fact]
    public void FixedStepPlacesWholeMultiplesInsideTheDomainAndOneOuterTickForAutomaticBounds() {
        var axis = new ChartAxis().TickStep(25);
        Assert.Equal(new double[] { 25, 50, 75, 100 }, ChartTicks.GenerateInside(axis, 3, 110));
        Assert.Equal(new double[] { 0, 25, 50, 75, 100, 125 }, ChartTicks.Generate(axis, 3, 110));
        Assert.Equal(new double[] { -50, -25, 0 }, ChartTicks.GenerateInside(axis, -60, 10));
        // Decimal steps keep their decimal values instead of accumulating binary error (0.30000000000000004).
        Assert.Equal(new double[] { 0, .1, .2, .3, .4, .5 }, ChartTicks.GenerateInside(new ChartAxis().TickStep(.1), 0, .5));
    }

    [Fact]
    public void AStepBelowTheFifteenthDecimalKeepsItsTicks() =>
        Assert.Equal(new[] { 0, 1e-16, 2e-16, 3e-16 }, ChartTicks.GenerateInside(new ChartAxis().TickStep(1e-16), 0, 3e-16));

    [Fact]
    public void ASmallStepKeepsLargerTicksInsideTheirRange() {
        const double Low = 1.000000000000001, High = 1.000000000000005;
        var ticks = ChartTicks.GenerateInside(new ChartAxis().TickStep(1e-16), Low, High);
        Assert.Equal(5, ticks.Count);
        Assert.All(ticks, tick => Assert.InRange(tick, Low, High));
    }

    [Fact]
    public void LogarithmicStepCountsWholePowersInEitherSignDomain() {
        var positive = new ChartAxis().LogarithmicScale().TickStep(2);
        Assert.Equal(new double[] { 1, 100, 10_000, 1_000_000 }, ChartTicks.GenerateInside(positive, 1, 2_000_000));
        var negative = new ChartAxis().LogarithmicScale(domain: ChartLogarithmicDomain.Negative).TickStep(1);
        Assert.Equal(new double[] { -1000, -100, -10 }, ChartTicks.GenerateInside(negative, -1000, -5));
    }

    [Fact]
    public void ExplicitValuesKeepTheirOrderInsideTheDomainAndTheNearestOuterValues() {
        var axis = new ChartAxis().TickValues(500, 0, 10, 100, 50, 10);
        Assert.Equal(new double[] { 0, 10, 50, 100, 500 }, axis.TickValues);
        Assert.Equal(new double[] { 10, 50, 100 }, ChartTicks.GenerateInside(axis, 5, 120));
        Assert.Equal(new double[] { 0, 10, 50, 100, 500 }, ChartTicks.Generate(axis, 5, 120));
        Assert.Equal(new double[] { 10, 50, 100 }, ChartTicks.ForAxis(axis, 5, 120));
    }

    [Fact]
    public void TicksOfVerySmallValuesKeepTheirPositionsAndCaptions() {
        var chart = new Chart().Size(600, 320).Line("Charge", new[] { new ChartPoint(1, 1e-18), new ChartPoint(2, 3e-18), new ChartPoint(3, 5e-18) });
        Assert.Equal(new double[] { 0, 1e-18, 2e-18, 3e-18 }, ChartAxisTickPolicy.Linear(0, 3e-18, 1e-18, inside: true));
        Assert.Equal(new double[] { 0, .1, .2, .3 }, ChartAxisTickPolicy.Linear(0, .3, .1, inside: true));
        var captions = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions.Where(region => region.Role == "axis-y-label").Select(region => region.Label!.Split('(')[0]).ToArray();
        Assert.True(captions.Length > 3, string.Join("|", captions));
        Assert.Equal(captions.Length, captions.Distinct().Count());
    }

    [Fact]
    public void CalendarStepPlacesTimeTicksOnMonthBoundaries() {
        var axis = new ChartAxis().TimeScale().TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Month));
        var ticks = ChartTicks.GenerateInside(axis, new DateTime(2026, 1, 10).ToOADate(), new DateTime(2026, 4, 20).ToOADate());
        Assert.Equal(new[] { new DateTime(2026, 2, 1), new DateTime(2026, 3, 1), new DateTime(2026, 4, 1) }, ticks.Select(DateTime.FromOADate));
    }

    [Fact]
    public void MinorTicksDivideEachMajorIntervalAndThePartialIntervalsAtBothEnds() {
        var linear = new ChartAxis().MinorTickCount(4);
        Assert.Equal(new double[] { -10, -5, 5, 10, 15, 20, 30, 35, 40, 45, 55, 60 },
            ChartAxisTickPolicy.Minor(linear, new double[] { 0, 25, 50 }, -10, 60));
        // A logarithmic decade divides in data units: 2…9 between 1 and 10, 20…90 between 10 and 100.
        var logarithmic = new ChartAxis().LogarithmicScale().MinorTickCount(8);
        Assert.Equal(new double[] { 2, 3, 4, 5, 6, 7, 8, 9, 20, 30, 40, 50, 60, 70, 80, 90 },
            ChartAxisTickPolicy.Minor(logarithmic, new double[] { 1, 10, 100 }, 1, 100));
    }

    [Fact]
    public void InvalidTickPoliciesRejectWithClearErrors() {
        foreach (var step in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxis().TickStep(step));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxis().TickValues(Enumerable.Range(0, ChartAxis.MaximumTickValues + 1).Select(value => (double)value)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxis().TickValues(1, double.NaN));
        Assert.Throws<ArgumentException>(() => new ChartAxis().TickValues());
        Assert.Throws<InvalidOperationException>(() => new ChartAxis().TickStep(5).TickValues(1, 2));
        Assert.Throws<InvalidOperationException>(() => new ChartAxis().TickValues(1, 2).TickStep(5));
        Assert.Throws<InvalidOperationException>(() => new ChartAxis().TickStep(5).TickSpacing(20, null));
        Assert.Throws<InvalidOperationException>(() => new ChartAxis().TickSpacing(20, null).TickValues(1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxis().TickSpacing(50, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartAxis().MinorTickCount(ChartAxis.MaximumMinorTickCount + 1));
        Assert.Empty(new ChartAxis().TickStep(5).AutomaticTicks().TickValues(1).AutomaticTicks().TickValues);

        Assert.Contains("calendar step", Render(chart => chart.Options.XAxis.TimeScale().TickStep(7)).Message);
        Assert.Contains("not a time axis", Render(chart => chart.Options.YAxis.TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Day))).Message);
        Assert.Contains("symmetric logarithmic", Render(chart => chart.Options.YAxis.Scale(ChartScaleKind.SymmetricLogarithmic).TickStep(10)).Message);
        Assert.Contains("whole powers", Render(chart => chart.Options.YAxis.LogarithmicScale().TickStep(1.5)).Message);
        Assert.Contains("limit is 1000", Render(chart => chart.Options.YAxis.Bounds(0, 100).TickStep(.01)).Message);

        static InvalidOperationException Render(Action<Chart> configure) {
            var chart = new Chart().Size(480, 300).Line("Measured", new[] { new ChartPoint(1, 5), new ChartPoint(2, 50) });
            configure(chart);
            return Assert.Throws<InvalidOperationException>(() => chart.Prepare(VisualExportRequest.ForChart(chart).Context));
        }
    }

    [Theory]
    [InlineData(null, 50d)]
    [InlineData(220d, null)]
    public void TickSpacingBoundsSteerTheAutomaticSearch(double? minimum, double? maximum) {
        var chart = new Chart().Size(900, 320).ShowHeader(false).Legend(false)
            .Line("Measured", new[] { new ChartPoint(0, 10), new ChartPoint(100, 40) });
        var automatic = Pitches(chart);
        chart.Options.XAxis.TickSpacing(minimum, maximum);
        var bounded = Pitches(chart);
        // The default reads about one tick per 80 drawing units; a 50-unit ceiling makes it denser, a 220-unit floor sparser.
        if (maximum.HasValue) Assert.True(bounded.Max() <= maximum.Value + .001 && bounded.Length > automatic.Length, string.Join(",", bounded));
        else Assert.True(bounded.Min() >= minimum!.Value - .001 && bounded.Length < automatic.Length, string.Join(",", bounded));

        static double[] Pitches(Chart chart) {
            var ticks = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions
                .Where(region => region.Role == "axis-x-label").Select(region => region.Bounds.Left).OrderBy(value => value).ToArray();
            return ticks.Skip(1).Select((value, index) => value - ticks[index]).ToArray();
        }
    }

    [Fact]
    public void AutomaticRangesEndOnAuthoredTicksSoBothPlotEdgesCarryCaptions() {
        // A logarithmic step of two powers around 0.8…72,000 ends on 0.01 and 1,000,000.
        var log = new Chart().Size(640, 360).ShowHeader(false).Legend(false)
            .Line("Payload", new[] { new ChartPoint(1, .8), new ChartPoint(2, 72_000) })
            .YAxis(axis => axis.LogarithmicScale().TickStep(2));
        Assert.Equal(new[] { .01, 1, 100, 10_000, 1_000_000 }, Ticks(log));
        // Explicit values keep only their own captions: the zero baseline gets none, and the top ends on 80 without padding.
        var values = new Chart().Size(640, 360).ShowHeader(false).Legend(false)
            .Line("Latency", new[] { new ChartPoint(0, 16), new ChartPoint(1, 73) })
            .YAxis(axis => axis.TickValues(20, 50, 80));
        Assert.Equal(new double[] { 20, 50, 80 }, Ticks(values));
        var prepared = values.Prepare(VisualExportRequest.ForChart(values).Context);
        var top = prepared.Scene.Nodes.OfType<VisualSceneLine>().Single(node => node.Role == "grid-y" && node.Start.Y == prepared.Scene.Nodes.OfType<VisualSceneLine>()
            .Where(line => line.Role == "grid-y").Min(line => line.Start.Y));
        Assert.Equal(top.Start.Y, prepared.Scene.Nodes.OfType<VisualSceneLine>().Single(node => node.Role == "axis-y").Start.Y, 6);

        static double[] Ticks(Chart chart) => chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions
            .Where(region => region.Role == "axis-y-label").Select(region => double.Parse(region.Label!.Substring(region.Label.LastIndexOf('(') + 1).TrimEnd(')'),
                System.Globalization.CultureInfo.InvariantCulture)).OrderBy(value => value).ToArray();
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void MinorLinesKeepVisibleInkAndDefaultBandsTintTheThemeGrid(ThemeMode mode) {
        var chart = new Chart().Size(640, 360).ShowHeader(false).Legend(false).Theme(VisualTheme.Graphite()).ThemeMode(mode)
            .Line("Measured", new[] { new ChartPoint(0, 12), new ChartPoint(10, 96) })
            .YAxis(axis => axis.TickStep(25).MinorTickCount(1).Grid(grid => grid.ShowBands()));
        var nodes = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.Nodes;
        var major = nodes.OfType<VisualSceneLine>().First(node => node.Role == "grid-y").Stroke!.Value;
        var minor = nodes.OfType<VisualSceneLine>().First(node => node.Role == "grid-y-minor").Stroke!.Value;
        var band = nodes.OfType<VisualSceneRectangle>().First(node => node.Role == "grid-y-band").Fill!.Value;
        Assert.Equal((major.R, major.G, major.B), (band.R, band.G, band.B));
        Assert.Equal((major.R, major.G, major.B), (minor.R, minor.G, minor.B));
        // The pale light grid keeps a visible floor above half its alpha; the darker grid keeps exactly half.
        if (mode == ThemeMode.Dark) Assert.InRange(minor.A, major.A / 2 - 1, major.A / 2 + 1);
        else Assert.InRange(minor.A, major.A / 2 + 20, major.A * .8 + 1);
    }

    [Fact]
    public void AxisGridStepMinorLinesAndBandsPaintTheSameGeometryInSvgAndNativePng() {
        var band = ChartColor.FromHex("#2F7D5B");
        var line = ChartColor.FromHex("#B04A3A");
        var chart = new Chart().Size(640, 360).ShowHeader(false).Legend(false)
            .Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Light)
            .Line("Measured", new[] { new ChartPoint(0, 12), new ChartPoint(10, 96) })
            .YAxis(axis => axis.TickStep(25).MinorTickCount(4)
                .Grid(grid => grid.Color(line).StrokeWidth(1.5).Dash(4, 3).BandOpacity(.2).BandColor(band).ShowBands()));
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var majors = prepared.Scene.Nodes.OfType<VisualSceneLine>().Where(node => node.Role == "grid-y").ToArray();
        var captions = prepared.Regions.Where(region => region.Role == "axis-y-label").Select(region => region.Label).ToArray();
        // The automatic value domain extends to the next multiple of the step: 0…100 in steps of 25.
        Assert.Equal(new[] { "0 (0)", "25 (25)", "50 (50)", "75 (75)", "100 (100)" }, captions);
        Assert.Equal(5, majors.Length);
        Assert.All(majors, node => { Assert.Equal(1.5, node.StrokeWidth); Assert.Equal(new double[] { 4, 3 }, node.Dash!); });
        Assert.Equal(16, prepared.Scene.Nodes.OfType<VisualSceneLine>().Count(node => node.Role == "grid-y-minor"));
        var bands = prepared.Scene.Nodes.OfType<VisualSceneRectangle>().Where(node => node.Role == "grid-y-band").ToArray();
        Assert.Equal(2, bands.Length);

        var svg = XDocument.Parse(prepared.ToSvg()).Descendants().ToArray();
        int Count(string role) => svg.Count(node => (string?)node.Attribute("data-cfx-role") == role);
        Assert.Equal((5, 16, 2), (Count("grid-y"), Count("grid-y-minor"), Count("grid-y-band")));
        Assert.All(svg.Where(node => (string?)node.Attribute("data-cfx-role") == "grid-y"),
            node => Assert.Equal("4 3", (string?)node.Attribute("stroke-dasharray")));

        // Each band paints native pixels inside its own rectangle.
        var image = prepared.ToRgbaImage(new VisualRenderOptions(supersampling: 1));
        var without = VisualSceneRasterRenderer.Render(new VisualScene(prepared.Scene.Size,
            prepared.Scene.Nodes.Where(node => node.Role != "grid-y-band").ToArray(), prepared.Scene.Diagnostics, prepared.Scene.Regions), supersampling: 1);
        foreach (var rectangle in bands) {
            var x = (int)(rectangle.Bounds.Left + rectangle.Bounds.Width / 3);
            var y = (int)(rectangle.Bounds.Top + rectangle.Bounds.Height / 3);
            var offset = (y * image.Width + x) * 4;
            Assert.True(Enumerable.Range(0, 3).Any(channel => image.Pixels[offset + channel] != without.Pixels[offset + channel]),
                "A grid band must paint in native raster output at its prepared position.");
        }
    }
}
