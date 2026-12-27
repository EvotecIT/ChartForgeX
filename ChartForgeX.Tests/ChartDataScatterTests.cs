using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.ChartDataFixtures;
using static ChartForgeX.Tests.ChartDataFormTests;

namespace ChartForgeX.Tests;

/// <summary>Scatters written as their data for the browser renderer: their axes are the native ones, what each point carries, and which charts are refused.</summary>
public sealed class ChartDataScatterTests {
    /// <summary>A scatter of latency by payload size in two series, with two decimals across and one up.</summary>
    internal static Chart Latency(int points, double scale = 1) {
        var random = new Random(7);
        var chart = Chart.Create().Title("Latency by payload").Size(720, 380);
        for (var series = 0; series < 2; series++) {
            var slope = 2 + series;
            chart.AddScatter(series == 0 ? "Warsaw" : "Berlin", Enumerable.Range(0, points / 2).Select(_ => {
                var x = Math.Round(random.NextDouble() * 64, 2);
                return new ChartPoint(x * scale, Math.Round(20 + x * slope + random.NextDouble() * 60, 1) * scale);
            }));
        }
        chart.Options.XAxis.Title = "Payload (MB)";
        chart.Options.YAxis.Title = "Response";
        chart.Options.ValueUnit = "ms";
        return chart;
    }

    private static readonly HtmlWidthSetOptions Zoom = new() { Hover = true, RangeNavigation = true, RangeGroup = "servers" };

