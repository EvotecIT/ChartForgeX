using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;
using static ChartForgeX.Tests.InteractiveDrilldownTests;

namespace ChartForgeX.Tests;

[Trait("BrowserSuite", "Compatibility")]
public sealed class InteractiveDrilldownBrowserTests {
    private const string Parent = "section.cfx-interactive-chart:not([data-cfx-drill-level])";
    private const string Child = "section.cfx-interactive-chart[data-cfx-drill-level=\"1\"]";
    private const string Breadcrumbs = " nav[data-cfx-drill-breadcrumbs] button";
    private static string PointIn(string section, int x) => section + " .cfx-stage g[data-cfx-role=\"point\"][data-cfx-x=\"" + x + "\"]";

    // The parent's reading state: selected categories, the standalone data window and the drawn zoom.
    private const string ViewScript = """
        selector=>{const root=document.querySelector(selector);return JSON.stringify({
            selected:[...root.querySelectorAll('.cfx-stage .cfx-selected[data-cfx-x]')].map(node=>node.dataset.cfxX),
            windows:root._cfxStandaloneViewport?.windows||null,zoom:root.dataset.cfxZoom||'1'});}
        """;

    private static Task<string> ViewAsync(IPage page) => page.EvaluateAsync<string>(ViewScript, Parent);
    private static Task WaitStatusAsync(IPage page, string text) =>
        page.WaitForFunctionAsync("text=>document.querySelector('[data-cfx-drill-status]')?.textContent===text", text);

    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Full, ChartSeriesKind.Bar)]
    [InlineData(HtmlChartRuntime.Standalone, ChartSeriesKind.Line)]
    public async Task PointerAndKeyboardOpenEmbeddedChildrenAndBreadcrumbsRestoreSelectionWindowAndFocus(HtmlChartRuntime runtime, ChartSeriesKind kind) {
        if (!Enabled) return;
        var html = Quarters(kind).ToInteractiveHtmlPage(options => {
            options.Runtime = runtime;
            options.Interaction.ChartId = "sales";
            options.Interaction.Enable(ChartInteractionFeatures.Zoom);
            options.Drilldown.Add("Q1", Regions("Q1")).Add("Q2", Regions("Q2"));
        });
        await using var session = await OpenAsync(html, 760, 620);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.drills=[];document.addEventListener('cfxdrill',e=>drills.push({action:e.detail.action,level:e.detail.level,targetId:e.detail.targetId,path:e.detail.path.map(p=>p.label)}));}");
        var describedBy = await page.Locator(PointIn(Parent, 1)).GetAttributeAsync("aria-description");
        Assert.Equal("Opens Q1 by region", describedBy);
        Assert.Null(await page.Locator(PointIn(Parent, 3)).GetAttributeAsync("aria-description"));

        // A category without a target keeps selection; the zoomed window is part of the view to restore.
        await page.Locator(PointIn(Parent, 3)).ClickAsync();
        var beforeZoom = await ViewAsync(page);
        await page.Locator(Parent + " [data-cfx-zoom=in]").ClickAsync();
        await SettlePresentationAsync(page);
        var before = await ViewAsync(page);
        Assert.Contains("\"selected\":[\"3\"]", before);
        Assert.NotEqual(beforeZoom, before);

        // Pointer drill: the child replaces the parent in place, with breadcrumbs and an announcement.
        await page.Locator(PointIn(Parent, 1)).ClickAsync();
        await page.Locator(Child).WaitForAsync();
        Assert.Equal("true", await page.Locator(Parent).GetAttributeAsync("data-cfx-drill-hidden"));
        Assert.True(await page.Locator(Child).IsVisibleAsync());
        Assert.False(await page.Locator(Parent).IsVisibleAsync());
        Assert.Equal("sales-q1", await page.Locator(Child).GetAttributeAsync("data-cfx-chart-id"));
        Assert.Equal("true", await page.Locator(Child).GetAttributeAsync("data-cfx-runtime-bound"));
        var crumbs = page.Locator(Child + " nav[data-cfx-drill-breadcrumbs] button");
        Assert.Equal(new[] { "Sales by quarter", "Q1 by region" }, await crumbs.AllTextContentsAsync());
        Assert.Equal("page", await crumbs.Nth(1).GetAttributeAsync("aria-current"));
        Assert.Equal("Drill-down path", await page.Locator(Child + " nav[data-cfx-drill-breadcrumbs]").GetAttributeAsync("aria-label"));
        Assert.True(await crumbs.Nth(1).EvaluateAsync<bool>("node=>document.activeElement===node"));
        await WaitStatusAsync(page, "Showing Q1 by region, level 2 of 2");
        Assert.Equal(0, await page.Locator(Child + " .cfx-selected").CountAsync());

        // Keyboard return: the parent breadcrumb is one Shift+Tab away and Enter activates it.
        await page.Keyboard.PressAsync("Shift+Tab");
        Assert.True(await crumbs.Nth(0).EvaluateAsync<bool>("node=>document.activeElement===node"));
        await page.Keyboard.PressAsync("Enter");
        await page.Locator(Child).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await SettlePresentationAsync(page);
        Assert.Null(await page.Locator(Parent).GetAttributeAsync("data-cfx-drill-hidden"));
        Assert.Equal(before, await ViewAsync(page));
        Assert.True(await page.Locator(PointIn(Parent, 1)).EvaluateAsync<bool>("node=>node.contains(document.activeElement)"));
        Assert.Equal(0, await page.Locator("nav[data-cfx-drill-breadcrumbs]").CountAsync());
        await WaitStatusAsync(page, "Back to Sales by quarter");

        // Keyboard drill: Enter opens the focused category, Space keeps selecting it.
        var second = page.Locator(PointIn(Parent, 2));
        await FocusWithKeyboardAsync(page, second);
        await page.Keyboard.PressAsync("Space");
        Assert.Equal(0, await page.Locator(Child).CountAsync());
        Assert.Contains("\"2\"", await ViewAsync(page));
        await page.Keyboard.PressAsync("Space");
        await page.Keyboard.PressAsync("Enter");
        await page.Locator(Child).WaitForAsync();
        Assert.Equal("sales-q2", await page.Locator(Child).GetAttributeAsync("data-cfx-chart-id"));
        await WaitStatusAsync(page, "Showing Q2 by region, level 2 of 2");
        // The child is an ordinary chart: its own points take keyboard focus and selection.
        var north = page.Locator(PointIn(Child, 1));
        await FocusWithKeyboardAsync(page, north);
        await page.Keyboard.PressAsync("Space");
        Assert.Equal(1, await page.Locator(Child + " .cfx-stage .cfx-selected").CountAsync());
        await page.Locator(Child + " nav[data-cfx-drill-breadcrumbs] button[data-cfx-drill-level=\"0\"]").ClickAsync();
        await page.Locator(Child).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await SettlePresentationAsync(page);
        Assert.Equal(before, await ViewAsync(page));
        Assert.True(await second.EvaluateAsync<bool>("node=>node.contains(document.activeElement)"));

        var drills = await page.EvaluateAsync<JsonElement>("()=>drills");
        Assert.Equal(new[] { "open:1:q1", "return:0:", "open:1:q2", "return:0:" },
            drills.EnumerateArray().Select(item => item.GetProperty("action").GetString() + ":" + item.GetProperty("level").GetInt32() + ":" + item.GetProperty("targetId").GetString()));
        Assert.Equal(new[] { "Sales by quarter", "Q1 by region" }, drills[0].GetProperty("path").EnumerateArray().Select(item => item.GetString()));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HostCallbackSuppliesOnDemandChildrenAndRejectionsKeepTheParent() {
        if (!Enabled) return;
        var renderer = new HtmlInteractiveChartRenderer();
        var html = Quarters().ToInteractiveHtmlPage(options => {
            options.Interaction.ChartId = "sales";
            options.Drilldown.AddOnDemand("Q3", "Q3 by region").AddOnDemand("Q4", "Q4 by region")
                .Add("Q1", Regions("Q1"), configure: child => child.Drilldown.AddOnDemand("North", "North sites"));
        });
        await using var session = await OpenAsync(html, 760, 620);
        var page = session.Page;
        await page.ExposeFunctionAsync("prepareChild", (string id) => renderer.PrepareSection(Regions(id), configure: options => {
            options.Interaction.ChartId = "sales-" + id; options.IdScope = "sales-" + id;
        }).Html);
        await page.EvaluateAsync("""
            ()=>{window.requests=[];window.errors=[];
                document.addEventListener('cfxdrillerror',e=>errors.push(e.detail.targetId+':'+e.detail.reason));
                document.addEventListener('cfxdrillrequest',async e=>{
                    const detail=e.detail;requests.push({targetId:detail.targetId,category:detail.category,level:detail.level,chartId:detail.chartId});
                    if(detail.targetId==='q4'){detail.reject('offline');return;}
                    detail.respond(await prepareChild(detail.category));
                });}
            """);

        await page.Locator(PointIn(Parent, 4)).ClickAsync();
        await WaitStatusAsync(page, "Q4 by region could not be loaded.");
        Assert.Equal(0, await page.Locator(Child).CountAsync());
        Assert.True(await page.Locator(Parent).IsVisibleAsync());
        Assert.Equal(new[] { "q4:offline" }, (await page.EvaluateAsync<string[]>("()=>errors")));

        await page.Locator(PointIn(Parent, 3)).ClickAsync();
        await page.Locator(Child).WaitForAsync();
        Assert.Equal("sales-Q3", await page.Locator(Child).GetAttributeAsync("data-cfx-chart-id"));
        await WaitStatusAsync(page, "Showing Q3 by region, level 2 of 2");
        await page.Locator(Child + " nav[data-cfx-drill-breadcrumbs] button[data-cfx-drill-level=\"0\"]").ClickAsync();
        await page.Locator(Child).WaitForAsync(new() { State = WaitForSelectorState.Detached });

        // An embedded child asks the host for its own on-demand level; the breadcrumbs cover all three.
        await page.Locator(PointIn(Parent, 1)).ClickAsync();
        await page.Locator(PointIn(Child, 1)).ClickAsync();
        const string grandchild = "section.cfx-interactive-chart[data-cfx-drill-level=\"2\"]";
        await page.Locator(grandchild).WaitForAsync();
        Assert.True(await page.Locator(Child).IsHiddenAsync());
        Assert.Equal(new[] { "Sales by quarter", "Q1 by region", "North sites" },
            await page.Locator(grandchild + " nav[data-cfx-drill-breadcrumbs] button").AllTextContentsAsync());
        await WaitStatusAsync(page, "Showing North sites, level 3 of 3");
        await page.Locator(grandchild + " nav[data-cfx-drill-breadcrumbs] button[data-cfx-drill-level=\"1\"]").ClickAsync();
        await page.Locator(grandchild).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        Assert.True(await page.Locator(Child).IsVisibleAsync());
        await WaitStatusAsync(page, "Back to Q1 by region");

        var requests = await page.EvaluateAsync<JsonElement>("()=>requests");
        Assert.Equal(new[] { "sales:q4:0", "sales:q3:0", "sales:north:1" }, requests.EnumerateArray()
            .Select(item => item.GetProperty("chartId").GetString() + ":" + item.GetProperty("targetId").GetString() + ":" + item.GetProperty("level").GetInt32()));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdaptiveDrilledChildKeepsBreadcrumbsFocusAndPrintBehaviorAcrossDrawingReplacement(bool onDemand) {
        if (!Enabled) return;
        static void ConfigureChild(HtmlChartInteractionOptions options) {
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
            options.Adaptive.Breakpoint = 560;
            options.Adaptive.NarrowWidth = 360;
        }
        var html = Quarters().ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation;
            if (onDemand) options.Drilldown.AddOnDemand("Q1", "Q1 by region");
            else options.Drilldown.Add("Q1", Regions("Q1"), configure: ConfigureChild);
        });
        await using var session = await OpenAsync(html, 820, 700);
        var page = session.Page;
        var renderer = new HtmlInteractiveChartRenderer();
        if (onDemand) {
            var section = renderer.PrepareSection(Regions("Q1"), configure: options => {
                ConfigureChild(options);
                options.IncludeContextMenu = true;
                options.Interaction.Enable(ChartInteractionFeatures.Export);
            });
            await page.Locator(Parent).EvaluateAsync("(root, html)=>root.addEventListener('cfxdrillrequest', event=>event.detail.respond(html))", section.Html);
        }
        await page.Locator(PointIn(Parent, 1)).ClickAsync();
        var current = page.Locator(Child + Breadcrumbs + "[aria-current=page]");
        Assert.True(await current.EvaluateAsync<bool>("node=>document.activeElement===node"));
        if (onDemand) {
            await page.Locator(PointIn(Child, 1)).ClickAsync(new() { Button = MouseButton.Right });
            await page.GetByRole(AriaRole.Menu).WaitForAsync();
            await page.Keyboard.PressAsync("Escape");
        }

        var back = page.Locator(Child + Breadcrumbs).First;
        await back.FocusAsync();
        await page.SetViewportSizeAsync(430, 700);
        await page.Locator(Child + "[data-cfx-adaptive-drawing=narrow]").WaitForAsync();
        Assert.True(await back.EvaluateAsync<bool>("node=>document.activeElement===node"));

        var replacement = renderer.PrepareSection(Regions("Updated"), configure: options => {
            ConfigureChild(options);
            options.Interaction.ChartId = "updated";
        });
        await page.Locator(Child).EvaluateAsync("(root, html)=>ChartForgeXCharts.get(root).update(html)", replacement.Html);
        Assert.Equal("updated", await page.Locator(Child).GetAttributeAsync("data-cfx-chart-id"));
        Assert.True(await back.EvaluateAsync<bool>("node=>document.activeElement===node"));
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.True(await page.Locator(Parent).IsVisibleAsync());
        Assert.True(await page.Locator(Child).IsHiddenAsync());
        await page.EmulateMediaAsync(new() { Media = Media.Screen });
        await back.ClickAsync();
        Assert.True(await page.Locator(Parent).IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task LateFeatureRegistrationDescribesTargetsAndDrilledChartsUseTheHostsNamedSlot() {
        if (!Enabled) return;
        var renderer = new HtmlInteractiveChartRenderer();
        var section = renderer.PrepareSection(Quarters(), configure: options => options.Drilldown.Add("Q1", Regions("Q1")));
        var html = "<style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style><div id=\"chart-host\"></div><script>"
            + HtmlInteractiveChartRenderer.Script + "</script>";
        await using var session = await OpenAsync(html, 820, 700);
        var page = session.Page;
        await page.EvaluateAsync("""
            html => {
                const host = document.querySelector('#chart-host');
                host.attachShadow({mode: 'open'}).innerHTML = '<slot name="chart"></slot>';
                host.insertAdjacentHTML('beforeend', html);
                host.firstElementChild.slot = 'chart';
                ChartForgeXCharts.mount(host.firstElementChild);
            }
            """, section.Html);
        await page.AddScriptTagAsync(new() { Content = HtmlInteractiveChartRenderer.FeatureScript });
        var point = page.Locator(PointIn(Parent, 1));
        Assert.Equal("Opens Q1 by region", await point.GetAttributeAsync("aria-description"));
        await point.ClickAsync();
        await page.Locator(Child).WaitForAsync();
        Assert.Equal("chart", await page.Locator(Child).EvaluateAsync<string>("node=>node.assignedSlot?.name"));
        Assert.Equal("chart", await page.Locator("[data-cfx-drill-status]").EvaluateAsync<string>("node=>node.assignedSlot?.name"));
        await page.Locator(Child + Breadcrumbs).First.ClickAsync();
        Assert.True(await point.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExternalDrilldownHandlesSceneReplacementAndRetryableLoadFailure(bool replaceScene) {
        if (!Enabled) return;
        var html = Quarters().ToInteractiveHtmlPage(options => {
            options.ExternalAssets = new HtmlAssetReferences("https://chartforgex.test/assets");
            options.Drilldown.Add("Q1", Regions("Q1"));
        });
        var files = HtmlInteractiveAssetFiles.Charts().ToDictionary(file => file.FileName);
        var allowFeature = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var featureRequests = 0;
        await using var session = await OpenAsync("<body></body>");
        var page = session.Page;
        await page.RouteAsync("https://chartforgex.test/assets/**", async route => {
            var filename = new Uri(route.Request.Url).Segments.Last();
            if (filename.StartsWith("cfx-feature-drilldown.", StringComparison.Ordinal)
                && Interlocked.Increment(ref featureRequests) == 1 && !await allowFeature.Task) {
                await route.AbortAsync();
                return;
            }
            await route.FulfillAsync(new() {
                Body = files[filename].Content,
                ContentType = filename.EndsWith(".css", StringComparison.Ordinal) ? "text/css" : "application/javascript",
                Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" }
            });
        });
        try {
            await page.SetContentAsync(html, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
            var parent = page.Locator(Parent);
            var point = page.Locator(PointIn(Parent, 1));
            await page.EvaluateAsync("()=>document.addEventListener('cfxdrillerror',e=>window.drillLoadError=e.detail.targetId)");
            await point.ClickAsync();
            if (!replaceScene) {
                allowFeature.SetResult(false);
                await page.WaitForFunctionAsync("()=>window.drillLoadError === 'q1'");
                Assert.Equal("Q1 by region could not be loaded.", await parent.Locator("[data-cfx-live]").TextContentAsync());
                Assert.True(await parent.IsVisibleAsync());
                await point.ClickAsync();
                await page.Locator(Child).WaitForAsync();
                return;
            }
            var replacement = new HtmlInteractiveChartRenderer().PrepareSection(Quarters());
            await parent.EvaluateAsync("(root, html)=>ChartForgeXCharts.get(root).update(html)", replacement.Html);
            allowFeature.SetResult(true);
            await page.WaitForFunctionAsync("()=>window[Symbol.for('ChartForgeX.chartFeatures')]?.drilldown?.open !== undefined");
            await SettlePresentationAsync(page);
            Assert.True(await page.Locator(Parent).IsVisibleAsync());
            Assert.Equal(0, await page.Locator(Child + ", [data-cfx-drill-status]").CountAsync());
            AssertNoConsoleErrors(session);
        } finally {
            allowFeature.TrySetResult(true);
        }
    }
}
