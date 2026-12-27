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

    private static string Data(Chart chart, string scope, bool hover = false) {
        Assert.True(new HtmlChartRenderer { Nonce = Nonce }.TryRenderData(chart, new HtmlWidthSetOptions { Hover = hover }, scope, out var html));
        return html;
    }

    private static string Page(string body, bool hover = false, bool rendererFirst = false, bool sameOriginFrame = false) {
        string Script(string source) => "<script nonce=\"" + Nonce + "\">" + source.Replace("</", "<\\/") + "</script>";
        var renderer = Script(HtmlDataChartAssets.Script);
        var hoverAssets = hover ? "<style nonce=\"" + Nonce + "\">" + HtmlChartDataAssets.HoverStyleSheet + "</style>"
            + Script(HtmlChartDataAssets.HoverScript) : "";
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\""
            + "default-src 'none'; script-src 'nonce-" + Nonce + "'; style-src 'nonce-" + Nonce + "'"
            + (sameOriginFrame ? "; frame-src 'self'" : "") + "\"><style nonce=\"" + Nonce
            + "\">#chart{width:900px}#line,#slot{width:640px}#line.narrow{width:320px}</style>"
            + Script("window.violations=[];addEventListener('securitypolicyviolation',e=>violations.push(e.effectiveDirective));")
            + "</head><body>" + body + Script(HtmlChartDataAssets.ReaderScript)
            + (rendererFirst ? renderer + hoverAssets : hoverAssets + renderer) + "</body></html>";
    }

    [BrowserFact]
    public async Task ALongLineFromDotNetDrawsASmallShapeAndReadsItsSpike() {
        var chart = Chart.Create().Title("Requests").AddLine("Requests", Enumerable.Range(0, 100_000).Select(index => new ChartPoint(index + 1, index == 61_803 ? 987 : index % 5)));
        await using var session = await OpenAsync(Page("<div id=\"line\">" + Data(chart, "long", hover: true) + "</div>", hover: true));
        var page = session.Page;
        var at = await page.EvaluateAsync<float[]>("""
            () => {
              const path = document.querySelector('#line path[stroke-linejoin]').getAttribute('d');
              const [x, y] = path.split(/[ML]/).filter(Boolean).map(point => point.split(' ').map(Number)).reduce((best, point) => point[1] < best[1] ? point : best);
              const point = new DOMPoint(x, y).matrixTransform(document.querySelector('#line svg').getScreenCTM());
              return [point.x, point.y, path.length];
            }
            """);
        Assert.InRange(at[2], 1, 100_000);
        await page.Mouse.MoveAsync(at[0], at[1]);
        Assert.Contains("987", await page.Locator(".cfx-h-tip").TextContentAsync(), StringComparison.Ordinal);
        AssertNoConsoleErrors(session);
    }

    private static Chart Orders(ChartSeriesKind kind = ChartSeriesKind.Line, ChartStepPosition? step = null) {
        var chart = Chart.Create().Title("Orders").XLabels("North", "South", "West");
        foreach (var (name, points) in new[] { ("Open", ChartPoints.FromXY(new[] { 1d, 2, 3 }, new double?[] { 4, null, 7 })), ("Closed", ChartPoints.FromValues(2, 3, 1)) }) {
            _ = kind == ChartSeriesKind.StackedArea ? chart.AddStackedArea(name, points) : chart.AddLine(name, points);
            if (step is { } position) {
                chart.Series[chart.Series.Count - 1].Interpolation = ChartInterpolation.Step;
                chart.Series[chart.Series.Count - 1].StepPosition = position;
            }
        }
        return chart;
    }

    // Stacked areas read each series' own value, not its stacked total.
    [BrowserTheory]
    [InlineData("line", false)]
    [InlineData("area", false)]
    [InlineData("line", true)]
    [InlineData("area", true)]
    [InlineData("step-line", false)]
    [InlineData("step-line", true)]
    [InlineData("step-area", false)]
    [InlineData("stacked-area", false)]
    [InlineData("stacked-area", true)]
    public async Task PointerAndKeyboardReadTheSameSampleAcrossEverySeries(string kind, bool time) {
        var chart = Chart.Create().Title("Orders");
        if (time) chart.Options.XAxis.TimeScale(TimeZoneInfo.Utc, true);
        else chart.XLabels("North", "South", "West");
        chart.Options.YAxis.LabelFormatter = ChartDataFixtures.Duration;
        chart.Options.Labels.NoData = "Missing sample";
        var instants = new[] { ChartDataFixtures.Start, ChartDataFixtures.Start.AddMinutes(10), ChartDataFixtures.Start.AddMinutes(60) };
        var xs = time ? instants.Select(instant => instant.ToOADate()).ToArray() : new[] { 1d, 2, 3 };
        var open = ChartPoints.FromXY(xs, new double?[] { 4, null, 7 });
        var closed = ChartPoints.FromXY(xs, new double?[] { 2, 3, 1 });
        _ = kind switch {
            "area" => chart.AddArea("Open", open).AddArea("Closed", closed),
            "step-line" => chart.AddStepLine("Open", open).AddStepLine("Closed", closed),
            "step-area" => chart.AddStepArea("Open", open).AddStepArea("Closed", closed),
            "stacked-area" => chart.AddStackedArea("Open", open).AddStackedArea("Closed", closed),
            _ => chart.AddLine("Open", open).AddLine("Closed", closed)
        };

        var fragment = Data(chart, "hover", hover: true);
        Assert.DoesNotContain("<svg", fragment, StringComparison.Ordinal);
        await using var session = await OpenAsync(Page("<div id=\"line\">" + fragment + "</div>"
            + "<div id=\"slot\">" + Data(chart, "plain") + "</div>", hover: true, rendererFirst: time), 740, 900);
        var page = session.Page;
        var svg = page.Locator("#line svg[data-cfx-renderer]");
        var mark = svg.Locator("[data-cfx-category='1'] circle");
        var tip = page.Locator("#cfx-e-tip");
        var at = await mark.EvaluateAsync<double[]>("""
            node => {
              const {x, y} = new DOMPoint(node.cx.baseVal.value + 8, node.cy.baseVal.value).matrixTransform(node.getScreenCTM());
              return [x, y];
            }
            """);
        await page.Mouse.MoveAsync((float)at[0], (float)at[1]);
        var head = await tip.Locator(".cfx-e-tip-head").TextContentAsync();
        if (time) Assert.StartsWith("2026-11-27 00:10", head, StringComparison.Ordinal);
        else Assert.Equal("South", head);
        Assert.Equal(new[] { "Open", "Closed" }, await tip.Locator(".cfx-e-tip-name").AllTextContentsAsync());
        Assert.Equal(new[] { "", "3 ms" }, await tip.Locator(".cfx-e-tip-value").AllTextContentsAsync());
        Assert.Equal(await mark.GetAttributeAsync("cx"), await svg.Locator(".cfx-h-line").GetAttributeAsync("x1"));
        Assert.Equal(await mark.EvaluateAsync<string>("node => getComputedStyle(node).fill"),
            await tip.Locator(".cfx-e-tip-key rect").Last.EvaluateAsync<string>("node => getComputedStyle(node).fill"));

        var stop = page.Locator(".cfx-h-stop");
        Assert.Equal(1, await stop.CountAsync());
        await stop.FocusAsync();
        await stop.PressAsync("Home");
        Assert.Equal(new[] { "4 ms", "2 ms" }, await tip.Locator(".cfx-e-tip-value").AllTextContentsAsync());
        await stop.PressAsync("ArrowRight");
        Assert.Equal(head, await tip.Locator(".cfx-e-tip-head").TextContentAsync());
        Assert.Contains("Open Missing sample, Closed 3 ms", await stop.GetAttributeAsync("aria-valuetext"), StringComparison.Ordinal);
        await stop.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => document.getElementById('cfx-e-tip').hidden");
        Assert.Equal(0, await page.Locator("[style]").CountAsync());
        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Line, null)]
    [InlineData(ChartSeriesKind.Line, ChartStepPosition.End)]
    [InlineData(ChartSeriesKind.StackedArea, ChartStepPosition.Start)]
    public async Task HoverTracksResizedAndAcceptedLiveDrawingsAndIsReleasedWithItsOwner(ChartSeriesKind kind, ChartStepPosition? step) {
        var type = kind == ChartSeriesKind.StackedArea ? "stacked-area" : "line";
        var stepText = step?.ToString().ToLowerInvariant();
        await using var session = await OpenAsync(Page("<div id=\"line\">" + Data(Orders(kind, step), "live", hover: true) + "</div>", hover: true), 740, 900);
        var page = session.Page;
        var stop = page.Locator(".cfx-h-stop");
        await stop.FocusAsync();
        await stop.PressAsync("Home");
        await stop.PressAsync("ArrowRight");
        await page.EvaluateAsync("() => document.getElementById('line').classList.add('narrow')");
        await page.WaitForFunctionAsync("() => document.querySelector('#line svg').viewBox.baseVal.width === 320");
        var line = page.Locator("svg .cfx-h-line");
        Assert.Equal(await page.Locator("[data-cfx-category='1'] circle").GetAttributeAsync("cx"), await line.GetAttributeAsync("x1"));

        // A live controller can take over the same figure. Each commit keeps the focused sample if its id survives.
        await page.EvaluateAsync("""
            ([type, step]) => {
              const host = document.querySelector('.chartforgex-data');
              window.descriptor = { type, step, label: 'Live orders',
                categories: [{id: '0', label: 'North'}, {id: '1', label: 'South'}, {id: '2', label: 'West'}],
                series: [{id: 'open', name: 'Open', values: [4, 8, 7]}, {id: 'closed', name: 'Closed', values: [2, 3, 1]}] };
              window.live = ChartForgeXRenderer.create(host, descriptor);
              descriptor.series[0].values[1] = 9;
              live.update(descriptor);
            }
            """, new[] { type, stepText });
        Assert.Equal("South, Open 9, Closed 3", await stop.GetAttributeAsync("aria-valuetext"));
        await page.EvaluateAsync("""
            () => {
              live.append({ categories: [{id: '3', label: 'East'}], values: {open: [12], closed: [6]} }, {maximum: 3});
              live.replaceSeries({ id: 'closed', name: 'Shipped', values: [10, 2, 7] });
            }
            """);
        Assert.Equal("South, Open 9, Shipped 10", await stop.GetAttributeAsync("aria-valuetext"));
        Assert.True(await stop.EvaluateAsync<bool>("el => el === document.activeElement"));
        await stop.PressAsync("End");
        Assert.Equal("East, Open 12, Shipped 7", await stop.GetAttributeAsync("aria-valuetext"));
        var tip = page.Locator("#cfx-e-tip");
        Assert.Equal(new[] { "12", "7" }, await tip.Locator(".cfx-e-tip-value").AllTextContentsAsync());
        Assert.Equal(1, await page.Locator("#line svg[data-cfx-renderer='" + type + "']").CountAsync());
        // A live window keeps stepping: three samples, a corner between each two and the outer tread.
        if (step != null) Assert.Equal(6, await page.Locator("#line svg path[fill='none']").First.EvaluateAsync<int>("path => path.getAttribute('d').split('L').length"));
        await page.EvaluateAsync("() => live.destroy()");
        Assert.Equal(0, await stop.CountAsync());
        await page.WaitForFunctionAsync("() => document.getElementById('cfx-e-tip').hidden");
        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    // Assistive technology reads a data-drawn chart as it reads its width set: the same accessible name and description. Chromium
    // reports both from its computed tree; every engine keeps the description as the drawing's <desc>.
    [BrowserTheory]
    [InlineData(ChartSeriesKind.Line, null)]
    [InlineData(ChartSeriesKind.Line, ChartStepPosition.End)]
    [InlineData(ChartSeriesKind.StackedArea, null)]
    public async Task ADataDrawnChartIsNamedAndDescribedAsItsWidthSet(ChartSeriesKind kind, ChartStepPosition? step) {
        var chart = Orders(kind, step);
        var widths = new HtmlChartRenderer().RenderWidths(chart, new HtmlWidthSetOptions(), "widths");
        await using var session = await OpenAsync("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"></head><body>"
            + "<div id=\"line\">" + Data(chart, "data") + "</div><div id=\"widths\">" + widths + "</div>"
            + "<script>" + HtmlChartDataAssets.ReaderScript.Replace("</", "<\\/") + "</script>"
            + "<script>" + HtmlDataChartAssets.Script.Replace("</", "<\\/") + "</script></body></html>", 740, 1400);
        var page = session.Page;
        // The width set shows the drawing that fits its container; the others are hidden from the tree.
        const string Drawn = "#line svg[data-cfx-renderer]", Native = "#widths svg[data-shown]";
        await page.EvaluateAsync("() => [...document.querySelectorAll('#widths svg')].find(svg => svg.getClientRects().length).setAttribute('data-shown', '')");
        var descriptions = await page.EvaluateAsync<string[]>("([drawn, native]) => [drawn, native].map(selector => "
            + "[...document.querySelector(selector).children].find(node => node.localName === 'desc')?.textContent ?? null)", new[] { Drawn, Native });
        Assert.False(string.IsNullOrWhiteSpace(descriptions[0]));
        Assert.Equal(descriptions[1], descriptions[0]);
        if (Engine != HtmlTinkerX.HtmlBrowserEngine.Chromium) return;
        var cdp = await page.Context.NewCDPSessionAsync(page);
        async Task<(string? Name, string? Description)> Computed(string selector) {
            var root = (await cdp.SendAsync("DOM.getDocument", new Dictionary<string, object> { ["depth"] = 0 }))!.Value.GetProperty("root").GetProperty("nodeId").GetInt32();
            var node = (await cdp.SendAsync("DOM.querySelector", new Dictionary<string, object> { ["nodeId"] = root, ["selector"] = selector }))!.Value.GetProperty("nodeId").GetInt32();
            var tree = (await cdp.SendAsync("Accessibility.getPartialAXTree", new Dictionary<string, object> { ["nodeId"] = node, ["fetchRelatives"] = false }))!.Value;
            var item = tree.GetProperty("nodes")[0];
            static string? Value(System.Text.Json.JsonElement item, string property) =>
                item.TryGetProperty(property, out var value) && value.TryGetProperty("value", out var text) ? text.GetString() : null;
            return (Value(item, "name"), Value(item, "description"));
        }
        var drawn = await Computed(Drawn);
        Assert.Equal("Orders", drawn.Name);
        Assert.Equal(descriptions[0], drawn.Description);
        Assert.Equal(await Computed(Native), drawn);
        AssertNoConsoleErrors(session);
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

    [BrowserFact]
    public async Task HoverFollowsAChartInNestedFramesWhenAnIntermediateFrameScrolls() {
        var body = "<style nonce=\"" + Nonce + "\">"
            + "#preview{position:fixed;inset:0 auto auto 0;margin:0;padding:0;border:0;max-width:none;max-height:none;overflow:visible}"
            + "#frame{margin-left:380px;width:300px;height:420px;border:6px solid}</style>"
            + "<dialog id=\"preview\" aria-label=\"Preview\"><iframe id=\"frame\" title=\"Chart preview\"></iframe></dialog><template id=\"copy\">"
            + Data(Orders().Size(640, 240), "framed", hover: true) + "</template>";
        await using var session = await OpenAsync(Page(body, hover: true), 740, 640);
        var page = session.Page;
        var at = await page.EvaluateAsync<double[]>("""
            nonce => {
              document.getElementById('preview').showModal();
              const outer = document.getElementById('frame'), middle = outer.contentDocument;
              const style = middle.createElement('style');
              style.setAttribute('nonce', nonce);
              style.textContent = 'dialog{position:static;margin:0;padding:0;border:0;max-width:none}';
              middle.head.append(style);
              function spacer(height) {
                const svg = middle.createElementNS('http://www.w3.org/2000/svg', 'svg');
                svg.setAttribute('display', 'block');
                svg.setAttribute('width', '1');
                svg.setAttribute('height', height);
                return svg;
              }
              const inner = middle.createElement('iframe');
              inner.width = '276'; inner.height = '260'; inner.title = 'Nested chart';
              const nestedDialog = middle.createElement('dialog');
              nestedDialog.append(inner);
              middle.body.append(spacer(240), nestedDialog, spacer(400));
              nestedDialog.show();
              const leaf = inner.contentDocument, body = leaf.body;
              body.append(leaf.importNode(document.getElementById('copy').content, true));
              ChartForgeXRenderer.mount(body);
              const mark = body.querySelector('[data-cfx-category="0"] circle');
              const point = new DOMPoint(mark.cx.baseVal.value, mark.cy.baseVal.value).matrixTransform(mark.getScreenCTM());
              const offsetX = frame => frame.getBoundingClientRect().left + frame.clientLeft;
              const offsetY = frame => frame.getBoundingClientRect().top + frame.clientTop;
              return [offsetX(outer) + offsetX(inner) + point.x, offsetY(outer) + offsetY(inner) + point.y];
            }
            """, Nonce);
        var tip = page.Locator("#cfx-e-tip");
        await page.Mouse.MoveAsync((float)at[0], (float)at[1]);
        Assert.Equal("North", await tip.Locator(".cfx-e-tip-head").TextContentAsync());
        Assert.True(await tip.EvaluateAsync<bool>("el => el.classList.contains('cfx-h-tip-start')"));
        Assert.True(await tip.EvaluateAsync<bool>("el => el.closest('dialog')?.id === 'preview'"));
        var stop = page.FrameLocator("#frame").FrameLocator("iframe").Locator(".cfx-h-stop");
        await stop.EvaluateAsync("el => el.focus({preventScroll: true})");
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("North", await tip.Locator(".cfx-e-tip-head").TextContentAsync());
        Assert.True(await tip.EvaluateAsync<bool>("el => el.classList.contains('cfx-h-tip-start')"));
        Assert.True(await tip.EvaluateAsync<bool>("el => el.classList.contains('cfx-h-tip-top')"));
        await page.EvaluateAsync("() => document.getElementById('frame').contentWindow.scrollTo(0, 200)");
        await page.WaitForFunctionAsync("() => !document.getElementById('cfx-e-tip').classList.contains('cfx-h-tip-top')");
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => document.getElementById('cfx-e-tip').hidden");
        Assert.True(await page.Locator("#preview").EvaluateAsync<bool>("el => el.open"));
        Assert.Equal(0, await page.Locator("#cfx-e-tip[style]").CountAsync());
        Assert.Equal("[]", await page.EvaluateAsync<string>("() => JSON.stringify(violations)"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AFrameWithItsOwnHoverRuntimeKeepsItsTooltipAndStyles() {
        var framePage = Page(Data(Orders(), "local", hover: true), hover: true);
        await using var session = await OpenAsync(Page("""
            <dialog id="preview" aria-label="Preview">
              <iframe src="/__cfx_local_chart.html" name="local" title="Local chart" width="520" height="360"></iframe>
            </dialog>
            """, sameOriginFrame: true), 740, 640, configurePageAsync: page =>
            page.RouteAsync("**/__cfx_local_chart.html", route => route.FulfillAsync(new() { ContentType = "text/html", Body = framePage })));
        var page = session.Page;
        await page.EvaluateAsync("() => document.getElementById('preview').showModal()");
        var frame = page.Frame("local") ?? throw new InvalidOperationException("The local chart frame is missing.");
        var stop = frame.Locator(".cfx-h-stop");
        await stop.EvaluateAsync("el => el.focus({preventScroll: true})");
        await page.Keyboard.PressAsync("Home");
        var tip = frame.Locator("#cfx-e-tip");
        Assert.Equal("North", await tip.Locator(".cfx-e-tip-head").TextContentAsync());
        Assert.Equal("fixed", await tip.EvaluateAsync<string>("el => getComputedStyle(el).position"));
        Assert.Equal(0, await page.Locator("#cfx-e-tip").CountAsync());
        Assert.Equal(0, await frame.Locator("#cfx-e-tip[style]").CountAsync());
        Assert.Equal("[]", await frame.EvaluateAsync<string>("() => JSON.stringify(violations)"));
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
