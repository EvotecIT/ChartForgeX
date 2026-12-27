using System.Text.Json;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Xunit;
using Xunit.Abstractions;
using static ChartForgeX.Tests.ChartDataFixtures;

namespace ChartForgeX.Tests;

/// <summary>Charts written as their data for the browser renderer: which charts qualify, and what the block tells the renderer.</summary>
public sealed class ChartDataFormTests {
    private readonly ITestOutputHelper _output;
    public ChartDataFormTests(ITestOutputHelper output) => _output = output;

    internal static readonly ChartStateCategory[] States = {
        new("up", "Up", ChartColor.FromHex("#2f9e44")),
        new("degraded", "Degraded", ChartColor.FromHex("#f08c00"), ChartStatePattern.Hatched),
        new("down", "Down", ChartColor.FromHex("#e03131"), ChartStatePattern.CrossHatched),
        new("maintenance", "Maintenance", ChartColor.FromHex("#868e96"), ChartStatePattern.Outlined, ChartStateEmphasis.Quiet)
    };

    /// <summary>A service heatmap shaped like a monitoring report's: rows of targets in sites, one cell a day, each with a tooltip and a link.</summary>
    internal static Chart Heatmap(int rows, int days, string? name = null) {
        var chart = Chart.Create().Size(1100, Math.Min(2400, rows * 12 + 120)).StateCategories(States)
            .XLabels(Enumerable.Range(0, days).Select(day => Start.AddDays(day - days).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        for (var row = 0; row < rows; row++) {
            var cells = Enumerable.Range(0, days).Select(day => (row * 7 + day * 3) % 41 == 0 ? (ChartHeatmapCell?)null
                : new ChartHeatmapCell(States[(row + day) % 13 == 0 ? 2 : (row + day) % 7 == 0 ? 1 : day % 17 == 0 ? 3 : 0].Key,
                    tooltip: "Availability " + (100 - (row + day) % 5) + "%", href: "#target-" + row));
            chart.AddHeatmapCategoryRow(name ?? "dc" + row.ToString("000", System.Globalization.CultureInfo.InvariantCulture), cells, "Site " + row / 50);
        }
        return chart;
    }

    private static JsonElement Block(string html) => JsonDocument.Parse(ChartDataBlockTests.Block(html)).RootElement;

    private static string Data(Chart chart, string? nonce = null) {
        Assert.True(new HtmlChartRenderer { Nonce = nonce }.TryRenderData(chart, new HtmlWidthSetOptions(), "chart", out var html));
        return html;
    }

    [Fact]
    public void AHeatmapCarriesItsColumnsStatesAndEveryCellWithItsTooltipAndLink() {
        var chart = Heatmap(60, 30);
        var html = Data(chart);
        Assert.Single(Regex.Matches(html, "<div class=\"" + HtmlChartRenderer.DataChartClass + "\" data-cfx-data-chart=\"heatmap\""));
        Assert.DoesNotContain("<svg", html, StringComparison.Ordinal);
        var root = Block(html);
        var texts = root.GetProperty("t").EnumerateArray().Select(text => text.GetString()).ToArray();
        var drawing = root.GetProperty("d");
        Assert.Equal(("heatmap", (double)chart.Options.Size.Height), (drawing.GetProperty("type").GetString(), drawing.GetProperty("h").GetDouble()));
        Assert.False(root.TryGetProperty("u", out _), "Heatmap rows aren't listed again as series without a table.");
        var states = drawing.GetProperty("states").EnumerateArray().Select(state => (state[0].GetString()!, state[2].GetString()!.ToLowerInvariant(), state[4].GetInt32())).ToArray();
        Assert.Equal(new[] { ("up", "#2f9e44", 0), ("degraded", "#f08c00", 1), ("down", "#e03131", 2), ("maintenance", "#868e96", 3) }, states);
        Assert.Equal(4, drawing.GetProperty("legend").GetInt32());
        var columns = Expand(drawing.GetProperty("cols")).Select(reference => texts[(int)reference!]).ToArray();
        Assert.Equal(30, columns.Length);
        Assert.Equal(Start.AddDays(-30).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture), columns[0]);
        var rows = drawing.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(60, rows.Length);
        for (var row = 0; row < rows.Length; row++) {
            var series = chart.Series[row];
            Assert.Equal(series.Name, rows[row].GetProperty("n").GetString());
            Assert.Equal(series.LaneGroup, texts[rows[row].GetProperty("g").GetInt32()]);
            var states_ = Expand(rows[row].GetProperty("k"));
            var tooltips = Expand(rows[row].GetProperty("tt"));
            var links = Expand(rows[row].GetProperty("hr"));
            for (var day = 0; day < 30; day++) {
                var cell = series.HeatmapCells[day];
                Assert.Equal(cell.HasValue ? Array.FindIndex(States, state => state.Key == cell.Value.State) : null, states_[day]);
                Assert.Equal(cell?.Tooltip, tooltips[day] is >= 0 ? texts[(int)tooltips[day]!] : null);
                Assert.Equal(cell?.Href, links[day] is >= 0 ? texts[(int)links[day]!] : null);
            }
        }
    }

    [Theory]
    [InlineData("line")]
    [InlineData("area")]
    [InlineData("column")]
    [InlineData("stacked")]
    [InlineData("bar")]
    [InlineData("stacked-area")]
    public void SeriesChartsOfOneKindAreDrawnFromTheirRows(string type) {
        // Lines and areas may have gaps; bars can't.
        var values = type is "line" or "area" or "stacked-area" ? new double?[] { 4, null, 7 } : new double?[] { 4, 1, 7 };
        var chart = Chart.Create().Title("Orders").XLabels("North", "South", "West");
        foreach (var name in new[] { "Open", "Closed" }) {
            var points = ChartPoints.FromXY(new[] { 1d, 2, 3 }, values);
            _ = type switch {
                "line" => chart.AddLine(name, points),
                "area" => chart.AddArea(name, points),
                "stacked-area" => chart.AddStackedArea(name, points),
                "bar" => chart.AddHorizontalBar(name, points),
                _ => chart.AddBar(name, points)
            };
            if (type == "stacked") chart.Series[chart.Series.Count - 1].StackGroup = "orders";
        }
        Assert.True(HtmlChartRenderer.CanRenderData(chart));
        var root = Block(Data(chart));
        var drawing = root.GetProperty("d");
        Assert.Equal((type, "Orders"), (drawing.GetProperty("type").GetString(), drawing.GetProperty("title").GetString()));
        Assert.Equal("series", root.GetProperty("k").GetString());
        Assert.Equal(new[] { "Open", "Closed" }, root.GetProperty("s").EnumerateArray().Select(series => series.GetProperty("name").GetString()));
        Assert.False(drawing.TryGetProperty("step", out _));
    }

    // Step lines and areas, and lines, areas and stacked areas that step, are drawn with the position every series steps at.
    [Theory]
    [InlineData(ChartSeriesKind.StepLine, null, "line", "end")]
    [InlineData(ChartSeriesKind.StepArea, null, "area", "end")]
    [InlineData(ChartSeriesKind.Line, ChartStepPosition.Start, "line", "start")]
    [InlineData(ChartSeriesKind.Area, ChartStepPosition.Middle, "area", "middle")]
    [InlineData(ChartSeriesKind.StackedArea, ChartStepPosition.End, "stacked-area", "end")]
    public void SteppedSeriesCarryWhereTheyStep(ChartSeriesKind kind, ChartStepPosition? position, string type, string step) {
        var chart = Chart.Create().XLabels("North", "South", "West");
        foreach (var name in new[] { "Open", "Closed" }) {
            var points = ChartPoints.FromValues(4, 1, 7);
            _ = kind switch {
                ChartSeriesKind.StepLine => chart.AddStepLine(name, points),
                ChartSeriesKind.StepArea => chart.AddStepArea(name, points),
                ChartSeriesKind.Line => chart.AddLine(name, points),
                ChartSeriesKind.Area => chart.AddArea(name, points),
                _ => chart.AddStackedArea(name, points)
            };
            if (position is { } at) {
                chart.Series[chart.Series.Count - 1].Interpolation = ChartInterpolation.Step;
                chart.Series[chart.Series.Count - 1].StepPosition = at;
            }
        }
        Assert.True(HtmlChartRenderer.CanRenderData(chart));
        var drawing = Block(Data(chart)).GetProperty("d");
        Assert.Equal((type, step), (drawing.GetProperty("type").GetString(), drawing.GetProperty("step").GetString()));
    }

    // The data form draws each series as the native renderer does, with the theme's defaults for its kind: a theme curve the
    // browser can't draw keeps the width set, a theme step draws stepped, and an authored setting wins over the theme. Series from
    // the factories and from Chart.AddLine take the theme's curve alike.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeDefaultsForASeriesKindDecideHowItIsDrawn(bool helper) {
        Chart Lines(Action<VisualSeriesDefaults> defaults, ChartInterpolation? authored = null) {
            var chart = Chart.Create().XLabels("A", "B", "C");
            if (helper) chart.AddLine("Count", ChartPoints.FromValues(1, 2, 3)).AddLine("Total", ChartPoints.FromValues(2, 3, 1));
            else chart.AddSeries(ChartSeries.CreateLine(new ChartSeriesId("count"), "Count", ChartPoints.FromValues(1, 2, 3)))
                .AddSeries(ChartSeries.CreateLine(new ChartSeriesId("total"), "Total", ChartPoints.FromValues(2, 3, 1)));
            chart.Options.Theme = new VisualThemeBuilder().Series(ChartSeriesKind.Line, defaults).Build();
            if (authored is { } interpolation) foreach (var series in chart.Series) series.Interpolation = interpolation;
            return chart;
        }
        Assert.False(HtmlChartRenderer.CanRenderData(Lines(line => line.Interpolation = ChartInterpolation.Smooth)));
        Assert.False(new HtmlChartRenderer().TryRenderData(Lines(line => line.Interpolation = ChartInterpolation.Smooth), new HtmlWidthSetOptions(), "chart", out var html));
        Assert.Equal(string.Empty, html);
        Assert.False(HtmlChartRenderer.CanRenderData(Lines(line => line.Dash = new[] { 6d, 4d })));
        Assert.Equal("end", Block(Data(Lines(line => line.Interpolation = ChartInterpolation.Step))).GetProperty("d").GetProperty("step").GetString());
        var authored = Block(Data(Lines(line => line.Interpolation = ChartInterpolation.Smooth, ChartInterpolation.Linear))).GetProperty("d");
        Assert.False(authored.TryGetProperty("step", out _));
    }

