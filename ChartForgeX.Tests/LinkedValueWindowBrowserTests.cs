using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Linked charts share the category window; a value window carries over only when the reader set it on a shared value domain.</summary>
public sealed class LinkedValueWindowBrowserTests {
    private const string Root = ".cfx-interactive-chart";
    private static readonly double[] Low = { 7, 20, 33, 58, 41, 25, 47, 52 }, High = { 12, 67, 30, 66, 44, 61, 25, 50 };

    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone)]
    [InlineData(HtmlChartRuntime.Full)]
    public async Task ZoomingOneChartKeepsThePeersOwnValueAxisAndWholeBars(HtmlChartRuntime runtime) {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Lines(60), Bars(80), runtime);
        var page = session.Page;
        await ZoomInAsync(page);
        var (first, peer) = await WindowsAsync(page);
        Assert.True(Minimum(first, "x") > 1);
        AssertWindow(peer, "x", Minimum(first, "x"), Maximum(first, "x"));
        AssertWindow(peer, "y", 0, 80);
        // Every visible bar ends inside the plot.
        Assert.Equal(0, await page.Locator(Root).Nth(1).EvaluateAsync<int>("""
            root=>{const grid=[...root.querySelectorAll('[data-cfx-role=grid-y]')].map(node=>node.getBoundingClientRect().top),top=Math.min(...grid);
                return [...root.querySelectorAll('[data-cfx-role=bar]')].filter(bar=>bar.getBoundingClientRect().top<top-1).length;}
            """));

        // The peer's own vertical zoom stays while the first chart moves along the categories, and a full reset clears it.
        await WheelValuesAsync(page, 1, -240);
        await page.WaitForFunctionAsync("()=>span(1,'y')<80");
        await SettlePresentationAsync(page);
        var zoomed = (await WindowsAsync(page)).Peer;
        AssertWindow((await WindowsAsync(page)).First, "y", 0, 60);
        await ZoomInAsync(page);
        (first, peer) = await WindowsAsync(page);
        AssertWindow(peer, "x", Minimum(first, "x"), Maximum(first, "x"));
        Assert.True(Minimum(peer, "x") > Minimum(zoomed, "x"));
        AssertWindow(peer, "y", Minimum(zoomed, "y"), Maximum(zoomed, "y"));
        await page.Locator(Root).First.Locator(".cfx-stage").HoverAsync();
        await page.Locator(Root).First.Locator("[data-cfx-reset]").First.ClickAsync();
        await SettlePresentationAsync(page);
        AssertWindow((await WindowsAsync(page)).Peer, "y", 0, 80);
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone)]
    [InlineData(HtmlChartRuntime.Full)]
    public async Task ADeliberateValueZoomCarriesOverBetweenChartsWithTheSameValueDomain(HtmlChartRuntime runtime) {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Lines(80), Bars(80), runtime);
        var page = session.Page;
        await WheelValuesAsync(page, 0, -240);
        await page.WaitForFunctionAsync("()=>span(0,'y')<80&&span(1,'y')<80");
        await SettlePresentationAsync(page);
        var (first, peer) = await WindowsAsync(page);
        AssertWindow(peer, "y", Minimum(first, "y"), Maximum(first, "y"));

        // Undoing the value zoom undoes it on the peer, and a later category zoom leaves both at their full values.
        await WheelValuesAsync(page, 0, 2400);
        await page.WaitForFunctionAsync("()=>span(0,'y')===80&&span(1,'y')===80");
        await ZoomInAsync(page);
        (first, peer) = await WindowsAsync(page);
        AssertWindow(peer, "x", Minimum(first, "x"), Maximum(first, "x"));
        AssertWindow((await WindowsAsync(page)).Peer, "y", 0, 80);
        AssertNoConsoleErrors(session);
    }

    // The line charts span 1 to 8 and the bar charts 0.5 to 8.5, so neither range may stand in for the other.
    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone, false, false)]
    [InlineData(HtmlChartRuntime.Standalone, false, true)]
    [InlineData(HtmlChartRuntime.Standalone, true, false)]
    [InlineData(HtmlChartRuntime.Standalone, true, true)]
    [InlineData(HtmlChartRuntime.Full, false, false)]
    [InlineData(HtmlChartRuntime.Full, true, false)]
    public async Task ReturningToTheFullViewRestoresEachChartsOwnRanges(HtmlChartRuntime runtime, bool horizontal, bool fromBars) {
        if (!Enabled) return;
        var lines = Lines(60); var bars = Bars(80);
        if (horizontal) {
            lines = Chart.Create().Size(680, 340).XAxis(x => x.Bounds(0, 60)).AddLine("Lines", Points(Low));
            lines.Options.Lines.Orientation = ChartOrientation.Horizontal;
            bars = Chart.Create().Size(680, 340).XAxis(x => x.Bounds(0, 80)).AddHorizontalBar("Bars", Points(High));
        }
        await using var session = fromBars ? await OpenPairAsync(bars, lines, runtime) : await OpenPairAsync(lines, bars, runtime);
        var page = session.Page; var category = horizontal ? "y" : "x";
        var (first, peer) = await WindowsAsync(page);
        Assert.NotEqual(Minimum(first, category), Minimum(peer, category));

        foreach (var reset in new[] { true, false }) {
            await ZoomInAsync(page);
            Assert.True(Minimum((await WindowsAsync(page)).Peer, category) > Minimum(peer, category));
            Assert.Equal(new[] { true, true }, await ZoomedAsync(page));
            if (reset) await page.Locator(Root).First.Locator("[data-cfx-reset]").First.ClickAsync();
            else for (var step = 0; step < 3; step++) await page.Locator(Root).First.Locator("[data-cfx-zoom=out]").ClickAsync();
            await SettlePresentationAsync(page);
            var (after, peerAfter) = await WindowsAsync(page);
            foreach (var axis in new[] { "x", "y" }) {
                AssertWindow(after, axis, Minimum(first, axis), Maximum(first, axis));
                AssertWindow(peerAfter, axis, Minimum(peer, axis), Maximum(peer, axis));
            }
            Assert.Equal(new[] { false, false }, await ZoomedAsync(page));
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ASharedBookmarkKeepsThePeersValueAxis() {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Lines(60), Bars(80), HtmlChartRuntime.Full);
        var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{const root=roots[0],charts=roots.map(root=>ChartForgeXCharts.get(root));charts[0].setXWindow(2,6);
                root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                const snapshot=JSON.parse(root.dataset.cfxInteractionSnapshot);
                charts[0].setXWindow(1,8);
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync:true}}));}
            """);
        AssertWindow((await WindowsAsync(page)).First, "x", 2, 6);
        AssertWindow((await WindowsAsync(page)).Peer, "x", 2, 6);
        AssertWindow((await WindowsAsync(page)).Peer, "y", 0, 80);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AValueAxisFittedToTheRemainingSeriesIsNotSharedAsAZoom() {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Lines(80).AddLine("Large", Points(70, 75, 78, 71, 79, 74, 72, 76)), Bars(80), HtmlChartRuntime.Standalone);
        var page = session.Page;
        await page.EvaluateAsync("()=>roots[0].querySelector('[data-cfx-role=legend-item][data-cfx-series=\"1\"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))");
        await page.WaitForFunctionAsync("()=>span(0,'y')<79");
        await ZoomInAsync(page);
        var (first, peer) = await WindowsAsync(page);
        AssertWindow(peer, "x", Minimum(first, "x"), Maximum(first, "x"));
        AssertWindow(peer, "y", 0, 80);
        AssertNoConsoleErrors(session);
    }

    // The fitted range of a line chart starts above zero, so the smallest drift of a sideways drag moves it.
    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone, false, 6)]
    [InlineData(HtmlChartRuntime.Standalone, false, -6)]
    [InlineData(HtmlChartRuntime.Standalone, true, 6)]
    [InlineData(HtmlChartRuntime.Standalone, true, -6)]
    [InlineData(HtmlChartRuntime.Full, false, -6)]
    public async Task PanningAFittedChartLeavesTheLinkedValuesInView(HtmlChartRuntime runtime, bool horizontal, int drift) {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Fitted(horizontal, true), Fitted(horizontal, false), runtime);
        var page = session.Page; var (category, value) = horizontal ? ("y", "x") : ("x", "y");
        await ToggleHighAsync(page, 0);
        await ZoomInAsync(page); await ZoomInAsync(page);
        var (before, peer) = await WindowsAsync(page);
        AssertWindow(peer, value, 0, 80);

        await PanAsync(page, horizontal ? drift : -60, horizontal ? -60 : drift);
        var (panned, pannedPeer) = await WindowsAsync(page);
        Assert.NotEqual(Minimum(before, category), Minimum(panned, category), 3);
        Assert.NotEqual(Minimum(before, value), Minimum(panned, value), 3);
        Assert.Equal(Maximum(before, value) - Minimum(before, value), Maximum(panned, value) - Minimum(panned, value), 6);
        AssertWindow(pannedPeer, category, Minimum(panned, category), Maximum(panned, category));
        AssertWindow(pannedPeer, value, 0, 80);

        await page.EvaluateAsync("()=>{window.saved=JSON.parse(roots[0].dataset.cfxInteractionSnapshot);}");
        await ToggleHighAsync(page, 0);
        AssertWindow((await WindowsAsync(page)).First, value, 0, 80);
        AssertWindow((await WindowsAsync(page)).Peer, value, 0, 80);
        await page.Locator(Root).First.Locator("[data-cfx-reset]").First.ClickAsync();
        await SettlePresentationAsync(page);
        var (full, fullPeer) = await WindowsAsync(page);
        foreach (var view in new[] { full, fullPeer }) { AssertWindow(view, category, 1, 8); AssertWindow(view, value, 0, 80); }

        await page.EvaluateAsync("()=>{roots[0].dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:saved,sync:true}}));}");
        await SettlePresentationAsync(page);
        var (restored, restoredPeer) = await WindowsAsync(page);
        AssertWindow(restored, value, Minimum(panned, value), Maximum(panned, value));
        AssertWindow(restoredPeer, category, Minimum(panned, category), Maximum(panned, category));
        AssertWindow(restoredPeer, value, 0, 80);
        AssertNoConsoleErrors(session);
    }

    // Without a legend fit the pinch chooses the value range itself, and both charts share one value domain.
    [BrowserTheory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task PinchingAFittedChartLeavesTheLinkedValuesInView(bool horizontal, bool fitted) {
        if (!Enabled || Engine != HtmlTinkerX.HtmlBrowserEngine.Chromium) return;
        await using var session = await OpenPairAsync(Fitted(horizontal, true), Fitted(horizontal, false), HtmlChartRuntime.Standalone);
        var page = session.Page; var (category, value) = horizontal ? ("y", "x") : ("x", "y");
        if (fitted) await ToggleHighAsync(page, 0);
        var before = (await WindowsAsync(page)).First;
        var box = await page.Locator(Root).First.Locator(".cfx-stage svg").First.BoundingBoxAsync();
        float x = box!.X + box.Width / 2, y = box.Y + box.Height / 2;
        var cdp = await page.Context.NewCDPSessionAsync(page);
        Task TouchAsync(string type, params float[] reach) => cdp.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> {
            ["type"] = type, ["touchPoints"] = reach.SelectMany(offset => new object[] { new { id = 1, x = x - offset, y }, new { id = 2, x = x + offset, y } }).ToArray()
        });
        await TouchAsync("touchStart", 40); await TouchAsync("touchMove", 60); await TouchAsync("touchMove", 80); await TouchAsync("touchEnd");
        await SettlePresentationAsync(page); await cdp.DetachAsync();
        var (pinched, peer) = await WindowsAsync(page);
        foreach (var axis in new[] { category, value }) Assert.True(Maximum(pinched, axis) - Minimum(pinched, axis) < (Maximum(before, axis) - Minimum(before, axis)) * .7);
        AssertWindow(peer, category, Minimum(pinched, category), Maximum(pinched, category));
        if (fitted) AssertWindow(peer, value, 0, 80);
        else AssertWindow(peer, value, Minimum(pinched, value), Maximum(pinched, value));
        AssertNoConsoleErrors(session);
    }

    // 10^log10(90) is not quite 90, which must not pass for a value zoom.
    [BrowserFact]
    public async Task PanningAFullLogarithmicAxisKeepsTheLinkedChartsFit() {
        if (!Enabled) return;
        Chart Logarithmic() => Chart.Create().Size(680, 340).YAxis(y => y.Scale(ChartScaleKind.Logarithmic).Bounds(2, 90))
            .AddLine("Low", Points(7, 20, 33, 38, 41, 25, 27, 32)).AddLine("High", Points(52, 67, 60, 76, 64, 61, 55, 70));
        await using var session = await OpenPairAsync(Logarithmic(), Logarithmic(), HtmlChartRuntime.Standalone);
        var page = session.Page;
        await ToggleHighAsync(page, 1);
        await ZoomInAsync(page);
        var fit = (await WindowsAsync(page)).Peer;
        Assert.True(Maximum(fit, "y") < 60);
        await PanAsync(page, -60, 6);
        var (panned, peer) = await WindowsAsync(page);
        AssertWindow(peer, "x", Minimum(panned, "x"), Maximum(panned, "x"));
        AssertWindow(peer, "y", Minimum(fit, "y"), Maximum(fit, "y"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AChartWithAnAxisBreakStillDeclinesAPeersZoom() {
        if (!Enabled) return;
        await using var session = await OpenPairAsync(Lines(60), Bars(80).YAxis(y => y.Break(14, 22)), HtmlChartRuntime.Standalone);
        var page = session.Page;
        var marks = "()=>JSON.stringify([...roots[1].querySelectorAll('[data-cfx-role=bar]')].map(node=>{const box=node.getBoundingClientRect();return [box.x,box.y,box.width,box.height].map(Math.round);}))";
        var before = await page.EvaluateAsync<string>(marks);
        await ZoomInAsync(page);
        Assert.True(Minimum((await WindowsAsync(page)).First, "x") > 1);
        Assert.Equal(before, await page.EvaluateAsync<string>(marks));
        AssertNoConsoleErrors(session);
    }

    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenPairAsync(Chart first, Chart second, HtmlChartRuntime runtime) {
        var session = await OpenAsync(new[] { first, second }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = runtime; options.Columns = 1; options.Interaction.GroupName = "linked-values";
            options.Interaction.Features = Enum.GetValues<ChartInteractionFeatures>().Aggregate((all, feature) => all | feature);
        }), 980, 1400);
        // Bookmarks read the windows in both runtimes; a standalone page has no controller.
        await session.Page.EvaluateAsync("""
            ()=>{window.roots=[...document.querySelectorAll('.cfx-interactive-chart')];
                window.views=()=>roots.map(root=>{root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                    return JSON.parse(root.dataset.cfxInteractionSnapshot).nativeViewport;});
                window.span=(index,axis)=>{const window=views()[index][axis];return window.maximum-window.minimum;};}
            """);
        return session;
    }

    private static async Task ZoomInAsync(IPage page) {
        await page.Locator(Root).First.Locator(".cfx-stage").HoverAsync();
        await page.Locator(Root).First.Locator("[data-cfx-zoom=in]").ClickAsync();
        await SettlePresentationAsync(page);
    }

    private static async Task ToggleHighAsync(IPage page, int chart) {
        await page.EvaluateAsync("chart=>roots[chart].querySelector('[data-cfx-role=legend-item][data-cfx-series=\"1\"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))", chart);
        await SettlePresentationAsync(page);
    }

    private static async Task PanAsync(IPage page, int deltaX, int deltaY) {
        var chart = page.Locator(Root).First;
        await chart.GetByRole(AriaRole.Button, new() { Name = "Pan chart" }).ClickAsync();
        var box = await chart.Locator(".cfx-stage svg").First.BoundingBoxAsync();
        float x = box!.X + box.Width / 2, y = box.Y + box.Height / 2;
        await page.Mouse.MoveAsync(x, y); await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + deltaX, y + deltaY, new() { Steps = 4 }); await page.Mouse.UpAsync();
        await SettlePresentationAsync(page);
    }

    private static async Task WheelValuesAsync(IPage page, int chart, float delta) {
        await page.Locator(Root).Nth(chart).Locator(".cfx-stage").HoverAsync();
        await page.Keyboard.DownAsync("Shift");
        await page.Mouse.WheelAsync(0, delta);
        await page.Keyboard.UpAsync("Shift");
    }

    private static async Task<(JsonElement First, JsonElement Peer)> WindowsAsync(IPage page) {
        var windows = (await page.EvaluateAsync<JsonElement>("()=>views()")).EnumerateArray().ToArray();
        return (windows[0], windows[1]);
    }

    // A chart offers its reset control only while its view differs from the full one.
    private static Task<bool[]> ZoomedAsync(IPage page) => page.EvaluateAsync<bool[]>("()=>roots.map(root=>!root.querySelector('[data-cfx-reset]').hidden)");

    private static double Minimum(JsonElement view, string axis) => view.GetProperty(axis).GetProperty("minimum").GetDouble();
    private static double Maximum(JsonElement view, string axis) => view.GetProperty(axis).GetProperty("maximum").GetDouble();

    private static void AssertWindow(JsonElement view, string axis, double minimum, double maximum) {
        Assert.Equal(minimum, Minimum(view, axis), 6);
        Assert.Equal(maximum, Maximum(view, axis), 6);
    }

    private static Chart Fitted(bool horizontal, bool low) {
        var chart = Chart.Create().Size(680, 340);
        chart = horizontal ? chart.XAxis(x => x.Bounds(0, 80)) : chart.YAxis(y => y.Bounds(0, 80));
        if (low) chart = chart.AddLine("Low", Points(7, 20, 33, 38, 41, 25, 27, 32));
        chart = chart.AddLine("High", Points(52, 67, 60, 76, 64, 61, 55, 70));
        if (horizontal) chart.Options.Lines.Orientation = ChartOrientation.Horizontal;
        return chart;
    }

    private static Chart Lines(double top) => Frame(top).AddLine("Lines", Points(Low));
    private static Chart Bars(double top) => Frame(top).AddBar("Bars", Points(High));
    private static Chart Frame(double top) => Chart.Create().Size(680, 340).YAxis(y => y.Bounds(0, top));
    private static ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();
}
