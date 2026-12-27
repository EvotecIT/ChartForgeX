using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Long lines and scatters: the drawing holds what its width can show, and everything a reader or host asks for comes from the full data.</summary>
public sealed class DataRendererScaleBrowserTests {
    // A line of `size` one-minute periods whose value is its index modulo 5, with one spike and one gap wide enough to see.
    private const string LongLine = """
        ([size, spike, gap, settings]) => {
          const start = Date.UTC(2026, 0, 1);
          window.period = index => ({ id: 'p' + index, label: 'P' + index, instant: start + index * 60000 });
          window.selected = [];
          const values = Array.from({ length: size }, (_, index) => index >= gap && index < gap + size / 50 ? null : index % 5);
          values[spike] = 987.125;
          window.chart = ChartForgeXRenderer.create(document.getElementById('chart'), { type: 'line', label: 'Requests',
            categories: Array.from({ length: size }, (_, index) => period(index)), series: [{ id: 'a', name: 'A', values }] },
            { range: true, ...(settings === 'select' && { onSelect: mark => selected.push(mark) }) });
          // The highest vertex of the line and where the drawing puts a value of the plot.
          window.peak = () => document.querySelector('#chart path[stroke-width="2"], #chart path[stroke-linejoin]').getAttribute('d').split(/[ML]/).filter(Boolean)
            .map(point => point.split(' ').map(Number)).reduce((best, point) => point[1] < best[1] ? point : best);
          window.client = ([x, y]) => { const point = new DOMPoint(x, y).matrixTransform(document.querySelector('#chart svg').getScreenCTM()); return [point.x, point.y]; };
        }
        """;

    private static Task Create(IPage page, int size, int spike, int gap, string settings = "") => page.EvaluateAsync(LongLine, new object[] { size, spike, gap, settings });

    [BrowserFact]
    public async Task AHundredThousandSamplesKeepTheirSpikeAndGapInASmallDrawing() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await Create(page, 100000, 61803, 20000);
        var state = await page.EvaluateAsync<string>("""
            () => {
              const svg = document.querySelector('#chart svg'), line = svg.querySelector('path[stroke-linejoin]').getAttribute('d'), [x] = peak();
              const plot = { x: 66, width: 640 - 66 - 24 }, at = index => plot.x + index / 99999 * plot.width;
              const runs = line.split('M').filter(Boolean).map(run => run.split('L').map(point => Number(point.split(' ')[0])));
              return [Math.abs(x - at(61803)) < .02, runs.length, Math.abs(runs[0].at(-1) - at(19999)) < .02, Math.abs(runs[1][0] - at(22000)) < .02,
                runs[1].at(-1) === 616, line.length < 100000, svg.getElementsByTagName('*').length < 100].join('|');
            }
            """);
        Assert.Equal("true|2|true|true|true|true|true", state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HoverReadsTheSourceValueBeforeAndAfterZooming() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await Create(page, 100000, 61803, 20000);
        async Task Read(string expected) {
            var at = await page.EvaluateAsync<float[]>("()=>client(peak())");
            await page.Mouse.MoveAsync(5, 5);
            await page.Mouse.MoveAsync(at[0], at[1]);
            Assert.Equal(expected, await page.Locator("[data-cfx-readout] title").TextContentAsync());
        }
        await Read("A, P61803: 987.125");
        // A period of 200 samples draws each of them, from the full data.
        await page.EvaluateAsync("()=>chart.setRange({from:period(61700).instant,to:period(61900).instant})");
        Assert.Equal("true", await page.EvaluateAsync<string>("()=>String(Math.abs(peak()[0]-(66+103/200*550))<.02)"));
        await Read("A, P61803: 987.125");
        // A period that still holds several samples per pixel is sampled again for that period.
        await page.EvaluateAsync("()=>chart.setRange({from:period(50000).instant,to:period(70000).instant})");
        Assert.Equal("true", await page.EvaluateAsync<string>("()=>String(Math.abs(peak()[0]-(66+11803/20000*550))<.02)"));
        await Read("A, P61803: 987.125");
        AssertNoConsoleErrors(session);
    }

