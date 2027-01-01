using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class GraphiteFrameTypographyTests {
    public static IEnumerable<object[]> Families() {
        foreach (var dark in new[] { false, true }) {
            foreach (var kind in Enum.GetValues<ChartSeriesKind>()) yield return new object[] { kind, ChartGaugeForm.Arc, dark };
            yield return new object[] { ChartSeriesKind.Gauge, ChartGaugeForm.Needle, dark };
            yield return new object[] { ChartSeriesKind.Gauge, ChartGaugeForm.Linear, dark };
        }
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryFamilyUsesSharedFrameTypography(ChartSeriesKind kind, ChartGaugeForm form, bool dark) {
        var chart = Create(kind).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Size(640, 360).Title("Shared title").Subtitle("Shared subtitle");
        chart.Options.Gauge.Form = form;
        var svg = XDocument.Parse(chart.ToSvg());
        var headings = svg.Descendants().Where(e => (string?)e.Attribute("data-cfx-role") == "frame-heading")
            .SelectMany(e => e.Descendants().Where(child => child.Name.LocalName == "text")).ToArray();
        var title = Assert.Single(headings, element => element.Value == "Shared title");
        var subtitle = Assert.Single(headings, element => element.Value == "Shared subtitle");
        var context = VisualExportRequest.ForChart(chart).Context;
        var colors = context.Theme.Resolve(context.ThemeMode);
        Assert.Equal(context.Theme.Typography.TitleSize, (double)title.Attribute("font-size")!);
        Assert.Equal("600", (string?)title.Attribute("font-weight"));
        Assert.Equal(colors.Foreground.ToCss(), (string?)title.Attribute("fill"));
        Assert.Equal(context.Theme.Typography.SubtitleSize, (double)subtitle.Attribute("font-size")!);
        Assert.Equal(colors.MutedForeground.ToCss(), (string?)subtitle.Attribute("fill"));
        Assert.Equal(context.Layout.PaddingEdges.Left, (double)title.Attribute("x")!);
        Assert.Equal((double)title.Attribute("x")!, (double)subtitle.Attribute("x")!);
        Assert.Contains((string?)title.Attribute("text-anchor"), new string?[] { null, "start" });
        Assert.Contains((string?)subtitle.Attribute("text-anchor"), new string?[] { null, "start" });
        Assert.True((double)title.Attribute("y")! + context.Theme.Typography.SubtitleSize < (double)subtitle.Attribute("y")!);
        Assert.NotEqual("none", (string?)title.Attribute("display"));
        Assert.NotEqual("none", (string?)subtitle.Attribute("display"));
    }

    private static Chart Create(ChartSeriesKind kind) {
        var chart = new Chart();
        var points = new[] { new ChartPoint(1, 30), new ChartPoint(2, 20), new ChartPoint(3, 10) };
        if (ChartSeriesKindTraits.SupportsPointSeriesMapping(kind)) return chart.Series("Measure", kind, points, p => p.X, p => p.Y);
        var ranges = new[] { new ChartRangeBand(1, 10, 30), new ChartRangeBand(2, 15, 25) };
        var candles = new[] { new ChartCandlestick(1, 15, 30, 10, 20) };
        var links = new[] { new ChartTreeLink("Root", "First", 30), new ChartTreeLink("Root", "Second", 20) };
        switch (kind) {
            case ChartSeriesKind.Bubble: return chart.Bubble("Measure", new[] { new ChartBubble(1, 20, 10) });
            case ChartSeriesKind.ErrorBar: return chart.ErrorBar("Measure", new[] { new ChartErrorBar(1, 20, yBounds: new ChartErrorBounds(10, 30)) });
            case ChartSeriesKind.Candlestick: return chart.Candlestick("Measure", candles);
            case ChartSeriesKind.Ohlc: return chart.Ohlc("Measure", candles);
            case ChartSeriesKind.RangeBand: return chart.RangeBand("Measure", ranges);
            case ChartSeriesKind.RangeArea: return chart.RangeArea("Measure", ranges);
            case ChartSeriesKind.DifferenceArea:
                return chart.DifferenceArea("Measure", new[] { new ChartDifferencePoint(1, 30, 10), new ChartDifferencePoint(2, 15, 25) });
            case ChartSeriesKind.Dumbbell: return chart.Dumbbell("Measure", new[] { new ChartDumbbell(1, 10, 30) });
            case ChartSeriesKind.RangeBar: return chart.RangeBar("Measure", new[] { new ChartInterval(1, 10, 30) });
            case ChartSeriesKind.BoxPlot: return chart.BoxPlot("Measure", 1, new[] { 10d, 15, 20, 25, 30 });
            case ChartSeriesKind.Heatmap: return chart.HeatmapRow("Measure", points);
            case ChartSeriesKind.HexbinHeatmap: return chart.HexbinHeatmapRow("Measure", points);
            case ChartSeriesKind.CalendarHeatmap: return chart.CalendarHeatmap("Measure", new[] { new ChartCalendarHeatmapItem(new DateTime(2026, 1, 5), 30) });
            case ChartSeriesKind.DottedMap: return chart.DottedMap("Measure", new[] { new ChartMapPoint("Warsaw", 21, 52) });
            case ChartSeriesKind.TileMap:
                var tiles = ChartTileMapCatalog.All()[0];
                return chart.TileMap("Measure", tiles, new[] { new ChartRegionMapItem(tiles.Regions[0].Code, 30) });
            case ChartSeriesKind.RegionMap:
                var map = ChartMapCatalog.All()[0];
                return chart.RegionMap("Measure", map, new[] { new ChartRegionMapItem(map.Regions[0].Code, 30) });
            case ChartSeriesKind.Gauge: return chart.Gauge("Measure", 30);
            case ChartSeriesKind.Circle: return chart.Circle("Measure", 30);
            case ChartSeriesKind.ProgressRing: return chart.ProgressRing("Measure", points);
            case ChartSeriesKind.LayeredRadial: return chart.LayeredRadial("Measure", new[] { new ChartRadialLayer("First", 30) });
            case ChartSeriesKind.Bullet: return chart.Bullet("Measure", 30, 40);
            case ChartSeriesKind.Waterfall: return chart.Waterfall("Measure", points);
            case ChartSeriesKind.Radar: return chart.Radar("Measure", points);
            case ChartSeriesKind.Funnel: return chart.Funnel("Measure", points);
            case ChartSeriesKind.Pyramid: return chart.Pyramid("Measure", points);
            case ChartSeriesKind.Timeline: return chart.TimelineItem("Measure", 1, 3);
            case ChartSeriesKind.Gantt: return chart.GanttTask("Measure", 1, 3);
            case ChartSeriesKind.Sankey: return chart.Sankey("Measure", new[] { new ChartNode("First", "First"), new ChartNode("Second", "Second") }, new[] { new ChartFlowLink("flow-1", "First", "Second", 30) });
            case ChartSeriesKind.Chord: return chart.Chord("Measure", new[] { new ChartNode("First", "First"), new ChartNode("Second", "Second") }, new[] { new ChartFlowLink("flow-1", "First", "Second", 30) });
            case ChartSeriesKind.Tree: return chart.Tree("Measure", new[] { new ChartNode("Root", "Root"), new ChartNode("First", "First"), new ChartNode("Second", "Second") }, links);
            case ChartSeriesKind.Sunburst: return chart.Sunburst("Measure", new[] { new ChartHierarchyItem("Root", "Root"), new ChartHierarchyItem("First", "First", "Root", 30), new ChartHierarchyItem("Second", "Second", "Root", 20) });
            case ChartSeriesKind.Pie: return chart.Pie("Measure", points);
            case ChartSeriesKind.Donut: return chart.Donut("Measure", points);
            case ChartSeriesKind.Slope: return chart.Slope("Measure", 30, 40);
            case ChartSeriesKind.Treemap: return chart.Treemap("Measure", new[] { new ChartHierarchyItem("First", "First", value: 30) });
            case ChartSeriesKind.Pictorial: return chart.Pictorial("Measure", new[] { new ChartPictorialItem("First", 30) });
            case ChartSeriesKind.ProgressBar: return chart.ProgressBars("Measure", new[] { new ChartProgressItem("First", 30) });
            case ChartSeriesKind.WordCloud: return chart.WordCloud("Measure", new[] { new ChartWordCloudItem("First", 30) });
            case ChartSeriesKind.PolarArea: return chart.PolarArea("Measure", points);
            case ChartSeriesKind.TrendLine: return chart.TrendLine("Measure", points);
            case ChartSeriesKind.Polar: return chart.Polar("Measure", points);
            case ChartSeriesKind.StateTimeline:
                return chart.StateCategories(new ChartStateCategory("ok", "Healthy", ChartColor.FromHex("#2A78D6")))
                    .StateTimelineLane("Measure", new[] { new ChartStateTimelineSegment(1, 3, "ok") });
            case ChartSeriesKind.GanttLane:
                return chart.StateCategories(new ChartStateCategory("ok", "Healthy", ChartColor.FromHex("#2A78D6")))
                    .GanttLane("Measure", new[] { new ChartGanttLaneItem(1, 3, "ok") });
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "Add a public-API fixture for this family.");
        }
    }
}
