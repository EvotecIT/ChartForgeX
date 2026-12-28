using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Rendering;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Linked charts tell a value window the reader asked for from one that was fitted to the data.</summary>
public sealed class LinkedReaderWindowBrowserTests {
    private static readonly double[] Readings = { 7, 20, 33, 58, 41, 25, 47, 52 };

    [BrowserFact]
    public async Task ACategoryRequestKeepsTheReadersValueWindowOnBothConnectedCharts() {
        if (!Enabled) return;
        await using var session = await OpenConnectedAsync("x,y", "x,y"); var page = session.Page;
        await RunAsync(page, "()=>charts[0].setViewport({x:{minimum:2,maximum:7},y:{minimum:20,maximum:50},valueDomain:'visibleCategories'})", 2);
        await AssertViewAsync(page, 1, 2, 7, 20, 50);
        await RunAsync(page, "()=>charts[0].setXWindow(3,6)", 4);
        await AssertViewAsync(page, 0, 3, 6, 20, 50);
        await AssertViewAsync(page, 1, 3, 6, 20, 50);
        AssertNoConsoleErrors(session);
    }

    // The peer's gestures cover only X in the second case; its host still accepts a Y window it is asked for.
    [BrowserTheory]
    [InlineData("x,y")]
    [InlineData("x")]
    public async Task ARestoredBookmarkBringsItsValueWindowToTheLinkedChart(string peerAxes) {
        if (!Enabled) return;
        await using var session = await OpenConnectedAsync("x,y", peerAxes); var page = session.Page;
        var initial = await ViewAsync(page, 1);
        var bookmark = new { version = 2, nativeViewport = new { x = new { minimum = 2, maximum = 6 }, y = new { minimum = 20, maximum = 50 }, valueDomain = "visibleCategories" } };
        await RunAsync(page, "snapshot=>charts[0].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync:true}}))", 2, bookmark);
        await AssertViewAsync(page, 0, 2, 6, 20, 50);
        await AssertViewAsync(page, 1, 2, 6, 20, 50);
        await page.Locator(".cfx-interactive-chart").First.HoverAsync();
        await RunAsync(page, "()=>charts[0].root.querySelector('[data-cfx-reset]').click()", 4);
        await AssertViewAsync(page, 1, 1, 8, initial.GetProperty("y").GetProperty("minimum").GetDouble(), initial.GetProperty("y").GetProperty("maximum").GetDouble());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AnUpdateRetiresTheReadersValueWindow() {
        if (!Enabled) return;
        await using var session = await OpenConnectedAsync("x,y", "x,y"); var page = session.Page;
        await RunAsync(page, "()=>charts[0].setViewport({x:{minimum:2,maximum:7},y:{minimum:20,maximum:50},valueDomain:'visibleCategories'})", 2);
        // The host replaces the drawing with one that has no value request, so its next fitted range is not the reader's.
        await page.EvaluateAsync("async()=>{const reply=await prepareLinked({chart:0,kind:'reset',basis:''});charts[0].update(reply.html,{basis:reply.basis});}");
        await RunAsync(page, "()=>charts[0].setViewport({x:{minimum:1,maximum:3},valueDomain:'visibleCategories'})", 4);
        var fitted = await ViewAsync(page, 0);
        Assert.True(fitted.GetProperty("y").GetProperty("maximum").GetDouble() < 50);
        // The linked chart holds the same readings in reverse, so it fits a different range to the same categories.
        Assert.True((await ViewAsync(page, 1)).GetProperty("y").GetProperty("maximum").GetDouble() > 50);
        // Neither fit is the reader's: a zoom of the linked chart leaves the first chart to its own values too.
        await RunAsync(page, "()=>charts[1].setXWindow(1,3)", 6);
        Assert.Equal(fitted.GetProperty("y").GetProperty("maximum").GetDouble(), (await ViewAsync(page, 0)).GetProperty("y").GetProperty("maximum").GetDouble(), 6);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AWindowThatEqualsALegendFitIsTheReadersOnlyWhenAskedFor() {
        if (!Enabled) return;
        await using var session = await OpenSavedAsync(Lines().AddLine("Large", Points(70, 75, 78, 71, 79, 74, 72, 76)), Lines()); var page = session.Page;
        await page.EvaluateAsync("()=>charts[0].root.querySelector('[data-cfx-role=legend-item][data-cfx-series=\"1\"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))");
        await SettlePresentationAsync(page);
        var fit = (await ViewAsync(page, 0)).GetProperty("y"); var low = fit.GetProperty("minimum").GetDouble(); var high = fit.GetProperty("maximum").GetDouble();
        Assert.True(high < 79);

        // A bookmark of the fitted view stays fitted when it returns.
        await page.EvaluateAsync("""
            ()=>{const root=charts[0].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:JSON.parse(root.dataset.cfxInteractionSnapshot),sync:true}}));
                charts[0].setXWindow(2,7);}
            """);
        await AssertViewAsync(page, 0, 2, 7, low, high); await AssertViewAsync(page, 1, 2, 7, 0, 80);

        await page.EvaluateAsync("fit=>charts[0].setYWindow(fit.low,fit.high)", new { low, high });
        await AssertViewAsync(page, 1, 2, 7, low, high);
        // The request survives capture and replay as well.
        await page.EvaluateAsync("""
            ()=>{const root=charts[0].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                const snapshot=JSON.parse(root.dataset.cfxInteractionSnapshot);charts[1].setViewport({x:{minimum:1,maximum:8},y:{minimum:0,maximum:80}});
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync:true}}));}
            """);
        await AssertViewAsync(page, 1, 2, 7, low, high);
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABookmarkWithNoWindowForALinkedChartStillRestoresItsSelection(bool invalid) {
        if (!Enabled) return;
        // A horizontal chart shares neither axis with a vertical one. A logarithmic chart shares X but cannot show a linear window.
        var peer = Lines();
        if (invalid) peer.XAxis(x => x.Scale(ChartScaleKind.Logarithmic));
        else { peer = Chart.Create().Size(680, 340).XAxis(x => x.Bounds(0, 90)).AddSeries(Shared()); peer.Options.Lines.Orientation = ChartOrientation.Horizontal; }
        await using var session = await OpenSavedAsync(Lines(), peer); var page = session.Page;
        var before = (await ViewAsync(page, 1)).GetRawText();
        await page.Locator(".cfx-interactive-chart").First.Locator(Point(0, 3)).FocusAsync(); await page.Keyboard.PressAsync("Space");
        await page.EvaluateAsync("""
            ()=>{const root=charts[0].root;charts[0].setXWindow(2,6);root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                window.bookmark=JSON.parse(root.dataset.cfxInteractionSnapshot);}
            """);
        Assert.Equal(1, await page.EvaluateAsync<int>("()=>bookmark.selectedTargets.length"));
        await page.EvaluateAsync("()=>charts[0].root.querySelector('[data-cfx-reset]').click()"); await SettlePresentationAsync(page);
        const string selected = "()=>charts[1].root.querySelectorAll('.cfx-stage .cfx-selected').length>0";
        Assert.False(await page.EvaluateAsync<bool>(selected));
        await page.EvaluateAsync("()=>charts[0].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:bookmark,sync:true}}))");
        await SettlePresentationAsync(page);
        Assert.Equal(!invalid, await page.EvaluateAsync<bool>(selected));
        Assert.Equal(before, (await ViewAsync(page, 1)).GetRawText());
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("cfxstate")]
    [InlineData("cfxstateapplied")]
    public async Task AListenerThatResetsTheChartDoesNotChangeTheBookmarkLinkedChartsReceive(string notification) {
        if (!Enabled) return;
        await using var session = await OpenSavedAsync(Lines(), Lines()); var page = session.Page;
        await page.EvaluateAsync("""
            notification=>{const root=charts[0].root,reset=()=>root.querySelector('[data-cfx-reset]').click();
                charts[0].setXWindow(2,6);
                if(notification==='cfxstate'){
                    root.addEventListener(notification,reset,{once:true});
                    root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:true}}));return;
                }
                root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                const snapshot=JSON.parse(root.dataset.cfxInteractionSnapshot);root.addEventListener(notification,reset,{once:true});
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync:true}}));}
            """, notification);
        await SettlePresentationAsync(page);
        await AssertViewAsync(page, 0, 1, 8, 0, 80); await AssertViewAsync(page, 1, 2, 6, 0, 80);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ABookmarkWithoutACategoryWindowLeavesTheLinkedChartsZoomAlone() {
        if (!Enabled) return;
        await using var session = await OpenSavedAsync(Lines(), Lines().YAxis(y => y.Bounds(0, 90))); var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{const apply=(chart,nativeViewport,sync)=>chart.root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:{version:2,nativeViewport},sync}}));
                apply(charts[1],{x:{minimum:3,maximum:6}},false);apply(charts[0],{y:{minimum:20,maximum:60}},true);}
            """);
        await SettlePresentationAsync(page);
        await AssertViewAsync(page, 0, 1, 8, 20, 60); await AssertViewAsync(page, 1, 3, 6, 0, 90);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ABookmarkWithoutAValueWindowLeavesTheLinkedChartsFitAlone() {
        if (!Enabled) return;
        await using var session = await OpenSavedAsync(Lines(), Lines().AddLine("Large", Points(70, 75, 78, 71, 79, 74, 72, 76))); var page = session.Page;
        await page.EvaluateAsync("()=>charts[1].root.querySelector('[data-cfx-role=legend-item][data-cfx-series=\"1\"]').dispatchEvent(new MouseEvent('click',{bubbles:true}))");
        await SettlePresentationAsync(page);
        var fit = (await ViewAsync(page, 1)).GetProperty("y"); var low = fit.GetProperty("minimum").GetDouble(); var high = fit.GetProperty("maximum").GetDouble();
        Assert.True(high < 79);
        await page.EvaluateAsync("""
            ()=>{const apply=(chart,nativeViewport,sync)=>chart.root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:{version:2,nativeViewport},sync}}));
                apply(charts[1],{y:{minimum:20,maximum:40}},false);apply(charts[0],{x:{minimum:1,maximum:8}},true);}
            """);
        await AssertViewAsync(page, 1, 1, 8, 20, 40);
        await page.EvaluateAsync("()=>charts[0].setXWindow(2,7)");
        await AssertViewAsync(page, 1, 2, 7, low, high);
        AssertNoConsoleErrors(session);
    }

    // The legend fits the first chart to 0..41, and a drag that drifts upward cannot move a range that starts at the bottom.
    [BrowserFact]
    public async Task ASidewaysPanOfAFittedChartLeavesTheLinkedValuesInView() {
        if (!Enabled) return;
        var source = Chart.Create().Size(680, 340).YAxis(y => y.Bounds(0, 80))
            .AddArea("Small", Points(7, 20, 33, 28, 41, 25, 30, 22)).AddArea("Large", Points(50, 60, 70, 75, 72, 66, 58, 61));
        await using var session = await OpenAsync(new[] { source, Lines() }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Full; options.Columns = 1; options.Interaction.GroupName = "reader-windows";
            options.Interaction.Features = Enum.GetValues<ChartInteractionFeatures>().Aggregate((all, feature) => all | feature);
        }), 980, 1400);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));}");
        var first = page.Locator(".cfx-interactive-chart").First;
        await first.GetByRole(Microsoft.Playwright.AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("Large") }).First.ClickAsync();
        await page.EvaluateAsync("()=>charts[0].setXWindow(2,6)");
        await SettlePresentationAsync(page);
        await AssertViewAsync(page, 0, 2, 6, 0, 41);
        await first.GetByRole(Microsoft.Playwright.AriaRole.Button, new() { Name = "Pan chart" }).ClickAsync();
        var box = await first.Locator(".cfx-stage svg").First.BoundingBoxAsync();
        float x = box!.X + box.Width / 2, y = box.Y + box.Height / 2;
        await page.Mouse.MoveAsync(x, y); await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x - 80, y - 6, new() { Steps = 4 }); await page.Mouse.UpAsync();
        await SettlePresentationAsync(page);
        var panned = await page.EvaluateAsync<double[]>("()=>charts.flatMap(chart=>[chart.getXWindow().minimum,chart.getYWindow().minimum,chart.getYWindow().maximum])");
        Assert.True(panned[0] > 2.1); Assert.Equal(panned[0], panned[3], 6);
        Assert.Equal(new double[] { 0, 41, 0, 80 }, new[] { panned[1], panned[2], panned[4], panned[5] });
        AssertNoConsoleErrors(session);
    }

    // Connecting a host drops the saved view; after disconnecting, the chart builds a new one while it is linked.
    [BrowserTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EveryLinkedChartReturnsToItsFullViewAfterAHostDisconnects(bool reset) {
        if (!Enabled) return;
        await using var session = await OpenAsync(new[] { Lines(), Lines(), Lines() }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Full; options.Columns = 1; options.Interaction.GroupName = "reader-windows";
            options.Interaction.Features = ChartInteractionFeatures.Zoom | ChartInteractionFeatures.SynchronizedCharts;
        }), 980, 1400);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));charts[1].connectViewport(async()=>null).connectViewport(null);charts[0].setXWindow(2,6);}");
        await SettlePresentationAsync(page);
        for (var chart = 0; chart < 3; chart++) await AssertViewAsync(page, chart, 2, 6, 0, 80);
        await page.EvaluateAsync(reset ? "()=>charts[0].root.querySelector('[data-cfx-reset]').click()" : "()=>charts[0].setXWindow(1,8)");
        await SettlePresentationAsync(page);
        for (var chart = 0; chart < 3; chart++) await AssertViewAsync(page, chart, 1, 8, 0, 80);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ALateReplyForAnOlderBookmarkKeepsTheNewerSelection() {
        if (!Enabled) return;
        // The horizontal chart shares neither axis with its peer, so its bookmark applies there without a host request.
        await using var session = await OpenConnectedAsync(true, "x,y", "x,y"); var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{window.target=index=>({seriesKey:'readings',seriesScope:'shared',targetKind:'point',observationId:'reading-'+index});
                window.selected=()=>[...new Set([...charts[1].root.querySelectorAll('.cfx-stage .cfx-selected')].map(node=>node.dataset.cfxObservationId))].join();
                window.held=new Promise(resolve=>window.release=resolve);
                charts[1].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{sync:false,snapshot:{version:2,selectedTargets:[target(2)],nativeViewport:{x:{minimum:2,maximum:6}}}}}));
                charts[0].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{sync:true,snapshot:{version:2,selectedTargets:[target(4)],nativeViewport:{x:{minimum:20,maximum:50}}}}}));}
            """);
        await page.WaitForFunctionAsync("()=>settled===1||failures.length");
        Assert.Equal("reading-4", await page.EvaluateAsync<string>("()=>selected()"));
        await RunAsync(page, "()=>release()", 2);
        Assert.Equal("reading-4", await page.EvaluateAsync<string>("()=>selected()"));
        var view = (await ViewAsync(page, 1)).GetProperty("x");
        Assert.Equal(2, view.GetProperty("minimum").GetDouble(), 6); Assert.Equal(6, view.GetProperty("maximum").GetDouble(), 6);
        AssertNoConsoleErrors(session);
    }

    // A saved page starts with the value window its author prepared. Linked charts don't take it, and a bookmark doesn't call it fitted.
    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABookmarkOfAPreparedValueWindowAsksTheHostForThatWindow(bool twoValueAxes) {
        if (!Enabled) return;
        HtmlChartSection Section(int chart) {
            var source = Lines();
            if (twoValueAxes) { source.AddLine("Rate", Points(1, 2, 3, 4, 3, 2, 1, 2)); source.Series[1].ValueAxis = ChartAxisSide.Secondary; }
            return new HtmlInteractiveChartRenderer().PrepareSection(source, chart == 0 ? new ChartCartesianViewport(y: new ChartAxisWindow(20, 50)) : null, options => {
                options.IdScope = "authored-" + chart; options.Interaction.ChartId = "authored-" + chart; options.Interaction.GroupName = "reader-windows";
                options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.StateBookmarks | ChartInteractionFeatures.SynchronizedCharts);
            });
        }
        await using var session = await OpenAsync("<!doctype html><html><head><style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style></head><body>" + Section(0).Html + Section(1).Html
            + "<script>" + HtmlInteractiveChartRenderer.FeatureScript + "</script><script>" + HtmlInteractiveChartRenderer.Script + "</script></body></html>", 980, 1400);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));charts[0].setXWindow(2,6);}");
        await SettlePresentationAsync(page);
        await AssertViewAsync(page, 0, 2, 6, 20, 50); await AssertViewAsync(page, 1, 2, 6, 0, 80);
        var requested = await page.EvaluateAsync<JsonElement>("""
            ()=>new Promise(resolve=>{const root=charts[0].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                const snapshot=JSON.parse(root.dataset.cfxInteractionSnapshot);
                charts[0].connectNative(request=>{resolve(request.sourceViewport.y);return new Promise(()=>{});},{basis:'authored',axes:['x','y']});
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync:false}}));})
            """);
        Assert.Equal(20, requested.GetProperty("minimum").GetDouble(), 6); Assert.Equal(50, requested.GetProperty("maximum").GetDouble(), 6);
        AssertNoConsoleErrors(session);
    }

    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenSavedAsync(Chart first, Chart second) {
        var session = await OpenAsync(new[] { first, second }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Full; options.Columns = 1; options.Interaction.GroupName = "reader-windows";
            options.Interaction.Features = Enum.GetValues<ChartInteractionFeatures>().Aggregate((all, feature) => all | feature);
        }), 980, 1400);
        await session.Page.EvaluateAsync("()=>{window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));}");
        return session;
    }

    private static Task<HtmlTinkerX.HtmlBrowserSession> OpenConnectedAsync(params string[] axes) => OpenConnectedAsync(false, axes);
    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenConnectedAsync(bool horizontalFirst, params string[] axes) {
        var host = new Host(horizontalFirst);
        var session = await OpenAsync(host.Page, 980, 1400); var page = session.Page;
        await page.ExposeFunctionAsync("prepareLinked", (JsonElement request) => host.Prepare(request));
        await page.EvaluateAsync("""
            axes=>{
                window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));
                window.requests=0;window.settled=0;window.failures=[];
                charts.forEach((chart,index)=>{
                    chart.root.addEventListener('cfxviewportrequest',()=>requests++);
                    chart.root.addEventListener('cfxviewportchange',()=>settled++);
                    chart.root.addEventListener('cfxviewporterror',event=>failures.push(event.detail.message));
                    chart.connectNative(async request=>{if(index===1)await window.held;return prepareLinked({...request,chart:index});},{basis:'initial-'+index,axes:axes[index].split(',')});
                });
            }
            """, axes);
        return session;
    }

    // Every request on either chart has been answered once the expected number has committed.
    private static async Task RunAsync(IPage page, string script, int commits, object? argument = null) {
        await page.EvaluateAsync(script, argument);
        await page.WaitForFunctionAsync("commits=>settled>=commits&&settled===requests||failures.length", commits);
        Assert.Empty(await page.EvaluateAsync<string[]>("()=>failures"));
        Assert.Equal(commits, await page.EvaluateAsync<int>("()=>settled"));
    }

    private static Task<JsonElement> ViewAsync(IPage page, int chart) => page.EvaluateAsync<JsonElement>("chart=>charts[chart].getViewport()", chart);
    private static async Task AssertViewAsync(IPage page, int chart, double left, double right, double bottom, double top) {
        var view = await ViewAsync(page, chart);
        foreach (var (axis, minimum, maximum) in new[] { ("x", left, right), ("y", bottom, top) }) {
            Assert.Equal(minimum, view.GetProperty(axis).GetProperty("minimum").GetDouble(), 6);
            Assert.Equal(maximum, view.GetProperty(axis).GetProperty("maximum").GetDouble(), 6);
        }
    }

    private static Chart Lines() => Chart.Create().Size(680, 340).YAxis(y => y.Bounds(0, 80)).AddSeries(Shared());
    // Linked charts match a selection by series and observation identity.
    private static ChartSeries Shared(bool reversed = false) {
        var series = new ChartSeries(new ChartSeriesId("readings"), "Readings", ChartSeriesKind.Line, Points(reversed ? Readings.Reverse().ToArray() : Readings));
        for (var index = 0; index < Readings.Length; index++) series.ObservationId(index, new ChartObservationId("reading-" + index));
        return series;
    }
    private static ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();

    /// <summary>Prepares each requested window, keeping an accepted value window and fitting the rest to the visible categories.</summary>
    private sealed class Host {
        private readonly HtmlInteractiveChartRenderer _renderer = new();
        private readonly Dictionary<string, HtmlChartSection> _sections = new();
        private readonly bool _horizontalFirst;
        internal Host(bool horizontalFirst) { _horizontalFirst = horizontalFirst; for (var chart = 0; chart < 2; chart++) _sections.Add("initial-" + chart, Section(chart, null)); }
        internal string Page => "<!doctype html><html><head><style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style></head><body style='margin:12px'>"
            + _sections["initial-0"].Html + _sections["initial-1"].Html
            + "<script>" + HtmlInteractiveChartRenderer.FeatureScript + "</script><script>" + HtmlInteractiveChartRenderer.Script + "</script></body></html>";
        internal object Prepare(JsonElement request) {
            lock (_sections) {
                var chart = request.GetProperty("chart").GetInt32();
                ChartCartesianViewport? viewport = null;
                if (request.GetProperty("kind").GetString() != "reset") {
                    var basis = _sections[request.GetProperty("basis").GetString()!].PreparedVisual;
                    var source = request.GetProperty("sourceViewport");
                    var x = source.TryGetProperty("x", out var category) ? basis.XProjection!.ConstrainViewport(NativeWindowTransport.Read(category)) : basis.CartesianViewport?.X;
                    var y = source.TryGetProperty("y", out var value) ? basis.YProjection!.ConstrainViewport(NativeWindowTransport.Read(value)) : basis.CartesianViewport?.Y;
                    var policy = request.TryGetProperty("valueDomain", out var domain) && domain.GetString() == "visibleCategories" ? ChartValueDomain.VisibleCategories : ChartValueDomain.FullData;
                    if (x != null || y != null) viewport = new ChartCartesianViewport(x, y, valueDomain: policy);
                }
                var token = "prepared-" + _sections.Count; _sections.Add(token, Section(chart, viewport));
                return new { html = _sections[token].Html, basis = token };
            }
        }
        private Chart Source(int chart) {
            var source = Chart.Create().Size(680, 340).AddSeries(Shared(chart == 1));
            if (_horizontalFirst && chart == 0) source.Options.Lines.Orientation = ChartOrientation.Horizontal;
            return source;
        }
        private HtmlChartSection Section(int chart, ChartCartesianViewport? viewport) => _renderer.PrepareSection(Source(chart), viewport, options => {
            options.IdScope = "linked-reader-" + chart; options.Interaction.ChartId = "linked-reader-" + chart; options.Interaction.GroupName = "reader-windows";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.StateBookmarks | ChartInteractionFeatures.SynchronizedCharts);
        });
    }
}
