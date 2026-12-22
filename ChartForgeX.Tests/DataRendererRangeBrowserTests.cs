using ChartForgeX.Core;
using ChartForgeX.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Zooming a browser chart into a period by drag and keyboard, returning to all of it, and keeping linked charts on one period.</summary>
public sealed class DataRendererRangeBrowserTests {
    private static HtmlWidthSetOptions Linked => new() { RangeNavigation = true, RangeGroup = "servers" };

    private const string Setup = """
        () => {
          window.chartOf = id => ChartForgeXRenderer.get(document.querySelector('#' + id + ' .chartforgex-data'));
          window.events = [];
          document.addEventListener('cfxrange', event => events.push(event.target.closest('.chart').id + (event.detail.linked ? ':linked' : '')));
          window.ranges = () => ['load', 'health', 'alone'].map(id => JSON.stringify(chartOf(id).range()));
        }
        """;

    private static Task<string[]> RangesAsync(IPage page) => page.EvaluateAsync<string[]>("()=>ranges()");

    private static async Task DragAsync(IPage page, string id, double from, double to) {
        var box = await page.Locator(id + " svg").BoundingBoxAsync() ?? throw new InvalidOperationException("No chart.");
        await page.Mouse.MoveAsync(box.X + (float)(box.Width * from), box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + (float)(box.Width * to), box.Y + box.Height / 2, new MouseMoveOptions { Steps = 4 });
    }

    private static string Body() => DataRendererLiveBrowserTests.Host(ChartDataFixtures.Lines(2, 400), Linked, "load")
        + DataRendererLiveBrowserTests.Host(ChartDataFormLayoutTests.Health(), Linked, "health")
        + DataRendererLiveBrowserTests.Host(ChartDataFixtures.Lines(1, 400), new HtmlWidthSetOptions { RangeNavigation = true }, "alone");

