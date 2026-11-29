using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class ScheduleEditBrowserTests {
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
    public async Task RepackingHidesAnOutsideCaptionThatWouldCoverAnotherBar() {
        if (!Enabled) return;
        var day = new DateTime(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(720, 300).XAxis(axis => axis.Bounds(day.ToOADate(), day.AddHours(8).ToOADate()))
            .AddGanttLane("Maintenance", new[] {
                new ChartGanttLaneItem(day.AddHours(1), day.AddHours(2), "planned", "Patch"),
                new ChartGanttLaneItem(day.AddHours(6), day.AddHours(7), "planned", "Backup")
            }, id: new ChartSeriesId("maintenance"))
            .AddGanttLane("On call", Array.Empty<ChartGanttLaneItem>());
        chart.Options.DataLabels.Placement = ChartDataLabelPlacement.Below;
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.SnapMinutes = 60;
        }), 760, 420);
        var page = session.Page;
        var item = page.Locator(Item("maintenance", 0));
        var caption = item.Locator("[data-cfx-role='data-label']");
        await item.FocusAsync();
        for (var step = 0; step < 4; step++) await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.True(await caption.IsVisibleAsync());
        await page.Keyboard.PressAsync("Alt+ArrowRight");
        Assert.False(await caption.IsVisibleAsync());
        Assert.Contains("Patch", await item.GetAttributeAsync("aria-label"));
        await page.Keyboard.PressAsync("Alt+ArrowLeft");
        Assert.True(await caption.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }
}
