using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class InteractiveSelectionDockBrowserTests {
    [BrowserTheory]
    [InlineData(HtmlChartCompareTray.ReserveSpace)]
    [InlineData(HtmlChartCompareTray.Collapse)]
    // An empty tray keeps its space by default; a collapsed one takes none until a mark is selected, and none once cleared.
    public async Task TheEmptyCompareTrayKeepsOrGivesBackItsSpace(HtmlChartCompareTray tray) {
        if (!Enabled) return;
        await using var session = await OpenAsync(StatusLines(false).ToInteractiveHtmlPage(options => options.CompareTray = tray), 980, 640);
        var page = session.Page;
        var dock = page.Locator("[data-cfx-compare-tray]");
        Task<double> HeightAsync() => dock.EvaluateAsync<double>("node=>node.getBoundingClientRect().height");
        double empty = await HeightAsync();
        if (tray == HtmlChartCompareTray.Collapse) Assert.Equal(0, empty);
        else Assert.True(empty > 0);

        await page.Locator(Point(1, 0)).FocusAsync();
        await page.Keyboard.PressAsync("Space");
        await page.WaitForFunctionAsync("()=>!document.querySelector('[data-cfx-compare-tray]').hidden");
        Assert.True(await HeightAsync() > 0);
        Assert.True(await dock.IsVisibleAsync());

        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("()=>document.querySelector('[data-cfx-compare-tray]').hidden");
        Assert.Equal(empty, await HeightAsync());
        AssertNoConsoleErrors(session);
    }
}
