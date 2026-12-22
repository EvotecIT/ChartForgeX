using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Pointer and keyboard editing of classic Gantt tasks and state timeline segments, compared with the accepted state rendered in C#.</summary>
public sealed class ScheduleEditTaskBrowserTests {
    private static readonly DateTime Day = ScheduleEditTaskStateTests.Day;

    private static string Mark(string series, int point = 0) => "[data-cfx-series-key=\"" + series + "\"][data-cfx-point=\"" + point + "\"][role=img]";

    private static void Edit(HtmlChartInteractionOptions options) {
        options.ScheduleEditing.Enabled = true;
        options.Interaction.Enable(ChartInteractionFeatures.Export);
    }

    private static async Task<IPage> StartAsync(IPage page) {
        await page.EvaluateAsync("""
            () => {
              window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
              window.proposals = []; window.changes = []; window.rejected = [];
              document.body.addEventListener('cfxscheduleedit', event => { proposals.push(event.detail); if (window.veto) event.preventDefault(); });
              document.body.addEventListener('cfxschedulechange', event => changes.push(event.detail));
              document.body.addEventListener('cfxscheduleeditrejected', event => rejected.push(event.detail));
            }
            """);
        return page;
    }

    private static async Task<(float X, float Y, float Width, float Height)> BoxAsync(IPage page, string mark) {
        var box = await page.Locator(mark + " [data-cfx-role$=\"-shape\"]").BoundingBoxAsync() ?? throw new InvalidOperationException("No visible mark: " + mark);
        return (box.X, box.Y, box.Width, box.Height);
    }

    private static async Task DragAsync(IPage page, string mark, double dx, double dy = 0, string at = "middle", bool release = true) {
        var box = await BoxAsync(page, mark);
        var x = at == "end" ? box.X + box.Width - 2 : at == "start" ? box.X + 2 : box.X + box.Width / 2;
        await page.Mouse.MoveAsync(x, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + (float)dx, box.Y + box.Height / 2 + (float)dy, new() { Steps = 5 });
        if (release) await page.Mouse.UpAsync();
    }

    private static async Task<HtmlScheduleEditState> StateAsync(IPage page) =>
        HtmlScheduleEditState.Parse((await page.EvaluateAsync<JsonElement>("() => editor.getScheduleState()")).GetRawText());

    private static HtmlScheduleEditItem Only(HtmlScheduleEditState state, string lane) => Assert.Single(state.Lanes.Single(entry => entry.Id == lane).Items);

    private static double Days(double value) => Math.Round(value - Day.ToOADate(), 4);

    // Every visible bar, its progress and every connector, in the SVG's own coordinates.
    private const string Drawing = """
        () => {
          const svg = document.querySelector('.cfx-stage svg'), back = svg.getScreenCTM().inverse(), lines = [];
          const visible = node => !node.closest('.cfx-schedule-deleted,.cfx-lane-collapsed');
          for (const shape of svg.querySelectorAll('[data-cfx-role$="-shape"],[data-cfx-schedule-shape],[data-cfx-role="gantt-progress"]')) {
            const mark = shape.closest('[data-cfx-series-key]'), box = shape.getBBox();
            if (!mark || !visible(shape) || !(box.width > 0)) continue;
            const matrix = back.multiply(shape.getScreenCTM());
            const a = new DOMPoint(box.x, box.y).matrixTransform(matrix), b = new DOMPoint(box.x + box.width, box.y + box.height).matrixTransform(matrix);
            if (b.x - a.x > .01) lines.push({ key: (mark.dataset.cfxLaneId || mark.dataset.cfxSeriesKey) + (shape.dataset.cfxRole === 'gantt-progress' ? ':progress' : ':bar'), values: [a.x, a.y, b.x, b.y] });
          }
          for (const path of svg.querySelectorAll('[data-cfx-role="gantt-dependency"] path')) {
            const link = path.closest('[data-cfx-role="gantt-dependency"]');
            if (visible(path)) lines.push({ key: link.dataset.cfxPredecessorId + '>' + link.dataset.cfxSuccessorId, values: path.getAttribute('d').match(/-?[\d.]+/g).map(Number) });
          }
          return lines.sort((left, right) => left.key < right.key ? -1 : left.key > right.key ? 1 : left.values[0] - right.values[0]);
        }
        """;

