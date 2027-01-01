using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class InteractiveChartLifecycleBrowserTests {
    // Chromium dispatches the automated press with its platform timestamps; Firefox automation
    // creates the pointerup only after the page finishes the pointerdown, so it cannot express this press.
    [BrowserFact]
    public async Task QuickClickSelectsWhenTheHostBlocksTheMainThreadBeforePointerUp() {
        if (!Enabled) return;
        var chart = new Chart().Size(800, 440).XLabels("Monday", "Tuesday", "Wednesday").DataLabels(false)
            .Bar("Capacity", ChartPoints.FromValues(90, 60, 75));
        await using var session = await OpenAsync(chart.ToInteractiveHtml(), 980, 800);
        var page = session.Page;
        // The host's own pointerdown work delays delivery of the pointerup past the chart's tap window.
        await page.EvaluateAsync("()=>document.addEventListener('pointerdown',()=>{const end=performance.now()+900;while(performance.now()<end){}})");
        var bar = page.Locator("[data-cfx-point='1'][data-cfx-series='0']");
        var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The Tuesday bar has no layout box.");
        await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        Assert.Equal("true", await bar.GetAttributeAsync("aria-selected"));
        AssertNoConsoleErrors(session);
    }

    // A mouse button may be held as long as the reader likes. On touch, a long press opens the context menu instead.
    [BrowserTheory]
    [InlineData("mouse", true)]
    [InlineData("touch", false)]
    public async Task APressHeldLongerThanATapSelectsOnlyWithAMouse(string pointerType, bool selects) {
        if (!Enabled) return;
        var chart = new Chart().Size(800, 440).XLabels("Monday", "Tuesday", "Wednesday").DataLabels(false)
            .Bar("Capacity", ChartPoints.FromValues(90, 60, 75));
        await using var session = await OpenAsync(chart.ToInteractiveHtml(), 980, 800);
        var page = session.Page;
        var bar = page.Locator("[data-cfx-point='1'][data-cfx-series='0']");
        if (pointerType == "mouse") {
            var box = await bar.BoundingBoxAsync() ?? throw new InvalidOperationException("The Tuesday bar has no layout box.");
            await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
            await page.Mouse.DownAsync(); await page.WaitForTimeoutAsync(900); await page.Mouse.UpAsync();
        } else await bar.EvaluateAsync("""
            async (bar, pointerType) => {
                const box = bar.getBoundingClientRect(), at = { pointerId: 7, pointerType, isPrimary: true, bubbles: true, composed: true, cancelable: true,
                    button: 0, detail: 1, clientX: box.x + box.width / 2, clientY: box.y + box.height / 2 };
                bar.dispatchEvent(new PointerEvent('pointerdown', at));
                await new Promise(done => setTimeout(done, 900));
                bar.dispatchEvent(new PointerEvent('pointerup', at));
                bar.dispatchEvent(new PointerEvent('click', at));
            }
            """, pointerType);
        Assert.Equal(selects ? "true" : null, await bar.GetAttributeAsync("aria-selected"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false, 1440)]
    [InlineData(true, 1440)]
    [InlineData(false, 390)]
    [InlineData(true, 390)]
    public async Task ReadableToolbarFollowsTheVisibleNativeCardWithoutAGutterOffset(bool dark, int width) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Readings(dark).ToInteractiveHtml(options => {
            options.Toolbar = HtmlChartToolbarLayout.Band;
            options.Interaction.Enable(ChartInteractionFeatures.Brush | ChartInteractionFeatures.Zoom);
        }), width, 800);
        var page = session.Page;
        await page.AddStyleTagAsync(new() { Content = ".cfx-stage svg { transition-duration: 1s !important; }" });
        Assert.Equal("readable", await page.Locator(Root).GetAttributeAsync("data-cfx-responsive-layout"));
        await AssertReadableToolbarEdgesAsync(page);
        await CaptureAsync(page, "readable-toolbar-card-" + dark + "-" + width);
        await page.Locator("[data-cfx-zoom='in']").ClickAsync();
        // The final scroll extent is defined after the zoom transition completes.
        await page.Locator(".cfx-stage svg").EvaluateAsync("async svg => { await Promise.all(svg.getAnimations().map(animation => animation.finished)); }");
        await AssertReadableToolbarEdgesAsync(page);
        await page.Locator(".cfx-stage").EvaluateAsync("stage=>stage.scrollLeft=stage.scrollWidth");
        await AssertReadableToolbarEdgesAsync(page);
        await CaptureAsync(page, "readable-toolbar-card-zoom-scroll-" + dark + "-" + width);
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Area, false, 1440, true)]
    [InlineData(ChartSeriesKind.StepArea, true, 390, true)]
    [InlineData(ChartSeriesKind.Area, true, 390, false)]
    [InlineData(ChartSeriesKind.StepArea, false, 1440, false)]
    public async Task NativeFillCoveredPointerActivatesTheObservationWithoutSelectingItsSeriesWrapper(
        ChartSeriesKind kind, bool dark, int width, bool tooltips) {
        if (!Enabled) return;
        var chart = new Chart().Size(720, 360)
            .Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Title("Covered area observations").XAxis(xAxis => xAxis.Bounds(1, 5)).YAxis(yAxis => yAxis.Bounds(0, 60))
            .Series(new ChartSeries(new ChartSeriesId("api"), "API", kind,
                new[] { new ChartPoint(1, 20), new ChartPoint(2, 20), new ChartPoint(3, 20), new ChartPoint(4, 20), new ChartPoint(5, 20) })
                .ObservationId(2, new ChartObservationId("api-covered")))
            .Series(new ChartSeries(new ChartSeriesId("worker"), "Worker", kind,
                new[] { new ChartPoint(1, 50), new ChartPoint(2, 50), new ChartPoint(3, 50), new ChartPoint(4, 50), new ChartPoint(5, 50) })
                .ObservationId(2, new ChartObservationId("worker-covered")));
        await using var session = await OpenAsync(chart.ToInteractiveHtml(options => {
            Fit(options);
            options.Tooltip.Range = HtmlChartTooltipRange.Exact;
            if (!tooltips) options.Interaction.Disable(ChartInteractionFeatures.Tooltips);
        }), width, 700);
        var page = session.Page;
        await BindControllerAsync(page);
        const string point = "[data-cfx-observation-id='api-covered']";
        var box = await BoxAsync(page, point);
        var x = (float)(box.X + box.Width / 2);
        var y = (float)(box.Y + box.Height / 2);
        var nativeHit = await page.EvaluateAsync<string>("p=>document.elementFromPoint(p[0],p[1]).closest('[data-cfx-series-key]').dataset.cfxSeriesKey", new double[] { x, y });
        Assert.Equal("worker", nativeHit);
        await page.Mouse.ClickAsync(x, y);
        Assert.Equal("worker-covered", await page.EvaluateAsync<string>("()=>chartController.getSelection()[0]?.observationId"));
        Assert.Equal("point", await page.EvaluateAsync<string>("()=>lifecycleSelections[0].target.targetKind"));
        Assert.Equal("worker", await page.EvaluateAsync<string>("()=>lifecycleSelections[0].target.seriesKey"));
        Assert.Equal(50, await page.EvaluateAsync<double>("()=>lifecycleSelections[0].target.numericValue"));
        Assert.Equal(1, await page.EvaluateAsync<int>("()=>lifecycleSelections.length"));
        if (tooltips) Assert.Equal("true", await page.Locator(Root).GetAttributeAsync("data-cfx-tooltip-pinned"));
        await CaptureAsync(page, "covered-fill-selection-" + kind + "-" + dark + "-" + width + "-" + tooltips);

        await page.Locator("[data-cfx-observation-id='worker-covered']").FocusAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.Equal(0, await page.EvaluateAsync<int>("()=>chartController.getSelection().length"));
        Assert.Equal(2, await page.EvaluateAsync<int>("()=>lifecycleSelections.length"));
        var fillInteriorY = await page.Locator(point).EvaluateAsync<double>("""
            node=>{
                const root=node.closest('.cfx-interactive-chart'),svg=node.ownerSVGElement,p=root._cfxDataProjection.plotBounds,
                    bottom=new DOMPoint(p.x,p.y+p.height).matrixTransform(svg.getScreenCTM()),r=node._cfxNativeRegion,
                    anchor=new DOMPoint(r.x+r.width/2,r.y+r.height/2).matrixTransform(svg.getScreenCTM());
                return (anchor.y+bottom.y)/2;
            }
            """);
        await page.Mouse.ClickAsync(x, (float)fillInteriorY);
        Assert.Equal("worker-covered", await page.EvaluateAsync<string>("()=>chartController.getSelection()[0]?.observationId"));
        Assert.Equal(3, await page.EvaluateAsync<int>("()=>lifecycleSelections.length"));
        await page.EvaluateAsync("()=>chartController.clearSelection()");
        var coveringPoint = await BoxAsync(page, "[data-cfx-observation-id='worker-covered']");
        await page.Mouse.ClickAsync(x, (float)(coveringPoint.Y - Math.Max(12, coveringPoint.Height * 3)));
        Assert.Equal(0, await page.EvaluateAsync<int>("()=>chartController.getSelection().length"));
        Assert.Equal(3, await page.EvaluateAsync<int>("()=>lifecycleSelections.length"));
        // Standalone mute removes the fact and rescales the remaining value domain.
        await page.Locator("[data-cfx-role=legend-item][data-cfx-series-key=worker]").ClickAsync();
        Assert.Equal("true", await page.Locator("[data-cfx-role=legend-item][data-cfx-series-key=worker]").GetAttributeAsync("data-cfx-muted"));
        // Point at the rescaled domain, not at a frame of the rescale transition.
        await SettlePresentationAsync(page);
        var remaining = await BoxAsync(page, point);
        var rescaledInteriorY = await page.Locator(point).EvaluateAsync<double>("""
            node=>{
                const p=node.closest('.cfx-interactive-chart')._cfxDataProjection.plotBounds,
                    bottom=new DOMPoint(p.x,p.y+p.height).matrixTransform(node.ownerSVGElement.getScreenCTM()),
                    bounds=node.getBoundingClientRect();
                return (bounds.top+bounds.height/2+bottom.y)/2;
            }
            """);
        var press = new double[] { remaining.X + remaining.Width / 2, rescaledInteriorY };
        // Read the native target under the press before it pins a tooltip over the plot.
        await page.EvaluateAsync("""
            p=>{
                const native=document.elementFromPoint(p[0],p[1]),owner=native.closest('[data-cfx-role=series]'),style=getComputedStyle(native);
                window.nativeUnderPress={nativeRole:native.dataset.cfxRole,nativeSeries:native.closest('[data-cfx-series-key]')?.dataset.cfxSeriesKey,
                  pointerEvents:style.pointerEvents,visibility:style.visibility,opacity:style.opacity,ownerClass:owner?.getAttribute('class')};
            }
            """, press);
        await page.Mouse.ClickAsync((float)press[0], (float)press[1]);
        var mutedState = await page.EvaluateAsync<JsonElement>("()=>({...nativeUnderPress,selection:chartController.getSelection(),events:lifecycleSelections})");
        await CaptureAsync(page, "covered-fill-muted-series-" + kind + "-" + dark + "-" + width + "-" + tooltips, mutedState);
        Assert.Equal("api", mutedState.GetProperty("nativeSeries").GetString());
        Assert.Equal("hidden", await page.Locator("[data-cfx-observation-id='worker-covered']").EvaluateAsync<string>("node=>getComputedStyle(node).visibility"));
        var selected = Assert.Single(mutedState.GetProperty("selection").EnumerateArray());
        Assert.Equal("api-covered", selected.GetProperty("observationId").GetString());
        Assert.Equal(4, mutedState.GetProperty("events").GetArrayLength());
        AssertNoConsoleErrors(session);
    }

    private static async Task AssertReadableToolbarEdgesAsync(Microsoft.Playwright.IPage page) {
        var bounds = await page.Locator(Root).EvaluateAsync<JsonElement>("""
            root=>{
                const stage=root.querySelector('.cfx-stage'),toolbar=root.querySelector('.cfx-toolbar'),
                  card=root.querySelector('.cfx-stage [data-cfx-role=frame-card]'),button=[...toolbar.querySelectorAll('button:not([hidden])')].at(-1),
                  sr=stage.getBoundingClientRect(),cr=card.getBoundingClientRect(),tr=toolbar.getBoundingClientRect(),br=button.getBoundingClientRect(),
                  style=getComputedStyle(card),matrix=card.getScreenCTM(),
                  stroke=style.stroke==='none'?0:(parseFloat(style.strokeWidth)||0)*Math.hypot(matrix.a,matrix.c)/2,
                  left=Math.max(sr.left+stage.clientLeft,cr.left-stroke),right=Math.min(sr.left+stage.clientLeft+stage.clientWidth,cr.right+stroke);
                return {left:Math.abs(tr.left-left),right:Math.abs(tr.right-right),buttonRight:Math.abs(br.right-tr.right),verticalScroll:stage.scrollHeight>stage.clientHeight};
            }
            """);
        Assert.InRange(bounds.GetProperty("left").GetDouble(), 0, .6);
        Assert.InRange(bounds.GetProperty("right").GetDouble(), 0, .6);
        Assert.InRange(bounds.GetProperty("buttonRight").GetDouble(), 0, .6);
    }
}