    // A pixel holds 180 samples here, so the pointer can't rest on one; the spike drawn under it is the one that is read.
    [BrowserFact]
    public async Task TheHoverReadoutFindsASpikeAmongTheSamplesOfItsPixel() {
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page("<div class=\"chart chartforgex-data\" data-cfx-hover=\"no data\" id=\"chart\"></div>"));
        var page = session.Page;
        await Create(page, 100000, 61803, 20000);
        var peak = await page.EvaluateAsync<float[]>("()=>client(peak()).map(Math.round)");
        await page.Mouse.MoveAsync(peak[0], peak[1]);
        Assert.Equal("987.125", await page.Locator("#cfx-e-tip .cfx-e-tip-value").TextContentAsync());
        await page.Mouse.MoveAsync(5, 5);
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("P0", await page.Locator("#cfx-e-tip .cfx-e-tip-head").TextContentAsync());
        Assert.Equal("100000", await page.Locator(".cfx-h-stop").GetAttributeAsync("aria-valuemax"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SelectionKeysAndAppendsReportSourceValuesPastTenThousand() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await Create(page, 100000, 61803, 20000, "select");
        var peak = await page.EvaluateAsync<float[]>("()=>client(peak())");
        await page.Mouse.ClickAsync(peak[0], peak[1]);
        Assert.Equal("p61803|987.125", await page.EvaluateAsync<string>("()=>selected[0].categoryId+'|'+selected[0].value"));
        await page.Locator("#chart [tabindex='0']").FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("A, P61804: 4", await page.EvaluateAsync<string>("()=>document.activeElement.getAttribute('aria-label')"));
        var state = await page.EvaluateAsync<string>("""
            () => {
              for (let index = 100000; index < 100020; index++) chart.append({ categories: [period(index)], values: { a: [index === 100007 ? 2000 : 1] } });
              const [x, y] = peak(), grown = chart.selection().value;
              for (let index = 100020; index < 100025; index++) chart.append({ categories: [period(index)], values: { a: [1] } }, { maximum: 100020 });
              return [Math.abs(x - (66 + 100007 / 100019 * 550)) < .02, grown, chart.selection().categoryId, document.activeElement.dataset.cfxCategory].join('|');
            }
            """);
        Assert.Equal("true|987.125|p61803|p61804", state);
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("p5", await page.EvaluateAsync<string>("()=>document.activeElement.dataset.cfxCategory"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SampledStackedAreasShareEveryBoundary() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string>("""
            () => {
              const size = 60000, host = document.getElementById('chart');
              ChartForgeXRenderer.create(host, { type: 'stacked-area', label: 'Stack', categories: Array.from({ length: size }, (_, index) => ({ id: String(index), label: 'C' + index })),
                series: [0, 1].map(series => ({ id: 's' + series, name: 'S' + series, values: Array.from({ length: size }, (_, index) => index === 31415 + series * 9000 ? 400 : (index * 7919 + series) % 13) })) });
              const [low, high] = Array.from(host.querySelectorAll('path[fill-opacity]'), path => path.getAttribute('d').slice(1, -1).split('L'));
              const upper = low.slice(0, low.length / 2), base = high.slice(high.length / 2).reverse();
              return [upper.length < 20000, upper.join() === base.join()].join('|');
            }
            """);
        Assert.Equal("true|true", state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task FlatLinesKeepTheirBaselineAndABatchCanTurnAScatterIntoALine() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), ticks = () => Array.from(host.querySelectorAll('text'), node => node.textContent).filter(text => /^-?[\d.]+$/.test(text)).map(Number);
              const line = value => ({ type: 'line', label: 'Flat', categories: ['A', 'B'].map(id => ({ id, label: id })), series: [{ id: 'a', name: 'A', values: [value, value] }] });
              const span = value => { chart.update(line(value)); return [Math.min(...ticks()), Math.max(...ticks())].join(); };
              const chart = ChartForgeXRenderer.create(host, line(1)), flat = [span(0), span(10), span(-10)];
              chart.update({ type: 'scatter', label: 'Points', series: [{ id: 'a', name: 'A', x: [1, 2], values: [3, 4] }] });
              chart.batch(live => { live.update(line(5)); live.append({ categories: [{ id: 'C', label: 'C' }], values: { a: [6] } }); });
              const appended = host.textContent.includes('C'), base = () => Math.min(...Array.from(host.querySelectorAll('svg line'), node => Number(node.getAttribute('y1'))));
              const top = base();
              chart.update({ ...line(5), series: [{ id: 'a', name: 'Load', values: [1, 2] }], showLegend: false });
              chart.append({ categories: [{ id: 'C', label: 'C' }], values: { a: [6] } });
              return [...flat, String(appended), String(Array.from(host.querySelectorAll('svg text')).filter(node => node.textContent.startsWith('Load')).length), String(top - base())];
            }
            """);
        Assert.Equal(new[] { "0,1", "0,10", "-10,0", "true", "0", "22" }, state);
        AssertNoConsoleErrors(session);
    }

    private const string Scatter = """
        ([size, settings]) => {
          let seed = 7;
          const random = () => (seed = seed * 16807 % 2147483647) / 2147483647, host = document.getElementById('chart');
          window.selected = [];
          window.data = { type: 'scatter', label: 'Latency by size', series: [{ id: 'a', name: 'A', x: Array.from({ length: size }, () => 200 + random() * 100), values: Array.from({ length: size }, () => 40 + random() * 10) }] };
          data.series[0].x[size - 1] = 250.25; data.series[0].values[size - 1] = 70.5; // Alone above the crowd.
          if (settings === 'hover') { host.className = 'chartforgex-data'; host.setAttribute('data-cfx-hover', 'no data'); }
          window.chart = ChartForgeXRenderer.create(host, data, settings === 'select' ? { onSelect: mark => selected.push(mark) } : {});
          window.lone = () => { const dots = Array.from(host.querySelectorAll('[data-cfx-dots]')).at(-1).getAttribute('d').split('M').filter(Boolean).map(dot => dot.replace('h0', '').split(' ').map(Number));
            const top = dots.reduce((best, dot) => dot[1] < best[1] ? dot : best), point = new DOMPoint(...top).matrixTransform(host.querySelector('svg').getScreenCTM()); return [point.x, point.y]; };
        }
        """;

    [BrowserFact]
    public async Task ACrowdedScatterDrawsOneShapeWithoutRingsAndReadsExactPoints() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync(Scatter, new object[] { 20000, "" });
        var drawn = await page.EvaluateAsync<string>("""
            () => {
              const svg = document.querySelector('#chart svg'), dots = svg.querySelectorAll('[data-cfx-dots]'), texts = Array.from(svg.querySelectorAll('text'), node => node.textContent);
              return [dots.length, svg.querySelectorAll('[data-cfx-category]').length, svg.getElementsByTagName('*').length < 60, texts.includes('200') && texts.includes('300'), texts.includes('0')].join('|');
            }
            """);
        Assert.Equal("1|0|true|true|false", drawn);
        var lone = await page.EvaluateAsync<float[]>("()=>lone()");
        await page.Mouse.MoveAsync(lone[0] + 6, lone[1] - 4);
        Assert.Equal("A, 250.25: 70.5", await page.Locator("[data-cfx-readout] title").TextContentAsync());
        await page.Mouse.MoveAsync(lone[0], lone[1] - 40);
        Assert.Equal(0, await page.Locator("[data-cfx-readout]").CountAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ScatterPointsAreSelectedReadFromLeftToRightAndUpdated() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync(Scatter, new object[] { 20000, "select" });
        var lone = await page.EvaluateAsync<float[]>("()=>lone()");
        await page.Mouse.ClickAsync(lone[0] + 5, lone[1]);
        Assert.Equal("a|19999|250.25|70.5", await page.EvaluateAsync<string>("()=>{const {seriesId,categoryId,x,value}=selected[0];return [seriesId,categoryId,x,value].join('|');}"));
        await page.Locator("#chart [tabindex='0']").FocusAsync();
        var order = await page.EvaluateAsync<string>("()=>{const x=data.series[0].x,sorted=x.map((_,at)=>at).sort((a,b)=>x[a]-x[b]);window.sorted=sorted;return String(sorted[sorted.indexOf(19999)+1]);}");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal(order, await page.EvaluateAsync<string>("()=>document.activeElement.dataset.cfxCategory"));
        await page.Keyboard.PressAsync("Home");
        Assert.True(await page.EvaluateAsync<bool>("()=>document.activeElement.dataset.cfxCategory===String(sorted[0])"));
        var state = await page.EvaluateAsync<string>("""
            () => {
              const values = data.series[0].values.slice(); values[19999] = 71.25;
              chart.replaceSeries({ ...data.series[0], values });
              let refused = false;
              try { chart.append({ categories: [], values: {} }); } catch (error) { refused = error instanceof TypeError; }
              return [chart.selection().x, chart.selection().value, refused].join('|');
            }
            """);
        Assert.Equal("250.25|71.25|true", state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AFewScatterPointsHaveMarksRingsAndTheirOwnNames() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart');
              const scatter = extra => ({ type: 'scatter', label: 'Servers', series: [{ id: 'eu', name: 'Europe', x: [30, 10, 20], values: [5, 7, null], ids: ['web3', 'web1', 'web2'], labels: ['Web 3', 'Web 1', 'Web 2'], ...extra }] });
              const chart = ChartForgeXRenderer.create(host, scatter(), { onSelect() {} });
              const marks = Array.from(host.querySelectorAll('[data-cfx-category]'), node => node.dataset.cfxCategory + '=' + node.getAttribute('aria-label'));
              const ring = host.querySelector('[data-cfx-ink]').getAttribute('stroke-width'), kept = host.querySelector('svg');
              const refused = [{ x: [1, 2] }, { x: [1, 2, null] }, { x: [1, 2, Infinity] }, { ids: ['a', 'a', 'b'] }, { labels: ['a'] }].every(extra => {
                try { chart.update(scatter(extra)); return false; } catch (error) { return error instanceof TypeError && host.querySelector('svg') === kept; }
              });
              const empty = ChartForgeXRenderer.create(host, scatter({ x: [], values: [], ids: null, labels: null }));
              return [marks.join(';'), ring, String(refused), String(/NaN|Infinity/.test(host.innerHTML))];
            }
            """);
        Assert.Equal(new[] { "web1=Europe, Web 1: 7;web3=Europe, Web 3: 5", "2", "true", "false" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheHoverReadoutNamesOneScatterPointForPointerAndKeyboard() {
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page("<div class=\"chart\" id=\"chart\"></div>"));
        var page = session.Page;
        await page.EvaluateAsync(Scatter, new object[] { 20000, "hover" });
        var lone = await page.EvaluateAsync<float[]>("()=>lone()");
        await page.Mouse.MoveAsync(lone[0] + 3, lone[1]);
        Assert.Equal("250.25|70.5", await page.EvaluateAsync<string>("()=>{const tip=document.getElementById('cfx-e-tip');return tip.textContent.includes('250.25')&&tip.querySelectorAll('.cfx-e-tip-value').length===1?'250.25|'+tip.querySelector('.cfx-e-tip-value').textContent:tip.textContent;}"));
        Assert.Equal(1, await page.Locator("#chart circle.cfx-h-line").CountAsync());
        await page.Mouse.MoveAsync(5, 5);
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.True(await page.EvaluateAsync<bool>("()=>{const {x,values}=data.series[0],at=x.indexOf(Math.min(...x));return document.activeElement.getAttribute('aria-valuenow')==='1'&&document.activeElement.dataset.cfxX===JSON.stringify(['a',String(at)]);}"));
        AssertNoConsoleErrors(session);
    }
}
