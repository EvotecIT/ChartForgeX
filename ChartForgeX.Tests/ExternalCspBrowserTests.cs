using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// Every interactive surface, split into asset files, runs under <c>script-src 'self'; style-src 'self'</c> without a
/// violation and without inline scripts or styles, before and after interaction. Add a surface to <see cref="Fixtures"/>.
/// </summary>
public sealed class ExternalCspBrowserTests {
    private static readonly XNamespace SvgNamespace = "http://www.w3.org/2000/svg";
    private static readonly Dictionary<string, Func<string>> Pages = new() {
        ["chart"] = () => Line().ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Export | ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan)),
        ["chart adaptive"] = () => Line().ToInteractiveHtmlPage(options => {
            options.Interaction.Enable(ChartInteractionFeatures.Export);
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive; options.Adaptive.Breakpoint = 1200;
        }),
        ["dashboard"] = () => new HtmlInteractiveDashboardRenderer().RenderPage(new[] { Line(), Bars() },
            options => options.Interaction.Enable(ChartInteractionFeatures.Export | ChartInteractionFeatures.SynchronizedCharts)),
        ["topology"] = () => new HtmlInteractiveTopologyRenderer().RenderPage(Topology(),
            new TopologyRenderOptions { Html = { ExportControls = true, ViewportControls = true } }),
        ["topology report"] = () => Topology().PrepareReport(new TopologyReportOptions { MaximumNodesPerPage = 1 }).ToInteractiveHtmlPage(),
        ["flow diagram"] = () => FlowRecipe.Create().ToInteractiveHtmlPage(),
        ["sequence diagram"] = () => SequenceRecipe.Create().ToInteractiveHtmlPage(),
        ["graph explorer"] = () => Graph().ToGraphExplorerHtmlPage(options => options.PersistThemePreference = false),
        ["graph explorer with asset references"] = () => Graph().ToGraphExplorerHtmlPage(options => {
            options.PersistThemePreference = false;
            options.ExternalAssets = new HtmlAssetReferences(ExternalCspBrowserHarness.AssetPath) { IncludeIntegrity = true };
        })
    };

    private static readonly Dictionary<string, string> Roots = new() {
        ["chart"] = ".cfx-interactive-chart", ["chart adaptive"] = ".cfx-interactive-chart", ["dashboard"] = ".cfx-interactive-chart",
        ["topology"] = "[data-chart-id]", ["topology report"] = "#content .diagram", ["flow diagram"] = "svg", ["sequence diagram"] = "svg",
        ["graph explorer"] = ".cfx-graph-explorer", ["graph explorer with asset references"] = ".cfx-graph-explorer"
    };

    public static IEnumerable<object[]> Fixtures => Pages.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void SplitPagesLoadEveryScriptAndStyleFromFiles(string fixture) =>
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(ExternalCspBrowserHarness.Split(Pages[fixture]()));

    [BrowserTheory]
    [MemberData(nameof(Fixtures))]
    public async Task SplitPagesRunUnderAFilesOnlyPolicy(string fixture) {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = ExternalCspBrowserHarness.Split(Pages[fixture]());
        if (fixture == "graph explorer") page = WithEarlierSplitStyle(page);
        var extra = fixture.EndsWith("with asset references", StringComparison.Ordinal) ? HtmlInteractiveAssetFiles.GraphExplorer() : null;
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page, extra);
        var browser = session.Page;
        if (fixture.StartsWith("graph explorer", StringComparison.Ordinal)) {
            // Physics for a scene this size runs in the same-origin worker file and settles there.
            await browser.WaitForFunctionAsync("() => document.querySelector('.cfx-graph-explorer').dataset.cfxGraphPhysicsThread === 'worker'"
                + " || document.querySelector('.cfx-graph-explorer').dataset.cfxGraphPhysicsState === 'stabilized'", null, new() { Timeout = 15000 });
            await browser.WaitForFunctionAsync("() => document.querySelector('.cfx-graph-explorer').dataset.cfxGraphPhysicsState === 'stabilized'", null, new() { Timeout = 30000 });
            Assert.Equal("worker", await browser.EvaluateAsync<string>("() => document.querySelector('.cfx-graph-explorer').dataset.cfxGraphPhysicsThread"));
        }
        if (fixture == "graph explorer") {
            var svg = await DownloadSvgAsync(browser, "[data-cfx-graph-action='export-svg']");
            Assert.Contains(svg.Descendants(SvgNamespace + "style"), style => style.Value.Contains(".cfx-graph-explorer", StringComparison.Ordinal));
        }
        await ExternalCspBrowserHarness.InteractAsync(browser, Roots[fixture]);
        if (fixture == "topology report") {
            await browser.Locator("#page").SelectOptionAsync("1");
            Assert.Contains("Page 1", await browser.Locator("#page-status").InnerTextAsync(), StringComparison.Ordinal);
            Assert.Equal(1, await browser.Locator("#content svg").CountAsync());
        }
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    [BrowserFact]
    public async Task SplitChartDownloadsSvgWithItsFontPaletteRule() {
        var chart = Line().TitleStyle(style => style.FontFamily("CFX Palette").ColorPaletteIndex(2));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.Interaction.Enable(ChartInteractionFeatures.Export);
            options.TextPresentation = HtmlChartTextPresentation.Browser;
        });
        var split = ExternalCspBrowserHarness.Split(html);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split);
        var svg = await DownloadSvgAsync(session.Page, "[data-cfx-export='svg']");
        Assert.Contains(svg.Descendants(SvgNamespace + "style"), style => style.Value.Contains("@font-palette-values --cfx-font-palette-2", StringComparison.Ordinal)
            && style.Value.Contains("CFX Palette", StringComparison.Ordinal));
        await ExternalCspBrowserHarness.AssertCleanAsync(session.Page);
    }

    [BrowserFact]
    public async Task SplitChartOpensAnEmbeddedDrilldownUnderAFilesOnlyPolicy() {
        var html = InteractiveDrilldownTests.Quarters().ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Drilldown.Add("Q1", InteractiveDrilldownTests.Regions("Q1"));
        });
        var split = ExternalCspBrowserHarness.Split(html);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split);
        var browser = session.Page;
        await browser.Locator(".cfx-stage [data-cfx-drillable][data-cfx-x='1']").First.ClickAsync();
        var child = browser.Locator("section[data-cfx-drill-level='1']");
        Assert.Equal("Q1 by region", await child.GetAttributeAsync("aria-label"));
        await child.Locator("[data-cfx-drill-breadcrumbs] button").First.ClickAsync();
        await child.WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    [BrowserFact]
    public async Task GraphDownloadRetainsStylesWhenOnlyTheSiblingSheetIsReadable() {
        const string cdn = "https://assets.chartforgex.test";
        var graph = GraphScene.Create("services", "Services").AddNode("a", "Service A");
        graph.Options.Enable(GraphSceneFeatures.Export);
        var split = HtmlExternalAssets.Split(graph.ToGraphExplorerHtmlPage(),
            new HtmlAssetReferences(cdn + "/" + ExternalCspBrowserHarness.AssetPath));
        await using var session = await ExternalCspBrowserHarness.OpenAsync(WithEarlierSplitStyle(split), assetOrigin: cdn);
        var browser = session.Page;
        var sheet = browser.Locator("link[data-cfx-external-styles]").Last;
        Assert.True(await sheet.EvaluateAsync<bool>("link => { try { return !link.sheet.cssRules; } catch (error) { return error.name === 'SecurityError'; } }"));

        var svg = await DownloadSvgAsync(browser, "[data-cfx-graph-action='export-svg']");
        Assert.Contains(svg.Descendants(SvgNamespace + "style"), style => style.Value.Contains(".other-fragment", StringComparison.Ordinal));
        Assert.Contains(svg.Descendants(SvgNamespace + "text"), label => label.Value == "Service A"
            && ((string?)label.Attribute("style"))?.Contains("text-anchor: middle", StringComparison.Ordinal) == true);
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    private static HtmlExternalPage WithEarlierSplitStyle(HtmlExternalPage page) {
        var earlier = ExternalCspBrowserHarness.Split("<style>.other-fragment{color:red}</style>");
        return new HtmlExternalPage(page.Html.Replace("<head>", "<head>" + earlier.Html, StringComparison.Ordinal),
            earlier.Files.Concat(page.Files).ToArray());
    }

    private static async Task<XDocument> DownloadSvgAsync(IPage browser, string selector) {
        var button = browser.Locator(selector).First;
        var download = await browser.RunAndWaitForDownloadAsync(() => button.EvaluateAsync("button => button.click()"));
        return XDocument.Load(await download.PathAsync() ?? throw new InvalidOperationException("Missing SVG download."));
    }

    [BrowserFact]
    public async Task HarnessReportsUnsplitMarkupBlockedWritesAndRuntimeErrors() {
        if (!InteractiveChartBrowser.Enabled) return;
        var inline = Pages["chart"]();
        var page = ExternalCspBrowserHarness.Split("<p>probe</p>");
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page);
        await session.Page.EvaluateAsync("() => document.querySelector('p').setAttribute('style', 'color:red')");
        await session.Page.EvaluateAsync("() => queueMicrotask(() => { throw new Error('runtime probe'); })");
        var error = await Assert.ThrowsAsync<Xunit.Sdk.TrueException>(() => ExternalCspBrowserHarness.AssertCleanAsync(session.Page));
        Assert.Contains("style-src-attr", error.Message, StringComparison.Ordinal);
        Assert.Contains("runtime probe", error.Message, StringComparison.Ordinal);
        Assert.Throws<Xunit.Sdk.TrueException>(() => ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(new HtmlExternalPage(inline, Array.Empty<HtmlAssetFile>())));
    }

    private static Chart Line() => Chart.Create().Title("Checks").Size(640, 360).XLabels("Mon", "Tue", "Wed", "Thu")
        .AddLine("Passed", new[] { new ChartPoint(1, 4), new ChartPoint(2, 6), new ChartPoint(3, 5), new ChartPoint(4, 7) })
        .AddLine("Failed", new[] { new ChartPoint(1, 1), new ChartPoint(2, 2), new ChartPoint(3, 1), new ChartPoint(4, 3) });

    private static Chart Bars() => Chart.Create().Title("Domains").Size(640, 360).XLabels("North", "South", "East")
        .AddBar("Controllers", new[] { new ChartPoint(1, 12), new ChartPoint(2, 9), new ChartPoint(3, 15) });

    private static TopologyChart Topology() => TopologyChart.Create().Id("notes").Title("Save a note")
        .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
        .AddNode("app", "Notes app", 0, 0, TopologyNodeKind.Person)
        .AddNode("api", "Notes API", 0, 0, TopologyNodeKind.Server)
        .AddNode("db", "Notes store", 0, 0, TopologyNodeKind.Database)
        .AddEdge("http", "app", "api", "HTTPS").AddEdge("sql", "api", "db", "SQL")
        .AddScenario("save", "Save a note", scenario => scenario.AddEdgeStep("http").AddEdgeStep("sql"));

    private static GraphScene Graph() {
        var scene = GraphScene.Create("services", "Services");
        for (var index = 0; index < 170; index++) scene.AddNode("n" + index, "Service " + index);
        for (var index = 1; index < 170; index++) scene.AddEdge("e" + index, "n" + (index - 1), "n" + index);
        scene.Options.Enable(GraphSceneFeatures.RuntimePhysics | GraphSceneFeatures.Stabilization | GraphSceneFeatures.Export);
        scene.Options.Physics.Solver = GraphPhysicsSolver.BarnesHut;
        return scene;
    }
}
