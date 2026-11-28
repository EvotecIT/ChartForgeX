using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class GraphClusterRuleBrowserTests {
    [BrowserTheory]
    [InlineData(HtmlGraphRenderBackend.Svg, false)]
    [InlineData(HtmlGraphRenderBackend.Canvas, true)]
    public async Task RuleClustersKeepIdsSelectionLayoutAndExportsWhenTheyOpenAndClose(HtmlGraphRenderBackend backend, bool dark) {
        if (!Enabled) return;
        var graph = GraphScene.Create("cluster-rules", "Directory sites")
            .AddNode("dc01", "DC01", node => Place(node, 240, 220))
            .AddNode("core", "Core", node => Place(node, 560, 220));
        for (var index = 1; index <= 4; index++) {
            var site = "s" + index;
            graph.AddNode(site, "Site " + index, node => Place(node, 120 + index * 50, 380)).AddEdge("dc01-" + site, "dc01", site);
        }

        graph.AddNode("printer", "Printer", node => Place(node, 640, 380)).AddEdge("core-printer", "core", "printer").AddEdge("s1-core", "s1", "core");
        graph.Options.Features = GraphSceneFeatures.Selection | GraphSceneFeatures.Clustering | GraphSceneFeatures.Export | GraphSceneFeatures.StateSnapshots;
        graph.Options.Cluster.Rules.Add(GraphClusterRule.Hubs(4));
        graph.Options.Cluster.Rules.Add(GraphClusterRule.Outliers());
        var html = graph.ToGraphExplorerHtmlPage(options => {
            options.RenderBackend = backend;
            options.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
            options.PersistThemePreference = false;
        });
        var externalPage = ExternalCspBrowserHarness.Split(html);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(externalPage);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(externalPage, width: 1100, height: 640);
        var page = session.Page;
        var pageErrors = new List<string>();
        page.PageError += (_, error) => pageErrors.Add(error);
        await page.EvaluateAsync("()=>{window.clusterExports=[];document.body.addEventListener('cfxgraphexport',event=>{event.preventDefault();clusterExports.push(event.detail.content);});}");

        var initial = await Inspect(page);
        Assert.Equal(new[] { "hub-dc01", "outliers-core" }, initial.GetProperty("clusters").EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToArray());
        Assert.All(initial.GetProperty("clusters").EnumerateArray(), item => Assert.False(item.GetProperty("collapsed").GetBoolean()));

        await page.EvaluateAsync("()=>ChartForgeXGraphExplorer.select('cluster-rules',[{role:'graph-node',id:'s2'}])");
        var closed = await page.EvaluateAsync<JsonElement>("()=>ChartForgeXGraphExplorer.cluster('cluster-rules','hub-dc01',true)");
        Assert.True(closed.GetProperty("collapsed").GetBoolean());
        var collapsed = await Inspect(page);
        AssertSelection(collapsed, "graph-cluster", "hub-dc01");
        Assert.True(await page.Locator("[data-cfx-role=graph-node][data-node-id=s2]").EvaluateAsync<bool>("node=>node.classList.contains('cfx-graph-cluster-collapsed-member')"));
        Assert.Equal("true", await page.Locator("[data-cfx-role=graph-cluster][data-cluster-id=hub-dc01]").GetAttributeAsync("aria-pressed"));
        Assert.Equal(Positions(initial), Positions(collapsed));

        var collapsedSvg = await ExportSvg(page);
        Assert.Contains("data-cluster-id=\"hub-dc01\"", collapsedSvg, StringComparison.Ordinal);
        Assert.Contains("data-cluster-collapsed=\"true\"", collapsedSvg, StringComparison.Ordinal);
        Assert.Contains("data-cluster-id=\"outliers-core\"", collapsedSvg, StringComparison.Ordinal);
        await AssertPrintAsync(page, backend, collapsed: true);

        Assert.False((await page.EvaluateAsync<JsonElement>("()=>ChartForgeXGraphExplorer.cluster('cluster-rules','hub-dc01',false)")).GetProperty("collapsed").GetBoolean());
        var reopened = await Inspect(page);
        AssertSelection(reopened, "graph-node", "s2");
        Assert.Equal("true", await page.Locator("[data-cfx-role=graph-node][data-node-id=s2]").GetAttributeAsync("aria-pressed"));
        Assert.Equal("false", await page.Locator("[data-cfx-role=graph-cluster][data-cluster-id=hub-dc01]").GetAttributeAsync("aria-pressed"));
        Assert.Equal(Positions(initial), Positions(reopened));
        var reopenedSvg = await ExportSvg(page);
        Assert.Contains("data-cluster-collapsed=\"false\"", reopenedSvg, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cluster-collapsed=\"true\"", reopenedSvg, StringComparison.Ordinal);

        await AssertPrintAsync(page, backend, collapsed: false);

        // Selecting the cluster again after clearing it cannot bring back its old member selection.
        await page.EvaluateAsync("()=>ChartForgeXGraphExplorer.cluster('cluster-rules','hub-dc01')");
        AssertSelection(await Inspect(page), "graph-cluster", "hub-dc01");
        await page.EvaluateAsync("""
            () => {
                ChartForgeXGraphExplorer.clearSelection('cluster-rules');
                ChartForgeXGraphExplorer.select('cluster-rules', [{role:'graph-cluster',id:'hub-dc01'}]);
                ChartForgeXGraphExplorer.cluster('cluster-rules','hub-dc01');
            }
            """);
        Assert.Empty((await Inspect(page)).GetProperty("selection").EnumerateArray());

        // State snapshots carry the rule cluster ids, so a restore closes the same cluster.
        await page.EvaluateAsync("()=>ChartForgeXGraphExplorer.applyState('cluster-rules',{version:1,clusters:[{id:'outliers-core',collapsed:true}],selection:[{role:'graph-cluster',id:'outliers-core'}]})");
        var restored = await Inspect(page);
        AssertSelection(restored, "graph-cluster", "outliers-core");
        Assert.True(restored.GetProperty("clusters").EnumerateArray().Single(item => item.GetProperty("id").GetString() == "outliers-core").GetProperty("collapsed").GetBoolean());
        Assert.False(await page.EvaluateAsync<bool>("()=>ChartForgeXGraphExplorer.cluster('cluster-rules','missing',true)"));
        Assert.Empty(pageErrors);
        AssertNoConsoleErrors(session);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    private static async Task AssertPrintAsync(IPage page, HtmlGraphRenderBackend backend, bool collapsed) {
        var before = await Inspect(page);
        var surface = page.Locator("[data-cfx-role=graph-print-surface]");
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await surface.Locator("svg").WaitForAsync();
        Assert.Equal(!collapsed, await surface.Locator("[data-node-id=s2]").IsVisibleAsync());
        Assert.Equal(!collapsed, await surface.Locator("[data-edge-id=dc01-s2]").IsVisibleAsync());
        Assert.Equal(collapsed, await surface.Locator("[data-cluster-id=hub-dc01] text").First.IsVisibleAsync());
        Assert.True(await surface.Locator("[data-edge-id=s1-core]").IsVisibleAsync());
        Assert.True(await surface.Locator("[data-node-id=printer]").IsVisibleAsync());

        var output = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(output)) {
            Directory.CreateDirectory(output);
            await surface.ScreenshotAsync(new() { Path = Path.Combine(output, $"cluster-print-{backend}-{collapsed}.png") });
        }

        await page.EmulateMediaAsync(new() { Media = Media.Screen });
        await surface.WaitForAsync(new() { State = WaitForSelectorState.Detached });
        var after = await Inspect(page);
        foreach (var key in new[] { "clusters", "positions", "selection" })
            Assert.Equal(before.GetProperty(key).GetRawText(), after.GetProperty(key).GetRawText());
    }

    private static void Place(GraphSceneNode node, double x, double y) {
        node.X = x;
        node.Y = y;
        node.Fixed = true;
        node.Size = 18;
    }

    private static void AssertSelection(JsonElement state, string role, string id) {
        var item = Assert.Single(state.GetProperty("selection").EnumerateArray());
        Assert.Equal(role, item.GetProperty("role").GetString());
        Assert.Equal(id, item.GetProperty("id").GetString());
    }

    private static string[] Positions(JsonElement state) => state.GetProperty("positions").EnumerateArray()
        .Select(item => item.GetProperty("id").GetString() + "@" + item.GetProperty("x").GetDouble().ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + item.GetProperty("y").GetDouble().ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
        .ToArray();

    private static Task<JsonElement> Inspect(IPage page) => page.EvaluateAsync<JsonElement>("()=>ChartForgeXGraphExplorer.captureState('cluster-rules')");

    private static Task<string> ExportSvg(IPage page) => page.EvaluateAsync<string>("async()=>{clusterExports.length=0;await ChartForgeXGraphExplorer.export('cluster-rules','svg');return clusterExports[0]||'';}");
}
