using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Primitives;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Mermaid;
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

    private static Task<string[]> TreeOrderAsync(IPage page) => page.Locator("[data-cfx-lane-tree] [role=tree]").EvaluateAsync<string[]>("""
        tree => {
            const read = (owner, prefix) => owner.getAttribute('aria-owns').split(' ').flatMap(id => {
                const header = document.getElementById(id);
                const name = prefix + header.dataset.cfxLaneGroupId;
                const group = document.getElementById(header.getAttribute('aria-owns'));
                return group?.getAttribute('role') === 'group' ? [name, ...read(group, name + '>')] : [name];
            });
            return read(tree, '');
        }
        """);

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
        Assert.Equal(new[] { "site/waw", "site/waw>site/waw/ad", "site/waw>site/waw/dns", "site/krk" }, await TreeOrderAsync(page));
        if (Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is { Length: > 0 } captures) {
            Directory.CreateDirectory(captures);
            await page.ScreenshotAsync(new() { Path = Path.Combine(captures, "nested-schedule-lanes.png") });
        }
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
        var hostStyle = await page.AddStyleTagAsync(new() { Content = "[aria-expanded=false] [data-cfx-role=gantt-lane-group] { display: none }" });
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-export=svg]").EvaluateAsync("button => button.click()"));
        await hostStyle.EvaluateAsync("node => node.remove()");
        var exported = XDocument.Parse(await File.ReadAllTextAsync(await download.PathAsync() ?? throw new InvalidOperationException("No SVG download.")));
        Assert.DoesNotContain(exported.Descendants(), node => ((string?)node.Attribute("class"))?.Contains("cfx-lane-collapsed") == true
            || node.Attribute("data-cfx-lane-shift") != null || (string?)node.Attribute("role") == "treeitem");
        var items = exported.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-item").ToArray();
        Assert.Equal(4, items.Length);
        var headers = exported.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-group").ToArray();
        Assert.Equal(4, headers.Length);
        Assert.All(items.Concat(headers), node => Assert.DoesNotContain("display:none", ((string?)node.Attribute("style") ?? "").Replace(" ", "")));
        Assert.True(await CollapsedAsync(page, Item("dc1")));
        Assert.Equal(events.GetArrayLength(), await page.EvaluateAsync<int>("() => laneEvents.length"));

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

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MixedRowsAndRepeatedHeaderOccurrencesStayAligned(bool reversed) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(780, 570).AddLaneGroup("a", "Site").AddLaneGroup("c", "Service", "a")
            .StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromHex("#218A63")));
        chart.Options.GridLineStyle = new ChartGridLineStyle { ShowHorizontalLines = true };
        chart.Options.YAxis.Reversed = reversed;
        var first = ChartSeries.CreateGanttTask(new ChartSeriesId("first"), "Start", 1, 3);
        var last = ChartSeries.CreateGanttTask(new ChartSeriesId("last"), "Finish", 7, 9);
        chart.AddSeries(first)
            .AddStateTimelineLane("", new[] { new ChartStateTimelineSegment(2, 5, "up") }, group: "c", id: new ChartSeriesId("blank"))
            .AddGanttLane("Operations", new[] { new ChartGanttLaneItem(2, 4, "up") }, group: "legacy", id: new ChartSeriesId("legacy"))
            .AddGanttLane("Site only", new[] { new ChartGanttLaneItem(3, 4, "up") }, group: "a")
            .AddGanttLane("Ungrouped", new[] { new ChartGanttLaneItem(2, 4, "up") })
            .AddGanttLane("Repeated", new[] { new ChartGanttLaneItem(2, 5, "up") }, group: "c", id: new ChartSeriesId("repeat"))
            .AddSeries(last).AddGanttDependency(first, last);
        chart.Series.Single(series => series.Id.Value == "repeat").RowOptions(new ChartMarkOptions(href: "/repeated-lane"));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options), 820, 640);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.lanes = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); }");
        Assert.Equal(new[] { "a", "a>c", "a", "a", "a>c" }, await TreeOrderAsync(page));
        var parents = page.Locator(Header("a")); var children = page.Locator(Header("c"));
        await parents.Nth(1).FocusAsync(); await page.Keyboard.PressAsync("ArrowRight");
        Assert.True(await parents.Nth(1).EvaluateAsync<bool>("node => node === document.activeElement"));
        await children.Last.FocusAsync(); await page.Keyboard.PressAsync("ArrowLeft"); await page.Keyboard.PressAsync("ArrowLeft");
        Assert.True(await parents.Last.EvaluateAsync<bool>("node => node === document.activeElement"));
        await page.EvaluateAsync("() => lanes.setLaneGroupExpanded('c', true)");
        await children.Last.FocusAsync();
        await page.EvaluateAsync("html => lanes.update(html)", chart.ToInteractiveHtmlFragmentWithoutAssets(Options));
        Assert.True(await children.Last.EvaluateAsync<bool>("node => node === document.activeElement"));
        Assert.Equal("0", await children.Last.GetAttributeAsync("tabindex"));
        const string legacyHeader = "[data-cfx-lane-group=legacy]:has([data-cfx-role=schedule-group])";
        const string lastTask = "[data-cfx-role=gantt-task][data-cfx-lane-id=last]";
        const string lastRow = "[data-cfx-role=schedule-row][data-cfx-lane-id=last]";
        const string lastGrid = "[data-cfx-lane-id=last]:has(> [data-cfx-role=schedule-row-grid])";
        const string link = "[data-cfx-role=gantt-dependency-line]";
        var legacyOffset = await TopAsync(page, Item("legacy")) - await TopAsync(page, legacyHeader);
        var lastOffset = await TopAsync(page, lastTask) - await TopAsync(page, lastRow);
        var dependency = await page.Locator(link).GetAttributeAsync("d");
        await page.EvaluateAsync("() => lanes.setLaneGroupExpanded('a', false)");
        Assert.True(await parents.Last.EvaluateAsync<bool>("node => node === document.activeElement"));
        Assert.True(await CollapsedAsync(page, "[data-cfx-role=state-timeline-segment][data-cfx-lane-id=blank]"));
        Assert.True(await CollapsedAsync(page, "[data-cfx-lane-id=blank]:has(> [data-cfx-role=schedule-row-grid])"));
        Assert.Contains("blank", (await page.EvaluateAsync<JsonElement>("() => lanes.getLaneGroups()[0].lanes"))
            .EnumerateArray().Select(lane => lane.GetString()));
        Assert.InRange(await TopAsync(page, Item("legacy")) - await TopAsync(page, legacyHeader), legacyOffset - 1, legacyOffset + 1);
        Assert.InRange(await TopAsync(page, lastTask) - await TopAsync(page, lastRow), lastOffset - 1, lastOffset + 1);
        var shift = await page.Locator(lastTask).GetAttributeAsync("data-cfx-lane-shift");
        Assert.NotNull(shift);
        Assert.Equal(shift, await page.Locator(lastGrid).GetAttributeAsync("data-cfx-lane-shift"));
        static double EndpointY(string? path) => double.Parse(path!.Split(' ')[^1], CultureInfo.InvariantCulture);
        var lastShift = double.Parse(shift!, CultureInfo.InvariantCulture);
        var endpointShift = EndpointY(await page.Locator(link).GetAttributeAsync("d")) - EndpointY(dependency);
        Assert.InRange(endpointShift, lastShift - .01, lastShift + .01);
        await page.EvaluateAsync("() => { lanes.setLaneGroupExpanded('a', true); lanes.setLaneGroupExpanded('c', true); }");
        Assert.Equal(dependency, await page.Locator(link).GetAttributeAsync("d"));
        var rowLink = page.Locator("a[data-cfx-role=schedule-row][data-cfx-lane-id=repeat]");
        await rowLink.FocusAsync();
        Assert.True(await rowLink.EvaluateAsync<bool>("node => node === document.activeElement"));
        await page.EvaluateAsync("() => lanes.setLaneGroupExpanded('a', false)");
        Assert.True(await parents.Last.EvaluateAsync<bool>("node => node === document.activeElement"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task CollapsedLaneGroupsUseOnlyFilesUnderStrictCsp() {
        if (!Enabled) return;
        var html = LaneGroupTests.SiteServiceHosts().ToInteractiveHtmlPage(options => options.Interaction.Features = ChartInteractionFeatures.Export);
        var split = ExternalCspBrowserHarness.Split(html);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split);
        var page = session.Page;
        Assert.Equal("graphics-document", await page.Locator(Root + " .cfx-stage svg").GetAttributeAsync("role"));
        await page.Locator(Header("site/waw")).ClickAsync();
        Assert.True(await CollapsedAsync(page, Item("dc1")));
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-export=svg]").EvaluateAsync("button => button.click()"));
        var svg = XDocument.Load(await download.PathAsync() ?? throw new InvalidOperationException("No SVG download."));
        Assert.Equal("img", (string?)svg.Root?.Attribute("role"));
        var mark = Assert.Single(svg.Descendants(), node => (string?)node.Attribute("data-cfx-role") == "gantt-lane-item"
            && (string?)node.Attribute("data-cfx-lane-id") == "dc1");
        Assert.DoesNotContain("display:none", ((string?)mark.Attribute("style") ?? "").Replace(" ", ""));
        Assert.True(await CollapsedAsync(page, Item("dc1")));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task ExternalScheduleAssetsServeGroupsSynchronouslyOnMountAndUpdate() {
        if (!Enabled) return;
        var gantt = new MermaidParser().ParseGantt("""
            gantt
            dateFormat YYYY-MM-DD
            section Implementation
            Start :first, 2026-01-01, 2d
            section Handoff
            Finish :last, 2026-01-06, 2d
            """).Document!;
        var initial = gantt.ToChart().Size(780, 480).AddTimelineItem("Review", new DateTime(2026, 1, 3), new DateTime(2026, 1, 5));
        initial.AddGanttDependency(initial.Series[0], initial.Series[1]);
        var html = initial.ToInteractiveHtmlPage(options => {
            options.ExternalAssets = new HtmlAssetReferences("https://chartforgex.test/assets") { IncludeIntegrity = true };
            options.Nonce = "lane-group-browser";
        });
        var files = HtmlInteractiveAssetFiles.Charts().ToDictionary(file => file.FileName);
        await using var session = await OpenAsync("<body></body>");
        var page = session.Page;
        await page.RouteAsync("https://chartforgex.test/assets/**", route => {
            var name = new Uri(route.Request.Url).Segments.Last();
            return route.FulfillAsync(new() {
                Body = files[name].Content,
                ContentType = name.EndsWith(".css", StringComparison.Ordinal) ? "text/css" : "application/javascript",
                Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" }
            });
        });
        await page.SetContentAsync(html, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        initial.AddLaneGroup("Implementation", "Implementation");
        var result = await page.EvaluateAsync<bool>("""
            html => {
                const lanes = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                if (lanes.getLaneGroups().length !== 0) return false;
                lanes.update(html).setLaneGroupExpanded('Implementation', false);
                return lanes.getLaneGroups().some(group => group.id === 'Implementation' && !group.expanded);
            }
            """, initial.ToInteractiveHtmlFragmentWithoutAssets());
        Assert.True(result);
        const string predecessor = "[data-cfx-role=gantt-task][data-cfx-lane-group-id=Implementation]";
        const string dependency = "[data-cfx-role=gantt-dependency]";
        Assert.True(await CollapsedAsync(page, predecessor));
        Assert.True(await CollapsedAsync(page, dependency));
        await page.EvaluateAsync("() => ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).setLaneGroupExpanded('Implementation', true)");
        Assert.True(await page.Locator(dependency).IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }
}