    [Fact]
    // A host that draws the chart another way still offers its table: the block on its own is the width set's block.
    public void TheDataBlockOnItsOwnIsTheWidthSetsBlock() {
        static string Block(string html) => Regex.Match(html, "<script type=\"application/json\" data-cfx-chart-data>(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        var chart = Lines(2, 30);
        var alone = new HtmlChartRenderer().RenderDataBlock(chart, 10);
        Assert.StartsWith("<div class=\"" + HtmlChartRenderer.DataBlockClass + "\" hidden>", alone);
        Assert.Equal(Block(new HtmlChartRenderer().RenderWidths(chart, new HtmlWidthSetOptions { IncludeData = true, MaxRows = 10 }, "chart")), Block(alone));
        Assert.NotEmpty(Block(alone));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlChartRenderer().RenderDataBlock(chart, -1));
    }

    [Fact]
    public void ChartsTheRendererCannotDrawStayWithTheWidthSet() {
        var uneven = Chart.Create().AddLine("Uneven", ChartPoints.FromXY(new[] { 1d, 2, 5 }, new double?[] { 1, 2, 3 }));
        var mixed = Chart.Create().XLabels("A", "B").AddLine("Line", ChartPoints.FromValues(1, 2)).AddBar("Bar", ChartPoints.FromValues(2, 3));
        var columnsOverTime = Chart.Create().AddBar("Hourly", new[] { new ChartPoint(Start, 1), new ChartPoint(Start.AddHours(1), 2) });
        columnsOverTime.Options.XAxis.TimeScale();
        foreach (var chart in new[] { Chart.Create().AddPie("Share", ChartPoints.FromValues(1, 2)), uneven, mixed, columnsOverTime,
                     Chart.Create().AddHeatmapRow("Numeric", new double[] { 1, 2, 3 }) }) {
            Assert.False(HtmlChartRenderer.CanRenderData(chart));
            Assert.False(new HtmlChartRenderer().TryRenderData(chart, new HtmlWidthSetOptions(), "chart", out var html));
            Assert.Equal(string.Empty, html);
        }
        Assert.True(HtmlChartRenderer.CanRenderData(Lines(2, 30)));
    }