    private static async Task AssertMatchesCSharpAsync(HtmlBrowserSessionView browser, Chart source) {
        var edited = await browser.Page.EvaluateAsync<JsonElement>(Drawing);
        var accepted = (await StateAsync(browser.Page)).ApplyTo(source);
        await using var session = await OpenAsync(accepted.ToInteractiveHtmlPage(Edit), browser.Width, browser.Height);
        var rendered = await session.Page.EvaluateAsync<JsonElement>(Drawing);
        static string Keys(JsonElement lines) => string.Join(",", lines.EnumerateArray().Select(line => line.GetProperty("key").GetString()));
        Assert.Equal(Keys(rendered), Keys(edited));
        foreach (var (expected, actual) in rendered.EnumerateArray().Zip(edited.EnumerateArray())) {
            var left = expected.GetProperty("values").EnumerateArray().Select(value => value.GetDouble()).ToArray();
            var right = actual.GetProperty("values").EnumerateArray().Select(value => value.GetDouble()).ToArray();
            Assert.True(left.Length == right.Length && left.Zip(right).All(pair => Math.Abs(pair.First - pair.Second) < .05),
                expected.GetProperty("key").GetString() + ": C# draws " + string.Join(" ", left) + ", the editor " + string.Join(" ", right));
        }
    }

    private sealed record HtmlBrowserSessionView(IPage Page, int Width, int Height);

    [BrowserFact]
    public async Task AnAuthoredTooltipStaysAndAChangedChartRefusesTheState() {
        if (!Enabled) return;
        Chart Source() {
            var chart = ScheduleEditTaskStateTests.Tasks();
            chart.Series[2].UpdateGanttItem(0, chart.Series[2].GanttItems[0].WithMarkOptions(new ChartMarkOptions(href: "https://example.com/build", tooltip: "Needs a sign-off")));
            return chart;
        }
        await using var session = await OpenAsync(Source().ToInteractiveHtmlPage(Edit), 980, 620);
        var page = await StartAsync(session.Page);
        var build = page.Locator("[data-cfx-series-key=build][data-cfx-point=\"0\"][role=link]");
        await build.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        await page.WaitForFunctionAsync("() => changes.length === 1");
        Assert.Matches("^Build: [^·]+, 25%$", await build.GetAttributeAsync("aria-label"));
        var tooltip = await build.EvaluateAsync<string?>("node => node.querySelector('title')?.textContent ?? null");
        Assert.StartsWith("Needs a sign-off · ", tooltip);

        // The state keeps the page's version, so C# accepts it for this chart and not for one it already changed.
        var state = await StateAsync(page);
        Assert.NotNull(state.Version);
        var chart = state.ApplyTo(Source());
        Assert.False(state.Matches(chart));
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TasksMoveAndResizeWithTheirLinksLikeTheCSharpRender(bool reversedRows) {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScheduleEditTaskStateTests.Tasks(reversed: reversedRows).ToInteractiveHtmlPage(options => {
            Edit(options);
            options.ScheduleEditing.SnapMinutes = 1440;
        }), 940, 560);
        var page = await StartAsync(session.Page);
        var view = new HtmlBrowserSessionView(page, 940, 560);
        var day = (await BoxAsync(page, Mark("discovery"))).Width / 5;
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.Tasks(reversed: reversedRows));

