using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

[Trait("Category", "Browser")]
public sealed class DashboardSharedLegendBrowserTests {
    private static string Page(HtmlChartRuntime runtime) => new[] {
        ChartGridSharedLegendTests.Panel("Warsaw", "Requests", "Errors"), ChartGridSharedLegendTests.Panel("Berlin", "Requests", "Errors"),
        ChartGridSharedLegendTests.Panel("Paris", "Requests", "Errors", "Latency")
    }.ToInteractiveHtmlDashboardPage(options => {
        options.Runtime = runtime; options.SharedLegend = true;
        options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation
            | ChartInteractionFeatures.LegendToggles | ChartInteractionFeatures.Export;
    });

    private static Task<int[]> HiddenAsync(IPage page, int series) => page.EvaluateAsync<int[]>(
        "series => Array.from(document.querySelectorAll('.cfx-interactive-chart'), root => Number(!!root.querySelector('.cfx-series-muted[data-cfx-series=\"' + series + '\"]')))", series);

    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone, 1100)]
    [InlineData(HtmlChartRuntime.Full, 390)]
    public async Task OneLegendShowsAndHidesItsSeriesInEveryChart(HtmlChartRuntime runtime, int width) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(runtime), width, 900);
        var page = session.Page;
        var buttons = page.Locator(".cfx-dashboard-legend button");
        Assert.Equal(new[] { "Requests", "Errors", "Latency" }, await buttons.AllInnerTextsAsync());
        // The charts' own legends are neither visible nor reachable.
        Assert.Equal(0, await page.Locator(".cfx-stage svg [data-cfx-role=legend-label]:visible, .cfx-responsive-legend:visible").CountAsync());
        Assert.Equal(0, await page.Locator("[data-cfx-role=legend-item]").CountAsync());

        await buttons.Nth(1).ClickAsync();
        Assert.Equal(new[] { 1, 1, 1 }, await HiddenAsync(page, 1));
        Assert.Equal(new[] { 0, 0, 0 }, await HiddenAsync(page, 0));
        Assert.Equal("false", await buttons.Nth(1).GetAttributeAsync("aria-pressed"));
        // Resetting one chart brings the series back there, so the shared entry is on again and hides the rest first.
        var first = page.Locator(".cfx-interactive-chart").First;
        await first.HoverAsync();
        await first.Locator("[data-cfx-reset]").ClickAsync();
        Assert.Equal(new[] { 0, 1, 1 }, await HiddenAsync(page, 1));
        Assert.Equal("true", await buttons.Nth(1).GetAttributeAsync("aria-pressed"));
        await buttons.Nth(1).FocusAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.Equal(new[] { 1, 1, 1 }, await HiddenAsync(page, 1));
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal(new[] { 0, 0, 0 }, await HiddenAsync(page, 1));
        await buttons.Nth(2).ClickAsync();
        Assert.Equal(new[] { 0, 0, 1 }, await HiddenAsync(page, 2));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));
        if (runtime == HtmlChartRuntime.Full) {
            // A host update replaces the drawing; the chart stays under the dashboard's legend.
            await first.EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)",
                ChartGridSharedLegendTests.Panel("Warsaw", "Requests", "Errors").ToInteractiveHtmlFragmentWithoutAssets());
            Assert.Equal(0, await first.Locator(".cfx-stage svg [data-cfx-role=legend-label]:visible, .cfx-responsive-legend:visible").CountAsync());
            await buttons.Nth(0).ClickAsync();
            Assert.Equal(new[] { 1, 1, 1 }, await HiddenAsync(page, 0));
            await buttons.Nth(0).ClickAsync();
            // A drawing with other series, or the same ones in another order, explains itself again.
            var pie = Chart.Create().Size(420, 280).Title("Share").XLabels("Open", "Closed").AddPie("Tickets", ChartPoints.FromValues(3, 7));
            foreach (var chart in new[] { pie, ChartGridSharedLegendTests.Panel("Warsaw", "Errors", "Requests") }) {
                await first.EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)", chart.ToInteractiveHtmlFragmentWithoutAssets());
                Assert.NotEqual(0, await first.Locator(".cfx-stage svg [data-cfx-role=legend-label]:visible, .cfx-responsive-legend:visible").CountAsync());
            }
            await buttons.Nth(0).ClickAsync();
            Assert.Equal(new[] { 0, 1, 1 }, await HiddenAsync(page, 0));
            await buttons.Nth(0).ClickAsync();
            // The original series return to the shared legend.
            await first.EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)",
                ChartGridSharedLegendTests.Panel("Warsaw", "Requests", "Errors").ToInteractiveHtmlFragmentWithoutAssets());
            await buttons.Nth(0).ClickAsync();
            Assert.Equal(new[] { 1, 1, 1 }, await HiddenAsync(page, 0));
            // An entry whose only chart has moved on has nothing left to show or hide.
            await page.Locator(".cfx-interactive-chart").Nth(2).EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)", pie.ToInteractiveHtmlFragmentWithoutAssets());
            Assert.True(await buttons.Nth(2).IsDisabledAsync());
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ChartsWithOneSeriesFollowTheSharedLegendWithoutOneOfTheirOwn() {
        if (!Enabled) return;
        var bars = Chart.Create().Size(420, 280).Title("Berlin").AddBar("Errors", new[] { new ChartPoint(1, 2), new ChartPoint(2, 5) });
        await using var session = await OpenAsync(new[] { ChartGridSharedLegendTests.Panel("Warsaw", "Requests"), ChartGridSharedLegendTests.Panel("Paris", "Requests"), bars }
            .ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true), 1100, 900);
        var page = session.Page; var buttons = page.Locator(".cfx-dashboard-legend button");
        Assert.Equal(new[] { "Requests", "Errors" }, await buttons.AllInnerTextsAsync());
        Assert.Equal(0, await page.Locator("[data-cfx-source-id^='legend-']").CountAsync());
        foreach (var (hidden, pressed) in new[] { (1, "false"), (0, "true") }) {
            await buttons.Nth(0).ClickAsync();
            Assert.Equal(new[] { hidden, hidden, 0 }, await HiddenAsync(page, 0));
            Assert.Equal(pressed, await buttons.Nth(0).GetAttributeAsync("aria-pressed"));
        }
        await buttons.Nth(1).ClickAsync();
        Assert.Equal(new[] { 0, 0, 1 }, await HiddenAsync(page, 0));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AnIsolatedSeriesReadsAsShownWithoutALegendOfItsOwn() {
        if (!Enabled) return;
        // The chart whose legend stays beside its plot isolates the series in the chart that has no legend.
        static Chart Lines(string title, params string[] names) {
            var chart = Chart.Create().Size(420, 280).Title(title);
            foreach (var name in names) chart.AddSeries(ChartSeries.CreateLine(new ChartSeriesId(name), name, new[] { new ChartPoint(1, name.Length), new ChartPoint(2, 5) }));
            return chart;
        }
        var beside = Lines("Warsaw", "Requests", "Errors").Legend(l => l.Position(ChartLegendPosition.Right));
        await using var session = await OpenAsync(new[] { beside, Lines("Paris", "Requests") }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Full; options.SharedLegend = true; options.Interaction.GroupName = "sites";
            options.Interaction.Features |= ChartInteractionFeatures.LegendToggles | ChartInteractionFeatures.KeyboardNavigation | ChartInteractionFeatures.SynchronizedCharts;
        }), 1100, 900);
        var page = session.Page; var button = page.Locator(".cfx-dashboard-legend button");
        await page.Locator("[data-cfx-role=legend-item]").First.FocusAsync(); await page.Keyboard.PressAsync("i");
        await page.Locator(".cfx-interactive-chart").Nth(1).Locator(".cfx-series-isolated-in").First.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        Assert.Equal("true", await button.GetAttributeAsync("aria-pressed"));
        await button.ClickAsync();
        Assert.Equal(1, (await HiddenAsync(page, 0))[1]);
        Assert.Equal("false", await button.GetAttributeAsync("aria-pressed"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DisposedChartsLeaveTheSharedLegend() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(HtmlChartRuntime.Full), 1100, 900);
        var page = session.Page; var buttons = page.Locator(".cfx-dashboard-legend button");
        // The drawing stays on the page, but nothing changes it any more.
        await page.EvaluateAsync("() => ChartForgeXCharts.get(document.querySelectorAll('.cfx-interactive-chart')[2]).dispose()");
        Assert.True(await buttons.Nth(2).IsDisabledAsync());
        await buttons.Nth(1).ClickAsync();
        Assert.Equal(new[] { 1, 1, 0 }, await HiddenAsync(page, 1));
        // Removing every chart from the page leaves nothing to show or hide.
        await page.EvaluateAsync("() => document.querySelectorAll('.cfx-interactive-chart').forEach(root => root.remove())");
        Assert.True(await buttons.Nth(0).IsDisabledAsync()); Assert.True(await buttons.Nth(1).IsDisabledAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ReplacedChartsStayUnderTheSharedLegendOnlyWhileTheirKeysMatch() {
        if (!Enabled) return;
        static Chart Marked(ChartMarkerShape shape) { var chart = ChartGridSharedLegendTests.Panel("Warsaw", "Requests", "Errors"); chart.Options.Legend.KeyShape = ChartLegendKeyShape.Marker; chart.Series[0].Markers.Shape = shape; return chart; }
        static Chart Colored(string color) { var chart = ChartGridSharedLegendTests.Panel("Berlin", "Latency"); chart.Series[0].Color = ChartColor.FromHex(color); return chart; }
        await using var session = await OpenAsync(new[] { Marked(ChartMarkerShape.Triangle), Colored("#0055AA") }
            .ToInteractiveHtmlDashboardPage(options => { options.Runtime = HtmlChartRuntime.Full; options.SharedLegend = true; }), 1100, 900);
        var page = session.Page; var roots = page.Locator(".cfx-interactive-chart"); var buttons = page.Locator(".cfx-dashboard-legend button");
        Task Update(int index, Chart chart) => roots.Nth(index).EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)", chart.ToInteractiveHtmlFragmentWithoutAssets());
        Task<int> OwnLabels() => roots.Nth(0).Locator(".cfx-stage svg [data-cfx-role=legend-label]:visible, .cfx-responsive-legend:visible").CountAsync();
        // Only the marker's shape differs.
        await Update(0, Marked(ChartMarkerShape.Diamond));
        Assert.NotEqual(0, await OwnLabels()); Assert.True(await buttons.Nth(0).IsDisabledAsync());
        // Its own legend works again, by keyboard too.
        var own = roots.Nth(0).Locator("[data-cfx-role=legend-item]").First;
        foreach (var hidden in new[] { 1, 0 }) {
            await own.FocusAsync(); await page.Keyboard.PressAsync("Space");
            Assert.Equal(new[] { hidden, 0 }, await HiddenAsync(page, 0));
        }
        // A legend beside the plot stays there, as it does when the dashboard is first drawn.
        await Update(0, Marked(ChartMarkerShape.Triangle).Legend(l => l.Position(ChartLegendPosition.Right)));
        Assert.NotEqual(0, await OwnLabels());
        await Update(0, Marked(ChartMarkerShape.Triangle));
        Assert.Equal(0, await OwnLabels()); Assert.False(await buttons.Nth(0).IsDisabledAsync());
        // The host may take the new drawing from another dashboard, where a shared legend described it.
        var other = new[] { Marked(ChartMarkerShape.Diamond) }.ToInteractiveHtmlDashboardPage(options => { options.Runtime = HtmlChartRuntime.Full; options.SharedLegend = true; });
        await roots.Nth(0).EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(new DOMParser().parseFromString(html, 'text/html').querySelector('.cfx-interactive-chart').outerHTML)", other);
        Assert.NotEqual(0, await OwnLabels()); Assert.True(await buttons.Nth(0).IsDisabledAsync());
        await Update(0, Marked(ChartMarkerShape.Triangle));
        // A chart with one series has no legend of its own to compare.
        await Update(1, Colored("#AA3300"));
        Assert.True(await buttons.Nth(2).IsDisabledAsync());
        await Update(1, Colored("#0055AA"));
        Assert.False(await buttons.Nth(2).IsDisabledAsync());
        // The legend's own script may still be loading when the host replaces a chart.
        await page.EvaluateAsync("() => { delete window[Symbol.for('ChartForgeX.chartFeatures')]['shared-legend']; }");
        await Update(0, Marked(ChartMarkerShape.Diamond));
        Assert.NotEqual(0, await OwnLabels());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DownloadedChartKeepsItsOwnLegend() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(HtmlChartRuntime.Standalone), 1100, 900);
        var page = session.Page;
        await page.Locator(".cfx-dashboard-legend button").Nth(1).ClickAsync();
        var first = page.Locator(".cfx-interactive-chart").First;
        await first.HoverAsync();
        var download = await page.RunAndWaitForDownloadAsync(() => first.Locator("[data-cfx-export=svg]").ClickAsync());
        var svg = await File.ReadAllTextAsync(await download.PathAsync() ?? throw new InvalidOperationException("No SVG was downloaded."));
        await page.SetContentAsync("<div id='saved'>" + svg + "</div>");
        var entries = page.Locator("#saved [data-cfx-source-id^='legend-series-']");
        Assert.Equal(2, await entries.CountAsync());
        Assert.All(await entries.EvaluateAllAsync<string[]>("nodes => nodes.map(node => getComputedStyle(node).visibility + ':' + (node.getBoundingClientRect().width > 0))"),
            state => Assert.Equal("visible:true", state));
        AssertNoConsoleErrors(session);
    }
}
