using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.ChartDataFixtures;

namespace ChartForgeX.Tests;

/// <summary>State timelines, limits, live windows and range navigation written as chart data for the browser renderer.</summary>
public sealed class ChartDataFormLayoutTests {
    internal static Chart Health(bool collapsed = false) {
        var chart = Chart.Create().Title("Service health").Size(900, 320).StateCategories(ChartDataFormTests.States)
            .AddLaneGroup("eu", "Europe", collapsed: collapsed).AddLaneGroup("dc", "Domain controllers", "eu");
        chart.Options.StateTimeline.SummaryHeader = "Uptime";
        chart.AddStateTimelineLane("DC1", new[] {
            new ChartStateTimelineSegment(Start, Start.AddHours(6), "up"), new ChartStateTimelineSegment(Start.AddHours(6), Start.AddHours(8), "down", "Power <lost>"),
            new ChartStateTimelineSegment(Start.AddHours(8), Start.AddHours(24), "up")
        }, summary: "91.7%", group: "dc");
        chart.AddStateTimelineLane("Mail", new[] { new ChartStateTimelineSegment(Start.AddHours(2), Start.AddHours(20), "degraded") });
        return chart;
    }

    private static JsonElement Drawing(Chart chart, HtmlWidthSetOptions? options = null) {
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, options ?? new HtmlWidthSetOptions(), "chart", out var html));
        return JsonDocument.Parse(ChartDataBlockTests.Block(html)).RootElement.GetProperty("d");
    }

    [Fact]
    public void AStateTimelineCarriesItsPeriodHeadersSummariesAndStatePaints() {
        var drawing = Drawing(Health());
        Assert.Equal("timeline", drawing.GetProperty("type").GetString());
        var from = new DateTimeOffset(Start).ToUnixTimeMilliseconds();
        Assert.Equal(new[] { (double)from, from + 86_400_000 }, drawing.GetProperty("span").EnumerateArray().Select(value => value.GetDouble()));
        Assert.Equal("Uptime", drawing.GetProperty("sh").GetString());
        Assert.Equal("[[2,\"91.7%\",[[0,\"Europe\"],[1,\"Domain controllers\"]]],[0,null,[[0,\"\"]]]]", drawing.GetProperty("lanes").GetRawText());
        Assert.Equal(new[] { "up", "degraded", "down", "maintenance" }, drawing.GetProperty("states").EnumerateArray().Select(state => state[0].GetString()));
        Assert.Equal(4, drawing.GetProperty("legend").GetInt32());
    }

    [Theory]
    [InlineData("collapsed")]
    [InlineData("labels")]
    [InlineData("annotation")]
    [InlineData("gantt")]
    [InlineData("rows")]
    public void ATimelineTheBrowserWouldDrawDifferentlyKeepsItsNativeDrawings(string reason) {
        var chart = Health(reason == "collapsed");
        var options = new HtmlWidthSetOptions();
        if (reason == "labels") chart.Options.XAxis.Labels.Add(new ChartAxisLabel(Start.ToOADate(), "Day one"));
        else if (reason == "annotation") chart.AddVerticalLine(Start.AddHours(3).ToOADate(), "Patch");
        else if (reason == "gantt") chart.AddGanttLane("Work", new[] { new ChartGanttLaneItem(Start, Start.AddHours(1), "up") });
        else if (reason == "rows") options.MaxRows = 3;
        Assert.False(new HtmlChartRenderer().TryRenderData(chart, options, "chart", out var html));
        Assert.Equal(string.Empty, html);
    }

    [Fact]
    public void LimitsAndBandsAreWrittenAndTheAxisReachesThem() {
        var chart = Lines(2, 40);
        var highest = chart.Series.SelectMany(series => series.RenderPoints).Max(point => point.Y);
        chart.AddHorizontalLine(highest * 3, "Limit", ChartColor.FromHex("#d6336c")).AddHorizontalBand(1, 2, "Target");
        var drawing = Drawing(chart);
        var references = drawing.GetProperty("refs").EnumerateArray().ToArray();
        Assert.Equal((highest * 3, highest * 3, "Limit"), (references[0][0].GetDouble(), references[0][1].GetDouble(), references[0][2].GetString()));
        Assert.Equal((1d, 2d, "Target", .14), (references[1][0].GetDouble(), references[1][1].GetDouble(), references[1][2].GetString(), references[1][4].GetDouble()));
        Assert.True(drawing.GetProperty("vv").EnumerateArray().Last().GetDouble() >= highest * 3);
        Assert.False(HtmlChartRenderer.CanRenderData(Lines(1, 40).AddVerticalLine(Start.ToOADate(), "Patch")));
        Assert.False(HtmlChartRenderer.CanRenderData(Chart.Create().XLabels("A", "B").AddHorizontalBar("Calls", ChartPoints.FromValues(1, 2)).AddHorizontalLine(1, "Limit")));
    }

    [Fact]
    public void LiveWindowsAndRangeNavigationAreWrittenAlikeFromPropertiesAndFluentCalls() {
        var chart = Lines(1, 40);
        chart.Options.Labels.ResetRange = "Cały zakres";
        var drawing = Drawing(chart, new HtmlWidthSetOptions { LiveMaximumPoints = 500, LiveMaximumAge = TimeSpan.FromMinutes(15), RangeNavigation = true, RangeGroup = "servers" });
        Assert.Equal((500, 900_000), (drawing.GetProperty("live").GetProperty("max").GetInt32(), drawing.GetProperty("live").GetProperty("span").GetInt32()));
        Assert.Equal(("Cały zakres", "servers"), (drawing.GetProperty("range").GetProperty("label").GetString(), drawing.GetProperty("range").GetProperty("group").GetString()));
        Assert.Equal(drawing.GetRawText(), Drawing(chart, new HtmlWidthSetOptions().LiveMaximumPoints(500).LiveMaximumAge(TimeSpan.FromMinutes(15))
            .RangeNavigation().RangeGroup("servers")).GetRawText());
        var plain = Drawing(chart);
        Assert.False(plain.TryGetProperty("live", out _) || plain.TryGetProperty("range", out _));
        // A chart over names has no period to zoom into and no age to trim by.
        var numbers = Drawing(ChartDataScatterTests.Latency(20), new HtmlWidthSetOptions { LiveMaximumPoints = 40, LiveMaximumAge = TimeSpan.FromMinutes(1) }).GetProperty("live");
        Assert.True(numbers.GetProperty("max").GetInt32() == 40 && !numbers.TryGetProperty("span", out _));

        var names = Drawing(Chart.Create().XLabels("A", "B").AddLine("Calls", ChartPoints.FromValues(1, 2)), new HtmlWidthSetOptions { LiveMaximumAge = TimeSpan.FromMinutes(1), RangeNavigation = true });
        Assert.False(names.TryGetProperty("live", out _) || names.TryGetProperty("range", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlWidthSetOptions { LiveMaximumPoints = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlWidthSetOptions { LiveMaximumAge = TimeSpan.Zero });
        Assert.Throws<ArgumentException>(() => new HtmlWidthSetOptions { RangeGroup = " " });
    }

    [Theory]
    [InlineData(ChartSeriesKind.Line, ThemeMode.Light)]
    [InlineData(ChartSeriesKind.Line, ThemeMode.Auto)]
    [InlineData(ChartSeriesKind.Area, ThemeMode.Dark)]
    [InlineData(ChartSeriesKind.Bar, ThemeMode.Auto)]
    public void SeriesTakeThePaintTheirNativeLegendShows(ChartSeriesKind kind, ThemeMode mode) {
        var chart = Chart.Create().XLabels("A", "B").ThemeMode(mode);
        foreach (var (name, color, state) in new (string, ChartColor?, ChartSeriesState)[] {
            ("First", null, ChartSeriesState.None), ("Authored", ChartColor.FromHex("#123456"), ChartSeriesState.None), ("Failed", null, ChartSeriesState.Danger), ("Other", null, ChartSeriesState.None) }) {
            _ = kind switch { ChartSeriesKind.Line => chart.AddLine(name, ChartPoints.FromValues(1, 2), color), ChartSeriesKind.Area => chart.AddArea(name, ChartPoints.FromValues(1, 2), color),
                _ => chart.AddBar(name, ChartPoints.FromValues(1, 2), color) };
            chart.Series[chart.Series.Count - 1].StateRole = state;
        }
        var auto = AutoThemeStyle.ForHtml(chart.Options.Theme, chart.Options.ThemeMode, chart.Options.SvgColorVariables);
        var options = new VisualSvgOptions("paints", chart.Options.SvgColorVariables, responsive: true);
        if (auto != null) options = options.WithColorScope(auto.Variables).WithSharedFont();
        var native = VisualSceneSvgRenderer.SeriesPaints(chart.PrepareNamingTimeZoneOnce().Scene, options);
        Assert.Equal(4, native.Count);
        Assert.Equal(native.OrderBy(paint => paint.Key), VisualSceneSvgRenderer.SeriesPaints(chart, options).OrderBy(paint => paint.Key));
    }

    [Fact]
    public void TimesOutsideTheDataReadInTheChartsZone() {
        // The axis starts before the clocks change on 29 March 2026 and all periods follow it.
        var from = new DateTime(2026, 3, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().StateCategories(ChartDataFormTests.States).AddStateTimelineLane("DC1", new[] { new ChartStateTimelineSegment(from.AddDays(4), from.AddDays(5), "up") });
        chart.Options.XAxis.TimeScale(Warsaw, true, ZoneName);
        chart.Options.XAxis.Min = from.ToOADate();
        Assert.Equal(new[] { 60d, 120d }, Offsets(chart));
        // Live values can carry a line past the next change.
        Assert.Equal(new[] { 60d, 120d, 60d }, Offsets(Lines(1, 40)).Take(3));
        // A 12-hour culture keeps the localized category labels of a line and the native drawing of a timeline.
        chart.Options.XAxis.Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        Assert.False(HtmlChartRenderer.CanRenderData(chart));
    }

    private static double[] Offsets(Chart chart) {
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, new HtmlWidthSetOptions(), "chart", out var html));
        return JsonDocument.Parse(ChartDataBlockTests.Block(html)).RootElement.GetProperty("x").GetProperty("o").EnumerateArray().Select(entry => entry[1].GetDouble()).ToArray();
    }

    [Fact]
    public void ALimitWithAHiddenLabelKeepsItsName() {
        var chart = Lines(1, 40);
        chart.AddAnnotation(new ChartAnnotation(ChartAnnotationKind.HorizontalLine, 30, null, "SLA limit", ChartColor.FromHex("#d6336c"), 1, showLabel: false));
        var limit = Drawing(chart).GetProperty("refs")[0];
        Assert.Equal(("SLA limit", 1), (limit[2].GetString(), limit[5].GetInt32()));
    }

    [Fact]
    public void MoreRegisteredStatesThanTheBrowserTakesKeepTheNativeDrawing() {
        static Chart Timeline(int states) => Chart.Create()
            .StateCategories(Enumerable.Range(0, states).Select(state => new ChartStateCategory("s" + state, "State " + state, ChartColor.FromHex("#2f9e44"))).ToArray())
            .AddStateTimelineLane("DC1", new[] { new ChartStateTimelineSegment(Start, Start.AddHours(6), "s1") });
        Assert.True(HtmlChartRenderer.CanRenderData(Timeline(64)));
        Assert.False(HtmlChartRenderer.CanRenderData(Timeline(65)));
        // So does any text longer than the browser reads.
        var header = Timeline(2); header.Options.StateTimeline.SummaryHeader = new string('h', 2001);
        var title = Timeline(2); title.Options.XAxis.Title = new string('t', 2001);
        Assert.False(HtmlChartRenderer.CanRenderData(header));
        Assert.False(HtmlChartRenderer.CanRenderData(title));
        var zone = Timeline(2); zone.Options.XAxis.TimeScale(Warsaw, false, new string('z', 1000));
        Assert.False(HtmlChartRenderer.CanRenderData(zone));
    }
}