    [BrowserTheory]
    [InlineData(640)]
    [InlineData(360)]
    public async Task ADragZoomsEveryLinkedChartAndResetReturnsThemAll(int width) {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(Body(), width), width + 60, 1300);
        var page = session.Page;
        await page.EvaluateAsync(Setup);
        Assert.Equal(new[] { "null", "null", "null" }, await RangesAsync(page));
        await DragAsync(page, "#load", .4, .7);
        Assert.Equal(1, await page.Locator("#load [data-cfx-range-band]").CountAsync());
        await page.Mouse.UpAsync();
        var ranges = await RangesAsync(page);
        Assert.NotEqual("null", ranges[0]);
        Assert.Equal(ranges[0], ranges[1]);
        Assert.Equal("null", ranges[2]);
        Assert.Equal(new[] { "load", "health:linked" }, (await page.EvaluateAsync<string[]>("()=>events")).OrderByDescending(name => name, StringComparer.Ordinal));
        Assert.Equal(0, await page.Locator("[data-cfx-range-band]").CountAsync());
        // Either chart's control returns both.
        await page.Locator("#health [data-cfx-range-reset]").ClickAsync();
        Assert.Equal(new[] { "null", "null", "null" }, await RangesAsync(page));
        Assert.Equal(0, await page.Locator("[data-cfx-range-reset]").CountAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheKeyboardZoomsMovesAndReturnsAndEscapeCancelsADrag() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(Body()), 700, 1300);
        var page = session.Page;
        await page.EvaluateAsync(Setup);
        await page.Locator("#load svg").FocusAsync();
        await page.Keyboard.PressAsync("+");
        var zoomed = (await RangesAsync(page))[0];
        Assert.NotEqual("null", zoomed);
        await page.Keyboard.PressAsync("Shift+ArrowLeft");
        var moved = (await RangesAsync(page))[0];
        Assert.NotEqual(zoomed, moved);
        Assert.Equal(moved, (await RangesAsync(page))[1]);
        await page.Keyboard.PressAsync("0");
        Assert.Equal("null", (await RangesAsync(page))[0]);
        await DragAsync(page, "#load", .4, .6);
        await page.Keyboard.PressAsync("Escape");
        await page.Mouse.UpAsync();
        Assert.Equal("null", (await RangesAsync(page))[0]);
        AssertNoConsoleErrors(session);
    }

    // Results that arrive while a reader looks at an earlier period leave that period, and a drag in progress, alone.
    [BrowserFact]
    public async Task LiveResultsKeepThePeriodAndTheDragInProgress() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(Body()), 700, 1300);
        var page = session.Page;
        await page.EvaluateAsync(Setup);
        await page.EvaluateAsync("()=>{window.add=index=>chartOf('load').append({categories:[{id:'n'+index,label:'N'+index,instant:new Date(Date.UTC(2030,0,1,0,index)).toISOString()}],values:{}});}");
        await DragAsync(page, "#load", .4, .6);
        await page.EvaluateAsync("()=>add(0)");
        await page.Mouse.UpAsync();
        var range = (await RangesAsync(page))[0];
        Assert.NotEqual("null", range);
        await page.EvaluateAsync("()=>{add(1);add(2);}");
        Assert.Equal(range, (await RangesAsync(page))[0]);
        Assert.Equal("TypeError", await page.EvaluateAsync<string>("()=>{const host=document.body.appendChild(document.createElement('div'));"
            + "const plain=ChartForgeXRenderer.create(host,{type:'line',label:'Plain',categories:[{id:'a',label:'A'}],series:[{id:'s',name:'S',values:[1]}]});"
            + "try{plain.setRange({from:0,to:1});return 'accepted';}catch(error){return error.name;}}"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ATimelineDrawsItsGroupsPeriodsAndLinksFromData() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(Body()), 700, 1300);
        var page = session.Page;
        var texts = await page.Locator("#health svg text").AllTextContentsAsync();
        foreach (var text in new[] { "Service health", "Europe", "Domain controllers", "DC1", "Mail", "91.7%", "Uptime" }) Assert.Contains(texts, value => value.Contains(text, StringComparison.Ordinal));
        Assert.Equal(4, await page.Locator("#health svg [data-cfx-category]").CountAsync());
        Assert.Contains("Power <lost>", string.Join("|", await page.Locator("#health svg title").AllTextContentsAsync()), StringComparison.Ordinal);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task LimitsStayOnTheirValueWhenLiveDataMovesTheScale() {
        if (!Enabled) return;
        var chart = Chart.Create().Title("Queue").XLabels("A", "B", "C").AddLine("Mail", ChartPoints.FromValues(10, 20, 30)).AddHorizontalLine(40, "Limit");
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(chart, new HtmlWidthSetOptions(), "queue")), 700, 600);
        var page = session.Page;
        Assert.Contains("Limit", await page.Locator("#queue svg").TextContentAsync(), StringComparison.Ordinal);
        await page.EvaluateAsync("()=>{const chart=ChartForgeXRenderer.get(document.querySelector('#queue .chartforgex-data'));const id=document.querySelector('#queue [data-cfx-series]').dataset.cfxSeries;"
            + "chart.append({categories:[{id:'d',label:'D'}],values:{[id]:[4000]}});}");
        Assert.Contains("Limit", await page.Locator("#queue svg").TextContentAsync(), StringComparison.Ordinal);
        AssertNoConsoleErrors(session);
    }

    // Period lanes end after their last category, zooming in never widens, and a handler that adjusts the range has the last word.
    [BrowserFact]
    public async Task RangesCoverTheLastPeriodNeverWidenAndStayTogether() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page + "<div id=\"peer\"></div><div id=\"plain\"></div>", 700, 1200);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const hour = 3600000, at = index => new Date(index * hour).toISOString(), categories = count => Array.from({ length: count }, (_, index) => ({ id: 'c' + index, label: 'C' + index, instant: at(index) }));
              const host = id => document.getElementById(id), length = chart => (Date.parse(chart.range().to) - Date.parse(chart.range().from)) / hour;
              const press = (id, key) => host(id).querySelector('svg').dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
              const lanes = ChartForgeXRenderer.create(host('chart'), { type: 'state-timeline', label: 'Health', states: [{ id: 'u', label: 'Up' }, { id: 'd', label: 'Down' }], categories: categories(4),
                series: [{ id: 'a', name: 'A', values: [0, 1, 0, 1] }] }, { range: true });
              lanes.setRange({ from: 3 * hour, to: 4 * hour });
              const last = Number(host('chart').querySelector("[data-cfx-category='c3'] rect").getAttribute('width')) > 100;
              const line = (id, options, type = 'line') => ChartForgeXRenderer.create(host(id), { type, label: id, categories: categories(100), series: [{ id: 'a', name: 'A', values: Array(100).fill(1) }] }, options);
              const chart = line('chart', { range: { group: 'g', onChange: next => { if (next && Date.parse(next.to) > 50 * hour) chart.setRange({ from: 10 * hour, to: 50 * hour }); } } });
              const peer = line('peer', { range: { group: 'g' } }), plain = line('plain', { range: { group: 'g' } }, 'column');
              chart.setRange({ from: 10 * hour, to: 11 * hour }); press('chart', '+');
              const narrow = length(chart);
              chart.setRange({ from: 10 * hour, to: 90 * hour });
              const together = [length(chart), length(peer), plain.range()].join();
              let refused = '';
              try { chart.setRange({ from: 0, to: 1e20 }); } catch (error) { refused = error.name; }
              return [String(last), String(narrow), together, refused, String(length(chart))];
            }
            """);
        Assert.Equal(new[] { "true", "1", "40,40,", "TypeError", "40" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ABatchValidatesAgainstTheStagedTypeAndDenseChartsTakeNewTextColours() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 700, 600);
        await session.Page.EvaluateAsync(DataRendererStreamingBrowserTests.Window, 2000);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const donut = { type: 'donut', label: 'Share', categories: [{ id: 'x', label: 'X' }, { id: 'y', label: 'Y' }], series: [{ id: 's', name: 'S', values: [1, 2] }] };
              let refused = 'accepted';
              try { chart.batch(live => { live.update(donut); live.replaceSeries({ id: 's', name: 'S', values: [-1, 2] }); }); } catch (error) { refused = 'refused'; }
              const start = Date.UTC(2026, 0, 1), dense = text => ({ type: 'line', label: 'Dense', paint: { text }, categories: Array.from({ length: 2000 }, (_, index) => ({ id: 't' + index, label: 'T' + index, instant: new Date(start + index * 1000).toISOString() })),
                series: [{ id: 'a', name: 'A', values: Array(2000).fill(1) }] });
              chart.update(dense('#111111')); chart.update(dense('#ffffff'));
              return [refused, document.querySelector('#chart svg').getAttribute('color')];
            }
            """);
        Assert.Equal(new[] { "refused", "#ffffff" }, state);
    }

    [BrowserFact]
    public async Task HandlersOfLinkedChartsSeeTheWholeGroupOnTheNewPeriod() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page + "<div id=\"second\"></div><div id=\"third\"></div>", 700, 1200);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const hour = 3600000, seen = [], charts = [], read = () => charts.map(chart => chart.range() ? Date.parse(chart.range().to) / hour : 0).join();
              document.addEventListener('cfxrange', event => seen.push('event ' + event.detail.linked + ' ' + read()));
              for (const id of ['chart', 'second', 'third']) charts.push(ChartForgeXRenderer.create(document.getElementById(id), { type: 'line', label: id,
                categories: Array.from({ length: 100 }, (_, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(index * hour).toISOString() })),
                series: [{ id: 'a', name: 'A', values: Array(100).fill(1) }] }, { range: { group: 'g', onChange: () => seen.push('change ' + read()) } }));
              charts[0].setRange({ from: 10 * hour, to: 20 * hour });
              return seen;
            }
            """);
        Assert.Equal(new[] { "change 20,20,20", "event false 20,20,20", "change 20,20,20", "event true 20,20,20", "change 20,20,20", "event true 20,20,20" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ALongResetLabelFitsAndAFailingHandlerDoesNotStopTheGroup() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page + "<div id=\"second\" style=\"width:320px\"></div>", 700, 1000);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const hour = 3600000, label = 'Reset the date range to the full reporting period', heard = [];
              const line = (id, onChange) => ChartForgeXRenderer.create(document.getElementById(id), { type: 'line', label: id,
                categories: Array.from({ length: 100 }, (_, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(index * hour).toISOString() })),
                series: [{ id: 'a', name: 'A', values: Array(100).fill(1) }] }, { range: { group: 'g', label, onChange } });
              const chart = line('chart', () => { throw new Error('handler'); }), second = line('second', () => heard.push('second'));
              let failure = '';
              try { chart.setRange({ from: hour, to: 9 * hour }); } catch (error) { failure = error.message; }
              const reset = document.querySelector('#second [data-cfx-range-reset]'), box = reset.querySelector('rect').getBBox(), text = reset.querySelector('text').getBBox();
              return [failure, heard.join(), String(second.range().to === chart.range().to), String(text.x >= box.x && text.x + text.width <= box.x + box.width), String(reset.getAttribute('aria-label') === label)];
            }
            """);
        Assert.Equal(new[] { "handler", "second", "true", "true", "true" }, state);
    }

    [BrowserFact]
    public async Task ADragEndsQuietlyWhenTheChartLosesItsTimeAndClockChangesLabelRealTimes() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 700, 600);
        var page = session.Page;
        // Warsaw clocks go from 02:00 to 03:00 at 01:00 UTC on 29 March 2026.
        var labels = await page.EvaluateAsync<string[]>("""
            () => {
              const change = Date.UTC(2026, 2, 29, 1), hour = 3600000;
              window.chart = ChartForgeXRenderer.create(document.getElementById('chart'), { type: 'line', label: 'Night', clock: { offsets: [[0, 60], [change, 120]] },
                categories: Array.from({ length: 6 }, (_, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(change + (index - 2) * hour).toISOString() })),
                series: [{ id: 'a', name: 'A', values: [1, 2, 3, 4, 5, 6] }] }, { range: true });
              return Array.from(document.querySelectorAll('#chart text'), node => node.textContent).filter(text => /\d\d:\d\d$/.test(text));
            }
            """);
        Assert.Contains("03:00", labels);
        Assert.DoesNotContain(labels, label => label.EndsWith("02:00", StringComparison.Ordinal));
        var box = await page.Locator("#chart svg").BoundingBoxAsync();
        await page.Mouse.MoveAsync(box!.X + 200, box.Y + 200);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + 300, box.Y + 200, new() { Steps = 4 });
        await page.EvaluateAsync("()=>chart.update({type:'line',label:'Plain',categories:[{id:'a',label:'A'},{id:'b',label:'B'}],series:[{id:'a',name:'A',values:[1,2]}]})");
        await page.Mouse.MoveAsync(box.X + 350, box.Y + 200, new() { Steps = 2 });
        await page.Mouse.UpAsync();
        Assert.Equal(0, await page.EvaluateAsync<int>("()=>document.querySelectorAll('[data-cfx-range-band]').length"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ShortRangesResetsAndClockGapsBehaveAtTheirEdges() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 700, 600);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), change = Date.UTC(2026, 2, 29, 1), minute = 60000;
              const line = (instants, options = {}) => ({ type: 'line', label: 'Edge', categories: instants.map((at, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(at).toISOString() })),
                series: [{ id: 'a', name: 'A', values: instants.map(() => 1) }], ...options });
              const press = key => host.querySelector('svg').dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
              const chart = ChartForgeXRenderer.create(host, line([0, 1, 2, 3]), { range: true });
              chart.setRange({ from: .25, to: .75 });
              const range = chart.range();
              chart.setRange(range);
              const whole = Date.parse(range.to) - Date.parse(range.from);
              chart.setRange({ from: 0, to: 2 });
              chart.update(line([1]));
              const zoomed = chart.range() !== null;
              press('0');
              const back = chart.range() === null;
              chart.update(line(Array.from({ length: 6 }, (_, index) => change + (index - 2) * minute), { clock: { offsets: [[0, 60], [change, 120]] } }));
              return [String(whole), String(zoomed), String(back), Array.from(host.querySelectorAll('text'), node => node.textContent).filter(text => /\d\d:\d\d$/.test(text)).join()];
            }
            """);
        Assert.Equal(new[] { "1", "true", "true", "03-29 01:58,01:59,03:00,03:01,03:02,03:03" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AReleaseOutsideAndTheHoverReaderAreRespected() {
        if (!Enabled) return;
        var options = new HtmlWidthSetOptions { Hover = true, RangeNavigation = true };
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(ChartDataFixtures.Lines(1, 100), options, "reader")), 700, 700);
        var page = session.Page;
        var box = await page.Locator("#reader svg").BoundingBoxAsync();
        float x = box!.X + 250, y = box.Y + 200;
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, box.Y + box.Height + 60);
        await page.Mouse.UpAsync();
        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 120, y, new() { Steps = 4 });
        await page.Mouse.UpAsync();
        const string range = "()=>JSON.stringify(ChartForgeXRenderer.get(document.querySelector('#reader .chartforgex-data')).range())";
        Assert.NotEqual("null", await page.EvaluateAsync<string>(range));
        await page.Locator("#reader .cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("0");
        Assert.Equal("null", await page.EvaluateAsync<string>(range));
        await page.Keyboard.PressAsync("Home");
        var first = await page.Locator("#reader .cfx-h-stop").GetAttributeAsync("data-cfx-x");
        await page.Keyboard.PressAsync("+");
        Assert.NotEqual("null", await page.EvaluateAsync<string>(range));
        Assert.Equal(first, await page.Locator("#reader .cfx-h-stop").GetAttributeAsync("data-cfx-x"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task PanningKeepsTheLengthAndWesternClockChangesLabelRealTimes() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 700, 600);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), hour = 3600000;
              const line = (instants, options = {}) => ({ type: 'line', label: 'Pan', categories: instants.map((at, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(at).toISOString() })),
                series: [{ id: 'a', name: 'A', values: instants.map(() => 1) }], ...options });
              const chart = ChartForgeXRenderer.create(host, line([0, 50, 100]), { range: true });
              const pan = (from, to) => {
                chart.setRange({ from, to });
                host.querySelector('svg').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', shiftKey: true, bubbles: true }));
                const range = chart.range();
                return Date.parse(range.from) + '-' + Date.parse(range.to);
              };
              const moved = [pan(0, 1), pan(0, 41), pan(-50, 150)].join();
              // New York clocks go from 02:00 to 03:00 at 07:00 UTC on 8 March 2026.
              const change = Date.UTC(2026, 2, 8, 7), start = Date.UTC(2026, 2, 8, 5);
              chart.update(line(Array.from({ length: 13 }, (_, index) => start + index * hour), { clock: { offsets: [[0, -300], [change, -240]] } }));
              let refused = '';
              try { chart.update(line([-2000, 3000], { clock: { offsets: [[-1, -150120000000], [0, -150119999940]] } })); } catch (error) { refused = error.name; }
              return [moved, Array.from(host.querySelectorAll('text'), node => node.textContent).filter(text => /\d\d:\d\d$/.test(text)).join(), refused];
            }
            """);
        Assert.Equal("TypeError", state[2]);
        Assert.Equal("1-2,10-51,-50-150", state[0]);
        Assert.Contains("04:00", state[1]);
        Assert.DoesNotContain("02:00", state[1]);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ARepeatedHourIsLabelledBothTimesAndEarlyYearsKeepTheirPlace() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page, 700, 600);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              // New York clocks go from 02:00 back to 01:00 at 06:00 UTC on 1 November 2026.
              const host = document.getElementById('chart'), change = Date.UTC(2026, 10, 1, 6), minute = 60000, clock = { offsets: [[0, -240], [change, -300]] };
              const labels = (instants, pattern) => {
                ChartForgeXRenderer.create(host, { type: 'line', label: 'Autumn', clock, categories: instants.map((at, index) => ({ id: 'c' + index, label: 'C' + index, instant: new Date(at).toISOString() })),
                  series: [{ id: 'a', name: 'A', values: instants.map(() => 1) }] });
                return Array.from(host.querySelectorAll('text'), node => node.textContent).filter(text => pattern.test(text)).join();
              };
              const year = value => new Date(0).setUTCFullYear(value, 6, 1);
              return [labels([change + 2 * minute, change + 7 * minute], /:\d\d$/), labels([change - 90 * minute, change + 90 * minute], /:\d\d$/), labels([year(40), year(44)], /^4\d-\d\d$/)];
            }
            """);
        Assert.Equal("11-01 01:02,01:03,01:04,01:05,01:06,01:07", state[0]);
        Assert.Equal("11-01 00:30,01:00,01:30,01:00,01:30,02:00,02:30", state[1]);
        Assert.Equal("40-07,41-01,41-07,42-01,42-07,43-01,43-07,44-01", state[2]);
        AssertNoConsoleErrors(session);
    }
}
