using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Charts written as their data draw in the browser under a strict policy, keep their links, names and keyboard order,
/// and draw when a page adds them later.</summary>
public sealed class DataFormBrowserTests {
    private const string Nonce = "ZGF0YS1mb3Jt";

    private static string Data(Chart chart, string scope) {
        Assert.True(new HtmlChartRenderer { Nonce = Nonce }.TryRenderData(chart, new HtmlWidthSetOptions(), scope, out var html));
        return html;
    }

    private static string Page(string body) => "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\""
        + "default-src 'none'; script-src 'nonce-" + Nonce + "'; style-src 'nonce-" + Nonce + "'\"><style nonce=\"" + Nonce + "\">#chart{width:900px}#line,#slot{width:640px}</style>"
        + "<script nonce=\"" + Nonce + "\">window.violations=[];"
        + "addEventListener('securitypolicyviolation',e=>violations.push(e.effectiveDirective));</script></head><body>" + body
        + "<script nonce=\"" + Nonce + "\">" + HtmlChartDataAssets.ReaderScript.Replace("</", "<\\/") + "</script>"
        + "<script nonce=\"" + Nonce + "\">" + HtmlDataChartAssets.Script.Replace("</", "<\\/") + "</script></body></html>";

    private static Chart Orders() {
        var chart = Chart.Create().Title("Orders").XLabels("North", "South", "West");
        chart.AddLine("Open", ChartPoints.FromXY(new[] { 1d, 2, 3 }, new double?[] { 4, null, 7 }));
        chart.AddLine("Closed", ChartPoints.FromValues(2, 3, 1));
        return chart;
    }