    private static JsonElement Block(Chart chart, HtmlWidthSetOptions? options = null) {
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, options ?? Zoom, "chart", out var html));
        Assert.Contains("data-cfx-data-chart=\"scatter\"", html, StringComparison.Ordinal);
        return JsonDocument.Parse(ChartDataBlockTests.Block(html)).RootElement;
    }

    private static string[] Texts(JsonElement root, JsonElement list) =>
        Expand(list).Select(reference => reference is >= 0 ? root.GetProperty("t")[(int)reference].GetString()! : "-").ToArray();

    [Fact]
    public void TheAxesAreThoseOfTheWholeNativeChart() {
        var random = new Random(11);
        var shapes = new Dictionary<string, Func<int, ChartPoint>> {
            ["whole"] = index => new(index, random.Next(0, 9)), ["decimal"] = index => new(random.NextDouble() * 9.7, random.NextDouble() * 431),
            ["constant"] = _ => new(4.5, 12), ["negative"] = _ => new(-random.NextDouble() * 80, -5 - random.NextDouble()),
            ["far"] = _ => new(1e6 + random.NextDouble() * 40, 5e8 * random.NextDouble()), ["tiny"] = _ => new(random.NextDouble() * 1e-5, random.NextDouble() * 1e-3),
            ["one decimal"] = index => new(index == 70 ? 3.5 : index % 20, index == 41 ? 2.5 : index % 6), ["counts"] = index => new(index % 30, 10_000 + index * 37)
        };
        foreach (var (name, shape) in shapes) foreach (var count in new[] { 1, 2, 150 }) foreach (var variant in Enumerable.Range(0, 6)) {
            var chart = Chart.Create().Title("T").Size(variant == 5 ? 420 : 800, variant == 5 ? 300 : 420);
            for (var series = 0; series < 2; series++) chart.AddScatter("S" + series, Enumerable.Range(0, count).Select(shape).ToArray());
            if (variant == 1) chart.Series[0].MarkerRadius = 12;
            if (variant == 2) { chart.Options.XAxis.Min = -100; chart.Options.YAxis.Max = 6e8; }
            if (variant == 3) chart.AddHorizontalLine(-40, "Floor");
            if (variant == 4) { chart.Options.XAxis.TickCount = 4; chart.Options.YAxis.ValueFormat = ChartValueFormat.Number("0.0 'ms'"); }
            var scatter = ChartDataBlock.Scatter(chart);
            Assert.True(scatter != null, name + " " + count + " " + variant);
            var native = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.DataProjection!;
            foreach (var (ours, theirs) in new[] { (scatter!.X, native.X), (scatter.Y, native.Y!) }) {
                Assert.True((ours.Minimum, ours.Maximum) == (theirs.Minimum, theirs.Maximum), name + " " + count + " " + variant + ": " + ours.Minimum + " to " + ours.Maximum + " for " + theirs.Minimum + " to " + theirs.Maximum);
                Assert.Equal(theirs.DisplayTicks.Select(tick => (tick.Value, tick.Text)), ours.DisplayTicks.Select(tick => (tick.Value, tick.Text)));
            }
        }
    }

    [Fact]
    public void AScatterCarriesItsAxesRadiiAndPackedDecimals() {
        var chart = Latency(2000);
        chart.Series[1].MarkerRadius = 6;
        var root = Block(chart);
        var drawing = root.GetProperty("d");
        Assert.Equal((2, "series", 1000), (root.GetProperty("v").GetInt32(), root.GetProperty("k").GetString(), root.GetProperty("s")[0].GetProperty("y").ValueKind == JsonValueKind.String ? 1000 : 0));
        Assert.Equal(("Payload (MB)", "Response"), (drawing.GetProperty("xn").GetString(), drawing.GetProperty("yn").GetString()));
        Assert.Equal(6, drawing.GetProperty("r")[1].GetDouble());
        Assert.Equal(4, drawing.GetProperty("ink").GetArrayLength());
        Assert.Equal(2, root.GetProperty("xs")[0].GetProperty("e").GetInt32());
        // The points come back in order of x, exactly as they were given.
        for (var index = 0; index < 2; index++) {
            var (vector, series) = (root.GetProperty("xs")[index], root.GetProperty("s")[index]);
            var x = vector.GetProperty("s").GetInt64();
            var xs = new[] { x }.Concat(Expand(vector.GetProperty("d")).Select(step => x += step!.Value)).Select(value => value / 100d);
            var points = chart.Series[index].Points.OrderBy(point => point.X).ToArray();
            Assert.Equal(points.Select(point => (point.X, point.Y)), xs.Zip(Expand(series.GetProperty("y")), (at, value) => (at, value!.Value / 10d)));
        }
        // A scatter has an area of its own: it takes no part in a group of periods.
        Assert.False(drawing.GetProperty("range").TryGetProperty("group", out _));
        Assert.False(Block(chart, new HtmlWidthSetOptions()).GetProperty("d").TryGetProperty("range", out _));
        Assert.False(drawing.TryGetProperty("nolegend", out _));
        Assert.True(Block(Chart.Create().AddScatter("Alone", ChartPoints.FromValues(1, 2))).GetProperty("d").TryGetProperty("nolegend", out _));
    }

    [Fact]
    public void LabelsTooltipsAndIdentitiesFollowTheirPoints() {
        var calls = 0;
        var chart = Chart.Create().AddScatter("Servers", new[] { new ChartPoint(30, 5), new ChartPoint(10, 7), new ChartPoint(20, 6) });
        var series = chart.Series[0];
        series.PointLabel(0, "db-3").PointLabel(1, "db-1");
        series.TooltipFormatter = context => { calls++; return context.Index == 2 ? null : "Server " + context.Index; };
        foreach (var index in new[] { 0, 1, 2 }) series.ObservationId(index, new ChartObservationId("host-" + index));
        var root = Block(chart);
        Assert.Equal(3, calls);
        var written = root.GetProperty("s")[0];
        Assert.Equal(new[] { "db-1", "-", "db-3" }, Texts(root, written.GetProperty("l")));
        Assert.Equal(new[] { "Server 1", "-", "Server 0" }, Texts(root, written.GetProperty("tt")));
        Assert.Equal(new[] { "host-1", "host-2", "host-0" }, written.GetProperty("id").EnumerateArray().Select(id => id.GetString()));
        Assert.True(HtmlChartRenderer.CanRenderData(chart));
        // An empty tooltip suppresses that of one point, which the browser can't.
        series.TooltipFormatter = context => context.Index == 2 ? string.Empty : null;
        Assert.False(HtmlChartRenderer.CanRenderData(chart));
    }

    [Theory]
    [InlineData("plain", true, "[\"\",\"\",0,0,1,\".\",\",\"]")]
    [InlineData("unit", true, "[\"\",\" ms\",1]")]
    [InlineData("percent", true, "[\"\",\"%\",0,2]")]
    [InlineData("words", false, null)]
    [InlineData("named", false, null)]
    public void AnAxisZoomsWhenItsCaptionsFollowARule(string kind, bool zooms, string? rule) {
        var chart = Chart.Create().AddScatter("Load", Enumerable.Range(0, 40).Select(index => new ChartPoint(index, index / 41d)).ToArray());
        var axis = chart.Options.YAxis;
        if (kind == "unit") axis.ValueFormat = ChartValueFormat.Number("0.0 'ms'");
        if (kind == "percent") axis.ValueFormat = ChartValueFormat.Number("0%");
        if (kind == "words") axis.LabelFormatter = value => value > .5 ? "busy" : "idle " + value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        if (kind == "named") axis.Labels.Add(new ChartAxisLabel(.5, "Half"));
        var drawing = Block(chart).GetProperty("d");
        Assert.Equal(zooms, drawing.TryGetProperty("range", out _));
        Assert.Equal(rule, drawing.TryGetProperty("yf", out var written) ? written.GetRawText() : null);
    }

    [Fact]
    public void ScattersTheBrowserWouldDrawDifferentlyStayWithTheWidthSet() {
        static Chart Points(Action<Chart>? change = null) {
            var chart = Chart.Create().AddScatter("Load", new[] { new ChartPoint(1, 2), new ChartPoint(2.5, 3), new ChartPoint(4, 1) });
            change?.Invoke(chart);
            return chart;
        }
        static Chart Series(Action<ChartSeries> change) => Points(chart => change(chart.Series[0]));
        static Chart Instants(Action<ChartAxis>? change = null, double offset = 60_000) {
            var chart = Chart.Create().AddScatter("Load", Enumerable.Range(0, 5).Select(index => new ChartPoint(46000 + index * offset / 86400000d, index)).ToArray());
            chart.Options.XAxis.TimeScale();
            change?.Invoke(chart.Options.XAxis);
            return chart;
        }
        var refused = new Dictionary<string, Chart> {
            ["a line beside the points"] = Points(chart => chart.AddLine("Trend", ChartPoints.FromValues(1, 2, 3))),
            ["marker shape"] = Series(series => series.Markers.Shape = ChartMarkerShape.Diamond),
            ["marker outline"] = Series(series => series.Markers.Stroke = ChartColor.FromHex("#e03131")),
            ["marker fill"] = Series(series => series.Markers.Fill = ChartColor.FromHex("#e03131")),
            ["hidden markers"] = Series(series => series.MarkerRadius = 0),
            ["marker radius"] = Series(series => series.MarkerRadius = 101),
            ["one point's colour"] = Series(series => series.PointColor(1, ChartColor.FromHex("#e03131"))),
            ["one point's pattern"] = Series(series => series.PointFillPattern(1, ChartFillPattern.DiagonalForward)),
            ["pattern"] = Series(series => series.FillPattern = ChartFillPattern.DiagonalForward),
            ["mark options"] = Series(series => series.MarkOptions = new ChartMarkOptions(href: "/details")),
            ["semantic role"] = Series(series => series.SemanticRole = "outlier"),
            ["state"] = Series(series => series.StateRole = ChartSeriesState.Danger),
            ["data labels"] = Series(series => series.ShowDataLabels = true),
            ["every chart label"] = Points(chart => chart.Options.DataLabels.Visible = true),
            ["secondary axis"] = Series(series => series.ValueAxis = ChartAxisSide.Secondary),
            ["long tooltip"] = Series(series => series.TooltipFormatter = _ => new string('x', 1801)),
            ["logarithmic"] = Points(chart => chart.Options.XAxis.LogarithmicScale()),
            ["reversed"] = Points(chart => chart.Options.YAxis.Reversed = true),
            ["named positions"] = Points(chart => chart.XLabels("A", "B", "C")),
            ["hidden axis"] = Points(chart => chart.Options.YAxis.Visible = false),
            ["no axes"] = Points(chart => chart.Options.ShowAxes = false),
            ["no grid"] = Points(chart => chart.Options.ShowGrid = false),
            ["grid style"] = Points(chart => chart.Options.XAxis.Grid = new ChartAxisGridStyle()),
            ["crossing"] = Points(chart => chart.Options.YAxis.CrossAt = 2),
            ["slanted captions"] = Points(chart => chart.Options.XAxis.LabelAngle = 45),
            ["subtitle"] = Points(chart => chart.Subtitle("Last week")),
            ["vertical line"] = Points(chart => chart.AddVerticalLine(2, "Now")),
            ["legend per point"] = Points(chart => chart.Options.Legend.ShowPoints = true),
            ["ordinal time"] = Instants(axis => axis.TimeSpacing = ChartTimeSpacing.Ordinal),
            ["written instants"] = Instants(axis => axis.ValueFormat = ChartValueFormat.Number("0")),
            ["counted instants"] = Instants(axis => axis.TickCount = 3),
            ["tick spacing"] = Points(chart => chart.Options.YAxis.TickSpacing(80, null)),
            ["caption density"] = Points(chart => chart.Options.XAxis.LabelDensity = ChartLabelDensity.Relaxed),
            ["part of a millisecond"] = Instants(offset: .5),
            ["no points"] = Chart.Create().AddScatter("Load", Array.Empty<ChartPoint>()),
            ["33 series"] = Enumerable.Range(0, 33).Aggregate(Chart.Create(), (chart, index) => chart.AddScatter("S" + index, ChartPoints.FromValues(index, 2)))
        };
        foreach (var (name, chart) in refused) Assert.False(HtmlChartRenderer.CanRenderData(chart), name);
        foreach (var chart in new[] { Points(), Instants(), Series(series => series.MarkerRadius = 9), Series(series => series.Color = ChartColor.FromHex("#e03131")),
                     Points(chart => { chart.Options.XAxis.Min = 2; chart.Options.YAxis.Max = 2; }), Points(chart => chart.AddHorizontalBand(1, 2, "Usual")) })
            Assert.True(HtmlChartRenderer.CanRenderData(chart));
    }

    [Fact]
    public void AScatterTakesAQuarterOfAMillionPointsASeriesAndAMillionInAll() {
        static ChartPoint[] Many(int count) => Enumerable.Range(0, count).Select(index => new ChartPoint(index * 7919L % 100_003 / 100d, index % 977)).ToArray();
        Assert.True(HtmlChartRenderer.CanRenderData(Chart.Create().AddScatter("Load", Many(250_000))));
        Assert.False(HtmlChartRenderer.CanRenderData(Chart.Create().AddScatter("Load", Many(250_001))));
        var most = Chart.Create();
        for (var index = 0; index < 4; index++) most.AddScatter("S" + index, Many(250_000));
        Assert.True(HtmlChartRenderer.CanRenderData(most));
        Assert.False(HtmlChartRenderer.CanRenderData(most.AddScatter("One more", Many(1))));
        Assert.True(new HtmlChartRenderer().TryRenderData(Latency(100_000), Zoom, "chart", out var html));
        Assert.True(html.Length < 400_000, html.Length + " characters for 100,000 points.");
        // Values such as bytes have a rule too, so they don't write a text for every point.
        var bytes = Chart.Create().AddScatter("Bytes", Enumerable.Range(0, 5000).Select(index => new ChartPoint(index, 4_000_000_000 + index * 7_919_113d)).ToArray());
        Assert.True(new HtmlChartRenderer().TryRenderData(bytes, Zoom, "chart", out html));
        Assert.True(html.Length < 90_000, html.Length + " characters for 5,000 points.");
        // A row limit never writes part of a chart.
        Assert.False(new HtmlChartRenderer().TryRenderData(Latency(100), new HtmlWidthSetOptions { MaxRows = 40 }, "chart", out _));
    }

    [Fact]
    public void CoordinatesTooFarApartForTheBrowserAreListed() {
        double[] X(params double[] x) => Block(Chart.Create().AddScatter("Load", x.Select(value => new ChartPoint(value, 1)))).GetProperty("xs")[0] is var vector && vector.TryGetProperty("a", out var listed)
            ? listed.EnumerateArray().Select(value => value.GetDouble()).ToArray() : Array.Empty<double>();
        Assert.Equal(new[] { -800000000000000.1, 800000000000000, 800000000000000.1 }, X(-800000000000000.1, 800000000000000, 800000000000000.1));
        Assert.Empty(X(1.5, 2.5, 4.1));
    }

    [Fact]
    public void AuthoredEndsAreMarked() {
        var chart = Latency(40);
        Assert.False(Block(chart).GetProperty("d").TryGetProperty("fix", out _));
        chart.Options.YAxis.Max = 100;
        Assert.Equal(new[] { 0, 0, 0, 1 }, Block(chart).GetProperty("d").GetProperty("fix").EnumerateArray().Select(value => value.GetInt32()));
    }

    [Fact]
    public void PointsAreRowsByTheirXAndTextsKeepWhatTellsThemApart() {
        var table = Chart.Create().AddScatter("A", new[] { new ChartPoint(12_345.678, .00012), new ChartPoint(1, .00034), new ChartPoint(1, .0001) })
            .AddScatter("B", new[] { new ChartPoint(1, .00021) }).ToDataTable();
        Assert.Equal((ChartDataTableKind.Series, 3), (table.Kind, table.TotalCount));
        Assert.Equal(new[] { "1", "1", "12,345.678" }, table.Rows.Select(row => row.Text));
        Assert.Equal(new[] { "0.00034", "0.0001", "0.00012" }, table.Rows.Select(row => row.Cells[0].Text));
        Assert.Equal(new[] { "0.00021", "", "" }, table.Rows.Select(row => row.Cells[1].Text ?? string.Empty));
        // Beside a line, whose rows are categories, points still have no rows of their own.
        Assert.Equal("Dots", Assert.Single(Chart.Create().AddLine("Line", ChartPoints.FromValues(1, 2)).AddScatter("Dots", ChartPoints.FromValues(1, 2)).ToDataTable().Unsupported).Name);
    }
}
