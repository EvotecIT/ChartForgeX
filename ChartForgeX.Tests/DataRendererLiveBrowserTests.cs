using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Live updates of dense browser charts: the drawing is kept, its element count follows the width, and reading, focus and selection survive.</summary>
public sealed class DataRendererLiveBrowserTests {
    // Script text inside an HTML page. The chart's data comes from C#, as a report or console page writes it.
    internal static string Page(string body, int width = 640) {
        string Script(string source) => "<script>" + source.Replace("</", "<\\/", StringComparison.Ordinal) + "</script>";
        return "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><style>body{margin:0;font-family:system-ui}.chart{width:" + width + "px}" + HtmlChartDataAssets.HoverStyleSheet
            + "</style></head><body>" + body + Script(HtmlChartDataAssets.ReaderScript) + Script(HtmlChartDataAssets.HoverScript) + Script(HtmlDataChartAssets.Script) + "</body></html>";
    }

    internal static string Host(Chart chart, HtmlWidthSetOptions options, string scope) {
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, options, scope, out var html));
        return "<div class=\"chart\" id=\"" + scope + "\">" + html + "</div>";
    }

    [BrowserFact]
    public async Task DenseAppendsKeepTheDrawingAndItsSizeWhateverTheWindowHolds() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync(DataRendererStreamingBrowserTests.Window, 5000);
        var state = await page.EvaluateAsync<string>("""
            () => {
              const host = document.getElementById('chart'), svg = host.querySelector('svg'), path = svg.querySelector('path[stroke]');
              const count = () => svg.getElementsByTagName('*').length, before = count(), shape = path.getAttribute('d');
              for (let index = 5000; index < 5050; index++) chart.append(tick(index), { maximum: 5000 });
              return [host.querySelector('svg') === svg, path.isConnected, path.getAttribute('d') !== shape, before < 600, Math.abs(count() - before) < 20,
                svg.querySelectorAll("[tabindex='0']").length].join('|');
            }
            """);
        Assert.Equal("true|true|true|true|true|1", state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EveryDenseObservationIsReachableByPointerAndKeyboard() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync(DataRendererStreamingBrowserTests.Window, 2000);
        var stop = page.Locator("#chart [data-cfx-category]");
        await stop.First.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("a/t2", await page.EvaluateAsync<string>("()=>selected.at(-1).seriesId+'/'+selected.at(-1).categoryId"));
        await page.Keyboard.PressAsync("End");
        Assert.Equal("b/t1999", await page.EvaluateAsync<string>("()=>document.activeElement.dataset.cfxSeries+'/'+document.activeElement.dataset.cfxCategory"));
        // A click selects the observation nearest to it, and an update keeps the selection with its current value.
        var plot = await page.Locator("#chart svg").BoundingBoxAsync();
        var target = await page.EvaluateAsync<float[]>("()=>{const box=document.activeElement.getBoundingClientRect();return [box.x+box.width/2,box.y+box.height/2];}");
        await page.Mouse.ClickAsync(target[0] - 2, target[1]);
        Assert.NotNull(plot);
        Assert.StartsWith("b/t19", await page.EvaluateAsync<string>("()=>selected.at(-1).seriesId+'/'+selected.at(-1).categoryId"), StringComparison.Ordinal);
        Assert.Equal("true", await page.EvaluateAsync<string>("()=>{const kept=chart.selection().categoryId;chart.append(tick(2000),{maximum:2000});return String(chart.selection().categoryId===kept);}"));
        AssertNoConsoleErrors(session);
    }

    // The window is authored with the chart, so a page appends without repeating it.
    [BrowserFact]
    public async Task AWindowWrittenWithTheChartTrimsWhatThePageAppends() {
        if (!Enabled) return;
        var points = Host(ChartDataFixtures.Lines(2, 300), new HtmlWidthSetOptions { LiveMaximumPoints = 300 }, "points");
        var age = Host(ChartDataFixtures.Lines(1, 300), new HtmlWidthSetOptions { LiveMaximumAge = TimeSpan.FromSeconds(30) }, "age");
        await using var session = await OpenAsync(Page(points + age), 700, 900);
        var state = await session.Page.EvaluateAsync<string>("""
            () => {
              const chartOf = id => ChartForgeXRenderer.get(document.querySelector('#' + id + ' .chartforgex-data'));
              const points = chartOf('points'), svg = document.querySelector('#points svg'), at = seconds => new Date(Date.UTC(2030, 0, 1, 0, 0, seconds)).toISOString();
              let oldest;
              const add = (chart, seconds) => chart.append({ categories: [{ id: 'n' + seconds, label: 'N' + seconds, instant: at(seconds) }], values: {} });
              for (let index = 0; index < 300; index++) add(points, index);
              let refused = 0;
              try { points.replaceSeries({ id: 'x', name: 'X', values: Array(301).fill(1) }); } catch { refused++; }
              points.replaceSeries({ id: 'x', name: 'X', values: Array(300).fill(1) });
              const age = chartOf('age');
              for (let index = 0; index < 45; index += 5) add(age, index);
              age.replaceSeries({ id: 'x', name: 'X', values: [1, 2, 3, 4, 5, 6, 7] });
              return [refused, document.querySelector('#points svg') !== null, ChartForgeXRenderer.get(document.body) ?? 'none'].join('|');
            }
            """);
        Assert.Equal("1|true|none", state);
        AssertNoConsoleErrors(session);
    }

    // The readout under a resting pointer shows the values now on screen, not those it opened with.
    [BrowserFact]
    public async Task ATooltipUnderARestingPointerFollowsNewData() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(Host(ChartDataFixtures.Lines(1, 200), new HtmlWidthSetOptions { Hover = true, LiveMaximumPoints = 200 }, "live")), 700, 600);
        var page = session.Page;
        var box = await page.Locator("#live svg").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + box.Width * .6f, box.Y + box.Height * .5f);
        await page.WaitForFunctionAsync("()=>{const tip=document.getElementById('cfx-e-tip');return tip&&!tip.hidden;}");
        var before = await page.Locator("#cfx-e-tip .cfx-e-tip-value").First.TextContentAsync();
        await page.EvaluateAsync("()=>{const chart=ChartForgeXRenderer.get(document.querySelector('#live .chartforgex-data')),id=JSON.parse(document.querySelector('#live script[data-cfx-chart-data]').textContent).s[0].key;"
            + "for(let index=0;index<150;index++)chart.append({categories:[{id:'n'+index,label:'N'+index,instant:new Date(Date.UTC(2030,0,1,0,0,index)).toISOString()}],values:{[id]:[987654]}});}");
        await page.WaitForFunctionAsync("()=>{const tip=document.getElementById('cfx-e-tip');return !tip.hidden&&tip.querySelector('.cfx-e-tip-value')?.textContent.replace(/\\D/g,'')==='987654';}");
        Assert.NotEqual("987654", before);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ASampleBetweenGapsStaysVisibleInADenseChart() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => ['line', 'area'].map(type => {
              const host = document.getElementById('chart');
              ChartForgeXRenderer.create(host, { type, label: 'Gaps', categories: Array.from({ length: 1000 }, (_, index) => ({ id: 'c' + index, label: 'C' + index })),
                series: [{ id: 'a', name: 'A', values: Array.from({ length: 1000 }, (_, index) => index % 2 ? null : 1) }] });
              const svg = host.querySelector('svg'), dots = svg.querySelector('[data-cfx-dots]');
              const box = dots.getBBox({ stroke: true }), painted = dots.getAttribute('stroke-linecap') === 'round' && Number(dots.getAttribute('stroke-width')) > 1;
              return [dots.getAttribute('d').split('M').length - 1, box.width > 300, painted, svg.getElementsByTagName('*').length < 200].join('|');
            })
            """);
        Assert.Equal(new[] { "500|true|true|true", "500|true|true|true" }, state);
        AssertNoConsoleErrors(session);
    }

    // Without a selection handler or a hover readout the browser's own tooltip names the nearest observation.
    [BrowserFact]
    public async Task APlainDenseChartNamesTheObservationUnderThePointer() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync("()=>{window.plain=ChartForgeXRenderer.create(document.getElementById('chart'),{type:'line',label:'Plain',categories:Array.from({length:2000},(_,i)=>({id:'c'+i,label:'C'+i})),series:[{id:'a',name:'A',values:Array(2000).fill(5)}]});}");
        var line = await page.EvaluateAsync<double[]>("()=>{const box=document.querySelector('#chart path[stroke-width]').getBoundingClientRect();return [box.x+box.width/2,box.y+box.height/2];}");
        await page.Mouse.MoveAsync((float)line[0], (float)line[1]);
        Assert.Matches("^A, C(9|10)\\d\\d: 5$", await page.EvaluateAsync<string>("([x,y])=>document.elementFromPoint(x,y).querySelector('title').textContent", line));
        Assert.Equal(1, await page.EvaluateAsync<int>("()=>document.querySelectorAll('[data-cfx-readout]').length"));
        await page.Mouse.MoveAsync((float)line[0], (float)line[1] + 120);
        Assert.Equal(0, await page.EvaluateAsync<int>("()=>document.querySelectorAll('[data-cfx-readout]').length"));
        AssertNoConsoleErrors(session);
    }

    // Overlapping periods lie on top of each other as they do in the native drawing: by start, then end.
    [BrowserFact]
    public async Task OverlappingPeriodsKeepTheNativePaintOrder() {
        if (!Enabled) return;
        var start = ChartDataFixtures.Start;
        var chart = Chart.Create().StateCategories(ChartDataFormTests.States).AddStateTimelineLane("DC1", new[] {
            new ChartStateTimelineSegment(start, start.AddHours(4), "down"), new ChartStateTimelineSegment(start, start.AddHours(10), "up") });
        await using var session = await OpenAsync(Page(Host(chart, new HtmlWidthSetOptions(), "order")), 700, 400);
        Assert.Equal(new[] { "down", "up" }, await session.Page.EvaluateAsync<string[]>("()=>Array.from(document.querySelectorAll('#order [data-cfx-category][data-cfx-state]'),node=>node.dataset.cfxState)"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task GridLinesStayInsideThePlotForValuesOnBothSidesOfZero() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var ticks = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart');
              ChartForgeXRenderer.create(host, { type: 'line', label: 'Signed', categories: ['a', 'b'].map(id => ({ id, label: id })), series: [{ id: 's', name: 'S', values: [-3, 5] }] });
              const lines = Array.from(host.querySelectorAll('line')).filter(line => line.getAttribute('y1') === line.getAttribute('y2')).map(line => Number(line.getAttribute('y1')));
              return [Math.min(...lines) >= 67, Math.max(...lines) <= 302.5, lines.length === 6].map(String);
            }
            """);
        Assert.Equal(new[] { "true", "true", "true" }, ticks);
    }

    [BrowserFact]
    public async Task PeriodsThatStartTogetherKeepTheirOwnFocus() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 900, 500);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              const period = (to, href) => ({ from: 0, to, state: 'up', href });
              ChartForgeXRenderer.create(document.getElementById('chart'), { type: 'timeline', label: 'Links', states: [{ id: 'up', label: 'Up', color: '#2f9e44' }],
                lanes: [{ id: 'a', name: 'A', periods: [period(3600000, '#first'), period(7200000, '#second')] }] });
              document.querySelector("a[href='#second']").focus();
              document.getElementById('chart').style.width = '500px';
            }
            """);
        await page.WaitForFunctionAsync("()=>document.querySelector('#chart svg').getAttribute('viewBox').startsWith('0 0 500 ')");
        Assert.Equal("#second", await page.EvaluateAsync<string>("()=>document.activeElement.getAttribute('href')"));
    }

    [BrowserFact]
    public async Task ReplacedChartsDropSelectionsAndTabStopsThatNoLongerApply() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart');
              const line = (count, value) => ({ type: 'line', label: 'Swap', categories: Array.from({ length: count }, (_, index) => ({ id: String(index), label: 'C' + index })), series: [{ id: '0', name: 'A', values: Array(count).fill(value) }] });
              const dense = ChartForgeXRenderer.create(host, line(2000, 1), { onSelect() {} }), stops = () => host.querySelectorAll("[tabindex='0']").length;
              dense.update(line(2000, null));
              const empty = stops();
              dense.update(line(2000, 2));
              const restored = stops();
              const small = ChartForgeXRenderer.create(host, line(3, 1), { onSelect() {} });
              host.querySelector("[data-cfx-category='0']").dispatchEvent(new MouseEvent('click', { bubbles: true }));
              const before = small.selection() !== null;
              small.update({ type: 'heatmap', label: 'Swap', columns: ['a'], states: [{ id: 'up', label: 'Up', color: '#2f9e44' }], rows: [{ id: '0', name: 'A', cells: [0], links: ['#a'] }] });
              return [empty, restored, before, small.selection()].map(String);
            }
            """);
        Assert.Equal(new[] { "1", "1", "true", "null" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HiddenLaneLabelsHideTheGroupHeadersToo() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => [true, false].map(laneLabels => {
              const host = document.getElementById('chart');
              ChartForgeXRenderer.create(host, { type: 'timeline', label: 'Health', laneLabels, states: [{ id: 'up', label: 'Up', color: '#2f9e44' }],
                lanes: [{ id: 'a', name: 'DC1', headers: [{ label: 'Europe', level: 0 }], periods: [{ from: 0, to: 3600000, state: 'up' }] }] });
              const texts = Array.from(host.querySelectorAll('svg text'), node => node.textContent);
              return texts.some(text => text.includes('Europe')) + ' ' + texts.some(text => text.includes('DC1'));
            })
            """);
        Assert.Equal(new[] { "true true", "false false" }, state);
        AssertNoConsoleErrors(session);
    }
}
