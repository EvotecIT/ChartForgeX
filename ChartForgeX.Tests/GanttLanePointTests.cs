using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Items at one instant beside a lane's intervals: a change, a deployment or an alert.</summary>
public sealed class GanttLanePointTests {
    private static readonly DateTime Day = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private static Chart History(int width = 960) => Chart.Create().Title("Incidents and changes").Size(width, 420)
        .StateCategories(new ChartStateCategory("critical", "Critical", ChartColor.FromHex("#d6336c")), new ChartStateCategory("change", "Change", ChartColor.FromHex("#4263eb"), ChartStatePattern.Outlined))
        .AddLaneGroup("eu", "Europe").AddLaneGroup("dc", "Domain controllers", "eu").GanttLaneNow(Day.AddHours(30))
        .AddGanttLane("DC1", new[] { ChartGanttLaneItem.At(Day.AddHours(3), "change", "Firmware", "By operations"), new ChartGanttLaneItem(Day.AddHours(8), Day.AddHours(16), "critical", "Replication") },
            "dc", id: new ChartSeriesId("dc1"))
        .AddGanttLane("DC2", new[] { ChartGanttLaneItem.At(Day, "change"), ChartGanttLaneItem.At(Day.AddHours(30), "change") }, "dc", id: new ChartSeriesId("dc2"));

    private static XElement[] Items(string svg) => XDocument.Parse(svg).Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-item").ToArray();

    [Theory]
    [InlineData("#0000001A", "#000000")] // a tenth of black on a light card is pale
    [InlineData("#000000", "#FFFFFF")]
    public void TheArrowOfAnOpenItemIsReadableOnATranslucentColour(string color, string ink) {
        var svg = Chart.Create().Size(600, 200).StateCategories(new ChartStateCategory("busy", "Busy", ChartColor.FromHex(color)))
            .AddGanttLane("DC1", new[] { new ChartGanttLaneItem(Day, null, "busy") }).GanttLaneNow(Day.AddHours(5)).ToSvg();
        var arrow = Assert.Single(XDocument.Parse(svg).Descendants(), node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-open-end");
        Assert.Equal(ink, (string?)arrow.Attribute("stroke"));
    }

    [Fact]
    public void APointIsOneInstantAndAnIntervalStillNeedsALength() {
        var point = ChartGanttLaneItem.At(Day, "change", "Firmware", "By operations");
        Assert.True(point.IsPoint);
        Assert.Equal((point.Start, "change", "Firmware", "By operations"), (point.End!.Value, point.Category, point.Label, point.Detail));
        Assert.False(new ChartGanttLaneItem(Day, null, "change").IsPoint);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartGanttLaneItem(Day, Day, "change"));
        Assert.True(History().Series[0].GanttLaneItems[0].IsPoint);
    }

    [Theory]
    [InlineData(960)]
    [InlineData(390)]
    public void PointsAreDiamondsWithATimeAndNoDuration(int width) {
        var chart = History(width);
        var items = Items(chart.ToSvg());
        Assert.Equal(4, items.Length);
        var point = items.Single(item => (string?)item.Attribute("data-cfx-series") == "0" && (string?)item.Attribute("data-cfx-point") == "0");
        Assert.Equal("true", (string?)point.Attribute("data-cfx-milestone"));
        Assert.Null(point.Attribute("data-cfx-meta-duration"));
        Assert.Null(point.Attribute("data-cfx-meta-end"));
        var title = point.Descendants().First(node => node.Name.LocalName == "title").Value;
        Assert.Contains("Firmware", title, StringComparison.Ordinal);
        Assert.DoesNotContain("–", title, StringComparison.Ordinal);
        Assert.Contains(point.Descendants(), node => node.Name.LocalName == "path" && (string?)node.Attribute("data-cfx-role") == "gantt-lane-item-shape");
        Assert.NotNull(items.Single(item => item.Attribute("data-cfx-meta-duration") != null));
        Assert.NotEmpty(chart.ToPng());
    }

    [Fact]
    public void TheDataTableAndTheEditedStateKeepAPointAPoint() {
        var table = new HtmlChartRenderer().RenderFragment(History(), new ChartForgeX.Rendering.VisualSvgOptions("points"), ChartDataTableMode.Details);
        Assert.Contains("Firmware", table, StringComparison.Ordinal);
        var at = Day.AddHours(5).ToOADate().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        var edited = HtmlScheduleEditState.Parse("{\"lanes\":[{\"id\":\"dc1\",\"items\":[{\"start\":" + at + ",\"end\":" + at + ",\"category\":\"change\",\"sourceLane\":\"dc1\",\"source\":0}]},{\"id\":\"dc2\",\"items\":[]}]}").ApplyTo(History());
        var moved = Assert.Single(edited.Series[0].GanttLaneItems);
        Assert.True(moved.IsPoint);
        Assert.Equal("Firmware", moved.Label);
        Assert.Equal(Day.AddHours(5).ToOADate(), moved.Start, 9);
    }