        await DragAsync(page, Mark("design"), day * 3);
        var design = Only(await StateAsync(page), "design");
        Assert.Equal((8, 15), (Days(design.Start), Days(design.End!.Value)));
        var change = await page.EvaluateAsync<JsonElement>("() => changes.at(-1)");
        Assert.Equal("move", change.GetProperty("operation").GetString());
        Assert.Equal("discovery", change.GetProperty("item").GetProperty("dependsOn")[0].GetString());
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.Tasks(reversed: reversedRows));
        Assert.Equal("Design: 2026-10-13 – 2026-10-20, 60%", await page.Locator(Mark("design")).GetAttributeAsync("aria-label"));

        await DragAsync(page, Mark("build"), day * 4, at: "end");
        Assert.Equal(28, Days(Only(await StateAsync(page), "build").End!.Value));
        await DragAsync(page, Mark("test"), -day * 12);
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.Tasks(reversed: reversedRows));

        // A task pushed past the right edge of a pinned window is cut there, together with its progress.
        await DragAsync(page, Mark("design"), day * 21);
        await DragAsync(page, Mark("ship"), -day * 20);
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.Tasks(reversed: reversedRows));
        Assert.Equal(-1, await page.EvaluateAsync<int>("() => ['add', 'regroup'].findIndex(operation => proposals.some(edit => edit.operation === operation))"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TaskKeyboardEditsAreValidatedAndLeaveMilestonesFixedInLength() {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScheduleEditTaskStateTests.Tasks().ToInteractiveHtmlPage(options => {
            Edit(options);
            options.ScheduleEditing.SnapMinutes = 1440;
        }), 940, 560);
        var page = await StartAsync(session.Page);
        await page.EvaluateAsync("limit => editor.setScheduleValidator(edit => !edit.item.end || edit.item.end <= limit || 'After the freeze')", Day.AddDays(31).ToOADate());
        await page.Locator(Mark("ship")).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        await page.Keyboard.PressAsync("Insert");
        var ship = Only(await StateAsync(page), "ship");
        Assert.Equal((31, 31, "milestone"), (Days(ship.Start), Days(ship.End!.Value), ship.Category));
        Assert.Equal(new[] { "move", "move" }, await page.EvaluateAsync<string[]>("() => proposals.map(edit => edit.operation)"));
        Assert.Equal("After the freeze", await page.EvaluateAsync<string>("() => rejected[0].reason"));

        // A canceled event and Escape during a drag both leave the bar and its connectors where they were.
        var before = (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText();
        await page.EvaluateAsync("() => { window.veto = true; }");
        await DragAsync(page, Mark("build"), 60);
        Assert.Equal(before, (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText());
        await DragAsync(page, Mark("build"), 60, release: false);
        Assert.NotEqual(before, (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText());
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        Assert.Equal(before, (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText());
        await page.EvaluateAsync("() => { window.veto = false; }");

        await page.Locator(Mark("build")).FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        var state = await StateAsync(page);
        Assert.Empty(state.Lanes.Single(lane => lane.Id == "build").Items);
        Assert.Equal(new[] { "discovery>design", "test>ship" }, state.ApplyTo(ScheduleEditTaskStateTests.Tasks()).GanttDependencies
            .Select(link => link.PredecessorId.Value + ">" + link.SuccessorId.Value));
        Assert.Equal(new[] { true, false, false, true }, await page.Locator("[data-cfx-role=gantt-dependency]").EvaluateAllAsync<bool[]>(
            "links => links.map(link => getComputedStyle(link).display !== 'none')"));
        Assert.Equal("test", await page.EvaluateAsync<string>("() => document.activeElement.dataset.cfxSeriesKey"));
        Assert.False(await page.Locator("[data-cfx-lane-id=build] [data-cfx-role=schedule-row-label]").IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AcceptedTaskEditsSurviveAdaptiveRedrawsAndHostUpdatesAndAnOpenTaskCloses() {
        if (!Enabled) return;
        Chart Plan() {
            var chart = ScheduleEditTaskStateTests.Tasks(sections: false);
            var rollout = ChartSeries.CreateGanttTask(new ChartSeriesId("rollout"), "Rollout", Day.AddDays(24).ToOADate(), Day.AddDays(25).ToOADate());
            rollout.UpdateGanttItem(0, ChartGanttItem.OpenEnded(Day.AddDays(24).ToOADate(), .5));
            return chart.AddSeries(rollout);
        }
        void Options(HtmlChartInteractionOptions options) { Edit(options); options.ScheduleEditing.SnapMinutes = 1440; }
        await using var session = await OpenAsync(Plan().ToInteractiveHtmlPage(options => {
            Options(options);
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
        }), 940, 560);
        var page = await StartAsync(session.Page);
        var day = (await BoxAsync(page, Mark("discovery"))).Width / 5;
        await DragAsync(page, Mark("rollout"), -day * 6, at: "end");
        await DragAsync(page, Mark("design"), day * 2);
        var rollout = Only(await StateAsync(page), "rollout");
        Assert.Equal((24, 34), (Days(rollout.Start), Days(rollout.End!.Value)));
        await page.Locator(Mark("test")).FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        var accepted = (await StateAsync(page)).ToJson();
        foreach (var (width, drawing) in new[] { (480, "narrow"), (940, "wide") }) {
            await page.SetViewportSizeAsync(width, 560);
            await page.WaitForFunctionAsync("drawing => editor.root.dataset.cfxAdaptiveDrawing === drawing", drawing);
            Assert.Equal(accepted, (await StateAsync(page)).ToJson());
            Assert.False(await page.Locator(Mark("test")).IsVisibleAsync());
            Assert.Equal(2, await page.Locator("[data-cfx-role=gantt-dependency]").EvaluateAllAsync<int>(
                "links => links.filter(link => getComputedStyle(link).display !== 'none').length"));
        }

        // The host renders what it accepted; the editor carries on from there with the same task IDs.
        var saved = (await StateAsync(page)).ApplyTo(Plan());
        await page.EvaluateAsync("html => editor.update(html)", saved.ToInteractiveHtmlFragmentWithoutAssets(Options));
        await page.Locator(Mark("design")).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowLeft");
        Assert.Equal((6, 13), (Days(Only(await StateAsync(page), "design").Start), Days(Only(await StateAsync(page), "design").End!.Value)));
        await AssertMatchesCSharpAsync(new HtmlBrowserSessionView(page, 940, 560), saved);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheOnlyConnectorAppearsWhenAnEditGivesItRoom() {
        if (!Enabled) return;
        Assert.Contains("data-cfx-geometry-status=\"insufficient-space\"", ScheduleEditTaskStateTests.Blocked().ToSvg(), StringComparison.Ordinal);
        void Options(HtmlChartInteractionOptions options) { Edit(options); options.ScheduleEditing.SnapMinutes = 1440; }
        await using var session = await OpenAsync(ScheduleEditTaskStateTests.Blocked().ToInteractiveHtmlPage(Options), 740, 400);
        var page = await StartAsync(session.Page);
        var day = (await BoxAsync(page, Mark("prepare"))).Width / 2;
        // A line segment, even one without length, would paint a round dot as wide as the stroke.
        var line = page.Locator("[data-cfx-role=gantt-dependency-line]");
        Assert.DoesNotContain("L", await page.Locator("[data-cfx-role=gantt-dependency] path").EvaluateAllAsync<string>("paths => paths.map(path => path.getAttribute('d')).join(' ')"), StringComparison.Ordinal);
        await DragAsync(page, Mark("switch"), day * 11);
        Assert.True(await line.EvaluateAsync<double>("path => path.getTotalLength()") > 20);
        Assert.NotEqual("none", await line.EvaluateAsync<string>("path => getComputedStyle(path).stroke"));
        await AssertMatchesCSharpAsync(new HtmlBrowserSessionView(page, 740, 400), ScheduleEditTaskStateTests.Blocked());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ASegmentRemovedFromARunStaysRemovedAcrossAnAdaptiveRedraw() {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScheduleEditTaskStateTests.States().ToInteractiveHtmlPage(options => {
            Edit(options);
            options.ScheduleEditing.SnapMinutes = 60;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
        }), 940, 440);
        var page = await StartAsync(session.Page);
        var original = await BoxAsync(page, Mark("api"));
        var hour = original.Width / 8;
        // Shorten the run past its first segment, then drag it back to the bounds it was drawn with.
        await DragAsync(page, Mark("api"), hour * 7, at: "start");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => changes.at(-1).item.source"));
        await DragAsync(page, Mark("api"), -hour * 7, at: "start");
        Assert.Equal(original.Width, (await BoxAsync(page, Mark("api"))).Width, 1f);
        Assert.Equal(new int?[] { 1, 2, 3 }, (await StateAsync(page)).Lanes.Single(lane => lane.Id == "api").Items.Select(item => item.Source));
        var accepted = (await StateAsync(page)).ToJson();
        foreach (var (width, drawing) in new[] { (480, "narrow"), (940, "wide") }) {
            await page.SetViewportSizeAsync(width, 440);
            await page.WaitForFunctionAsync("drawing => editor.root.dataset.cfxAdaptiveDrawing === drawing", drawing);
            Assert.Equal(accepted, (await StateAsync(page)).ToJson());
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SegmentsMoveResizeRegroupAndKeepEverySourceInARun() {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScheduleEditTaskStateTests.States().ToInteractiveHtmlPage(options => {
            Edit(options);
            options.ScheduleEditing.SnapMinutes = 60;
        }), 940, 440);
        var page = await StartAsync(session.Page);
        var view = new HtmlBrowserSessionView(page, 940, 440);
        var hour = (await BoxAsync(page, Mark("api"))).Width / 8;
        double Hours(double value) => Math.Round(Days(value) * 24, 2);
        async Task<string> LaneAsync(string id) => string.Join(" ", (await StateAsync(page)).Lanes.Single(lane => lane.Id == id).Items
            .Select(item => (item.SourceLane is null ? "new" : item.SourceLane + item.Source) + "=" + Hours(item.Start) + "-" + Hours(item.End!.Value)));

        // Shortening a run past its first segment drops that segment only; the run reports what it still joins.
        await page.Locator(Mark("api")).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal("api0=1-7 api1=7-9 api2=8-10 api3=12-24", await LaneAsync("api"));
        Assert.Equal(new[] { 0, 1 }, await page.EvaluateAsync<int[]>("() => changes.at(-1).item.sources"));
        await page.Keyboard.PressAsync("Alt+ArrowLeft");
        await DragAsync(page, Mark("api"), hour * 7, at: "start");
        Assert.Equal("api1=7-8 api2=8-10 api3=12-24", await LaneAsync("api"));
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.States());

        // The outage moves to the other lane by pointer, then back by keyboard.
        var api = await BoxAsync(page, Mark("api", 2)); var db = await BoxAsync(page, Mark("db"));
        await DragAsync(page, Mark("api", 2), hour * 3, db.Y - api.Y);
        Assert.Equal("db0=1-9 api2=11-13", await LaneAsync("db"));
        Assert.Equal("Timeout", (await StateAsync(page)).ApplyTo(ScheduleEditTaskStateTests.States()).Series[1].StateTimelineSegments[1].Detail);
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.States());
        await page.Locator("[data-cfx-role=state-timeline-segment][data-cfx-status=down]").FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowUp");
        Assert.Equal("api1=7-8 api2=11-13 api3=12-24", await LaneAsync("api"));
        Assert.Equal("down", await page.EvaluateAsync<string>("() => document.activeElement.dataset.cfxStatus"));

        // New segments use the drawing's own band, and Delete removes one.
        await page.Mouse.DblClickAsync(db.X + db.Width + (float)hour * 4, db.Y + db.Height / 2);
        Assert.StartsWith("db0=1-9 new=", await LaneAsync("db"), StringComparison.Ordinal);
        await AssertMatchesCSharpAsync(view, ScheduleEditTaskStateTests.States());
        await page.Locator(Mark("db")).FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        Assert.StartsWith("new=", await LaneAsync("db"), StringComparison.Ordinal);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task MixedSchedulesKeepEachKindInItsOwnLanesAndRouteLinksAroundMovedBars() {
        if (!Enabled) return;
        Chart Mixed() {
            var chart = Chart.Create().Size(900, 420).Title("Release").StateCategories(
                new ChartStateCategory("up", "Up", ChartColor.FromHex("#218A63")), new ChartStateCategory("work", "Work", ChartColor.FromHex("#2563eb")));
            chart.XAxis(axis => axis.Bounds(Day.ToOADate(), Day.AddDays(20).ToOADate()));
            var first = ChartSeries.CreateGanttTask(new ChartSeriesId("first"), "Prepare", Day.AddDays(1).ToOADate(), Day.AddDays(5).ToOADate());
            var last = ChartSeries.CreateGanttTask(new ChartSeriesId("last"), "Switch", Day.AddDays(8).ToOADate(), Day.AddDays(12).ToOADate());
            return chart.AddSeries(first)
                .AddGanttLane("Crew", new[] { new ChartGanttLaneItem(Day.AddDays(13), Day.AddDays(16), "work") }, id: new ChartSeriesId("crew"))
                .AddStateTimelineLane("Site", new[] { new ChartStateTimelineSegment(Day.AddDays(14), Day.AddDays(18), "up") }, id: new ChartSeriesId("site"))
                .AddSeries(last).AddGanttDependency(first, last);
        }
        void Options(HtmlChartInteractionOptions options) { Edit(options); options.ScheduleEditing.SnapMinutes = 1440; }
        await using var session = await OpenAsync(Mixed().ToInteractiveHtmlPage(Options), 940, 520);
        var page = await StartAsync(session.Page);
        var view = new HtmlBrowserSessionView(page, 940, 520);
        await AssertMatchesCSharpAsync(view, Mixed());
        var day = (await BoxAsync(page, Mark("first"))).Width / 4;
        // The crew bar lands on the connector's vertical run; dropping it on another kind of lane keeps it in its own.
        var crew = await BoxAsync(page, Mark("crew")); var site = await BoxAsync(page, Mark("site"));
        await DragAsync(page, Mark("crew"), -day * 6, site.Y - crew.Y);
        Assert.Equal((7, 10), (Days(Only(await StateAsync(page), "crew").Start), Days(Only(await StateAsync(page), "crew").End!.Value)));
        await AssertMatchesCSharpAsync(view, Mixed());
        await DragAsync(page, Mark("site"), -day * 8);
        await AssertMatchesCSharpAsync(view, Mixed());
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClassicSectionsCollapseAndKeepTheirStateAcrossUpdatesPrintAndExport(bool reversedRows) {
        if (!Enabled) return;
        var html = ScheduleEditTaskStateTests.Tasks(reversed: reversedRows).ToInteractiveHtmlPage(Edit);
        await using var session = await OpenAsync(html, 940, 560);
        var page = await StartAsync(session.Page);
        const string plan = "[data-cfx-lane-header][data-cfx-lane-group-id=Plan]", deliver = "[data-cfx-lane-header][data-cfx-lane-group-id=Deliver]";
        const string band = "[data-section=Plan] [data-cfx-role=gantt-section-band]";
        async Task<double> TopAsync(string selector) => await page.Locator(selector).EvaluateAsync<double>("node => node.getBoundingClientRect().top");
        async Task<double> HeightAsync(string selector) => await page.Locator(selector).EvaluateAsync<double>("node => node.getBoundingClientRect().height");
        var expanded = (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText();
        var row = await HeightAsync(band) / 2;
        var (buildTop, bandTop) = (await TopAsync(Mark("build")), await TopAsync(band));

        await page.Locator(plan).ClickAsync();
        Assert.Equal("false", await page.Locator(plan).GetAttributeAsync("aria-expanded"));
        Assert.Equal("Plan", await page.Locator(plan).GetAttributeAsync("aria-label"));
        Assert.False(await page.Locator(Mark("design")).IsVisibleAsync());
        // One row stays for the section name, so the rows after it close up by the other one.
        var direction = reversedRows ? 1 : -1;
        Assert.Equal(row, await HeightAsync(band), 0);
        Assert.Equal(bandTop + (reversedRows ? row : 0), await TopAsync(band), 0);
        Assert.Equal(buildTop + direction * row, await TopAsync(Mark("build")), 0);
        var label = await page.Locator(plan).BoundingBoxAsync(); var area = await page.Locator(band).BoundingBoxAsync();
        Assert.InRange(label!.Y + label.Height / 2, area!.Y + area.Height / 2 - 3, area.Y + area.Height / 2 + 3);
        Assert.Equal(new[] { false, false, true, true }, await page.Locator("[data-cfx-role=gantt-dependency]").EvaluateAllAsync<bool[]>(
            "links => links.map(link => getComputedStyle(link).display !== 'none')"));

        // Editing below a collapsed section keeps the visible connector on its bars.
        await page.Locator(Mark("test")).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        var tip = await page.EvaluateAsync<double>("""
            () => {
              const arrow = document.querySelector('[data-cfx-successor-id=test] [data-cfx-role=gantt-dependency-arrow]').getBoundingClientRect();
              const bar = document.querySelector('[data-cfx-role=gantt-task][data-cfx-series-key=test] [data-cfx-role=gantt-task-shape]').getBoundingClientRect();
              return Math.min(Math.abs(arrow.bottom - bar.top), Math.abs(arrow.right - bar.left));
            }
            """);
        Assert.InRange(tip, 0, 2);
        await page.Keyboard.PressAsync("Alt+ArrowLeft");

        await page.EvaluateAsync("() => dispatchEvent(new Event('beforeprint'))");
        Assert.True(await page.Locator(Mark("design")).IsVisibleAsync());
        await page.EvaluateAsync("() => dispatchEvent(new Event('afterprint'))");
        Assert.False(await page.Locator(Mark("design")).IsVisibleAsync());
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-export=svg]").EvaluateAsync("button => button.click()"));
        var exported = XDocument.Load(await download.PathAsync() ?? throw new InvalidOperationException("No SVG download."));
        Assert.DoesNotContain(exported.Descendants(), node => node.Attribute("data-cfx-section-height") != null || node.Attribute("data-cfx-lane-shift") != null
            || ((string?)node.Attribute("class"))?.Contains("cfx-lane") == true);

        await page.EvaluateAsync("html => editor.update(html)", ScheduleEditTaskStateTests.Tasks(reversed: reversedRows).ToInteractiveHtmlFragmentWithoutAssets(Edit));
        Assert.False(await page.Locator(Mark("design")).IsVisibleAsync());
        Assert.Equal(row, await HeightAsync(band), 0);
        await page.Locator(deliver).FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.False(await page.Locator(Mark("ship")).IsVisibleAsync());
        await page.Keyboard.PressAsync("Enter");
        await page.EvaluateAsync("() => editor.setLaneGroupExpanded('Plan', true)");
        Assert.Equal(expanded, (await page.EvaluateAsync<JsonElement>(Drawing)).GetRawText());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ConnectorsKeepAvoidingReadOnlyTimelineRanges() {
        if (!Enabled) return;
        Chart Mixed() {
            var chart = Chart.Create().Size(700, 300).Title("Move");
            chart.XAxis(axis => axis.Bounds(Day.ToOADate(), Day.AddDays(20).ToOADate()));
            var pack = ChartSeries.CreateGanttTask(new ChartSeriesId("pack"), "Pack", Day.AddDays(1).ToOADate(), Day.AddDays(4).ToOADate());
            var unpack = ChartSeries.CreateGanttTask(new ChartSeriesId("unpack"), "Unpack", Day.AddDays(8).ToOADate(), Day.AddDays(12).ToOADate());
            return chart.AddSeries(pack).AddTimelineItem("Freeze", Day.AddDays(6), Day.AddDays(10)).AddSeries(unpack).AddGanttDependency(pack, unpack);
        }
        await using var session = await OpenAsync(Mixed().ToInteractiveHtmlPage(options => { Edit(options); options.ScheduleEditing.SnapMinutes = 1440; }), 740, 400);
        var page = await StartAsync(session.Page);
        await DragAsync(page, Mark("pack"), (await BoxAsync(page, Mark("pack"))).Width / 3, at: "end");
        Assert.Equal(5, Days(Only(await StateAsync(page), "pack").End!.Value));
        await AssertMatchesCSharpAsync(new HtmlBrowserSessionView(page, 740, 400), Mixed());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ConnectorsAvoidLanePointsWhereTheCSharpRenderDoes() {
        if (!Enabled) return;
        Chart Mixed() {
            var chart = Chart.Create().Size(700, 300).Title("Move").StateCategories(new ChartStateCategory("gate", "Gate", ChartColor.FromHex("#2563eb")));
            chart.XAxis(axis => axis.Bounds(Day.ToOADate(), Day.AddDays(20).ToOADate()));
            var pack = ChartSeries.CreateGanttTask(new ChartSeriesId("pack"), "Pack", Day.AddDays(1).ToOADate(), Day.AddDays(4).ToOADate());
            var unpack = ChartSeries.CreateGanttTask(new ChartSeriesId("unpack"), "Unpack", Day.AddDays(8).ToOADate(), Day.AddDays(12).ToOADate());
            return chart.AddSeries(pack).AddGanttLane("Gate", new[] { ChartGanttLaneItem.At(Day.AddDays(8), "gate") }, id: new ChartSeriesId("gate"))
                .AddSeries(unpack).AddGanttDependency(pack, unpack);
        }
        await using var session = await OpenAsync(Mixed().ToInteractiveHtmlPage(options => { Edit(options); options.ScheduleEditing.SnapMinutes = 360; }), 740, 400);
        var page = await StartAsync(session.Page);
        var view = new HtmlBrowserSessionView(page, 740, 400);
        // Walk the successor past the point, so the connector's run passes both beside and through it.
        await page.Locator(Mark("unpack")).FocusAsync();
        for (var step = 0; step < 4; step++) {
            await page.Keyboard.PressAsync("Alt+ArrowRight");
            await AssertMatchesCSharpAsync(view, Mixed());
        }
        await page.Locator(Mark("gate")).FocusAsync();
        for (var step = 0; step < 4; step++) {
            await page.Keyboard.PressAsync("Alt+ArrowRight");
            await AssertMatchesCSharpAsync(view, Mixed());
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("Cutover window")]
    [InlineData("Design phase, owned by Ops")]
    public async Task AnEditedTaskReportsItsDatesAndProgressAfterItsAuthoredLabel(string label) {
        if (!Enabled) return;
        var chart = ScheduleEditTaskStateTests.Tasks();
        var design = chart.Series.Single(series => series.Id.Value == "design");
        design.UpdateGanttItem(0, design.GanttItems[0].WithMarkOptions(new ChartMarkOptions(accessibleLabel: label)));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => { Edit(options); options.ScheduleEditing.SnapMinutes = 1440; }), 940, 560);
        var page = session.Page;
        Assert.Equal(label, await page.Locator(Mark("design")).GetAttributeAsync("aria-label"));
        await page.Locator(Mark("design")).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal(label + " · 2026-10-11 – 2026-10-18, 60%", await page.Locator(Mark("design")).GetAttributeAsync("aria-label"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task OnlyEditableKindsShowTheGrabCursor() {
        if (!Enabled) return;
        // The new item's category shares its name with an editing target that is switched off.
        var chart = Chart.Create().Size(700, 300).Title("Crew").StateCategories(new ChartStateCategory("GanttTasks", "Work", ChartColor.FromHex("#2563eb")));
        chart.AddGanttTask("Prepare", Day, Day.AddDays(4), id: new ChartSeriesId("prepare"));
        chart.AddGanttLane("Crew", new[] { new ChartGanttLaneItem(Day.AddDays(5), Day.AddDays(9), "GanttTasks") }, id: new ChartSeriesId("crew"));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            Edit(options);
            options.ScheduleEditing.Targets = HtmlChartScheduleEditingTargets.GanttLanes;
            options.ScheduleEditing.NewItemCategory = "GanttTasks";
        }), 740, 400);
        async Task<string> CursorAsync(string mark) => await session.Page.Locator(mark).EvaluateAsync<string>("node => getComputedStyle(node).cursor");
        Assert.Equal("grab", await CursorAsync(Mark("crew")));
        Assert.NotEqual("grab", await CursorAsync(Mark("prepare")));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(HtmlChartTextPresentation.Automatic, false)]
    [InlineData(HtmlChartTextPresentation.Browser, false)]
    [InlineData(HtmlChartTextPresentation.NativeContours, false)]
    [InlineData(HtmlChartTextPresentation.NativeContours, true)]
    public async Task ACollapsedSectionShowsOnlyTheNameLinesThatFitItsRow(HtmlChartTextPresentation text, bool mixed) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(460, 230).Title("Plan");
        for (var index = 0; index < 8; index++)
            chart.AddGanttTask("Task number " + index, Day.AddDays(index), Day.AddDays(index + 3), group: index < 4 ? "Discovery and technical planning" : "Delivery");
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => { Edit(options); options.TextPresentation = text; }), 500, 330);
        var page = session.Page;
        const string ink = """
            () => {
              const box = node => { const { top, bottom } = node.getBoundingClientRect(); return { top, bottom }; };
              const section = document.querySelector('[data-section^=Discovery]');
              const lines = Array.from(section.querySelectorAll('[data-cfx-role=gantt-section-label] > *')).filter(node => getComputedStyle(node).display !== 'none').map(box);
              const band = box(section.querySelector('[data-cfx-role=gantt-section-band]'));
              return [lines.length, Math.min(...lines.map(line => line.top)) - band.top, band.bottom - Math.max(...lines.map(line => line.bottom))];
            }
            """;
        // A line whose glyphs have no outlines, such as a color glyph, falls back to text beside glyph-only lines.
        if (mixed) await page.EvaluateAsync("""
            () => {
              const line = document.querySelector('[data-section^=Discovery] [data-cfx-role=gantt-section-label]').children[1];
              const text = document.createElementNS('http://www.w3.org/2000/svg', 'text');
              const [x, y] = line.querySelector('use').getAttribute('transform').match(/-?[\d.]+/g).slice(-2);
              text.setAttribute('x', x); text.setAttribute('y', y); text.setAttribute('font-size', line.getAttribute('font-size'));
              text.textContent = line.dataset.cfxInkLine;
              line.replaceWith(text);
            }
            """);
        var expanded = await page.EvaluateAsync<double[]>(ink);
        Assert.Equal(3, expanded[0]);
        var header = page.Locator("[data-cfx-lane-header]").First;
        await header.ClickAsync();
        var collapsed = await page.EvaluateAsync<double[]>(ink);
        Assert.Equal(1, collapsed[0]);
        Assert.InRange(collapsed[1], 0, 10); Assert.InRange(collapsed[2], 0, 10);
        Assert.Equal("Discovery and technical planning", await header.GetAttributeAsync("aria-label"));
        await header.ClickAsync();
        Assert.Equal(expanded, await page.EvaluateAsync<double[]>(ink));
        AssertNoConsoleErrors(session);
    }
}