    // The browser places values on a linear axis from zero and draws through every sample, and takes a bounded heatmap.
    [Fact]
    public void ChartsTheBrowserWouldDrawDifferentlyStayWithTheWidthSet() {
        var logarithmic = Lines(1, 30);
        logarithmic.Options.YAxis.LogarithmicScale();
        var bounded = Lines(1, 30);
        bounded.Options.YAxis.Max = 1000;
        var broken = Chart.Create().XLabels("A", "B", "C").AddLine("Broken", new[] { new ChartPoint(1, 1), new ChartPoint(2, 2, true), new ChartPoint(3, 3) });
        var manyStates = Chart.Create().XLabels(Enumerable.Range(0, 65).Select(day => "D" + day).ToArray())
            .StateCategories(Enumerable.Range(0, 65).Select(state => new ChartStateCategory("s" + state, "State " + state, ChartColor.FromHex("#2f9e44"))).ToArray());
        manyStates.AddHeatmapCategoryRow("dc0", Enumerable.Range(0, 65).Select(state => (ChartHeatmapCell?)new ChartHeatmapCell("s" + state)));
        var skipped = Chart.Create().XLabels("A", "B", "C").AddLine("Every row", ChartPoints.FromValues(1, 2, 3))
            .AddLine("Skips B", ChartPoints.FromXY(new[] { 1d, 3 }, new double?[] { 1, 3 }));
        var belowZero = Chart.Create().XLabels("A", "B").AddLine("Offset", ChartPoints.FromValues(-10, 10));
        belowZero.Options.YAxis.Min = 0;
        var coloured = Chart.Create().XLabels("A", "B").AddBar("Orders", ChartPoints.FromValues(1, 2));
        coloured.Series[0].PointColor(1, ChartColor.FromHex("#e03131"));
        var empty = Chart.Create().XLabels("Mon", "Tue").AddHeatmapCategoryRow("dc0", new ChartHeatmapCell?[] { null, null });
        var linked = Heatmap(2, 3);
        linked.Series[0].UpdateHeatmapCell(0, new ChartHeatmapCell(States[0].Key).WithMarkOptions(new ChartMarkOptions(href: "/details")));
        var normalized = Chart.Create().XLabels("A", "B").AddBar("Share", ChartPoints.FromValues(1, 2));
        normalized.Series[0].StackGroup = "share";
        normalized.Series[0].NormalizedTo = 100;
        var reversed = Chart.Create().XLabels("A", "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        reversed.Options.YAxis.Reversed = true;
        var steppedApart = Chart.Create().XLabels("A", "B").AddStepLine("Count", ChartPoints.FromValues(1, 2)).AddStepLine("Total", ChartPoints.FromValues(2, 3));
        steppedApart.Series[1].StepPosition = ChartStepPosition.Start;
        var stepAndStraight = Chart.Create().XLabels("A", "B").AddStepLine("Count", ChartPoints.FromValues(1, 2)).AddLine("Total", ChartPoints.FromValues(2, 3));
        var twoStacks = Chart.Create().XLabels("A", "B").AddStackedArea("Up", ChartPoints.FromValues(1, 2)).AddStackedArea("Down", ChartPoints.FromValues(2, 1));
        twoStacks.Series[1].StackGroup = "other";
        var alignedGap = Chart.Create().XLabels("A", "B", "C").AddStackedArea("Up", ChartPoints.FromXY(new[] { 1d, 2, 3 }, new double?[] { 1, null, 3 }))
            .AddStackedArea("Down", ChartPoints.FromValues(2, 1, 2));
        foreach (var series in alignedGap.Series) series.StackedAreaMissingData = ChartStackedAreaMissingDataPolicy.Zero;
        // Samples out of row order are joined in the series' order natively, and the browser moves instants between two milliseconds.
        var descending = Chart.Create().XLabels("A", "B").AddStepLine("Count", new[] { new ChartPoint(2, 10), new ChartPoint(1, 1) });
        var subMillisecond = Chart.Create().AddStackedArea("Load", new[] { new ChartPoint(46000d, 1), new ChartPoint(46000d + .5 / 86400000d, 2) });
        subMillisecond.Options.XAxis.TimeScale();
        var fractionalMilliseconds = Chart.Create().AddStepLine("Load", new[] { 0, 1.1, 2.7 }.Select(offset => new ChartPoint(46000d + offset / 86400000d, offset)).ToArray());
        fractionalMilliseconds.Options.XAxis.TimeScale();
        var sameInstant = Chart.Create().AddStepLine("Load", new[] { 0, .01, 1 }.Select(offset => new ChartPoint(46000d + offset / 86400000d, offset)).ToArray());
        sameInstant.Options.XAxis.TimeScale();
        var steppedBars = Chart.Create().XLabels("A", "B").AddBar("Count", ChartPoints.FromValues(1, 2));
        steppedBars.Series[0].Interpolation = ChartInterpolation.Step;
        var smooth = Chart.Create().XLabels("A", "B").AddArea("Count", ChartPoints.FromValues(1, 2));
        smooth.Series[0].Interpolation = ChartInterpolation.Smooth;
        var stackedAcross = Chart.Create().XLabels("A", "B").AddHorizontalBar("Up", ChartPoints.FromValues(1, 2)).AddHorizontalBar("Down", ChartPoints.FromValues(2, 1));
        stackedAcross.Options.Bars.Mode = ChartBarMode.Stacked;
        var longTooltip = Heatmap(2, 3);
        longTooltip.Series[0].UpdateHeatmapCell(0, new ChartHeatmapCell(States[0].Key, tooltip: new string('x', 2001)));
        var longName = Heatmap(2, 3, new string('n', 2001));
        var ordinal = Lines(1, 30);
        ordinal.Options.XAxis.TimeSpacing = ChartTimeSpacing.Ordinal;
        var dashed = Chart.Create().XLabels("A", "B", "C").AddLine("Count", ChartPoints.FromValues(1, 2, 3));
        dashed.Series[0].StrokeStyleFrom(2.5, new ChartStrokeStyle(dash: new[] { 6d, 5d }));
        var longTitle = Chart.Create().Title(new string('t', 2001)).XLabels("A", "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        longTitle.Accessibility.Name = "Summary";
        var longLabel = Chart.Create().XLabels(new string('x', 2001), "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        var logCategories = Chart.Create().AddLine("Count", ChartPoints.FromXY(new[] { 1d, 2, 3 }, new double?[] { 1, 2, 3 }));
        logCategories.Options.XAxis.Scale = ChartScaleKind.Logarithmic;
        var boundedCategories = Chart.Create().XLabels("A", "B", "C").AddLine("Count", ChartPoints.FromValues(1, 2, 3));
        boundedCategories.Options.XAxis.Max = 5;
        var controlLink = Heatmap(2, 3);
        controlLink.Series[0].UpdateHeatmapCell(0, new ChartHeatmapCell(States[0].Key, href: "\n/details"));
        foreach (var chart in new[] { logarithmic, bounded, broken, manyStates, Heatmap(251, 1000), skipped, belowZero, coloured, empty, linked,
                     normalized, reversed, steppedApart, stepAndStraight, twoStacks, alignedGap, descending, subMillisecond, fractionalMilliseconds, sameInstant, steppedBars, smooth, stackedAcross, longTooltip, longName, ordinal, dashed, longTitle, longLabel, controlLink, logCategories, boundedCategories })
            Assert.False(HtmlChartRenderer.CanRenderData(chart));
        // Nothing the native drawing shows beside the marks is left out.
        var beside = new Dictionary<string, Action<Chart>> {
            ["subtitle"] = chart => chart.Subtitle("Last week"), ["chart labels"] = chart => chart.Options.DataLabels.Visible = true,
            ["series labels"] = chart => chart.Series[0].ShowDataLabels = true, ["tooltips"] = chart => chart.Series[0].TooltipFormatter = _ => "Outage",
            ["no axes"] = chart => chart.Options.ShowAxes = false, ["no grid"] = chart => chart.Options.ShowGrid = false,
            ["hidden category axis"] = chart => chart.Options.XAxis.Visible = false, ["hidden value axis"] = chart => chart.Options.YAxis.Visible = false,
            ["sparkline"] = chart => chart.Options.IsSparkline = true, ["unnamed series"] = chart => chart.Series[0].ShowInLegend = false
        };
        foreach (var (name, change) in beside)
            foreach (var chart in new[] { Lines(2, 30), Chart.Create().XLabels("A", "B").AddBar("Up", ChartPoints.FromValues(1, 2)).AddBar("Down", ChartPoints.FromValues(2, 1)) }) {
                change(chart);
                Assert.False(HtmlChartRenderer.CanRenderData(chart), name);
            }
        var titled = Heatmap(2, 3).Subtitle("Last week");
        Assert.False(HtmlChartRenderer.CanRenderData(titled));
        // A missing value is a gap the data marks, and a zero minimum is fine while nothing is below it.
        var gap = Chart.Create().XLabels("A", "B", "C").AddLine("Gap", ChartPoints.FromXY(new[] { 1d, 2, 3 }, new double?[] { 1, null, 3 }));
        var fromZero = Chart.Create().XLabels("A", "B").AddLine("Count", ChartPoints.FromValues(1, 10));
        fromZero.Options.YAxis.Min = 0;
        Assert.True(HtmlChartRenderer.CanRenderData(gap));
        // A step line and a line that steps at the same position draw alike; an aligned stack with every value draws as stacked.
        var stepped = Chart.Create().XLabels("A", "B").AddStepLine("Count", ChartPoints.FromValues(1, 2)).AddLine("Total", ChartPoints.FromValues(2, 3));
        stepped.Series[1].Interpolation = ChartInterpolation.Step;
        var alignedFull = Chart.Create().XLabels("A", "B").AddStackedArea("Up", ChartPoints.FromValues(1, 2)).AddStackedArea("Down", ChartPoints.FromValues(2, 1));
        foreach (var series in alignedFull.Series) series.StackedAreaMissingData = ChartStackedAreaMissingDataPolicy.Gap;
        Assert.True(HtmlChartRenderer.CanRenderData(stepped));
        Assert.True(HtmlChartRenderer.CanRenderData(alignedFull));
        var millisecond = Chart.Create().AddStackedArea("Load", new[] { new ChartPoint(46000d, 1), new ChartPoint(46000d + 1 / 86400000d, 2) });
        millisecond.Options.XAxis.TimeScale();
        Assert.True(HtmlChartRenderer.CanRenderData(millisecond));
        Assert.True(HtmlChartRenderer.CanRenderData(fromZero));

        var lines = Lines(1, 30);
        Assert.False(new HtmlChartRenderer().TryRenderData(lines, new HtmlWidthSetOptions { MaxRows = 29 }, "chart", out _));
        Assert.True(new HtmlChartRenderer().TryRenderData(lines, new HtmlWidthSetOptions { MaxRows = 30 }, "chart", out _));
        Assert.True(HtmlChartRenderer.CanRenderData(Heatmap(250, 1000)));
        // Lines draw one shape per series, so they take more categories than columns, which draw each value.
        Assert.True(HtmlChartRenderer.CanRenderData(Lines(4, 250_000)));
        Assert.False(HtmlChartRenderer.CanRenderData(Lines(1, 250_001)));
        Assert.False(HtmlChartRenderer.CanRenderData(Lines(5, 200_001)));
        Assert.True(HtmlChartRenderer.CanRenderData(Chart.Create().AddBar("Load", ChartPoints.FromValues(new double[10_000]))));
        Assert.False(HtmlChartRenderer.CanRenderData(Chart.Create().AddBar("Load", ChartPoints.FromValues(new double[10_001]))));
        // Columns stacked by the chart-wide bar mode are drawn stacked, as the width set draws them.
        var stackedColumns = Chart.Create().XLabels("A", "B").AddBar("Up", ChartPoints.FromValues(1, 2)).AddBar("Down", ChartPoints.FromValues(2, 1));
        stackedColumns.Options.Bars.Mode = ChartBarMode.Stacked;
        Assert.Equal("stacked", Block(Data(stackedColumns)).GetProperty("d").GetProperty("type").GetString());
        var linkedHeatmap = Heatmap(2, 3);
        linkedHeatmap.Series[0].UpdateHeatmapCell(0, new ChartHeatmapCell(States[0].Key, href: "/details"));
        var label2000 = Chart.Create().XLabels(new string('x', 2000), "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        Assert.True(HtmlChartRenderer.CanRenderData(linkedHeatmap));
        Assert.True(HtmlChartRenderer.CanRenderData(label2000));
    }

    // The browser draws the value axis on clean steps (1, 2, 2.5 or 5 × 10ⁿ, whole numbers for counts) out to the next one beyond
    // the data, as the native drawing ends its axis, and labels them with the value axis's own format.
    [Theory]
    [InlineData("stacked", "-5 0 5 10")]
    [InlineData("count", "0 2 4 6 8")]
    [InlineData("fractional", "0 20 40 60 80 100")]
    [InlineData("bars", "0 500 1000 1500")]
    [InlineData("flat", "0 0.2 0.4 0.6 0.8 1")]
    [InlineData("eighths", "0 0.125 0.25 0.375 0.5 0.625 0.75 0.875 1")]
    [InlineData("tall", "0 20 40 60 80 100")]
    public void ValueTicksAreCleanStepsWithTheValueAxisFormat(string shape, string expected) {
        var chart = shape switch {
            "stacked" => Chart.Create().XLabels("A", "B").AddBar("Up", ChartPoints.FromValues(2, 3)).AddBar("Down", ChartPoints.FromValues(5, -4)),
            "count" => Chart.Create().XLabels("A", "B", "C").AddLine("Incidents", ChartPoints.FromValues(3, 7, 2)),
            "fractional" => Chart.Create().XLabels("A", "B", "C", "D").AddLine("Latency", ChartPoints.FromValues(12.4, 81.7, 40.2, 7.9)),
            "flat" => Chart.Create().XLabels("A", "B").AddLine("Idle", ChartPoints.FromValues(0, 0)),
            "eighths" => Chart.Create().XLabels("A", "B").AddLine("Share", ChartPoints.FromValues(0.3, 0.95)),
            // A tall chart starts from more ticks, as the native drawing does at the height the browser draws.
            "tall" => Chart.Create().Size(640, 600).XLabels("A", "B", "C", "D").AddLine("Latency", ChartPoints.FromValues(12.4, 81.7, 40.2, 7.9)),
            _ => Chart.Create().XLabels("A", "B").AddHorizontalBar("Size", ChartPoints.FromValues(1400, 230))
        };
        if (shape == "stacked") chart.Options.Bars.Mode = ChartBarMode.Stacked;
        if (shape == "eighths") chart.Options.YAxis.TickStep(0.125);
        (shape == "bars" ? chart.Options.XAxis : chart.Options.YAxis).LabelFormatter = value => value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ms";
        var root = Block(Data(chart));
        var texts = root.GetProperty("t").EnumerateArray().Select(text => text.GetString()).ToArray();
        var labels = Expand(root.GetProperty("d").GetProperty("vt")).Select(reference => texts[(int)reference!]).ToArray();
        var ticks = root.GetProperty("d").GetProperty("vv").EnumerateArray().Select(tick => tick.GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(expected, string.Join(" ", ticks));
        Assert.Equal(ticks.Select(tick => tick + " ms"), labels);
        if (shape != "tall") return;
        // At its own height the native drawing starts from the same count and shows the same ticks.
        var native = chart.Prepare(ChartForgeX.Rendering.VisualExportRequest.ForChart(chart).Context).Scene.Nodes.OfType<ChartForgeX.Rendering.VisualSceneText>()
            .Where(node => node.Role == "axis-y-label").Select(node => string.Join("", node.Text.Lines.Select(line => line.Text)));
        Assert.Equal(labels.OrderBy(text => text, StringComparer.Ordinal), native.OrderBy(text => text, StringComparer.Ordinal));
    }

    // The native drawing fits ticks to measured spacing and label density, which the browser doesn't measure.
    [Fact]
    public void AValueAxisFittedToSpacingOrDensityKeepsItsDrawing() {
        var spaced = Chart.Create().XLabels("A", "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        spaced.Options.YAxis.TickSpacing(10000, null);
        var dense = Chart.Create().XLabels("A", "B").AddLine("Count", ChartPoints.FromValues(1, 2));
        dense.Options.YAxis.LabelDensity = ChartLabelDensity.All;
        Assert.False(HtmlChartRenderer.CanRenderData(spaced));
        Assert.False(HtmlChartRenderer.CanRenderData(dense));
    }

    [Fact]
    public void TextThatLooksLikeMarkupStaysInertAndReadsBackExactly() {
        const string name = "</script><b>dc</b>";
        var chart = Heatmap(2, 3, name);
        chart.Series[0].ReplaceHeatmapCells(new ChartHeatmapCell?[] { new("up", tooltip: "<!-- & \"quoted\" -->", href: "?a=1&b=</script>"), null, null });
        var html = Data(chart, nonce: "abc");
        var block = ChartDataBlockTests.Block(html);
        Assert.DoesNotContain("<", block, StringComparison.Ordinal);
        var root = JsonDocument.Parse(block).RootElement;
        var texts = root.GetProperty("t").EnumerateArray().Select(text => text.GetString()).ToArray();
        var row = root.GetProperty("d").GetProperty("rows")[0];
        Assert.Equal(name, row.GetProperty("n").GetString());
        Assert.Equal("<!-- & \"quoted\" -->", texts[(int)Expand(row.GetProperty("tt"))[0]!]);
        Assert.Equal("?a=1&b=</script>", texts[(int)Expand(row.GetProperty("hr"))[0]!]);
        // The reserved height moves to the page's stylesheet under a strict policy.
        Assert.DoesNotContain(" style=", html, StringComparison.Ordinal);
        Assert.StartsWith("<style nonce=\"abc\"", html, StringComparison.Ordinal);
    }

    /// <summary>An Auto heatmap whose states are the theme's operational states, so the native drawing paints them with theme properties.</summary>
    internal static Chart ThemedHeatmap(ThemeMode mode) {
        var chart = Chart.Create().Size(800, 260).ThemeMode(mode);
        var states = chart.Options.Theme.Resolve(ThemeMode.Light).ToTokens().Status.OperationalStateCategories()
            .Select(state => state.Key == "up" ? new ChartStateCategory(state.Key, state.Label, state.Color, state.Pattern, ChartStateEmphasis.Quiet) : state).ToArray();
        chart.StateCategories(states).XLabels(states.Select(state => state.Key).ToArray());
        for (var row = 0; row < 3; row++)
            chart.AddHeatmapCategoryRow("Site " + row, states.Select(state => (ChartHeatmapCell?)new ChartHeatmapCell(state.Key, tooltip: state.Label, href: "#" + state.Key)).ToArray());
        return chart;
    }

    [Fact]
    public void AnAutoHeatmapPaintsItsCellsWithTheExpressionsOfItsWidthSet() {
        var chart = ThemedHeatmap(ThemeMode.Auto);
        var html = Data(chart);
        var widths = new HtmlChartRenderer().RenderWidths(chart, "chart");
        // Both forms define the theme's properties on their own element, so the page's colour scheme and shared roles apply.
        Assert.Contains("data-cfx-theme-mode=\"auto\"", html, StringComparison.Ordinal);
        Assert.Contains("@media (prefers-color-scheme:dark)", html, StringComparison.Ordinal);
        var drawing = Block(html).GetProperty("d");
        var states = drawing.GetProperty("states").EnumerateArray().ToArray();
        Assert.Equal(chart.Series[0].HeatmapCells.Count, states.Length);
        foreach (var state in states) {
            var fill = state[7].GetString()!;
            Assert.StartsWith(fill.StartsWith("color-mix(", StringComparison.Ordinal) ? "color-mix(in srgb, var(--cfx-auto-" : "var(--cfx-auto-", fill, StringComparison.Ordinal);
            Assert.Contains("{fill:" + fill + ";", widths, StringComparison.Ordinal);
            if (state[4].GetInt32() == 3) Assert.Contains("stroke:" + state[8].GetString() + ";", widths, StringComparison.Ordinal);
            if (state[4].GetInt32() is 1 or 2) Assert.Contains("stroke:" + state[9].GetString() + ";", widths, StringComparison.Ordinal);
        }
        var ink = drawing.GetProperty("ink").EnumerateArray().Select(paint => paint.GetString()!).ToArray();
        Assert.All(ink, paint => Assert.StartsWith("var(--cfx-auto-", paint, StringComparison.Ordinal));
        Assert.Contains("fill:" + ink[1] + ";", widths, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void ChartsInAFixedModeKeepLiteralColours(ThemeMode mode) {
        var chart = ThemedHeatmap(mode);
        var html = Data(chart);
        Assert.DoesNotContain("var(", html, StringComparison.Ordinal);
        var drawing = Block(html).GetProperty("d");
        Assert.All(drawing.GetProperty("states").EnumerateArray(), state => Assert.Equal(7, state.GetArrayLength()));
        var text = chart.Options.Theme.ResolvePresentation(mode).Text.ToHex();
        Assert.Equal(text, drawing.GetProperty("ink")[0].GetString(), ignoreCase: true);
    }

    [Fact]
    public void AnAutoSeriesChartPaintsItsSeriesAsItsLegendDoes() {
        var chart = Chart.Create().ThemeMode(ThemeMode.Auto).XLabels("North", "South").AddLine("Open", ChartPoints.FromValues(1, 2)).AddLine("Closed", ChartPoints.FromValues(2, 1));
        var widths = new HtmlChartRenderer().RenderWidths(chart, "chart");
        foreach (var series in Block(Data(chart)).GetProperty("s").EnumerateArray()) {
            var paint = series.GetProperty("c").GetString()!;
            Assert.StartsWith("var(--cfx-auto-", paint, StringComparison.Ordinal);
            Assert.Contains(paint, widths, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AMonitoringHeatmapIsAFractionOfItsWidthSet() {
        var chart = Heatmap(200, 30);
        var data = Data(chart);
        var widths = new HtmlChartRenderer().RenderWidths(chart, "chart");
        _output.WriteLine("200 x 30 heatmap: data form " + data.Length + " characters (" + ChartDataBlockTests.Gzip(data) + " gzip), width set "
            + widths.Length + " (" + ChartDataBlockTests.Gzip(widths) + " gzip)");
        Assert.True(data.Length * 20 < widths.Length, data.Length + " against " + widths.Length);
    }

    // The block's integer lists: a list with [value, count] pairs, or a packed text of differences (ChartDataBlock.Json.Run).
    internal static long?[] Expand(JsonElement list) {
        var result = new List<long?>();
        if (list.ValueKind == JsonValueKind.String) {
            var text = list.GetString()!;
            long last = 0, value = 0, place = 1;
            foreach (var code in text) {
                if (code == '!') { result.Add(null); continue; }
                var digit = code - 35 - (code > 60 ? 1 : 0) - (code > 92 ? 1 : 0);
                value += digit % 45 * place; place *= 45;
                if (digit >= 45) continue;
                last += value % 2 == 1 ? -(value + 1) / 2 : value / 2;
                result.Add(last);
                value = 0; place = 1;
            }
            return result.ToArray();
        }
        foreach (var item in list.EnumerateArray()) {
            if (item.ValueKind == JsonValueKind.Array) for (var i = 0; i < item[1].GetInt32(); i++) result.Add(item[0].ValueKind == JsonValueKind.Null ? null : item[0].GetInt64());
            else result.Add(item.ValueKind == JsonValueKind.Null ? null : item.GetInt64());
        }
        return result.ToArray();
    }
}