    [Fact]
    public void AnEditedStateCannotStretchAPointOrCollapseAnInterval() {
        static string N(double hours) => Day.AddHours(hours).ToOADate().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var (source, end) in new[] { (0, 7d), (1, 5d) })
            Assert.Throws<ArgumentException>(() => HtmlScheduleEditState.Parse("{\"lanes\":[{\"id\":\"dc1\",\"items\":[{\"start\":" + N(5) + ",\"end\":" + N(end)
                + ",\"category\":\"change\",\"sourceLane\":\"dc1\",\"source\":" + source + "}]}]}").ApplyTo(History()));
    }

    // Beside tasks the diamond on the first instant has the same room as in lanes alone.
    [Fact]
    public void APointOnTheFirstInstantStaysWholeBesideTasks() {
        var chart = Chart.Create().Size(800, 300).AddGanttLane("Changes", new[] { ChartGanttLaneItem.At(Day, "change") })
            .AddGanttTask("Patch", Day.AddDays(2), Day.AddDays(4));
        var svg = XDocument.Parse(chart.ToSvg());
        var plot = chart.PrepareNamingTimeZoneOnce().Scene.Regions.Single(region => region.Id == "schedule-plot").Bounds;
        var shape = svg.Descendants().First(node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-item-shape");
        var left = System.Text.RegularExpressions.Regex.Matches((string)shape.Attribute("d")!, @"[ML]\s*(-?[\d.]+)").Select(match => double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Min();
        Assert.True(left >= plot.Left - .01, $"{left} is left of the plot at {plot.Left}.");
    }

    [BrowserFact]
    public async Task EditingMovesAPointButNeverStretchesIt() {
        if (!Enabled) return;
        var html = History(760).ToInteractiveHtmlPage(options => { options.ScheduleEditing.Enabled = true; options.ScheduleEditing.SnapMinutes = 60; });
        await using var session = await OpenAsync(html, 820, 520);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.editor=ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));window.first=()=>{const item=editor.getScheduleState().lanes.find(lane=>lane.id==='dc1').items.find(item=>item.source===0);return [item.start,item.end];};}");
        const string target = "[data-cfx-role=\"gantt-lane-item\"][data-cfx-lane-id=\"dc1\"][data-cfx-point=\"0\"]";
        var shape = page.Locator(target + " [data-cfx-role=\"gantt-lane-item-shape\"]").First;
        var before = await page.EvaluateAsync<double[]>("()=>first()");
        var box = await shape.BoundingBoxAsync();
        // Its edge is as good a handle as its centre: there is nothing to resize.
        await page.Mouse.MoveAsync(box!.X + box.Width - 3, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width - 3 + 60, box.Y + box.Height / 2, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        var moved = await page.EvaluateAsync<double[]>("()=>first()");
        Assert.True(moved[0] > before[0]);
        Assert.Equal(moved[0], moved[1]);
        var after = await shape.BoundingBoxAsync();
        Assert.Equal(box.Width, after!.Width, 1);
        Assert.InRange(after.X - box.X, 40, 80);
        await page.Locator(target).FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        Assert.Equal(moved, await page.EvaluateAsync<double[]>("()=>first()"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task APointsTooltipNamesItsTimeOnce() {
        if (!Enabled) return;
        await using var session = await OpenAsync(History(760).ToInteractiveHtmlPage(), 820, 520);
        await session.Page.Locator("[data-cfx-role=\"gantt-lane-item\"][data-cfx-lane-id=\"dc1\"][data-cfx-point=\"0\"] [data-cfx-role=\"gantt-lane-item-shape\"]").First.HoverAsync();
        var tooltip = await session.Page.Locator(".cfx-tooltip").First.InnerTextAsync();
        Assert.Equal(2, tooltip.Split("2026-12-01").Length);
        Assert.Contains("By operations", tooltip);
        Assert.Equal("Firmware", await session.Page.Locator(".cfx-tooltip__title").First.InnerTextAsync());
        AssertNoConsoleErrors(session);
    }

    // Small diamonds of a crowded chart follow the pointer from where they are, and one dragged out of the plot leaves nothing behind.
    [BrowserFact]
    public async Task ASmallPointFollowsThePointerAndDisappearsOutsideThePlot() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(760, 220).StateCategories(new ChartStateCategory("change", "Change", ChartColor.FromHex("#4263eb")));
        for (var lane = 0; lane < 14; lane++) chart.AddGanttLane("DC" + lane, new[] { ChartGanttLaneItem.At(Day.AddHours(12), "change"), new ChartGanttLaneItem(Day.AddHours(20), Day.AddHours(24), "change"), ChartGanttLaneItem.At(Day, "change") }, id: new ChartSeriesId("dc" + lane));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => { options.ScheduleEditing.Enabled = true; options.ScheduleEditing.SnapMinutes = 1; }), 820, 400);
        var page = session.Page;
        var shape = page.Locator("[data-cfx-role=\"gantt-lane-item\"][data-cfx-lane-id=\"dc3\"][data-cfx-point=\"0\"] [data-cfx-role=\"gantt-lane-item-shape\"]").First;
        var box = await shape.BoundingBoxAsync();
        Assert.True(box!.Width < 12, "The diamond should be smaller than the usual size, not " + box.Width + ".");
        float x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 40, y, new MouseMoveOptions { Steps = 4 });
        var moved = await shape.BoundingBoxAsync();
        Assert.InRange(moved!.X - box.X, 39, 41);
        await page.Mouse.MoveAsync(x + 900, y, new MouseMoveOptions { Steps = 4 });
        Assert.Equal(0, await shape.EvaluateAsync<double>("node=>node.getBoundingClientRect().width"), 1);
        await page.Mouse.UpAsync();
        AssertNoConsoleErrors(session);
    }
}
