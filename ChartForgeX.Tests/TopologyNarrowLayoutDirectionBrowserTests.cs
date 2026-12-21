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
}
