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

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFocusedBarKeepsItsGuideWhenThePageResizesTheChart(bool pointerVisited) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", Mark);
        if (pointerVisited) {
            await MoveToAsync(page, Point(0, 2));
            await MoveAwayAsync(page);
        }
        await AssertReadoutAsync(page, "focus");
        await page.EvaluateAsync("()=>{ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).resize();}");
        await AssertReadoutAsync(page, "after resize() at the same size");
        await page.EvaluateAsync("""
            ()=>{const root=document.querySelector('.cfx-interactive-chart');root.style.width='560px';ChartForgeXCharts.get(root).resize();}
            """);
        await AssertReadoutAsync(page, "after resize() in a narrower page");
        // A pinned tooltip closed with Escape stays closed.
        await page.Keyboard.PressAsync("Enter");
        await page.Keyboard.PressAsync("Escape");
        await page.EvaluateAsync("()=>{ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).resize();}");
        Assert.True(await page.Locator(".cfx-tooltip").EvaluateAsync<bool>("tip=>tip.hidden"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AFocusedBarRegainsItsGuideBesideAPinnedTooltipWhenThePointerLeaves() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", Mark);
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        var pinned = await TooltipTextAsync(page);
        await MoveToAsync(page, Point(0, 3));
        await MoveAwayAsync(page);
        await AssertReadoutAsync(page, "after the pointer left a pinned chart");
        Assert.Equal("true", await page.Locator(Root).GetAttributeAsync("data-cfx-tooltip-pinned"));
        Assert.Equal(pinned, await TooltipTextAsync(page));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ThePointerKeepsItsGuideBesideAPinnedTooltipUntilItLeaves() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false, exact: true), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", Mark);
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        // Above the first bar the pointer reads its category without hitting the bar itself.
        var bar = await BoxAsync(page, Point(0, 0));
        await MoveToAsync(page, Point(0, 0), offsetY: -bar.Height / 2 - 20);
        await SettlePresentationAsync(page);
        Assert.Equal("0", await page.Locator(Root).EvaluateAsync<string>("root=>root.querySelector('.cfx-crosshair').hidden?'hidden':root.dataset.cfxCrosshair.split('|').at(-3)"));
        await MoveAwayAsync(page);
        await AssertReadoutAsync(page, "after the pointer left");
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Bar)]
    [InlineData(ChartSeriesKind.HorizontalBar)]
    public async Task TheFocusOutlineOfACutBarStaysWithThePlot(ChartSeriesKind kind) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(kind, dark: false), 820, 680);
        var page = session.Page;
        await TabToAsync(page, "Tab", ZoomIn);
        for (var press = 0; press < 2; press++) await page.Keyboard.PressAsync("Enter");
        await EasedAsync(page);
        await TabToAsync(page, "Shift+Tab", Mark);
        await page.Keyboard.PressAsync("Home");
        var state = await page.EvaluateAsync<double[]>("""
            async()=>{
                let cut=0,past=0,seen=0;
                for(const mark of document.querySelectorAll('.cfx-stage [data-cfx-point]')){
                    mark.focus();
                    for(let frame=0;frame<2;frame++)await new Promise(requestAnimationFrame);
                    const outline=document.querySelector('[data-cfx-focus-ink]'),guide=document.querySelector('.cfx-crosshair');
                    if(document.activeElement!==mark||!outline||guide.hidden)continue;
                    seen++;
                    const plot=guide.getBoundingClientRect(),line=outline.getBoundingClientRect(),bar=mark.getBoundingClientRect();
                    const over=box=>Math.max(plot.left-box.left,box.right-plot.right,plot.top-box.top,box.bottom-plot.bottom);
                    cut=Math.max(cut,over(bar));past=Math.max(past,over(line));
                }
                return [seen,cut,past];
            }
            """);
        Assert.True(state[0] > 0, "No bar took focus with its guide.");
        Assert.True(state[1] > 6, $"The zoom did not cut a bar, only {state[1]} px of {state[0]} bars.");
        Assert.True(state[2] <= 5, $"The outline runs {state[2]} px past the plot.");
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EscapeClosesTheReadoutOfAFocusedMarkUntilTheNextMark() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{const dialog=document.createElement('dialog');dialog.id='around';document.body.append(dialog);
                dialog.append(document.querySelector('.cfx-interactive-chart'));dialog.showModal();}
            """);
        await TabToAsync(page, "Tab", Mark);
        await AssertReadoutAsync(page, "focus");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("closed", await ReadoutAsync(page));
        Assert.True(await page.EvaluateAsync<bool>("mark=>document.activeElement.matches(mark)&&document.getElementById('around').open", Mark));
        await page.EvaluateAsync("()=>{ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).resize();}");
        await EasedAsync(page);
        Assert.Equal("closed", await ReadoutAsync(page));
        await page.Keyboard.PressAsync("ArrowRight");
        await AssertReadoutAsync(page, "the next mark");
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EscapeInAFocusedChartKeepsTheDialogOpenInsideAClosedShadowRoot(bool pinned) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{const chart=document.querySelector('.cfx-interactive-chart'),dialog=document.createElement('dialog'),host=document.createElement('div');
                const styles=[...document.querySelectorAll('style')].map(style=>style.cloneNode(true));
                window.chart=chart;dialog.id='around';dialog.append(host);document.body.append(dialog);
                host.attachShadow({mode:'closed'}).append(...styles,chart);dialog.showModal();}
            """);
        await page.EvaluateAsync("mark=>chart.querySelector(mark).focus()", Point(0, 1));
        if (pinned) await page.Keyboard.PressAsync("Space");
        else {
            // The pointer takes the values over while focus stays on the mark.
            var box = await page.EvaluateAsync<double[]>("mark=>{const b=chart.querySelector(mark).getBoundingClientRect();return [b.x+b.width/2,b.y+b.height/2];}", Point(0, 2));
            await page.Mouse.MoveAsync((float)box[0], (float)box[1]);
            await page.Mouse.MoveAsync((float)box[0] + 2, (float)box[1] + 2);
        }
        await page.WaitForFunctionAsync("pinned=>!chart.querySelector('.cfx-tooltip').hidden&&(chart.dataset.cfxTooltipPinned==='true')===pinned", pinned);
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("closed, dialog open", await page.EvaluateAsync<string>(
            "async()=>{for(let frame=0;frame<4;frame++)await new Promise(requestAnimationFrame);return (chart.querySelector('.cfx-tooltip').hidden?'closed':'open')+', dialog '+(document.getElementById('around').open?'open':'closed');}"));
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("()=>!document.getElementById('around').open");
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EscapeClosesTheReadoutUnderAStillPointer() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(ChartSeriesKind.Bar, dark: false), 820, 680);
        var page = session.Page;
        await MoveToAsync(page, Point(0, 1));
        await page.WaitForFunctionAsync("()=>!document.querySelector('.cfx-tooltip').hidden&&!document.querySelector('.cfx-crosshair').hidden");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("closed", await ReadoutAsync(page));
        await MoveToAsync(page, Point(0, 2));
        await page.WaitForFunctionAsync("()=>!document.querySelector('.cfx-tooltip').hidden");
        AssertNoConsoleErrors(session);
    }

    private static Task<string> ReadoutAsync(IPage page) => page.EvaluateAsync<string>("""
        async()=>{
            for(let frame=0;frame<4;frame++)await new Promise(requestAnimationFrame);
            return document.querySelector('.cfx-tooltip').hidden&&document.querySelector('.cfx-crosshair').hidden?'closed':'open';
        }
        """);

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
                return [mark.matches(':focus-visible')?'':'focus',!tip.hidden&&tip.textContent.includes(mark.dataset.cfxY)?'':'tooltip',guide.hidden?'guide':root.dataset.cfxCrosshair.split('|').slice(-4,-2).join()===mark.dataset.cfxSeries+','+mark.dataset.cfxPoint?'':'the guide of this mark'].filter(Boolean).join(', ');
            }
            """);
        Assert.True(state.Length == 0, "Missing for " + moment + ": " + state + ".");
    }

    private static string Page(ChartSeriesKind kind, bool dark, bool exact = false) {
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
            if (exact) options.Tooltip.Range = HtmlChartTooltipRange.Exact;
            options.Interaction.Enable(ChartInteractionFeatures.Zoom).Enable(ChartInteractionFeatures.Brush);
        });
    }
}
