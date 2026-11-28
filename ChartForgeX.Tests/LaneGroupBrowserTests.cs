using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Collapse, keyboard tree navigation, updates, print and export for nested lane groups.</summary>
public sealed class LaneGroupBrowserTests {
    private const string Root = ".cfx-interactive-chart";

    private static string Header(string id) => "[data-cfx-lane-header][data-cfx-lane-group-id=\"" + id + "\"]";

    private static string Item(string lane) => "[data-cfx-role=\"gantt-lane-item\"][data-cfx-lane-id=\"" + lane + "\"]";

    private static void Options(HtmlChartInteractionOptions options) => options.Interaction.Enable(ChartInteractionFeatures.Export);

    private static Task<bool> CollapsedAsync(IPage page, string selector) =>
        page.Locator(selector).EvaluateAsync<bool>("node => node.classList.contains('cfx-lane-collapsed') && getComputedStyle(node).display === 'none'");

    private static Task<double> TopAsync(IPage page, string selector) =>
        page.Locator(selector).EvaluateAsync<double>("node => node.getBoundingClientRect().top");

    [BrowserFact]
    public async Task NestedGroupsCollapseWithPointerAndTreeKeysAndKeepStateAcrossUpdates() {
        if (!Enabled) return;
        var chart = LaneGroupTests.SiteServiceHosts();
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options), 760, 520);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.laneEvents = []; document.body.addEventListener('cfxlanegroup', event => laneEvents.push(event.detail)); window.lanes = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");

        // The authored initial state: DNS starts collapsed, the rest expanded, and the tree owns every header.
        Assert.Equal("false", await page.Locator(Header("site/waw/dns")).GetAttributeAsync("aria-expanded"));
        Assert.Equal("true", await page.Locator(Header("site/waw")).GetAttributeAsync("aria-expanded"));
        Assert.True(await CollapsedAsync(page, Item("ns1")));
        Assert.Equal("treeitem", await page.Locator(Header("site/waw/ad")).GetAttributeAsync("role"));
        Assert.Equal("2", await page.Locator(Header("site/waw/ad")).GetAttributeAsync("aria-level"));
        Assert.Equal(4, await page.Locator("[data-cfx-lane-tree][role=tree]").EvaluateAsync<int>("tree => tree.getAttribute('aria-owns').split(' ').length"));
        var groups = await page.EvaluateAsync<JsonElement>("() => lanes.getLaneGroups()");
        Assert.Equal(new[] { "site/waw", "site/waw/ad", "site/waw/dns", "site/krk" }, groups.EnumerateArray().Select(group => group.GetProperty("id").GetString()));
        Assert.Equal(new[] { "dc1", "dc2", "ns1" }, groups[0].GetProperty("lanes").EnumerateArray().Select(lane => lane.GetString()));

        // Tree keys: one tab stop, arrows move between visible headers and open or close them.
        await page.Locator(Header("site/waw")).FocusAsync();
        Assert.Equal("0", await page.Locator(Header("site/waw")).GetAttributeAsync("tabindex"));
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.True(await page.Locator(Header("site/waw/dns")).EvaluateAsync<bool>("node => document.activeElement === node"));
        var krakowCollapsed = await TopAsync(page, Item("dc3"));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("true", await page.Locator(Header("site/waw/dns")).GetAttributeAsync("aria-expanded"));
        Assert.False(await CollapsedAsync(page, Item("ns1")));
        Assert.True(await TopAsync(page, Item("dc3")) > krakowCollapsed + 10);
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.True(await CollapsedAsync(page, Item("ns1")));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.True(await page.Locator(Header("site/waw")).EvaluateAsync<bool>("node => document.activeElement === node"));

        // A pointer collapses a whole site; its services and hosts leave and the next site moves up.
        await page.Locator(Header("site/waw")).ClickAsync();
        Assert.Equal("false", await page.Locator(Header("site/waw")).GetAttributeAsync("aria-expanded"));
        foreach (var hidden in new[] { Item("dc1"), Item("dc2"), Item("ns1"), Header("site/waw/ad"), Header("site/waw/dns") }) Assert.True(await CollapsedAsync(page, hidden));
        Assert.True(await TopAsync(page, Item("dc3")) < krakowCollapsed - 20);
        var events = await page.EvaluateAsync<JsonElement>("() => laneEvents");
        Assert.Equal("site/waw", events[events.GetArrayLength() - 1].GetProperty("groupId").GetString());
        Assert.Equal("pointer", events[events.GetArrayLength() - 1].GetProperty("source").GetString());

        // Print and export read the expanded drawing; the browser state returns after printing.
        await page.EvaluateAsync("() => dispatchEvent(new Event('beforeprint'))");
        Assert.False(await CollapsedAsync(page, Item("ns1")));
        await page.EvaluateAsync("() => dispatchEvent(new Event('afterprint'))");
        Assert.True(await CollapsedAsync(page, Item("dc1")));
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-export=svg]").EvaluateAsync("button => button.click()"));
        var exported = XDocument.Parse(await File.ReadAllTextAsync(await download.PathAsync() ?? throw new InvalidOperationException("No SVG download.")));
        Assert.DoesNotContain(exported.Descendants(), node => ((string?)node.Attribute("class"))?.Contains("cfx-lane-collapsed") == true || node.Attribute("data-cfx-lane-shift") != null);
        Assert.Equal(4, exported.Descendants().Count(node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-item"));

        // A host update with the same group IDs keeps what the reader collapsed and expanded.
        await page.EvaluateAsync("html => lanes.update(html)", chart.ToInteractiveHtmlFragmentWithoutAssets(Options));
        Assert.Equal("false", await page.Locator(Header("site/waw")).GetAttributeAsync("aria-expanded"));
        Assert.True(await CollapsedAsync(page, Item("dc1")));
        await page.EvaluateAsync("() => lanes.setLaneGroupExpanded('site/waw', true)");
        Assert.False(await CollapsedAsync(page, Item("dc1")));
        Assert.Equal("false", await page.Locator(Header("site/waw/dns")).GetAttributeAsync("aria-expanded"));
        Assert.True(await page.EvaluateAsync<bool>("() => { try { lanes.setLaneGroupExpanded('missing', true); return false; } catch (error) { return error instanceof TypeError; } }"));
        AssertNoConsoleErrors(session);
    }
}
