using System.Globalization;
using System.Text.RegularExpressions;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class TopologyNarrowLayoutDirectionBrowserTests {
    [BrowserFact]
    public async Task ExportAndPrint_NarrowVariantOnAPhone_UseTheAuthoredDrawing() {
        if (!Enabled) return;
        var chart = TopologyChart.Create().Id("narrow-export").Viewport(new TopologyViewport(960, 360)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .AddAutoNode("admins", "Administrators").AddAutoNode("internal", "Internal networks")
            .AddAutoNode("dc", "Domain controllers").AddAutoNode("ca", "Certificate authorities")
            .AddEdge("a-dc", "admins", "dc", "RDP").AddEdge("i-dc", "internal", "dc", "LDAP").AddEdge("i-ca", "internal", "ca", "RPC");
        var options = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false, Html = { ViewportControls = true, ExportControls = true } };
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.TopToBottom;
        await using var session = await OpenAsync(new HtmlInteractiveTopologyRenderer().RenderPage(chart, options), 390, 850);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>document.querySelectorAll('[data-cfx-runtime-bound=true]').length===2");
        var narrow = page.Locator("[data-cfx-layout-variant=narrow]");
        Assert.True(await narrow.IsVisibleAsync(), "A phone-width page should show the narrow drawing.");

        var download = await page.RunAndWaitForDownloadAsync(() => narrow.Locator("[data-cfx-topology-export=svg]").ClickAsync());
        var exported = await File.ReadAllTextAsync((await download.PathAsync())!);
        var box = Regex.Match(exported, "viewBox=\"[-0-9.]+ [-0-9.]+ (?<w>[0-9.]+) (?<h>[0-9.]+)\"");
        Assert.True(double.Parse(box.Groups["w"].Value, CultureInfo.InvariantCulture) > double.Parse(box.Groups["h"].Value, CultureInfo.InvariantCulture),
            "The narrow drawing's export should be the authored landscape drawing.");

        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.Equal("block", await page.Locator("[data-cfx-layout-variant=wide]").EvaluateAsync<string>("e=>getComputedStyle(e).display"));
        Assert.Equal("none", await narrow.EvaluateAsync<string>("e=>getComputedStyle(e).display"));
    }
    [BrowserFact]
    public async Task NarrowVariant_WideCardsOnAPhone_KeepsLabelsReadable() {
        if (!Enabled) return;
        var chart = TopologyChart.Create().Id("narrow-text").Viewport(new TopologyViewport(960, 680, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight);
        foreach (var (id, name) in new[] { ("admins", "Administrators"), ("internal", "Internal networks"), ("other", "Other addresses") }) {
            chart.AddAutoNode(id, name, width: 200, height: 56);
        }
        foreach (var (id, name) in new[] { ("dc", "Domain controllers"), ("ca", "Certificate authorities"), ("sync", "Directory sync"), ("mail", "Mail servers") }) {
            chart.AddAutoNode(id, name, width: 240, height: 64);
            chart.AddEdge("admins-" + id, "admins", id, "RDP, WinRM", routing: TopologyEdgeRouting.Curved);
        }
        chart.AddEdge("internal-dc", "internal", "dc", "LDAP", routing: TopologyEdgeRouting.Curved).AddEdge("other-mail", "other", "mail", "SMTP", routing: TopologyEdgeRouting.Curved);
        var options = new TopologyRenderOptions {
            NodeDisplayMode = TopologyNodeDisplayMode.Card, FitContentToViewport = true, IncludeLegend = false, LayeredRankSpacing = 360, LayeredNodeSpacing = 36,
            KeepEdgeLabelsOnRoute = true, Html = { ViewportControls = true }
        };
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.TopToBottom;
        await using var session = await OpenAsync(new HtmlInteractiveTopologyRenderer().RenderPage(chart, options), 390, 850);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>document.querySelectorAll('[data-cfx-runtime-bound=true]').length===2");

        // The size each node and edge label is drawn at on screen, after the drawing is scaled into the page.
        var sizes = await page.Locator("[data-cfx-layout-variant=narrow] .cfx-topology-viewport > svg").EvaluateAsync<double[]>(@"svg=>
            [...svg.querySelectorAll('[data-cfx-role=topology-node-label] [font-size],[data-cfx-role=topology-edge-label-text] [font-size]')]
                .map(t=>parseFloat(t.getAttribute('font-size'))*t.getScreenCTM().a)");
        Assert.NotEmpty(sizes);
        // Fitted into a 680-pixel drawing, a 390-pixel phone drew these labels at about 7 pixels.
        Assert.All(sizes, size => Assert.True(size >= 9.5, $"A label was drawn at {size:0.0} px."));
    }

    private static string ScenarioPage() {
        var options = new TopologyRenderOptions { IncludeLegend = false, Html = { ViewportControls = true, ExportControls = true } }.Html(html => html.ScenarioPanel());
        options.Html.ScenarioUrlState = true;
        options.Html.ScenarioControls = true;
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.TopToBottom;
        return TopologyScenarioPlaybackTests.ReplicationChart().ToInteractiveHtmlPage(options);
    }

    [BrowserTheory]
    // A link copied from either drawing restores the scenario and step on both, at desktop and at phone width.
    [InlineData(1000)]
    [InlineData(390)]
    public async Task ScenarioLink_CopiedFromTheAuthoredDrawing_RestoresOnBothDrawings(int width) {
        if (!Enabled) return;
        var page = ScenarioPage();
        var session = await HtmlTinkerX.HtmlBrowser.OpenSessionForNavigationAsync(new HtmlTinkerX.HtmlBrowserLaunchOptions {
            Browser = Engine, Headless = true, Timeout = 15000, ViewportWidth = width, ViewportHeight = 850,
            BrowserExecutablePath = Environment.GetEnvironmentVariable("CFX_TEST_BROWSER_EXECUTABLE")
        });
        await using (session) {
            var browser = session.Page;
            await browser.RouteAsync("https://chartforgex.test/**", route => route.FulfillAsync(new() { Body = page, ContentType = "text/html; charset=utf-8" }));
            await browser.GotoAsync("https://chartforgex.test/topology.html?cfxk-c.replication-scenario=replicate&cfxk-c.replication-scenarioStep=2");
            await browser.WaitForFunctionAsync("()=>document.querySelectorAll('[data-cfx-runtime-bound=true]').length===2");
            foreach (var variant in new[] { "wide", "narrow" }) {
                var wrapper = browser.Locator($"[data-cfx-layout-variant={variant}] .cfx-topology-wrapper");
                Assert.Equal("replicate", await wrapper.GetAttributeAsync("data-cfx-active-scenario"));
                Assert.Equal("2", await wrapper.GetAttributeAsync("data-cfx-active-scenario-step"));
            }
        }
    }

    [BrowserFact]
    public async Task Export_NarrowDrawingWithItsOwnScenarioAndFilter_CarriesThemOntoTheAuthoredDrawing() {
        if (!Enabled) return;
        await using var session = await OpenAsync(ScenarioPage(), 390, 850);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>document.querySelectorAll('[data-cfx-runtime-bound=true]').length===2");
        var narrow = page.Locator("[data-cfx-layout-variant=narrow] .cfx-topology-wrapper");
        await narrow.Locator("[data-cfx-topology-scenario='replicate']").First.ClickAsync();
        await narrow.Locator("[data-cfx-scenario-step-control=next]").ClickAsync();
        await narrow.EvaluateAsync("w=>w.dispatchEvent(new CustomEvent('cfx-topology-set-filter',{detail:{query:'admin'}}))");

        var download = await page.RunAndWaitForDownloadAsync(() => narrow.Locator("[data-cfx-topology-export=svg]").ClickAsync());
        var exported = await File.ReadAllTextAsync((await download.PathAsync())!);
        var state = await page.EvaluateAsync<string[]>(@"text=>{
            const svg=new DOMParser().parseFromString(text,'image/svg+xml');
            const edge=svg.querySelector('[data-cfx-role=topology-edge][data-edge-id=ldap]');
            const hidden=svg.querySelector('[data-cfx-role=topology-node][data-node-id=dc02]');
            return [edge?.getAttribute('class')||'', hidden?.getAttribute('class')||''];
        }", exported);
        Assert.Contains("cfx-topology-html-scenario-step-active", state[0], StringComparison.Ordinal);
        Assert.Contains("cfx-topology-html-filter-hidden", state[1], StringComparison.Ordinal);
        // The authored drawing on screen keeps its own state.
        var wide = page.Locator("[data-cfx-layout-variant=wide] .cfx-topology-wrapper");
        Assert.Null(await wide.GetAttributeAsync("data-cfx-active-scenario"));
        Assert.Equal(0, await wide.Locator(".cfx-topology-html-scenario-active,.cfx-topology-html-filter-hidden").CountAsync());
    }
    [BrowserFact]
    public async Task Export_NarrowFilterHidingTheSharedTailOwner_MovesTheTailToAVisibleRoute() {
        if (!Enabled) return;
        var options = TopologyRoutingFixtures.Options();
        options.ShareIncomingTrunks = true;
        options.Html.ExportControls = true;
        options.Html.ViewportControls = true;
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.LeftToRight;
        var chart = TopologyRoutingFixtures.FanIn(false).LayoutDirection(TopologyLayoutDirection.TopToBottom);
        await using var session = await OpenAsync(new HtmlInteractiveTopologyRenderer().RenderPage(chart, options), 390, 850);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>document.querySelectorAll('[data-cfx-runtime-bound=true]').length===2");
        var wideTail = page.Locator("[data-cfx-layout-variant=wide] [data-cfx-role=topology-shared-trunk-tail]");
        string owner = await wideTail.EvaluateAsync<string>("t=>t.closest('[data-cfx-role=topology-edge]').dataset.edgeId");
        string kept = new[] { "e0", "e1", "e2" }.First(id => id != owner);
        var narrow = page.Locator("[data-cfx-layout-variant=narrow] .cfx-topology-wrapper");
        await narrow.EvaluateAsync("(w,q)=>w.dispatchEvent(new CustomEvent('cfx-topology-set-filter',{detail:{query:q}}))", kept);

        var download = await page.RunAndWaitForDownloadAsync(() => narrow.Locator("[data-cfx-topology-export=svg]").ClickAsync());
        var exported = await File.ReadAllTextAsync((await download.PathAsync())!);
        var tail = await page.EvaluateAsync<string[]>(@"text=>{
            const tail=new DOMParser().parseFromString(text,'image/svg+xml').querySelector('[data-cfx-role=topology-shared-trunk-tail]');
            return [tail?.closest('[data-cfx-role=topology-edge]')?.getAttribute('data-edge-id')||'', tail?.style.display||''];
        }", exported);
        Assert.Equal(kept, tail[0]);
        Assert.NotEqual("none", tail[1]);
        Assert.Equal(owner, await wideTail.EvaluateAsync<string>("t=>t.closest('[data-cfx-role=topology-edge]').dataset.edgeId"));
    }
}
