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

    // The first chart keeps another value policy, so the second one declines its bookmark of the view it was drawn with.
    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALegendFitOutlivesADeclinedBookmarkAndReturnsWithItsOwn(bool declined) {
        if (!Enabled) return;
        HtmlChartSection Section(int chart) => new HtmlInteractiveChartRenderer().PrepareSection(
            chart == 1 ? Lines().AddLine("Large", Points(70, 75, 78, 71, 79, 74, 72, 76)) : Lines(),
            chart == 0 ? new ChartCartesianViewport(x: new ChartAxisWindow(2, 7), valueDomain: ChartValueDomain.VisibleCategories) : null, options => {
                options.IdScope = "legend-fit-" + chart; options.Interaction.ChartId = "legend-fit-" + chart; options.Interaction.GroupName = "reader-windows";
                options.Interaction.Features = Enum.GetValues<ChartInteractionFeatures>().Aggregate((all, feature) => all | feature);
            });
        await using var session = await OpenAsync("<!doctype html><html><head><style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style></head><body>" + Section(0).Html + Section(1).Html + Section(2).Html
            + "<script>" + HtmlInteractiveChartRenderer.FeatureScript + "</script><script>" + HtmlInteractiveChartRenderer.Script + "</script></body></html>", 980, 1800);
        var page = session.Page;
        await page.EvaluateAsync("""
            ()=>{window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));
                window.apply=(chart,snapshot,sync)=>chart.root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot,sync}}));
                charts[1].root.querySelector('[data-cfx-role=legend-item][data-cfx-series="1"]').dispatchEvent(new MouseEvent('click',{bubbles:true}));}
            """);
        await SettlePresentationAsync(page);
        var fit = (await ViewAsync(page, 1)).GetProperty("y"); var low = fit.GetProperty("minimum").GetDouble(); var high = fit.GetProperty("maximum").GetDouble();
        Assert.True(high < 79);
        await page.EvaluateAsync(declined ? """
            ()=>{const root=charts[0].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                apply(charts[0],JSON.parse(root.dataset.cfxInteractionSnapshot),true);}
            """ : """
            ()=>{const root=charts[1].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                const snapshot=JSON.parse(root.dataset.cfxInteractionSnapshot);charts[2].setXWindow(2,7).setXWindow(1,8);window.full=charts[1].getViewport().y.maximum;apply(charts[1],snapshot,false);}
            """);
        await SettlePresentationAsync(page);
        if (!declined) Assert.Equal(80, await page.EvaluateAsync<double>("()=>full"), 6);
        await AssertViewAsync(page, 1, 1, 8, low, high);
        await page.EvaluateAsync("()=>{apply(charts[1],{version:2,nativeViewport:{y:{minimum:20,maximum:40}}},false);charts[2].setXWindow(2,7);}");
        await AssertViewAsync(page, 1, 2, 7, low, high);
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

    // The first chart falls while the linked one climbs, so its fitted range holds none of the linked chart's values.
    // Both span the same readings, which gives them one full value domain.
    [BrowserTheory]
    [InlineData(false, 0)]
    [InlineData(false, 6)]
    [InlineData(false, -6)]
    [InlineData(true, 0)]
    [InlineData(true, 6)]
    [InlineData(true, -6)]
    public async Task DraggingAConnectedChartLeavesTheLinkedValuesInView(bool horizontal, int drift) {
        if (!Enabled) return;
        await using var session = await OpenDraggableAsync(horizontal); var page = session.Page;
        var (category, value) = horizontal ? ("y", "x") : ("x", "y");
        await RunAsync(page, $"()=>charts[0].setViewport({{{category}:{{minimum:3,maximum:6}},valueDomain:'visibleCategories'}})", 2);
        var before = await ViewAsync(page, 0);
        await DragAsync(page, 0, horizontal, drift, 4);
        var panned = await ViewAsync(page, 0); var peer = await ViewAsync(page, 1);
        Assert.NotEqual(Bound(before, category, "minimum"), Bound(panned, category, "minimum"), 3);
        Assert.Equal(Span(before, value), Span(panned, value), 6);
        if (drift != 0) Assert.NotEqual(Bound(before, value, "minimum"), Bound(panned, value, "minimum"), 3);
        Assert.Equal(Bound(panned, category, "minimum"), Bound(peer, category, "minimum"), 6);
        await AssertValuesInViewAsync(page, 1, category, value);

        // Dragging the linked chart as well pins nothing: each chart fits the next categories again.
        await DragAsync(page, 1, horizontal, drift, 6);
        await AssertValuesInViewAsync(page, 0, category, value);
        await DragAsync(page, 0, horizontal, drift, 8);
        await AssertValuesInViewAsync(page, 1, category, value);

        // A bookmark of the dragged view restores it without handing its value range to the linked chart.
        await RunAsync(page, """
            ()=>{const root=charts[0].root;root.dispatchEvent(new CustomEvent('cfx-capture-state',{detail:{sync:false}}));
                root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{snapshot:JSON.parse(root.dataset.cfxInteractionSnapshot),sync:true}}));}
            """, 10);
        await AssertValuesInViewAsync(page, 1, category, value);

        // A value window the reader asks for is still shared, and stays shared through a drag.
        await RunAsync(page, $"()=>charts[0].setViewport({{{value}:{{minimum:30,maximum:70}}}})", 12);
        Assert.Equal(30, Bound(await ViewAsync(page, 1), value, "minimum"), 6);
        await DragAsync(page, 0, horizontal, 6, 14);
        panned = await ViewAsync(page, 0); peer = await ViewAsync(page, 1);
        Assert.NotEqual(30, Bound(panned, value, "minimum"), 3);
        foreach (var side in new[] { "minimum", "maximum" }) Assert.Equal(Bound(panned, value, side), Bound(peer, value, side), 6);
        AssertNoConsoleErrors(session);
    }

    // Between two drags the drawing is replaced by something other than a viewport reply.
    [BrowserTheory]
    [InlineData("annotation")]
    [InlineData("layout")]
    public async Task ADraggedFitStaysFittedWhenTheDrawingIsReplaced(string replacement) {
        if (!Enabled) return;
        await using var session = await OpenDraggableAsync(false, replacement == "layout"); var page = session.Page;
        await RunAsync(page, "()=>charts[0].setViewport({x:{minimum:3,maximum:6},valueDomain:'visibleCategories'})", 2);
        await DragAsync(page, 0, false, 6, 4);
        if (replacement == "annotation") {
            await page.EvaluateAsync("()=>charts[0].applyAnnotationChange({operation:'remove',id:'note'})");
            await page.WaitForFunctionAsync("()=>!charts[0].root.querySelector('.cfx-stage [data-cfx-annotation-id=note]')");
        } else {
            Assert.Equal("wide", await page.EvaluateAsync<string>("()=>charts[0].root.dataset.cfxAdaptiveDrawing"));
            await page.SetViewportSizeAsync(420, 1400);
            await page.WaitForFunctionAsync("()=>charts.every(chart=>chart.root.dataset.cfxAdaptiveDrawing==='narrow')");
            await SettlePresentationAsync(page);
        }
        await DragAsync(page, 0, false, 6, 6);
        await AssertValuesInViewAsync(page, 1, "x", "y");
        AssertNoConsoleErrors(session);
    }

    // The drag kept the values fitted, but the bookmark names its own.
    [BrowserFact]
    public async Task ADraggedFitGivesWayToTheValuesOfABookmark() {
        if (!Enabled) return;
        await using var session = await OpenDraggableAsync(false); var page = session.Page;
        await RunAsync(page, "()=>charts[0].setViewport({x:{minimum:3,maximum:6},valueDomain:'visibleCategories'})", 2);
        await DragAsync(page, 0, false, 6, 4);
        await RunAsync(page, """
            ()=>charts[0].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{sync:true,snapshot:{version:2,
                nativeViewport:{y:{minimum:20,maximum:60},valueDomain:'visibleCategories'}}}}))
            """, 6);
        foreach (var chart in new[] { 0, 1 }) {
            Assert.Equal(20, Bound(await ViewAsync(page, chart), "y", "minimum"), 6);
            Assert.Equal(60, Bound(await ViewAsync(page, chart), "y", "maximum"), 6);
        }
        AssertNoConsoleErrors(session);
    }

    // A saved page zooms the categories with its buttons and wheel, and the values only with Shift.
    [BrowserTheory]
    [InlineData(false, "button")]
    [InlineData(true, "button")]
    [InlineData(false, "keyboard")]
    [InlineData(false, "wheel")]
    [InlineData(true, "wheel")]
    [InlineData(false, "shift")]
    [InlineData(true, "shift")]
    public async Task ZoomingAConnectedChartSharesValuesOnlyWhenTheReaderAimsAtThem(bool horizontal, string input) {
        if (!Enabled) return;
        await using var session = await OpenDraggableAsync(horizontal); var page = session.Page;
        var (category, value) = horizontal ? ("y", "x") : ("x", "y"); var values = input == "shift";
        await RunAsync(page, $"()=>charts[0].setViewport({{{category}:{{minimum:2.5,maximum:6.5}},valueDomain:'visibleCategories'}})", 2);
        var before = await ViewAsync(page, 0);
        var chart = page.Locator(".cfx-interactive-chart").First; await chart.HoverAsync();
        if (input == "button") await chart.Locator("[data-cfx-zoom=in]").ClickAsync();
        else if (input == "keyboard") { await chart.Locator("[data-cfx-zoom=in]").FocusAsync(); await page.Keyboard.PressAsync("Enter"); }
        else {
            var box = await chart.Locator(".cfx-stage svg").First.BoundingBoxAsync();
            await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
            if (values) await page.Keyboard.DownAsync("Shift");
            await page.Mouse.WheelAsync(0, -240);
            if (values) await page.Keyboard.UpAsync("Shift");
        }
        await RunAsync(page, "()=>{}", 4);
        var zoomed = await ViewAsync(page, 0); var peer = await ViewAsync(page, 1);
        if (values) {
            Assert.Equal(Span(before, category), Span(zoomed, category), 6);
            Assert.True(Span(zoomed, value) < Span(before, value));
            Assert.Equal(Bound(zoomed, value, "minimum"), Bound(peer, value, "minimum"), 6);
        } else {
            Assert.True(Span(zoomed, category) < Span(before, category));
            Assert.Equal(Bound(zoomed, category, "minimum"), Bound(peer, category, "minimum"), 6);
            await AssertValuesInViewAsync(page, 0, category, value); await AssertValuesInViewAsync(page, 1, category, value);
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ZoomingOutAfterADragReturnsBothChartsToTheirFullView(bool horizontal) {
        if (!Enabled) return;
        await using var session = await OpenDraggableAsync(horizontal); var page = session.Page;
        var (category, value) = horizontal ? ("y", "x") : ("x", "y"); var full = (await ViewAsync(page, 0)).GetRawText();
        await RunAsync(page, $"()=>charts[0].setViewport({{{category}:{{minimum:2.5,maximum:6.5}},valueDomain:'visibleCategories'}})", 2);
        await DragAsync(page, 0, horizontal, 6, 4);
        var zoomOut = page.Locator(".cfx-interactive-chart").First.Locator("[data-cfx-zoom=out]");
        await zoomOut.ClickAsync(); await RunAsync(page, "()=>{}", 6);
        await AssertValuesInViewAsync(page, 0, category, value);
        for (var commits = 8; commits <= 12; commits += 2) { await zoomOut.ClickAsync(); await RunAsync(page, "()=>{}", commits); }
        foreach (var axis in new[] { category, value }) for (var chart = 0; chart < 2; chart++) {
            var view = await ViewAsync(page, chart); using var whole = JsonDocument.Parse(full);
            foreach (var side in new[] { "minimum", "maximum" }) Assert.Equal(Bound(whole.RootElement, axis, side), Bound(view, axis, side), 6);
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HostRepliesAndUpdatesKeepTheReadersModeAndScenario() {
        if (!Enabled) return;
        await using var session = await OpenConnectedAsync("x,y", "x,y"); var page = session.Page;
        const string state = "()=>{const data=charts[0].root.dataset;return [data.cfxMode,data.cfxActiveScenario,data.cfxActiveScenarioStep,data.cfxScenarioPlayback].map(value=>value||'').join()+','+(charts[0].root.querySelector('[data-cfx-mode-button=pan]')?.getAttribute('aria-pressed')||'');}";
        await RunAsync(page, "()=>charts[0].setXWindow(2,6)", 2);
        await page.EvaluateAsync("()=>charts[0].root.querySelector('[data-cfx-scenario=review]').click()");
        await page.EvaluateAsync("()=>charts[0].root.dispatchEvent(new CustomEvent('cfx-set-scenario-step',{detail:{index:1}}))");
        // Two drags in a row need Pan switched on once.
        await DragAsync(page, 0, false, 0, 4);
        Assert.Equal("pan,review,1,idle,true", await page.EvaluateAsync<string>(state));
        await DragAsync(page, 0, false, 0, 6, false);
        Assert.Equal("pan,review,1,idle,true", await page.EvaluateAsync<string>(state));
        Assert.NotEqual(0, await page.Locator(".cfx-interactive-chart").First.Locator(".cfx-scenario-step-active").CountAsync());

        // A bookmark applied while an older request is waiting keeps its mode and scenario when the reply arrives.
        await RunAsync(page, """
            ()=>{charts[0].setXWindow(3,5);charts[0].root.dispatchEvent(new CustomEvent('cfx-apply-state',{detail:{sync:false,
                snapshot:{version:2,mode:'',scenario:{id:'review',stepIndex:'0',playback:'paused'},selectedTargets:[]}}}));}
            """, 8);
        Assert.Equal(",review,0,paused,false", await page.EvaluateAsync<string>(state));

        // An ordinary update keeps them too; a drawing without Pan or the scenario falls back to its own.
        const string update = "async kind=>{const reply=await prepareLinked({chart:0,kind,basis:''});charts[0].update(reply.html,{basis:reply.basis});}";
        await page.EvaluateAsync("()=>charts[0].root.querySelector('[data-cfx-mode-button=pan]').click()");
        await page.EvaluateAsync(update, "reset");
        Assert.Equal("pan,review,0,paused,true", await page.EvaluateAsync<string>(state));
        await page.EvaluateAsync(update, "plain");
        Assert.Equal(",,,,", await page.EvaluateAsync<string>(state));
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

    // Low-level connections return only the section, so the page keeps each chart's basis.
    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenDraggableAsync(bool horizontal, bool adaptive = false) {
        var host = new Host(horizontal, horizontal, adaptive, new double[] { 76, 70, 43, 36, 28, 18, 9, 5 }, new double[] { 5, 9, 60, 64, 69, 72, 76, 74 });
        var session = await OpenAsync(host.Page, 980, 1400); var page = session.Page;
        await page.ExposeFunctionAsync("prepareLinked", (JsonElement request) => host.Prepare(request));
        await page.EvaluateAsync("""
            ()=>{
                window.charts=[...document.querySelectorAll('.cfx-interactive-chart')].map(root=>ChartForgeXCharts.get(root));
                window.requests=0;window.settled=0;window.failures=[];
                charts.forEach((chart,index)=>{
                    let basis='initial-'+index;
                    chart.root.addEventListener('cfxviewportrequest',()=>requests++);
                    chart.root.addEventListener('cfxviewportchange',()=>settled++);
                    chart.root.addEventListener('cfxviewporterror',event=>failures.push(event.detail.message));
                    const prepare=async request=>{const reply=await prepareLinked({...request,basis,chart:index});basis=reply.basis;return reply.html;};
                    chart.connectViewport(prepare).connectAnnotations(prepare);
                });
            }
            """);
        return session;
    }

    private static async Task DragAsync(IPage page, int chart, bool horizontal, int drift, int commits, bool choosePan = true) {
        var root = page.Locator(".cfx-interactive-chart").Nth(chart);
        await root.HoverAsync();
        var pan = root.Locator("[data-cfx-mode-button=pan]");
        if (choosePan && await pan.GetAttributeAsync("aria-pressed") != "true") await pan.ClickAsync();
        var box = await root.Locator(".cfx-stage svg").First.BoundingBoxAsync();
        float x = box!.X + box.Width / 2, y = box.Y + box.Height / 2;
        await page.Mouse.MoveAsync(x, y); await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + (horizontal ? drift : -70), y + (horizontal ? 40 : drift), new() { Steps = 4 }); await page.Mouse.UpAsync();
        await RunAsync(page, "()=>{}", commits);
    }

    private static double Bound(JsonElement view, string axis, string side) => view.GetProperty(axis).GetProperty(side).GetDouble();
    private static double Span(JsonElement view, string axis) => Bound(view, axis, "maximum") - Bound(view, axis, "minimum");
    private static async Task AssertValuesInViewAsync(IPage page, int chart, string category, string value) {
        var view = await ViewAsync(page, chart);
        var readings = chart == 0 ? new double[] { 76, 70, 43, 36, 28, 18, 9, 5 } : new double[] { 5, 9, 60, 64, 69, 72, 76, 74 };
        var visible = readings.Where((_, index) => index + 1 >= Bound(view, category, "minimum") && index + 1 <= Bound(view, category, "maximum")).ToArray();
        Assert.NotEmpty(visible);
        Assert.All(visible, reading => Assert.InRange(reading, Bound(view, value, "minimum"), Bound(view, value, "maximum")));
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
    private static ChartSeries Shared(bool reversed = false) => Series(reversed ? Readings.Reverse().ToArray() : Readings);
    private static ChartSeries Series(double[] readings) {
        var series = new ChartSeries(new ChartSeriesId("readings"), "Readings", ChartSeriesKind.Line, Points(readings));
        for (var index = 0; index < Readings.Length; index++) series.ObservationId(index, new ChartObservationId("reading-" + index));
        return series;
    }
    private static ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();

    /// <summary>Prepares each requested window, keeping an accepted value window and fitting the rest to the visible categories.</summary>
    private sealed class Host {
        private readonly HtmlInteractiveChartRenderer _renderer = new();
        private readonly Dictionary<string, HtmlChartSection> _sections = new();
        private readonly bool[] _horizontal;
        private readonly double[][]? _readings;
        private readonly bool _adaptive;
        internal Host(bool horizontalFirst, bool horizontalSecond = false, bool adaptive = false, params double[][] readings) {
            _adaptive = adaptive;
            _horizontal = new[] { horizontalFirst, horizontalSecond }; _readings = readings.Length == 0 ? null : readings;
            for (var chart = 0; chart < 2; chart++) _sections.Add("initial-" + chart, Section(chart, null));
        }
        internal string Page => "<!doctype html><html><head><style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style></head><body style='margin:12px'>"
            + _sections["initial-0"].Html + _sections["initial-1"].Html
            + "<script>" + HtmlInteractiveChartRenderer.FeatureScript + "</script><script>" + HtmlInteractiveChartRenderer.Script + "</script></body></html>";
        internal object Prepare(JsonElement request) {
            lock (_sections) {
                var chart = request.GetProperty("chart").GetInt32();
                ChartCartesianViewport? viewport = null;
                var kind = request.GetProperty("kind").GetString();
                if (kind == "remove") viewport = _sections[request.GetProperty("basis").GetString()!].PreparedVisual.CartesianViewport;
                else if (kind is not ("reset" or "plain")) {
                    var section = _sections[request.GetProperty("basis").GetString()!];
                    var basis = request.TryGetProperty("drawing", out var drawing) && drawing.GetString() == "narrow" ? section.NarrowPreparedVisual! : section.PreparedVisual;
                    var windows = request.TryGetProperty("sourceViewport", out var source); JsonElement window;
                    double Position(string side) => request.GetProperty(side).GetDouble();
                    var x = request.TryGetProperty("left", out _) ? basis.XProjection!.ConstrainViewport(Position("left"), Position("right"))
                        : windows && source.TryGetProperty("x", out window) ? basis.XProjection!.ConstrainViewport(NativeWindowTransport.Read(window)) : basis.CartesianViewport?.X;
                    var y = request.TryGetProperty("top", out _) ? basis.YProjection!.ConstrainViewport(Position("top"), Position("bottom"))
                        : windows && source.TryGetProperty("y", out window) ? basis.YProjection!.ConstrainViewport(NativeWindowTransport.Read(window)) : basis.CartesianViewport?.Y;
                    var policy = request.TryGetProperty("valueDomain", out var domain) && domain.GetString() == "visibleCategories" ? ChartValueDomain.VisibleCategories : ChartValueDomain.FullData;
                    if (x != null || y != null) viewport = new ChartCartesianViewport(x, y, valueDomain: policy);
                }
                var token = "prepared-" + _sections.Count; _sections.Add(token, Section(chart, viewport, kind == "plain", kind != "remove"));
                return new { html = _sections[token].Html, basis = token };
            }
        }
        private Chart Source(int chart, bool noted) {
            var source = Chart.Create().Size(680, 340).AddSeries(_readings == null ? Shared(chart == 1) : Series(_readings[chart]));
            if (noted && _readings != null && !_horizontal[chart]) source.AddAnnotation(ChartAnnotation.Note(new ChartPoint(4, 40), "Note", ChartForgeX.Primitives.ChartColor.FromRgb(37, 99, 235), new ChartAnnotationId("note")));
            if (_horizontal[chart]) source.Options.Lines.Orientation = ChartOrientation.Horizontal;
            return source;
        }
        private HtmlChartSection Section(int chart, ChartCartesianViewport? viewport, bool plain = false, bool noted = true) => _renderer.PrepareSection(Source(chart, noted), viewport, options => {
            if (_adaptive) options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
            options.IdScope = "linked-reader-" + chart; options.Interaction.ChartId = "linked-reader-" + chart; options.Interaction.GroupName = "reader-windows";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.StateBookmarks | ChartInteractionFeatures.SynchronizedCharts);
            if (plain) return;
            options.Interaction.Enable(ChartInteractionFeatures.Pan | ChartInteractionFeatures.StepPlayback);
            options.Interaction.AddScenario("review", "Review readings", scenario => scenario
                .AddSeriesStep(new ChartSeriesId("readings"), "Readings").AddSeriesStep(new ChartSeriesId("readings"), "Readings again"));
        });
    }
}
