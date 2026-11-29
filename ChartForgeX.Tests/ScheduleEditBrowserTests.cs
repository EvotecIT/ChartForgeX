using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Pointer and keyboard Gantt lane editing with host validation, and the accepted state rendered back in C#.</summary>
public sealed class ScheduleEditBrowserTests {
    private static string Item(string lane, int point) => "[data-cfx-role=\"gantt-lane-item\"][data-cfx-lane-id=\"" + lane + "\"][data-cfx-point=\"" + point + "\"]";

    private static async Task<(float X, float Y, float Width, float Height)> BoxAsync(IPage page, string selector) {
        var box = await page.Locator(selector + " [data-cfx-role=\"gantt-lane-item-shape\"]").BoundingBoxAsync() ?? throw new InvalidOperationException("No item box.");
        return (box.X, box.Y, box.Width, box.Height);
    }

    private static Task<JsonElement> StateAsync(IPage page) => page.EvaluateAsync<JsonElement>("() => editor.getScheduleState()");

    private static double Hours(JsonElement item, string name) => Math.Round(DateTime.FromOADate(item.GetProperty(name).GetDouble()).Subtract(new DateTime(2026, 10, 27)).TotalHours, 2);

    private static JsonElement Lane(JsonElement state, string id) => state.GetProperty("lanes").EnumerateArray().Single(lane => lane.GetProperty("id").GetString() == id);