    [BrowserFact]
    public async Task AHeatmapDrawsEveryCellWithItsNameLinkAndPatternAndMovesThroughTheGridByKeyboard() {
        var chart = ChartDataFormTests.Heatmap(12, 30);
        await using var session = await OpenAsync(Page("<div id=\"chart\">" + Data(chart, "heatmap") + "</div>"), 960, 900);
        var page = session.Page;
        await page.WaitForSelectorAsync("svg[data-cfx-renderer=heatmap]");
        var cells = chart.Series.SelectMany((row, index) => row.HeatmapCells.Select((cell, day) => (index, day, cell))).Where(item => item.cell.HasValue).ToArray();
        Assert.Equal(cells.Length, await page.Locator("svg a[data-cfx-state]").CountAsync());
        Assert.Equal(1, await page.Locator("svg [tabindex='0']").CountAsync());
        var columns = Enumerable.Range(0, 30).Select(day => ChartDataFixtures.Start.AddDays(day - 30).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        foreach (var (row, day, cell) in cells.Where(item => item.index == 3)) {
            var node = page.Locator("svg a[data-cfx-series='" + row + "'][data-cfx-category='" + day + "']");
            var state = ChartDataFormTests.States.Single(category => category.Key == cell!.Value.State);
            var caption = chart.Series[row].Name + ", " + columns[day] + ": " + state.Label + ". " + cell!.Value.Tooltip;
            Assert.Equal((caption, caption, "#target-3", state.Key), (await node.GetAttributeAsync("aria-label"), await node.Locator("title").TextContentAsync(),
                await node.GetAttributeAsync("href"), await node.GetAttributeAsync("data-cfx-state")));
            Assert.Equal(state.Pattern is ChartStatePattern.Hatched or ChartStatePattern.CrossHatched,
                await node.EvaluateAsync<bool>("n => [...n.querySelectorAll('rect')].some(r => /^url\\(#/.test(r.getAttribute('fill')) && document.getElementById(r.getAttribute('fill').slice(5, -1))?.tagName === 'pattern')"));
        }
        // The cell's own state colour, not a series palette colour.
        Assert.Equal("#e03131", (await page.Locator("svg a[data-cfx-state='down'] rect").First.GetAttributeAsync("fill"))?.ToLowerInvariant());
        Assert.Equal(4, await page.Locator("svg [data-cfx-legend]").CountAsync());

        var first = page.Locator("svg [tabindex='0']");
        await first.FocusAsync();
        var start = await page.EvaluateAsync<int[]>("() => [+document.activeElement.dataset.cfxSeries, +document.activeElement.dataset.cfxCategory]");
        var (startRow, startColumn) = (start[0], start[1]);
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.True(await page.EvaluateAsync<bool>("([row, column]) => +document.activeElement.dataset.cfxSeries === row && +document.activeElement.dataset.cfxCategory > column",
            new[] { startRow, startColumn }));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.Equal(startRow + 1, await page.EvaluateAsync<int>("() => +document.activeElement.dataset.cfxSeries"));
        Assert.Equal(1, await page.Locator("svg [tabindex='0']").CountAsync());
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => location.hash === '#target-" + (startRow + 1) + "'");

        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AMonitoringSizedHeatmapDrawsEveryCell() {
        var chart = ChartDataFormTests.Heatmap(200, 30);
        // A monitoring report's description names every target and its availability.
        chart.Accessibility.Description = string.Join(" ", Enumerable.Range(0, 200).Select(row => "dc" + row + " was available 99.5% of the last 30 days, with 2 degraded days."));
        await using var session = await OpenAsync(Page("<div id=\"chart\">" + Data(chart, "large") + "</div>"), 960, 900);
        var page = session.Page;
        await page.WaitForSelectorAsync("svg[data-cfx-renderer=heatmap]");
        Assert.Equal(chart.Series.Sum(row => row.HeatmapCells.Count(cell => cell.HasValue)), await page.Locator("svg a[data-cfx-state]").CountAsync());
        Assert.Equal(chart.Accessibility.Description, await page.Locator("svg desc").TextContentAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AHeatmapsDataReadsAsATableOfItsRowsAndItsDescriptorsAreChecked() {
        var chart = ChartDataFormTests.Heatmap(3, 4);
        chart.Options.YAxis.Title = "Target";
        await using var session = await OpenAsync(Page("<div id=\"chart\">" + Data(chart, "table") + "</div><div id=\"slot\"></div>"), 960, 900);
        var page = session.Page;
        await page.WaitForSelectorAsync("svg[data-cfx-renderer=heatmap]");
        var columns = Enumerable.Range(0, 4).Select(day => ChartDataFixtures.Start.AddDays(day - 4).ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture));
        var expected = new[] { "heatmap", "Target" }.Concat(columns).Concat(chart.Series.SelectMany(row => new[] { row.Name }
            .Concat(row.HeatmapCells.Select(cell => cell.HasValue ? ChartDataFormTests.States.Single(state => state.Key == cell.Value.State).Label : null))));
        var table = await page.EvaluateAsync<string?[]>("""
            () => {
              const data = CfxEnhance.data(document.querySelector('#chart .chartforgex-data'));
              if (data.unsupported.length) return [];
              return [data.kind, data.categoryTitle, ...data.series.map(series => series.name), ...data.rows().flatMap(row => [row.text, ...row.cells.map(cell => cell && cell.text)])];
            }
            """);
        Assert.Equal(expected, table);

        // A link whose scheme hides behind a tab is refused, and a heatmap can change inside a batch.
        var checks = await page.EvaluateAsync<string?[]>("""
            () => {
              const host = document.getElementById('slot');
              const chart = { type: 'heatmap', label: 'Checks', columns: ['Mon'], states: [{ id: 'up', label: 'Up', color: '#2f9e44' }], rows: [{ id: 'r', name: 'dc0', cells: [0] }] };
              let refused = null, batched = null;
              try { ChartForgeXRenderer.create(host, { ...chart, rows: [{ ...chart.rows[0], links: ['java	script:alert(1)'] }] }); } catch (error) { refused = error.message; }
              const drawn = ChartForgeXRenderer.create(host, chart);
              try { drawn.batch(live => live.update({ ...chart, columns: ['Tue'] })); } catch (error) { batched = error.message; }
              return [refused, batched, [...host.querySelectorAll('svg text')].some(text => text.textContent.includes('Tue')) ? 'Tue' : null];
            }
            """);
        Assert.Equal(new string?[] { "ChartForgeX: heatmap links can't contain control characters.", null, "Tue" }, checks);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AnAutoHeatmapFollowsThePagesColourScheme() {
        await using var session = await OpenAsync(Page("<div id=\"chart\">" + Data(ChartDataFormTests.ThemedHeatmap(ThemeMode.Auto), "auto") + "</div>"), 960, 600);
        var page = session.Page;
        await page.WaitForSelectorAsync("svg[data-cfx-renderer=heatmap]");
        const string fill = "() => getComputedStyle(document.querySelector('svg a[data-cfx-state=degraded] rect')).fill";
        Assert.Equal("rgb(199, 132, 4)", await page.EvaluateAsync<string>(fill));
        // The quiet state's paint mixes its colour with transparent, as the native drawing does.
        Assert.Matches(@"^(rgba\(29, 138, 82, 0\.38\)|color\(srgb 0\.11\d* 0\.54\d* 0\.32\d* / 0\.38\))$",
            await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('svg a[data-cfx-state=up] rect')).fill"));
        Assert.Equal(0, await page.Locator("#chart [style]").CountAsync());
        await page.EmulateMediaAsync(new() { ColorScheme = Microsoft.Playwright.ColorScheme.Dark });
        Assert.NotEqual("rgb(199, 132, 4)", await page.EvaluateAsync<string>(fill));
        // A page that defines the shared colour role paints the cells with it.
        await page.EvaluateAsync("() => document.documentElement.style.setProperty('--hfx-color-severity-medium-fill', '#123456')");
        Assert.Equal("rgb(18, 52, 86)", await page.EvaluateAsync<string>(fill));
        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DataChartsDrawOnceAndAChartAddedOrRemovedLaterIsDrawnOrReleased() {
        // More columns than a chart takes series: a heatmap's columns aren't series paints.
        var later = ChartDataFormTests.Heatmap(4, 40);
        var orders = Orders();
        orders.Accessibility.Name = "Open and closed orders by region";
        orders.Options.YAxis.LabelFormatter = value => value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ms";
        await using var session = await OpenAsync(Page("<div id=\"line\">" + Data(orders, "line") + "</div>"
            + "<template id=\"later\">" + Data(later, "later") + "</template><div id=\"slot\"></div>"
            + "<div id=\"block\"><p>Drawn elsewhere</p>" + new HtmlChartRenderer().RenderDataBlock(orders) + "</div>"), 700, 900);
        var page = session.Page;
        await page.WaitForSelectorAsync("#line svg[data-cfx-renderer=line]");
        // The figure keeps the accessible name and the drawing shows the chart's visible title.
        Assert.Equal("Open and closed orders by region", await page.Locator("#line .chartforgex-data").GetAttributeAsync("aria-label"));
        Assert.Equal("Orders", await page.Locator("#line svg").GetAttributeAsync("aria-label"));
        Assert.Equal("Orders", await page.Locator("#line svg > text").First.TextContentAsync());
        // Value ticks fall on the chart's clean steps and, with mark titles, read as the chart formats its values.
        var texts = await page.Locator("#line svg > text").AllTextContentsAsync();
        Assert.Equal(new[] { "0 ms", "2 ms", "4 ms", "6 ms", "8 ms" }, texts.Where(text => text.EndsWith(" ms", StringComparison.Ordinal)));
        Assert.Equal("Closed, North: 2 ms", await page.Locator("#line svg [data-cfx-series] > title").Nth(2).TextContentAsync());
        Assert.Equal(5, await page.Locator("#line svg [data-cfx-series]").CountAsync());
        // The table reader reads the same block, and a block written on its own for a chart drawn another way; the renderer leaves that one alone.
        Assert.Equal(3, await page.EvaluateAsync<int>("() => CfxEnhance.data(document.querySelector('#line .chartforgex-data')).rows().length"));
        Assert.Equal(3, await page.EvaluateAsync<int>("() => CfxEnhance.data(document.getElementById('block')).rows().length"));
        Assert.Equal(0, await page.Locator("#block svg").CountAsync());
        Assert.Equal(0, await page.EvaluateAsync<int>("() => ChartForgeXRenderer.mount(document)"));

        await page.EvaluateAsync("() => document.getElementById('slot').append(document.getElementById('later').content.cloneNode(true))");
        await page.WaitForSelectorAsync("#slot svg[data-cfx-renderer=heatmap]");
        // The column window shows the latest columns that fit the width.
        Assert.InRange(await page.Locator("#slot svg a[data-cfx-state]").CountAsync(), 4, later.Series.Sum(row => row.HeatmapCells.Count(cell => cell.HasValue)));
        await page.EvaluateAsync("() => { window.removed = document.querySelector('#slot .chartforgex-data'); window.removed.remove(); }");
        await page.WaitForFunctionAsync("() => !window.removed.querySelector('svg')");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => ChartForgeXRenderer.unmount(window.removed)"));

        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    // A page can draw charts it put in a frame of its own, such as the copy it prints from: the drawing is made in the frame's document.
    [BrowserFact]
    public async Task ThePagesRendererDrawsAChartInAFrameItFills() {
        await using var session = await OpenAsync(Page("<iframe id=\"frame\" title=\"Print copy\"></iframe><template id=\"copy\">" + Data(Orders(), "copy") + "</template>"), 700, 900);
        var page = session.Page;
        Assert.Equal(1, await page.EvaluateAsync<int>("""
            () => {
              const body = document.getElementById('frame').contentDocument.body;
              body.append(body.ownerDocument.importNode(document.getElementById('copy').content, true));
              return ChartForgeXRenderer.mount(body);
            }
            """));
        var drawn = await page.EvaluateAsync<string?[]>("""
            () => {
              const svg = document.getElementById('frame').contentDocument.querySelector('.chartforgex-data svg[data-cfx-renderer=line]');
              return [svg?.ownerDocument === document.getElementById('frame').contentDocument ? 'frame' : 'elsewhere', svg?.querySelectorAll('[data-cfx-series]').length + ''];
            }
            """);
        Assert.Equal(new[] { "frame", "5" }, drawn);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => ChartForgeXRenderer.unmount(document.getElementById('frame').contentDocument.body)"));
        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    // Given ticks draw the value axis of a line chart; a chart on a fixed scale, such as win/loss by sign, refuses them.
    [BrowserFact]
    public async Task GivenValueTicksDrawTheValueAxisOfChartsThatHaveOne() {
        await using var session = await OpenAsync(Page("<div id=\"chart\"></div>"), 700, 900);
        var result = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), categories = [{ id: 'a', label: 'A' }, { id: 'b', label: 'B' }];
              const series = [{ id: 's', name: 'Share', values: [0.3, 0.95] }];
              ChartForgeXRenderer.create(host, { type: 'line', label: 'Share', categories, series, valueTicks: [0, 0.25, 0.5, 0.75, 1] });
              const ticks = [...host.querySelectorAll('svg > text')].map(t => t.textContent).filter(t => /^[0-9.]+$/.test(t)).join(' ');
              let refused = false;
              try { ChartForgeXRenderer.create(document.createElement('div'), { type: 'win-loss', label: 'Runs', categories, series: [{ id: 'r', name: 'Runs', values: [1, -1] }], valueTicks: [0, 10] }); }
              catch (error) { refused = error instanceof TypeError; }
              return [ticks, String(refused)];
            }
            """);
        Assert.Equal(new[] { "0 0.25 0.5 0.75 1", "true" }, result);
        AssertNoConsoleErrors(session);
    }
}
