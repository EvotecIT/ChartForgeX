using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class InteractiveFocusReadoutBrowserTests {
    [BrowserTheory]
    [InlineData(ChartSeriesKind.Bar, false, 820)]
    [InlineData(ChartSeriesKind.HorizontalBar, true, 820)]
    [InlineData(ChartSeriesKind.Line, false, 390)]
    [InlineData(ChartSeriesKind.Scatter, true, 390)]
    public async Task FocusReturningFromTheToolbarShowsTheTooltipAndGuide(ChartSeriesKind kind, bool dark, int width) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(kind, dark), width, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", Mark);
        await AssertReadoutAsync(page, "first focus");
        await TabToAsync(page, "Tab", ZoomIn);
        await TabToAsync(page, "Shift+Tab", Mark);
        await AssertReadoutAsync(page, "back from the toolbar");

        // A zoom leaves the first bars cut by the window; they stay reachable and keep their guide.
        await TabToAsync(page, "Tab", ZoomIn);
        await page.Keyboard.PressAsync("Enter");
        await TabToAsync(page, "Shift+Tab", Mark);
        await AssertReadoutAsync(page, "while the zoom eases");
        await TabToAsync(page, "Tab", ZoomIn);
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Enter");
        await EasedAsync(page);
        await TabToAsync(page, "Shift+Tab", Mark);
        await AssertReadoutAsync(page, "after the zoom");

        // Reset eases the whole window back while the reader already moves to a mark that was outside it.
        await TabToAsync(page, "Tab", "[data-cfx-reset],[data-cfx-zoom-reset]");
        await page.Keyboard.PressAsync("Enter");
        await TabToAsync(page, "Tab", Mark);
        await page.Keyboard.PressAsync("Home");
        await AssertReadoutAsync(page, "the first mark after a reset");
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HidingASeriesKeepsTheGuideOfTheNextFocusedBar() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", "[data-cfx-role=legend-item]");
        await page.Keyboard.PressAsync("Enter");
        await TabToAsync(page, "Tab", Mark);
        await AssertReadoutAsync(page, "a bar of the remaining series");
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AFocusedBarKeepsAPinnedReadoutAndRegainsItsGuideWhenThePointerLeaves() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", Mark);
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        var pinned = await TooltipTextAsync(page);
        await TabToAsync(page, "Tab", ZoomIn);
        await TabToAsync(page, "Shift+Tab", Mark);
        Assert.Equal("true", await page.Locator(Root).GetAttributeAsync("data-cfx-tooltip-pinned"));
        Assert.Equal(pinned, await TooltipTextAsync(page));
        await page.Keyboard.PressAsync("Escape");
        Assert.True(await page.Locator(".cfx-tooltip").EvaluateAsync<bool>("tip=>tip.hidden"));

        await page.Keyboard.PressAsync("ArrowRight");
        await MoveToAsync(page, Point(0, 0));
        await MoveAwayAsync(page);
        await AssertReadoutAsync(page, "after the pointer left");
        AssertNoConsoleErrors(session);
    }

    private const string Root = ".cfx-interactive-chart";
    private const string Mark = ".cfx-stage [data-cfx-point]";
    private const string ZoomIn = "[data-cfx-zoom=in]";

    private static async Task TabToAsync(IPage page, string key, string selector) {
        for (var press = 0; press < 12; press++) {
            await page.Keyboard.PressAsync(key);
            if (await page.EvaluateAsync<bool>("selector=>document.activeElement.matches(selector)", selector)) return;
        }
        Assert.Fail(key + " never reached " + selector + ".");
    }

    private static Task EasedAsync(IPage page) => page.WaitForFunctionAsync("()=>!document.querySelector('.cfx-interactive-chart')._cfxStandaloneViewport?.motionTarget");

    // The readout has to stand once easing and the frames that follow it are over, not only at the moment of focus.
    private static async Task AssertReadoutAsync(IPage page, string moment) {
        await EasedAsync(page);
        var state = await page.EvaluateAsync<string>("""
            async()=>{
                for(let frame=0;frame<4;frame++)await new Promise(requestAnimationFrame);
                const root=document.querySelector('.cfx-interactive-chart'),mark=document.activeElement,tip=root.querySelector('.cfx-tooltip'),guide=root.querySelector('.cfx-crosshair');
                return [mark.matches(':focus-visible')?'':'focus',!tip.hidden&&tip.textContent.includes(mark.dataset.cfxY)?'':'tooltip',guide.hidden?'guide':''].filter(Boolean).join(', ');
            }
            """);
        Assert.True(state.Length == 0, "Missing for " + moment + ": " + state + ".");
    }

    private static string Page(ChartSeriesKind kind, bool dark) {
        var current = new[] { new ChartPoint(1, 4), new ChartPoint(2, 7), new ChartPoint(3, 5), new ChartPoint(4, 9) };
        var previous = new[] { new ChartPoint(1, 3), new ChartPoint(2, 6), new ChartPoint(3, 8), new ChartPoint(4, 2) };
        var chart = Chart.Create().Size(640, 360).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Title("Findings by week").Legend();
        foreach (var (name, points) in new[] { ("Current", current), ("Previous", previous) })
            _ = kind switch {
                ChartSeriesKind.Bar => chart.AddBar(name, points),
                ChartSeriesKind.HorizontalBar => chart.AddHorizontalBar(name, points),
                ChartSeriesKind.Line => chart.AddLine(name, points),
                _ => chart.AddScatter(name, points)
            };
        return chart.ToInteractiveHtmlPage(options => {
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
            options.IncludeResetButton = true;
            options.Interaction.Enable(ChartInteractionFeatures.Zoom).Enable(ChartInteractionFeatures.Brush);
        });
    }
}