    [BrowserFact]
    public async Task HostApprovedPointerAndKeyboardEditsExportAStateThatCSharpRendersBack() {
        if (!Enabled) return;
        var html = ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => { options.ScheduleEditing.Enabled = true; options.ScheduleEditing.SnapMinutes = 60; });
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); window.edits = []; window.changes = []; window.rejected = [];"
            + "document.body.addEventListener('cfxscheduleedit', event => { edits.push(event.detail); if (window.vetoNext) { window.vetoNext = false; event.preventDefault(); } });"
            + "document.body.addEventListener('cfxschedulechange', event => changes.push(event.detail)); document.body.addEventListener('cfxscheduleeditrejected', event => rejected.push(event.detail)); }");
        var state = await StateAsync(page);
        Assert.Equal(new[] { "dc1", "dc2", "dc3" }, state.GetProperty("lanes").EnumerateArray().Select(lane => lane.GetProperty("id").GetString()));

        // Pointer move: drag DC1's patch one hour (snap = 60 minutes) to the right.
        var patch = await BoxAsync(page, Item("dc1", 0));
        var hour = patch.Width / 3;
        await page.Mouse.MoveAsync(patch.X + patch.Width / 2, patch.Y + patch.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(patch.X + patch.Width / 2 + hour, patch.Y + patch.Height / 2, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        var dc1 = Lane(await StateAsync(page), "dc1").GetProperty("items");
        Assert.Equal(2, Hours(dc1[0], "start")); Assert.Equal(5, Hours(dc1[0], "end"));
        Assert.Equal("move", (await page.EvaluateAsync<string>("() => changes.at(-1).operation")));

        // Pointer resize: drag the right edge one hour further.
        patch = await BoxAsync(page, Item("dc1", 0));
        await page.Mouse.MoveAsync(patch.X + patch.Width - 2, patch.Y + patch.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(patch.X + patch.Width - 2 + hour, patch.Y + patch.Height / 2, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        dc1 = Lane(await StateAsync(page), "dc1").GetProperty("items");
        Assert.Equal(2, Hours(dc1[0], "start")); Assert.Equal(6, Hours(dc1[0], "end"));

        // A host veto through the cancelable event leaves the state as it was; Escape cancels a drag in progress.
        await page.EvaluateAsync("() => { window.vetoNext = true; }");
        patch = await BoxAsync(page, Item("dc1", 0));
        await page.Mouse.MoveAsync(patch.X + patch.Width / 2, patch.Y + patch.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(patch.X + patch.Width / 2 + hour, patch.Y + patch.Height / 2, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.Equal(2, Hours(Lane(await StateAsync(page), "dc1").GetProperty("items")[0], "start"));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => rejected.length"));
        var before = await BoxAsync(page, Item("dc1", 0));
        await page.Mouse.MoveAsync(before.X + before.Width / 2, before.Y + before.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(before.X + before.Width / 2 + hour * 2, before.Y + before.Height / 2, new MouseMoveOptions { Steps = 5 });
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        Assert.Equal(before.X, (await BoxAsync(page, Item("dc1", 0))).X, 1);
        Assert.Equal(2, Hours(Lane(await StateAsync(page), "dc1").GetProperty("items")[0], "start"));

        // Pointer regroup: drag DC1's reboot down onto DC3.
        var reboot = await BoxAsync(page, Item("dc1", 1));
        var dc3Row = await page.Locator("[data-cfx-role=\"schedule-row\"][data-cfx-lane-id=\"dc3\"]").BoundingBoxAsync();
        await page.Mouse.MoveAsync(reboot.X + reboot.Width / 2, reboot.Y + reboot.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(reboot.X + reboot.Width / 2, dc3Row!.Y + dc3Row.Height / 2, new MouseMoveOptions { Steps = 6 });
        await page.Mouse.UpAsync();
        var dc3 = Lane(await StateAsync(page), "dc3").GetProperty("items");
        Assert.Equal("dc1", dc3[0].GetProperty("sourceLane").GetString()); Assert.Equal(1, dc3[0].GetProperty("source").GetInt32());
        Assert.Equal("regroup", (await page.EvaluateAsync<string>("() => changes.at(-1).operation")));

        // Keyboard: a validator rejects edits past 22:00, Alt+arrows move and resize, Insert adds, Delete removes.
        await page.EvaluateAsync("() => editor.setScheduleValidator(edit => edit.item.end === null || edit.item.end <= 46322 + 22 / 24 + 1e-6 || 'After the window')");
        var backup = page.Locator(Item("dc2", 0));
        await backup.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        var dc2 = Lane(await StateAsync(page), "dc2").GetProperty("items");
        Assert.Equal(3, Hours(dc2[0], "start")); Assert.Equal(7, Hours(dc2[0], "end"));
        await page.Keyboard.PressAsync("Insert");
        Assert.Equal(2, Lane(await StateAsync(page), "dc2").GetProperty("items").GetArrayLength());
        Assert.True(await page.EvaluateAsync<bool>("() => document.activeElement.hasAttribute('data-cfx-schedule-item')"));
        await backup.FocusAsync();
        for (var step = 0; step < 16; step++) await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        Assert.Equal(22, Hours(Lane(await StateAsync(page), "dc2").GetProperty("items").EnumerateArray().Single(item => item.TryGetProperty("source", out _)), "end"));
        Assert.Equal("After the window", await page.EvaluateAsync<string>("() => rejected.at(-1).reason"));
        await page.Keyboard.PressAsync("Delete");
        dc2 = Lane(await StateAsync(page), "dc2").GetProperty("items");
        Assert.Equal(1, dc2.GetArrayLength()); Assert.False(dc2[0].TryGetProperty("source", out _));
        Assert.Equal("delete", await page.EvaluateAsync<string>("() => changes.at(-1).operation"));

        // Pointer add: double-click an empty part of DC3.
        var row = await page.Locator("[data-cfx-role=\"schedule-row\"][data-cfx-lane-id=\"dc3\"]").BoundingBoxAsync();
        var plot = await page.Locator(Item("dc1", 0) + " [data-cfx-role=\"gantt-lane-item-shape\"]").BoundingBoxAsync();
        await page.EvaluateAsync("() => { window.stageDoubleClicks = 0; editor.root.querySelector('.cfx-stage').addEventListener('dblclick', () => stageDoubleClicks++); }");
        await page.Mouse.DblClickAsync(plot!.X + 2, row!.Y + row.Height / 2);
        Assert.Equal(2, Lane(await StateAsync(page), "dc3").GetProperty("items").GetArrayLength());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => stageDoubleClicks"));

        // The exported state renders back through C# with the same lanes and items.
        var json = await page.EvaluateAsync<string>("() => JSON.stringify(editor.getScheduleState())");
        var chart = HtmlScheduleEditState.Parse(json).ApplyTo(ScheduleEditStateTests.Plan());
        Assert.Equal(new[] { 1, 1, 2 }, chart.Series.Select(series => series.GanttLaneItems.Count));
        Assert.Equal("Reboot", chart.Series[2].GanttLaneItems.Single(item => item.Label != null).Label);
        var rendered = chart.ToInteractiveHtmlFragmentWithoutAssets(options => options.ScheduleEditing.Enabled = true);
        await page.EvaluateAsync("html => editor.update(html)", rendered);
        var reloaded = await StateAsync(page);
        Assert.Equal(new[] { 1, 1, 2 }, reloaded.GetProperty("lanes").EnumerateArray().Select(lane => lane.GetProperty("items").GetArrayLength()));
        Assert.Equal(4, await page.Locator("[data-cfx-role=\"gantt-lane-item\"]").CountAsync());
        var rerendered = page.Locator(Item("dc2", 0));
        await rerendered.FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        await page.EvaluateAsync("() => editor.setScheduleValidator(() => 'Host veto')");
        await page.EvaluateAsync("html => editor.update(html)", rendered);
        await rerendered.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal("Host veto", await page.EvaluateAsync<string>("() => rejected.at(-1).reason"));
        Assert.Equal(reloaded.ToString(), (await StateAsync(page)).ToString());
        Assert.Contains("gantt-lane-item", chart.ToSvg(), StringComparison.Ordinal);
        Assert.True(chart.ToPng().Length > 1000);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EditedChartWithHiddenLaneLabelsAndClippedItemsKeepsTheFullAuthoredSchedule() {
        if (!Enabled) return;
        var chart = ScheduleEditStateTests.Plan();
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        // Use fractional OLE dates directly to exercise more precision than the SVG's display attributes retain.
        var precise = day.AddHours(1).ToOADate() + 1000d / TimeSpan.TicksPerDay;
        chart.Series[0].UpdateGanttLaneItem(0, new ChartGanttLaneItem(precise, day.AddHours(4).ToOADate(), "planned", "Patch"));
        chart.Options.YAxis.Visible = false;
        chart.Options.XAxis.Max = day.AddHours(5.5).ToOADate();
        var html = chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        var visible = page.Locator(Item("dc2", 0));
        await visible.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        var state = await StateAsync(page);
        var applied = HtmlScheduleEditState.Parse(state.GetRawText()).ApplyTo(chart);
        Assert.Equal(new[] { 2, 1, 0 }, applied.Series.Select(lane => lane.GanttLaneItems.Count));
        Assert.Equal(precise, applied.Series[0].GanttLaneItems[0].Start);
        Assert.Equal("Reboot", applied.Series[0].GanttLaneItems[1].Label);
        Assert.Equal(2.25, Hours(Lane(state, "dc2").GetProperty("items")[0], "start"));
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        Assert.Empty(Lane(await StateAsync(page), "dc2").GetProperty("items").EnumerateArray());
        Assert.Single(Lane(await StateAsync(page), "dc3").GetProperty("items").EnumerateArray());
        var emptySpace = await page.EvaluateAsync<float[]>("""
            () => {
              const source = JSON.parse(editor.root.dataset.cfxScheduleSource);
              const row = source.rows.find(row => row.id === 'dc3');
              const plot = JSON.parse(editor.root.dataset.cfxPreparedChart).dataProjection.plotBounds;
              const screen = editor.root.querySelector('.cfx-stage svg').getScreenCTM();
              const point = new DOMPoint(plot.x + plot.width * .1, (row.top + row.bottom) / 2).matrixTransform(screen);
              return [point.x, point.y];
            }
            """);
        await page.Mouse.DblClickAsync(emptySpace[0], emptySpace[1]);
        Assert.Equal(2, Lane(await StateAsync(page), "dc3").GetProperty("items").GetArrayLength());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RegroupedMarkFollowsTheDestinationGroupAndSkipsCollapsedLanes() {
        if (!Enabled) return;
        var html = LaneGroupTests.SiteServiceHosts().ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        await using var session = await OpenAsync(html, 760, 480);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        var moved = page.Locator("[data-cfx-role=\"gantt-lane-item\"][data-cfx-series-key=\"dc2\"]");
        await moved.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        Assert.Equal("dc3", await moved.GetAttributeAsync("data-cfx-lane-id"));
        var state = await StateAsync(page);
        Assert.Equal(2, Lane(state, "dc3").GetProperty("items").GetArrayLength());
        Assert.Single(Lane(state, "ns1").GetProperty("items").EnumerateArray());
        await page.EvaluateAsync("() => editor.setLaneGroupExpanded('site/waw', false)");
        Assert.True(await moved.IsVisibleAsync());
        await page.EvaluateAsync("() => editor.setLaneGroupExpanded('site/krk', false)");
        Assert.False(await moved.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DoubleClickOnAStateTimelineRowDoesNotAddToTheAdjacentGanttLane() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = ScheduleEditStateTests.Plan().AddStateTimelineLane("Service",
            new[] { new ChartStateTimelineSegment(day, day.AddHours(1), "planned") }, id: new ChartSeriesId("service"));
        var html = chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        var before = await StateAsync(page);
        var row = await page.Locator("[data-cfx-role=\"schedule-row\"][data-cfx-lane-id=\"service\"]").BoundingBoxAsync();
        var gantt = await BoxAsync(page, Item("dc1", 1));
        await page.Mouse.DblClickAsync(gantt.X + gantt.Width / 2, row!.Y + row.Height / 2);
        var after = await StateAsync(page);
        Assert.Equal(new[] { "dc1", "dc2", "dc3" }, after.GetProperty("lanes").EnumerateArray().Select(lane => lane.GetProperty("id").GetString()));
        Assert.Equal(before.GetRawText(), after.GetRawText());
        var applied = HtmlScheduleEditState.Parse(after.GetRawText()).ApplyTo(chart);
        Assert.Single(applied.Series[3].StateTimelineSegments);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AddedBarStaysInThePlotAndNavigableWhileAdaptiveDrawingsKeepAcceptedState() {
        if (!Enabled) return;
        var html = ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.NewItemMinutes = 240;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
            options.Tooltip.PinOnSelect = true;
        });
        await using var session = await OpenAsync(html, 850, 480);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        var backup = page.Locator(Item("dc2", 0));
        await backup.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        await page.Keyboard.PressAsync("Insert");
        var added = page.Locator("[data-cfx-schedule-item]");
        Assert.True(await added.EvaluateAsync<bool>("node => node === document.activeElement"));
        var before = await StateAsync(page);
        Assert.True(Hours(Lane(before, "dc2").GetProperty("items")[1], "end") > 8);
        Assert.True(await added.EvaluateAsync<bool>("""
            node => {
              const bounds = JSON.parse(editor.root.dataset.cfxPreparedChart).dataProjection.plotBounds;
              const rect = node.querySelector('rect');
              return rect.width.baseVal.value > 0 && rect.x.baseVal.value + rect.width.baseVal.value <= bounds.x + bounds.width + .001;
            }
            """));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.False(await added.EvaluateAsync<bool>("node => node === document.activeElement"));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.True(await added.EvaluateAsync<bool>("node => node === document.activeElement"));
        var start = await added.GetAttributeAsync("data-cfx-meta-start");
        Assert.Contains(start!, await TooltipTextAsync(page));
        Assert.Equal(await added.GetAttributeAsync("aria-label"), await page.Locator("[data-cfx-live]").TextContentAsync());
        await page.Keyboard.PressAsync("Enter");
        Assert.Single((await page.EvaluateAsync<JsonElement>("() => editor.getSelection()")).EnumerateArray());
        Assert.Equal("true", await page.Locator(".cfx-interactive-chart").GetAttributeAsync("data-cfx-tooltip-pinned"));
        await page.Keyboard.PressAsync("Space");
        Assert.Empty((await page.EvaluateAsync<JsonElement>("() => editor.getSelection()")).EnumerateArray());
        await added.Locator("rect").ClickAsync();
        var clicked = Assert.Single((await page.EvaluateAsync<JsonElement>("() => editor.getSelection()")).EnumerateArray());
        Assert.Equal(await added.GetAttributeAsync("data-cfx-target-id"), clicked.GetProperty("targetId").GetString());
        Assert.Equal("true", await page.Locator(".cfx-interactive-chart").GetAttributeAsync("data-cfx-tooltip-pinned"));
        await added.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await page.Locator(Item("dc1", 0)).FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        await added.FocusAsync();
        var accepted = (await StateAsync(page)).GetRawText();
        foreach (var (width, drawing) in new[] { (480, "narrow"), (850, "wide") }) {
            await page.SetViewportSizeAsync(width, 480);
            await page.WaitForFunctionAsync("drawing => editor.root.dataset.cfxAdaptiveDrawing === drawing", drawing);
            Assert.Equal(accepted, (await StateAsync(page)).GetRawText());
            Assert.True(await added.EvaluateAsync<bool>("node => node === document.activeElement"));
            Assert.False(await page.Locator(Item("dc1", 0)).IsVisibleAsync());
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task BrushOwnsItsDragAndDeletingAnItemUpdatesSelectionAndComparison() {
        if (!Enabled) return;
        var html = ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.Interaction.Enable(ChartInteractionFeatures.Brush);
        });
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        await page.EvaluateAsync("() => { const root = document.querySelector('.cfx-interactive-chart'); window.editor = ChartForgeXCharts.get(root);"
            + "window.selectionCounts = []; window.comparisonCounts = []; root.addEventListener('cfxselectionchange', e => selectionCounts.push(e.detail.targets.length));"
            + "root.addEventListener('cfxcompare', e => comparisonCounts.push(e.detail.count)); }");
        var brush = page.Locator("[data-cfx-mode-button=\"brush\"]");
        await brush.PressAsync("Enter");
        var before = (await StateAsync(page)).GetRawText();
        var bar = await BoxAsync(page, Item("dc1", 0));
        await page.Mouse.MoveAsync(bar.X + bar.Width / 2, bar.Y + bar.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(bar.X + bar.Width * .75f, bar.Y + bar.Height * .75f, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.Equal(before, (await StateAsync(page)).GetRawText());
        await brush.PressAsync("Enter");
        var item = page.Locator(Item("dc1", 0));
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal(1.25, Hours(Lane(await StateAsync(page), "dc1").GetProperty("items")[0], "start"));
        await page.EvaluateAsync("() => editor.select({seriesKeys: ['dc1', 'dc2']}, {mode:'replace'})");
        Assert.Equal(3, await page.EvaluateAsync<int>("() => editor.getSelection().length"));
        await page.Keyboard.PressAsync("Delete");
        Assert.Equal(2, await page.EvaluateAsync<int>("() => editor.getSelection().length"));
        Assert.Equal(2, await page.EvaluateAsync<int>("() => selectionCounts.at(-1)"));
        Assert.Equal(2, await page.EvaluateAsync<int>("() => comparisonCounts.at(-1)"));
        Assert.False(await item.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ReentrantCallbacksCannotPublishAnEditAheadOfTheCurrentChange() {
        if (!Enabled) return;
        var html = ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("dc1", 0));
        await item.FocusAsync();
        await item.EvaluateAsync("""
            mark => {
              window.editor = ChartForgeXCharts.get(mark.closest('.cfx-interactive-chart'));
              editor.select({seriesKeys: ['dc1']});
              window.changes = [];
              const nestedEdit = () => mark.dispatchEvent(new KeyboardEvent('keydown', {
                key: 'ArrowRight', altKey: true, bubbles: true, cancelable: true
              }));
              editor.root.addEventListener('cfxcompare', nestedEdit, { once: true });
              editor.root.addEventListener('cfxschedulechange', nestedEdit, { once: true });
              editor.root.addEventListener('cfxschedulechange', event => changes.push(event.detail.state.lanes[0].items[0]));
            }
            """);
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        var first = Assert.Single((await page.EvaluateAsync<JsonElement>("() => changes")).EnumerateArray());
        Assert.Equal(1.25, Hours(first, "start"));
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        var starts = (await page.EvaluateAsync<JsonElement>("() => changes")).EnumerateArray().Select(change => Hours(change, "start"));
        Assert.Equal(new[] { 1.25, 1.5 }, starts);
        Assert.Equal(1.5, Hours(Lane(await StateAsync(page), "dc1").GetProperty("items")[0], "start"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("compare")]
    [InlineData("selection")]
    [InlineData("tooltip")]
    public async Task StandaloneReportEditorUsesHostValidationAndStopsWhenACallbackUpdatesTheChart(string callback) {
        if (!Enabled) return;
        var chart = ScheduleEditStateTests.Plan();
        void Configure(HtmlChartInteractionOptions options) {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.ReportReview;
            options.ScheduleEditing.Enabled = true;
            options.Tooltip.PinOnSelect = true;
        }
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Configure), 760, 420);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
              window.changes = 0;
              window.rejection = null;
              editor.root.addEventListener('cfxschedulechange', () => changes++);
              editor.root.addEventListener('cfxscheduleeditrejected', event => { rejection = event.detail.reason; });
              editor.setScheduleValidator(() => 'Host veto');
            }
            """);
        var before = (await StateAsync(page)).GetRawText();
        var mark = page.Locator(Item("dc1", 0));
        await mark.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal("Host veto", await page.EvaluateAsync<string>("() => rejection"));
        Assert.Equal(before, (await StateAsync(page)).GetRawText());

        if (callback == "tooltip") {
            await page.Keyboard.PressAsync("Enter");
            Assert.Equal("true", await page.Locator(".cfx-interactive-chart").GetAttributeAsync("data-cfx-tooltip-pinned"));
        }
        chart.Title("Replacement");
        await page.EvaluateAsync("""
            ({ html, callback }) => {
              editor.setScheduleValidator(null);
              editor.select({seriesKeys: ['dc1']});
              window.eventsAfterUpdate = [];
              let updated = false;
              editor.root.addEventListener('cfxupdated', () => { updated = true; });
              for (const name of ['cfxselectionchange', 'cfxcompare'])
                editor.root.addEventListener(name, () => { if (updated) eventsAfterUpdate.push(name); });
              const replace = () => { if (!updated) editor.update(html); };
              if (callback === 'tooltip') editor.setTooltipRenderer(() => { replace(); return 'Tooltip'; });
              else editor.root.addEventListener(callback === 'selection' ? 'cfxselect' : 'cfxcompare', replace, { once: true });
            }
            """, new { html = chart.ToInteractiveHtmlFragmentWithoutAssets(Configure), callback });
        await mark.FocusAsync();
        await page.Keyboard.PressAsync(callback == "selection" ? "Delete" : "Alt+ArrowRight");
        var root = page.Locator(".cfx-interactive-chart");
        Assert.Equal("Replacement", await root.GetAttributeAsync("aria-label"));
        Assert.Null(await root.GetAttributeAsync("data-cfx-tooltip-pinned"));
        Assert.Equal(before, (await StateAsync(page)).GetRawText());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => changes"));
        Assert.Empty(await page.EvaluateAsync<string[]>("() => eventsAfterUpdate"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task MovingAnAuthoredBarKeepsTheClipFixedAndUpdatesItsTimeReadouts() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(720, 300).XAxis(axis => axis.Bounds(day.ToOADate(), day.AddHours(8).ToOADate()))
            .AddGanttLane("Maintenance", new[] { new ChartGanttLaneItem(day.AddHours(2), day.AddHours(11), "planned", "Patch") },
                id: new ChartSeriesId("maintenance"));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.SnapMinutes = 60;
        });
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("maintenance", 0));
        var shape = item.Locator("[data-cfx-role=\"gantt-lane-item-shape\"]");
        var clipX = await shape.EvaluateAsync<double>("node => node.closest('[clip-path]').getScreenCTM().e");
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowLeft");
        Assert.Equal(clipX, await shape.EvaluateAsync<double>("node => node.closest('[clip-path]').getScreenCTM().e"), 3);
        await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
        Assert.Contains("01:00", await item.GetAttributeAsync("data-cfx-meta-start"));
        Assert.Contains("11:00", await item.GetAttributeAsync("data-cfx-meta-end"));
        Assert.Equal("10h", await item.GetAttributeAsync("data-cfx-meta-duration"));
        Assert.Contains("Patch", await item.GetAttributeAsync("aria-label"));
        Assert.Contains("01:00", await item.GetAttributeAsync("aria-label"));
        var box = await shape.BoundingBoxAsync();
        var outline = await page.Locator("[data-cfx-focus-ink]").BoundingBoxAsync();
        Assert.InRange(box!.X - outline!.X, 2f, 5f);
        Assert.InRange(outline.X + outline.Width - box.X - box.Width, 2f, 5f);
        await page.Mouse.MoveAsync(box!.X + box.Width * .75f, box.Y + box.Height / 2);
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-tooltip')?.innerText.includes('10h')");
        var tooltip = await TooltipTextAsync(page);
        Assert.Contains("01:00", tooltip);
        Assert.Contains("10h", tooltip);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AcceptingOverlappingIntervalsRepacksOnlyTheAffectedLane() {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.SnapMinutes = 60;
        }), 760, 420);
        var page = session.Page;
        var first = Item("dc1", 0);
        var second = Item("dc1", 1);
        var otherLane = await BoxAsync(page, Item("dc2", 0));
        await page.Locator(first).FocusAsync();
        for (var step = 0; step < 3; step++) await page.Keyboard.PressAsync("Alt+ArrowRight");
        var moved = await BoxAsync(page, first);
        var stationary = await BoxAsync(page, second);
        Assert.True(moved.X + moved.Width > stationary.X);
        Assert.True(moved.Y + moved.Height <= stationary.Y);
        Assert.Equal(otherLane.Y, (await BoxAsync(page, Item("dc2", 0))).Y, 1);
        await page.Keyboard.PressAsync("Insert");
        var added = await page.Locator("[data-cfx-schedule-shape]").BoundingBoxAsync();
        stationary = await BoxAsync(page, second);
        Assert.True(added!.X < stationary.X + stationary.Width);
        Assert.True(added.Y + added.Height <= stationary.Y || stationary.Y + stationary.Height <= added.Y);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ResizingCentersAnInsideCaptionAndHidesItWhenItCannotFit() {
        if (!Enabled) return;
        var chart = ScheduleEditStateTests.Plan();
        chart.Options.DataLabels.Placement = ChartDataLabelPlacement.Inside;
        var original = chart.Series[0].GanttLaneItems[0];
        chart.Series[0].UpdateGanttLaneItem(0, new ChartGanttLaneItem(original.Start, original.End, original.Category, "Planned service maintenance"));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true), 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("dc1", 0));
        var caption = item.Locator("[data-cfx-role='data-label']");
        Assert.True(await caption.IsVisibleAsync());
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        var bar = await BoxAsync(page, Item("dc1", 0));
        var fitted = await caption.BoundingBoxAsync();
        Assert.InRange(Math.Abs(bar.X + bar.Width / 2 - fitted!.X - fitted.Width / 2), 0f, 1f);
        for (var step = 0; step < 10; step++) await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        Assert.False(await caption.IsVisibleAsync());
        Assert.Contains("Planned service maintenance", await item.GetAttributeAsync("aria-label"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ResizeKeepsAnAuthoredOutlineWithItsBarAndAddUsesAnUnusedRegisteredColor() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(720, 300).XAxis(axis => axis.Bounds(day.ToOADate(), day.AddHours(8).ToOADate()))
            .StateCategories(new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb"), ChartStatePattern.Outlined),
                new ChartStateCategory("queued", "Queued", ChartColor.FromHex("#a65016")))
            .AddGanttLane("Maintenance", new[] { new ChartGanttLaneItem(day.AddHours(2), day.AddHours(6), "planned") },
                id: new ChartSeriesId("maintenance"));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.SnapMinutes = 60;
            options.ScheduleEditing.NewItemCategory = "queued";
        });
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("maintenance", 0));
        var outline = item.Locator("[data-cfx-role=\"gantt-lane-item-shape-outline\"]");
        var previous = (await outline.BoundingBoxAsync())!.Width;
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        var resized = await outline.BoundingBoxAsync();
        var fill = await BoxAsync(page, Item("maintenance", 0));
        Assert.True(resized!.Width < previous);
        Assert.InRange(Math.Abs(fill.X + fill.Width - resized.X - resized.Width), 0f, 1f);
        await page.Keyboard.PressAsync("Insert");
        var added = page.Locator("[data-cfx-schedule-shape]");
        Assert.Equal("#a65016", (await added.GetAttributeAsync("fill"))?.ToLowerInvariant());
        Assert.Contains("Queued", await page.Locator("[data-cfx-schedule-item]").GetAttributeAsync("aria-label"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartStatePattern.Outlined)]
    [InlineData(ChartStatePattern.Hatched)]
    [InlineData(ChartStatePattern.CrossHatched)]
    public async Task AddedBarKeepsItsCategoryPatternWhenResized(ChartStatePattern pattern) {
        if (!Enabled) return;
        var chart = ScheduleEditStateTests.Plan().StateCategories(
            new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb")),
            new ChartStateCategory("new", "New", ChartColor.FromHex("#a65016"), pattern),
            new ChartStateCategory("risky", "Risky", ChartColor.FromHex("#d4302f")));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.NewItemCategory = "new";
        });
        await using var session = await OpenAsync(html, 760, 420);
        var page = session.Page;
        await page.Locator(Item("dc1", 0)).FocusAsync();
        await page.Keyboard.PressAsync("Insert");
        var bar = page.Locator("[data-cfx-schedule-item]");
        var shape = bar.Locator("[data-cfx-schedule-shape]");
        if (pattern == ChartStatePattern.Outlined) {
            Assert.Equal("#a65016", (await shape.GetAttributeAsync("stroke"))?.ToLowerInvariant());
            Assert.Equal("3 2", await shape.GetAttributeAsync("stroke-dasharray"));
        } else {
            var hatch = bar.Locator("[data-cfx-schedule-hatch]");
            var lines = await bar.Locator("pattern path").GetAttributeAsync("d");
            Assert.Equal(pattern == ChartStatePattern.CrossHatched ? 4 : 3, lines!.Count(character => character == 'M'));
            Assert.Equal("url(#" + await bar.Locator("pattern").GetAttributeAsync("id") + ")", await hatch.GetAttributeAsync("fill"));
            await page.Keyboard.PressAsync("Alt+Shift+ArrowRight");
            Assert.Equal(await shape.GetAttributeAsync("width"), await hatch.GetAttributeAsync("width"));
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DelayedAssetBindsOneEditorAfterTheHostUpdatesTheChart(bool initiallyEditable) {
        if (!Enabled) return;
        var chart = ScheduleEditStateTests.Plan();
        void Configure(HtmlChartInteractionOptions options) {
            options.ExternalAssets = new HtmlAssetReferences("assets");
            options.ScheduleEditing.Enabled = true;
        }
        var options = new HtmlChartInteractionOptions();
        Configure(options);
        var assets = HtmlInteractiveAssetFiles.Charts(chart, options).ToDictionary(file => file.FileName);
        var html = chart.ToInteractiveHtmlPage(page => {
            Configure(page);
            page.ScheduleEditing.Enabled = initiallyEditable;
        });
        var replacement = chart.Title("Updated schedule").ToInteractiveHtmlFragmentWithoutAssets(Configure);
        await using var session = await OpenAsync(html, 760, 420, configurePageAsync: page =>
            page.RouteAsync("**/assets/*", async route => {
                var file = assets[Path.GetFileName(new Uri(route.Request.Url).LocalPath)];
                if (file.FileName.StartsWith("cfx-feature-schedule-edit.", StringComparison.Ordinal)) {
                    await page.EvaluateAsync("""
                        html => {
                          window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                          editor.update(html);
                          window.edits = 0;
                          editor.root.addEventListener('cfxscheduleedit', () => edits++);
                        }
                        """, replacement);
                }
                await route.FulfillAsync(new() { ContentType = file.ContentType, Body = file.Content });
            }));
        var page = session.Page;
        if (!initiallyEditable) {
            Assert.Equal(0, await page.Locator("script[data-cfx-feature='schedule-edit']").CountAsync());
            await page.EvaluateAsync("""
                html => {
                  const controller = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                  if (controller.getScheduleState() !== null) throw new Error('Editing is already enabled.');
                  controller.update(html);
                }
                """, replacement);
        }
        await page.WaitForFunctionAsync("() => window.editor?.getScheduleState() !== null && !!window.editor");
        Assert.Equal("Updated schedule", await page.Locator(".cfx-interactive-chart").GetAttributeAsync("aria-label"));
        Assert.Equal(1, await page.Locator(".cfx-schedule-status").CountAsync());
        await page.Locator(Item("dc1", 0)).FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => edits"));
        Assert.Equal(1.25, Hours(Lane(await StateAsync(page), "dc1").GetProperty("items")[0], "start"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AddedBarsFollowSeriesIsolationWhenCreatedAndRegrouped() {
        if (!Enabled) return;
        await using var session = await OpenAsync(
            ScheduleEditStateTests.Plan().ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true), 760, 420);
        var page = session.Page;
        var root = page.Locator(".cfx-interactive-chart");
        var backup = page.Locator(Item("dc2", 0));
        await backup.FocusAsync();
        await page.Keyboard.PressAsync("Insert");
        var added = page.Locator("[data-cfx-schedule-item='new-1']");
        var authored = await BoxAsync(page, Item("dc1", 0));
        await page.Mouse.DblClickAsync(authored.X + authored.Width / 4, authored.Y + authored.Height / 2);
        Assert.NotNull(await root.GetAttributeAsync("data-cfx-isolated-series"));
        Assert.True(await added.EvaluateAsync<bool>("node => node.classList.contains('cfx-series-isolated-out')"));
        await page.Mouse.DblClickAsync(authored.X + authored.Width / 4, authored.Y + authored.Height / 2);
        Assert.Null(await root.GetAttributeAsync("data-cfx-isolated-series"));

        await added.Locator("[data-cfx-schedule-shape]").DblClickAsync();
        Assert.Equal("1:series:dc2", await root.GetAttributeAsync("data-cfx-isolated-series"));
        await backup.FocusAsync();
        await page.Keyboard.PressAsync("Insert");
        var second = page.Locator("[data-cfx-schedule-item='new-2']");
        Assert.True(await second.EvaluateAsync<bool>("node => node.classList.contains('cfx-series-isolated-in')"));
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        Assert.Equal("dc3", await second.GetAttributeAsync("data-cfx-lane-id"));
        Assert.Equal("2", await second.GetAttributeAsync("data-cfx-series"));
        Assert.True(await second.EvaluateAsync<bool>("node => node.classList.contains('cfx-series-isolated-out')"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RegroupingFromAPackedLaneCentersTheBarOnItsDestination() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(720, 420)
            .AddGanttLane("Packed", Enumerable.Repeat(new ChartGanttLaneItem(day.AddHours(1), day.AddHours(4), "planned"), 5),
                id: new ChartSeriesId("packed"))
            .AddGanttLane("Destination", new[] { new ChartGanttLaneItem(day.AddHours(5), day.AddHours(6), "planned") },
                id: new ChartSeriesId("destination"));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true), 760, 540);
        var page = session.Page;
        var item = page.Locator(Item("packed", 0));
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        var moved = await BoxAsync(page, Item("destination", 0) + "[data-cfx-series-key=\"packed\"]");
        var destinationCenter = await page.EvaluateAsync<double>("""
            () => {
              const root = document.querySelector('.cfx-interactive-chart');
              const row = JSON.parse(root.dataset.cfxScheduleSource).rows.find(row => row.id === 'destination');
              const screen = root.querySelector('[data-cfx-role="gantt-lanes"]').getScreenCTM();
              return new DOMPoint(0, (row.top + row.bottom) / 2).matrixTransform(screen).y;
            }
            """);
        Assert.Equal(destinationCenter, moved.Y + moved.Height / 2, 1);
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartGanttOpenEndStyle.Arrow)]
    [InlineData(ChartGanttOpenEndStyle.Fade)]
    public async Task ClosingAnOpenItemRemovesItsContinuationInk(ChartGanttOpenEndStyle style) {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(720, 300).XAxis(axis => axis.Bounds(day.ToOADate(), day.AddHours(8).ToOADate()))
            .StateCategories(new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb")))
            .GanttLaneNow(day.AddHours(5))
            .AddGanttLane("Window", new[] { new ChartGanttLaneItem(day.AddHours(1), null, "planned") }, id: new ChartSeriesId("window"));
        chart.Options.Gantt.OpenEndStyle = style;
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true), 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("window", 0));
        var arrow = item.Locator("[data-cfx-role=\"gantt-lane-open-end\"]");
        var shape = item.Locator("[data-cfx-role=\"gantt-lane-item-shape\"]");
        if (style == ChartGanttOpenEndStyle.Arrow) Assert.True(await arrow.IsVisibleAsync());
        else Assert.StartsWith("url(", await shape.GetAttributeAsync("fill"));
        await item.FocusAsync();
        await page.Keyboard.PressAsync("Alt+Shift+ArrowLeft");
        Assert.Equal("false", await item.GetAttributeAsync("data-cfx-open"));
        if (style == ChartGanttOpenEndStyle.Arrow) Assert.False(await arrow.IsVisibleAsync());
        else Assert.Equal("#2563eb", (await shape.GetAttributeAsync("fill"))?.ToLowerInvariant());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EditedTimeRangeReachesSelectionAndDownloadAtAxisPrecision() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = ScheduleEditStateTests.Plan().XAxis(axis => axis.TimeScale());
        chart.Series[0].UpdateGanttLaneItem(0, new ChartGanttLaneItem(day.AddHours(1).AddTicks(12000), day.AddHours(4), "planned"));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.Interaction.Enable(ChartInteractionFeatures.Export);
        }), 760, 420);
        var page = session.Page;
        var mark = page.Locator(Item("dc1", 0));
        var id = await mark.GetAttributeAsync("data-cfx-target-id");
        const string original = "2026-10-27T01:00:00.0012000Z";
        Assert.Equal(original, await mark.GetAttributeAsync("data-cfx-range-start-instant"));
        await mark.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        var range = new[] { "2026-10-27T01:15:00.0012000Z", "2026-10-27T04:15:00.0000000Z" };
        var selected = await mark.EvaluateAsync<JsonElement>("""
            node => {
              window.editor = ChartForgeXCharts.get(node.closest('.cfx-interactive-chart'));
              editor.select({seriesKeys: ['dc1']});
              return editor.getSelection().find(target => target.targetId === node.dataset.cfxTargetId).range;
            }
            """);
        Assert.Equal(range, selected.EnumerateArray().Select(value => value.GetString()));
        var download = await page.RunAndWaitForDownloadAsync(() => page.EvaluateAsync("() => editor.exportData('json')"));
        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(await download.PathAsync() ?? throw new InvalidOperationException("No data download.")));
        var row = Assert.Single(document.RootElement.EnumerateArray(), target => target.GetProperty("targetId").GetString() == id);
        Assert.Equal(range, row.GetProperty("range").EnumerateArray().Select(value => value.GetString()));

        await page.Keyboard.PressAsync("Insert");
        var added = page.Locator("[data-cfx-schedule-item]");
        Assert.Equal("2026-10-27T04:15:00.0000000Z", await added.GetAttributeAsync("data-cfx-range-start-instant"));
        await page.EvaluateAsync("() => editor.dispose()");
        Assert.Equal(original, await mark.GetAttributeAsync("data-cfx-range-start-instant"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DataDownloadsReflectAcceptedEditsAndRetainCollapsedLaneData() {
        if (!Enabled) return;
        var chart = LaneGroupTests.SiteServiceHosts();
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.Interaction.Enable(ChartInteractionFeatures.Export);
        }), 760, 480);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.editor = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        var deleted = page.Locator(Item("dc2", 0));
        var removedId = await deleted.GetAttributeAsync("data-cfx-target-id");
        await page.EvaluateAsync("() => editor.setLaneGroupExpanded('site/krk', false)");
        var retained = page.Locator(Item("dc3", 0));
        Assert.False(await retained.IsVisibleAsync());
        var retainedId = await retained.GetAttributeAsync("data-cfx-target-id");
        Assert.False(string.IsNullOrWhiteSpace(removedId));
        Assert.False(string.IsNullOrWhiteSpace(retainedId));
        await deleted.FocusAsync();
        await page.Keyboard.PressAsync("Delete");
        var moved = page.Locator(Item("dc1", 0));
        var movedId = await moved.GetAttributeAsync("data-cfx-target-id");
        await moved.FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowDown");
        foreach (var format in new[] { "csv", "json" }) {
            var download = await page.RunAndWaitForDownloadAsync(() => page.EvaluateAsync("format => editor.exportData(format)", format));
            var content = await File.ReadAllTextAsync(await download.PathAsync() ?? throw new InvalidOperationException("No data download."));
            Assert.DoesNotContain(removedId!, content);
            Assert.Contains(retainedId!, content);
            if (format == "json") {
                using var document = JsonDocument.Parse(content);
                var row = Assert.Single(document.RootElement.EnumerateArray(), item => item.GetProperty("targetId").GetString() == movedId);
                Assert.Equal("dc1", row.GetProperty("seriesKey").GetString());
                Assert.Equal("dc2", row.GetProperty("laneId").GetString());
                Assert.Equal("DC2", row.GetProperty("lane").GetString());
            } else {
                Assert.Contains("\"laneId\"", content);
                Assert.Contains("\"DC2\"", content);
            }
        }
        AssertNoConsoleErrors(session);
    }
}
