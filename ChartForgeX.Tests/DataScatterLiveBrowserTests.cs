using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Points appended to a scatter in the browser: which leave the window, and what stays with the ones that remain.</summary>
public sealed class DataScatterLiveBrowserTests {
    [BrowserFact]
    public async Task ASelectedPointKeepsItsNameUntilItLeavesTheWindow() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              window.chart = ChartForgeXRenderer.create(document.getElementById('chart'), { type: 'scatter', label: 'Points',
                series: [{ id: 'a', name: 'A', x: [9, 2, 7, 4], values: [1, 2, 3, 4], texts: ['one', 'two', 'three', 'four'] }] }, { onSelect() {}, live: { maximum: 4 } });
              window.names = () => Array.from(document.querySelectorAll('#chart [data-cfx-category]'), node => node.dataset.cfxCategory).sort().join();
              window.add = (...x) => chart.append({ points: { a: { x, values: x.map(() => 5) } } });
              window.chosen = () => { const item = chart.selection(); return item ? [item.categoryId, item.x, item.value].join() : 'none'; };
            }
            """);
        await page.Locator("#chart [data-cfx-category='2']").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.EvaluateAsync("() => { add(6); add(1); }");
        Assert.Equal("2,3,4,5|2,7,3|2", await page.EvaluateAsync<string>("() => [names(), chosen(), document.activeElement.dataset.cfxCategory].join('|')"));
        // Another series added in between keeps the names too.
        await page.EvaluateAsync("() => { chart.replaceSeries({ id: 'b', name: 'B', x: [3], values: [3] }); add(8); }");
        Assert.Equal("none", await page.EvaluateAsync<string>("() => chosen()"));
        Assert.Equal("0,3,4,5,6", await page.EvaluateAsync<string>("() => names()"));
        Assert.Equal("a", await page.EvaluateAsync<string>("() => document.activeElement.dataset.cfxSeries"));
        Assert.Equal("A, 4: four", await page.EvaluateAsync<string>("() => document.querySelector(\"#chart [data-cfx-series='a'][data-cfx-category='3']\").getAttribute('aria-label')"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AReplacedPointDoesNotPassItsNameToAnother() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var states = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), fresh = { id: 'a', name: 'A', x: [10, 20, 30, 40], values: [6, 7, 8, 9] };
              const names = () => Array.from(host.querySelectorAll('[data-cfx-category]'), node => node.dataset.cfxCategory).join();
              const replaced = (moves, change) => {
                const chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', series: [{ ...fresh, x: [1, 2, 3, 4] }] }, { onSelect() {}, live: { maximum: 4 } });
                if (moves) chart.append({ points: { a: { x: [5], values: [5] } } });
                host.querySelector("[data-cfx-category='2']").dispatchEvent(new MouseEvent('click', { bubbles: true }));
                const before = chart.selection()?.x;
                change(chart);
                return [before, chart.selection()?.x ?? 'none', names()].join('|');
              };
              const single = chart => chart.replaceSeries(fresh), whole = chart => chart.update({ type: 'scatter', label: 'Points', series: [fresh] });
              const batched = chart => chart.batch(() => { chart.append({ points: { a: { x: [6, 7, 8], values: [1, 1, 1] } } }); chart.replaceSeries(fresh); });
              const removed = chart => chart.batch(() => { chart.update({ type: 'scatter', label: 'Points', series: [{ id: 'b', name: 'B', x: [1], values: [1] }] }); chart.replaceSeries(fresh); });
              return [replaced(true, single), replaced(true, whole), replaced(true, batched), replaced(true, removed).replace(/\|0,/, '|'), replaced(false, single)];
            }
            """);
        // Before a window moves, a point without an id is named by its place.
        Assert.Equal(new[] { "3|none|5,6,7,8", "3|none|5,6,7,8", "3|none|8,9,10,11", "3|none|5,6,7,8", "3|30|0,1,2,3" }, states);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task OverTimeTheEarliestPointsLeaveEvenWhenTheyCameLate() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), start = Date.UTC(2030, 0, 1), at = seconds => start + seconds * 1000;
              const left = () => Array.from(host.querySelectorAll('[data-cfx-category]'), node => node.dataset.cfxSeries + node.dataset.cfxCategory).sort().join();
              const point = (id, seconds) => ({ ids: [id], x: [at(seconds)], values: [1] });
              const create = () => ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', clock: {}, series: [
                { id: 'a', name: 'A', ids: ['10', '20', '30'], x: [at(10), at(20), at(30)], values: [1, 2, 3] }, { id: 'b', name: 'B', ids: ['12'], x: [at(12)], values: [1] }] });
              const states = [];
              let chart = create();
              chart.append({ points: { a: point('15', 15) } }, { maximum: 3 });
              states.push(left());
              chart.append({ points: { a: point('5', 5) } }, { maximum: 3 });
              states.push(left());
              // The newest point of any series sets the span.
              chart.append({ points: { a: point('45', 45) } }, { span: 20000 });
              states.push(left());
              chart.append({ points: { b: { x: [at(46)], values: [1] } } });
              states.push(left());
              // What is refused leaves the chart as it was.
              const refused = change => { try { chart.append(...change); return 'taken'; } catch (error) { return error.constructor.name; } };
              states.push([[{ points: { c: point('1', 50) } }], [{ categories: [], values: {} }], [{ points: { a: point('45', 50) } }], [{ points: { a: { x: [at(50)], values: [1] } } }],
                [{ points: { a: { ids: ['x'], x: [null], values: [1] } } }], [{ points: { a: { ids: ['x'], x: [9e15], values: [1] } } }], [{ points: { a: null } }]].map(refused).join());
              states.push(left());
              // The axis follows the points instead of ending on the next round step.
              const box = node => node.getBoundingClientRect(), dots = Array.from(host.querySelectorAll('[data-cfx-category] [data-cfx-ink], [data-cfx-category][data-cfx-ink]')), grid = Array.from(host.querySelectorAll('svg line')).map(box).sort((a, b) => b.width - a.width)[0];
              const right = Math.max(...dots.map(dot => box(dot).right));
              states.push(String(dots.length > 0 && grid.right - right < grid.width * .04 && right < grid.right + 1));
              chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', series: [{ id: 'a', name: 'A', x: [1], values: [1] }] });
              states.push(refused([{ points: { a: { x: [2], values: [2] } } }, { span: 5 }]));
              return states;
            }
            """);
        Assert.Equal(new[] { "a15,a20,a30,b12", "a15,a20,a30,b12", "a30,a45", "a30,a45,b1", "TypeError,TypeError,TypeError,TypeError,TypeError,TypeError,TypeError", "a30,a45,b1", "true", "TypeError" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AnEmptyOrOversizedAppendAndASingleInstantAreHandled() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var states = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), states = [];
              const names = () => Array.from(host.querySelectorAll('[data-cfx-category]'), node => node.dataset.cfxCategory).join();
              let chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', series: [{ id: 'a', name: 'A', x: [1, 2], values: [1, 2] }] });
              chart.append({ points: { a: { x: [], values: [], ids: [] } } }, { maximum: 1 });
              states.push(names());
              // Too many points are refused before they are read, even when the window would keep only a few.
              let read = 0;
              const many = new Proxy(new Array(250001).fill(1), { get(list, key) { if (/^\d+$/.test(String(key))) read++; return Reflect.get(list, key); } });
              try { chart.append({ points: { a: { x: many, values: many } } }, { maximum: 5 }); states.push('taken'); } catch (error) { states.push(error.constructor.name + read); }
              states.push(names());
              const instant = Date.UTC(2030, 0, 1, 12);
              chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', clock: {}, series: [{ id: 'a', name: 'A', x: [instant], values: [1] }] });
              // Half a minute on each side of the point; at the last instant there is, the whole minute lies before it.
              const minute = at => {
                const line = Array.from(host.querySelectorAll('svg line'), node => node.getBoundingClientRect()).sort((a, b) => b.width - a.width)[0], dot = host.querySelector('[data-cfx-category]').getBoundingClientRect();
                const ticks = Array.from(host.querySelectorAll('svg text')).filter(node => /:\d\d:\d\d/.test(node.textContent)).map(node => {
                  const box = node.getBoundingClientRect(), [hours, minutes, seconds] = node.textContent.match(/(\d+):(\d\d):(\d\d)/).slice(1).map(Number);
                  return [box.left + box.width / 2, (hours * 60 + minutes) * 60 + seconds];
                }).sort((a, b) => a[0] - b[0]);
                const [first, last] = [ticks[0], ticks[ticks.length - 1]];
                const seconds = (last[1] - first[1]) / (last[0] - first[0]) * line.width;
                return [ticks.length > 1 && Math.abs(seconds - 60) < 3, Math.abs(dot.left + dot.width / 2 - line.left - line.width * at) < 2, host.textContent.includes('NaN')].join();
              };
              states.push(minute(.5));
              ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', clock: {}, series: [{ id: 'a', name: 'A', x: [8.64e15], values: [1] }] });
              states.push(minute(1));
              // An append that changes no point leaves the axes and captions the chart was written with.
              chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Points', xDomain: [0, 5], valueDomain: [0, 25], series: [{ id: 'a', name: 'A', x: [2, 3], values: [10, 20], ids: ['p', 'q'] }] });
              const written = host.innerHTML;
              chart.append({ points: {} }).append({ points: { a: { x: [], values: [], ids: [] } } }, { maximum: 2 });
              states.push(String(host.innerHTML === written));
              // A new point can't take the id of one that leaves with the same append.
              try { chart.append({ points: { a: { x: [9], values: [9], ids: ['p'] } } }, { maximum: 1 }); states.push('taken'); } catch (error) { states.push(error.constructor.name); }
              states.push(names());
              // Nor with the same batch, which is then left out as a whole. Once the point has left the drawing its id is free.
              const add = id => chart.append({ points: { a: { x: [4], values: [9], ids: [id] } } }, { maximum: 2 });
              try { chart.batch(() => { add('r'); add('p'); }); states.push('taken'); } catch (error) { states.push(error.constructor.name); }
              states.push(names());
              add('r'); add('p');
              states.push(names());
              return states;
            }
            """);
        Assert.Equal(new[] { "1", "RangeError0", "1", "true,true,false", "true,true,false", "true", "TypeError", "p,q", "TypeError", "p,q", "r,p" }, states);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ANativeScatterTakesPointsWithTheWindowItWasWrittenWith() {
        if (!Enabled) return;
        var data = Chart.Create().Title("Latency").Size(640, 380).AddScatter("Load", new[] { new ChartPoint(1, 10), new ChartPoint(2, 20), new ChartPoint(3, 30) });
        data.Options.ValueUnit = "ms";
        data.Options.YAxis.Min = 0;
        var options = new HtmlWidthSetOptions { Hover = true, RangeNavigation = true, LiveMaximumPoints = 3 };
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(data, options, "chart"), 700), 760, 700);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.chart = ChartForgeXRenderer.get(document.querySelector('#chart .chartforgex-data')); window.id = document.querySelector('#chart [data-cfx-series]').dataset.cfxSeries; }");
        const string Tip = "() => document.getElementById('cfx-e-tip').innerText.split('\\n').filter(Boolean).join('|')";
        await page.Locator("#chart .cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("ArrowLeft");
        var before = await page.EvaluateAsync<string>(Tip);
        Assert.Contains("20", before, StringComparison.Ordinal);
        // The readout stays on its point, with the text it was written with, and the new point brings its own.
        await page.EvaluateAsync("() => { chart.append({ points: { [id]: { x: [90], values: [40], labels: ['Ninety'], texts: ['40 ms'] } } }); }");
        Assert.Equal(before, await page.EvaluateAsync<string>(Tip));
        await page.Keyboard.PressAsync("End");
        Assert.Equal("Ninety|Load|40 ms", await page.EvaluateAsync<string>(Tip));
        Assert.Equal("3", await page.Locator("#chart .cfx-h-stop").GetAttributeAsync("aria-valuemax"));
        // A window of missing readings keeps the reader's place and says so, until readings come back.
        const string Stop = "() => { const stop = document.querySelector('#chart .cfx-h-stop'); return [document.activeElement === stop, stop?.ariaValueMax, stop?.ariaValueText].join('|'); }";
        await page.EvaluateAsync("() => { window.stop = document.activeElement; chart.append({ points: { [id]: { x: [91, 92, 93], values: [null, null, null] } } }); }");
        Assert.Equal("true|0|No data", await page.EvaluateAsync<string>(Stop));
        foreach (var key in new[] { "ArrowLeft", "+", "0" }) await page.Keyboard.PressAsync(key);
        await page.EvaluateAsync("() => { chart.append({ points: { [id]: { x: [94, 95], values: [50, 60] } } }); }");
        Assert.Equal("true|2|95, Load 60", await page.EvaluateAsync<string>(Stop));
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("true|2|94, Load 50", await page.EvaluateAsync<string>(Stop));
        Assert.True(await page.EvaluateAsync<bool>("() => window.stop === document.activeElement"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ALongFeedStaysAtTheSizeOfItsWindow() {
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string>("""
            () => {
              const host = document.getElementById('chart'), value = at => Math.sin(at) * 50;
              const points = (from, count) => ({ x: Array.from({ length: count }, (_, at) => from + at), values: Array.from({ length: count }, (_, at) => value(from + at)) });
              const chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Feed', series: [{ id: 'a', name: 'A', ...points(0, 5000) }] }, { onSelect() {}, live: { maximum: 5000 } });
              const nodes = () => host.getElementsByTagName('*').length, before = nodes();
              for (let step = 0; step < 100; step++) chart.append({ points: { a: points(5000 + step * 50, 50) } });
              const whole = ChartForgeXRenderer.create(Object.assign(document.body.appendChild(document.createElement('div')), { style: 'width:640px' }), { type: 'scatter', label: 'Feed', series: [{ id: 'a', name: 'A', ...points(5000, 5000) }] });
              const inked = scope => Array.from(scope.querySelectorAll('svg path'), node => node.getAttribute('d')).join();
              return [Math.abs(nodes() - before) < 12, inked(host).length > 1000 && inked(host) === inked(document.body.lastElementChild)].join();
            }
            """);
        Assert.Equal("true,true", state);
        AssertNoConsoleErrors(session);
    }
}
