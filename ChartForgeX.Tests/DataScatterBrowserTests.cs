using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>A .NET scatter drawn from its data block: the same picture as its native drawing, and an area zoomed by pointer and keyboard with exact readouts.</summary>
public sealed class DataScatterBrowserTests {
    private static HtmlWidthSetOptions Zoom => new() { Hover = true, RangeNavigation = true, RangeGroup = "servers" };

    private const string Setup = """
        () => {
          window.host = document.querySelector('#chart .chartforgex-data');
          window.chart = ChartForgeXRenderer.get(host);
          window.events = [];
          document.addEventListener('cfxrange', event => events.push(event.detail));
          window.ticks = () => Array.from(host.querySelectorAll('svg text'), node => node.textContent).filter(text => /^-?[\d.,]+k?$/.test(text));
          window.near = value => { const { x, y, width, height } = host.querySelector('svg').getBoundingClientRect(); return [x + width * value[0], y + height * value[1]]; };
          window.tip = () => { const tip = document.getElementById('cfx-e-tip'); return tip && !tip.hidden && tip.getClientRects().length ? tip.innerText.split('\n').filter(Boolean) : []; };
        }
        """;

    private static async Task DragAsync(IPage page, double fromX, double fromY, double toX, double toY) {
        var from = await page.EvaluateAsync<float[]>("value => near(value)", new[] { fromX, fromY });
        var to = await page.EvaluateAsync<float[]>("value => near(value)", new[] { toX, toY });
        await page.Mouse.MoveAsync(from[0], from[1]);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to[0], to[1], new MouseMoveOptions { Steps = 4 });
        await page.Mouse.UpAsync();
    }

    private static Task<double[]?> RangeAsync(IPage page) =>
        page.EvaluateAsync<double[]?>("() => { const range = chart.range(); return range && [range.from, range.to, range.low, range.high]; }");

    [BrowserTheory]
    [InlineData("decimal")]
    [InlineData("time")]
    [InlineData("negative")]
    [InlineData("large")]
    [InlineData("missing")]
    [InlineData("decimal", 640, 180)]
    [InlineData("decimal", 1000, 800)]
    [InlineData("negative", 1000, 300)]
    public async Task ItsPointsAndCaptionsAreThoseOfTheNativeDrawing(string shape, int width = 640, int height = 380) {
        if (!Enabled) return;
        var random = new Random(3);
        var chart = Chart.Create().Title("Points").Size(width, height);
        for (var series = 0; series < 2; series++) {
            var x = Enumerable.Range(0, 12).Select(index => shape == "time" ? ChartDataFixtures.Start.AddMinutes(index * 17 + series).ToOADate() : Math.Round(random.NextDouble() * 40, 2) - (shape == "negative" ? 60 : 0)).ToArray();
            var y = Enumerable.Range(0, 12).Select(index => shape == "missing" && index % 4 == 1 ? (double?)null
                : shape == "large" ? 4_000_000_000 + random.Next() : Math.Round(random.NextDouble() * 90 - (shape == "negative" ? 120 : 0), 1)).ToArray();
            chart.AddScatter("S" + series, ChartPoints.FromXY(x, y));
        }
        if (shape == "time") chart.Options.XAxis.TimeScale(TimeZoneInfo.Utc, true);
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(chart, Zoom, "chart") + "<div id=\"native\">" + chart.ToSvg() + "</div>", width), width + 40, 900);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              // Each drawing's points as fractions of the span of all of them, so only their arrangement counts.
              const placed = root => {
                const dots = Array.from(root.querySelectorAll('circle, [data-cfx-role="marker"]')).map(node => { const box = node.getBoundingClientRect(); return [box.x + box.width / 2, box.y + box.height / 2]; });
                const least = [0, 1].map(axis => Math.min(...dots.map(dot => dot[axis]))), span = [0, 1].map(axis => Math.max(...dots.map(dot => dot[axis])) - least[axis]);
                return Array.from(new Set(dots.map(dot => dot.map((value, axis) => ((value - least[axis]) / span[axis]).toFixed(2)).join(',')))).sort();
              };
              const captions = root => Array.from(new Set(Array.from(root.querySelectorAll('svg text'), node => node.textContent.replace('−', '-')).filter(text => /\d/.test(text) && !/^S\d/.test(text)))).sort();
              const ours = document.getElementById('chart'), native = document.getElementById('native'), a = placed(ours), b = placed(native);
              const close = a.length === b.length && a.every(dot => b.some(other => dot.split(',').every((value, axis) => Math.abs(value - other.split(',')[axis]) < .02)));
              return [String(a.length), close ? 'same' : JSON.stringify([a, b]), captions(ours).join('|'), captions(native).join('|')];
            }
            """);
        Assert.Equal(shape == "missing" ? "18" : "24", state[0]);
        Assert.True(state[1] == "same", state[1]);
        // Every row a host reads has the texts of the chart's own table.
        var rows = await session.Page.EvaluateAsync<string[]>("() => CfxEnhance.data(document.querySelector('#chart .chartforgex-data')).rows().map(row => [row.text, ...row.cells.map(cell => cell && cell.text || '')].join('|'))");
        Assert.Equal(chart.ToDataTable().Rows.Select(row => string.Join("|", new[] { row.Text }.Concat(row.Cells.Select(cell => cell.Text ?? string.Empty)))), rows);
        // Over time both drawings pick round times for the room they have, and write them their own way.
        if (shape != "time") Assert.Equal(state[3], state[2]);
        else Assert.All(new[] { "01:00", "02:00", "03:00" }, time => { Assert.Contains(time, state[2], StringComparison.Ordinal); Assert.Contains(time, state[3], StringComparison.Ordinal); });
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(700, ColorScheme.Light)]
    [InlineData(360, ColorScheme.Dark)]
    public async Task ADragZoomsBothAxesAndReadoutsStayExact(int width, ColorScheme scheme) {
        if (!Enabled) return;
        var data = ChartDataScatterTests.Latency(100_000);
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(data, Zoom, "chart")
            + DataRendererLiveBrowserTests.Host(ChartDataFixtures.Lines(1, 60), Zoom, "load"), width), width + 60, 900);
        var page = session.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = scheme });
        await page.EvaluateAsync(Setup);
        var whole = await page.EvaluateAsync<string[]>("() => ticks()");
        await DragAsync(page, .4, .7, .6, .45);
        var range = await RangeAsync(page);
        Assert.NotNull(range);
        Assert.True(range![0] > 0 && range[1] < 64 && range[2] > 0 && range[3] < 300, string.Join(" ", range));
        Assert.NotEqual(whole, await page.EvaluateAsync<string[]>("() => ticks()"));
        // A line beside it, asked to share its range, keeps its own: a scatter's isn't a period.
        Assert.Equal("null|false", await page.EvaluateAsync<string>("() => [JSON.stringify(ChartForgeXRenderer.get(document.querySelector('#load .chartforgex-data')).range()), events[0].linked].join('|')"));
        // The readout under the pointer names a point of the chart, inside the area in view, with its own texts.
        var points = data.Series.SelectMany(series => series.Points.Select(point => (series.Name, X: point.X.ToString("0.##", CultureInfo.InvariantCulture), Y: point.Y.ToString("0.#", CultureInfo.InvariantCulture) + "\u00a0ms", Point: point))).ToLookup(point => (point.Name, point.X, point.Y), point => point.Point);
        async Task<string[]> ReadAsync(double x, double y) {
            var at = await page.EvaluateAsync<float[]>("value => near(value)", new[] { x, y });
            await page.Mouse.MoveAsync(at[0], at[1]);
            return await page.EvaluateAsync<string[]>("() => tip()");
        }
        var found = 0;
        foreach (var (x, y) in new[] { (.4, .6), (.5, .6), (.55, .5), (.6, .7), (.7, .5) }) {
            var tip = await ReadAsync(x, y);
            if (tip.Length == 0) continue;
            found++;
            var point = points[(tip[1], tip[0], tip[2])];
            Assert.True(point.Any(), string.Join("/", tip));
            Assert.Contains(point, value => value.X >= range[0] && value.X <= range[1] && value.Y >= range[2] && value.Y <= range[3]);
        }
        Assert.True(found > 0);
        await page.Mouse.DblClickAsync((await page.EvaluateAsync<float[]>("() => near([.5, .6])"))[0], (await page.EvaluateAsync<float[]>("() => near([.5, .6])"))[1]);
        Assert.Null(await RangeAsync(page));
        Assert.Equal(whole, await page.EvaluateAsync<string[]>("() => ticks()"));
        // A drag along one axis leaves the other whole.
        await DragAsync(page, .3, .6, .6, .6);
        range = await RangeAsync(page);
        Assert.Equal("true", await page.EvaluateAsync<string>("() => { const range = chart.range(); chart.setRange({ from: range.from, to: range.to }); return String(JSON.stringify(range) === JSON.stringify(chart.range())); }"));
        await page.Locator("#chart [data-cfx-range-reset]").ClickAsync();
        Assert.Null(await RangeAsync(page));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AnAreaWithoutPointsSaysSoAndLeadsBack() {
        if (!Enabled) return;
        var data = Chart.Create().Title("Two").Size(640, 380).AddScatter("Load", new[] { new ChartPoint(1, 1), new ChartPoint(3, 3) });
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(data, Zoom, "chart"), 700), 760, 700);
        var page = session.Page;
        await page.EvaluateAsync(Setup);
        const string Stop = "() => { const stop = document.querySelector('#chart .cfx-h-stop'); return ['valuemin', 'valuenow', 'valuemax'].map(name => stop.getAttribute('aria-' + name)).join() + '|' + /[13]/.test(stop.getAttribute('aria-valuetext')); }";
        Assert.Equal("1,2,2|true", await page.EvaluateAsync<string>(Stop));
        await page.EvaluateAsync("() => { chart.setRange({ from: 1.5, to: 2.5, low: 1.5, high: 2.5 }); }");
        Assert.Equal("0,0,0|false", await page.EvaluateAsync<string>(Stop));
        await page.Locator("#chart .cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("0");
        Assert.Null(await RangeAsync(page));
        // The same while a value is being read from the keyboard.
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal(new[] { "1", "Load", "1" }, await page.EvaluateAsync<string[]>("() => tip()"));
        await page.EvaluateAsync("() => { chart.setRange({ from: 1.5, to: 2.5, low: 1.5, high: 2.5 }); }");
        Assert.Equal("0,0,0|false", await page.EvaluateAsync<string>(Stop));
        Assert.Empty(await page.EvaluateAsync<string[]>("() => tip()"));
        await page.Keyboard.PressAsync("0");
        // The slider is back on the point that was being read.
        Assert.Equal("1,1,2|true", await page.EvaluateAsync<string>(Stop));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ReplacingASeriesFitsTheEndNobodyChose() {
        if (!Enabled) return;
        var data = Chart.Create().Title("Two").Size(640, 380).AddScatter("Load", new[] { new ChartPoint(1, 1), new ChartPoint(2, 2) });
        data.Options.XAxis.Min = 0;
        data.Options.YAxis.Max = 50;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(data, Zoom, "chart"), 700), 760, 700);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.querySelector('#chart .chartforgex-data'), chart = ChartForgeXRenderer.get(host), id = host.querySelector('[data-cfx-series]').getAttribute('data-cfx-series');
              const read = () => {
                const numbers = Array.from(host.querySelectorAll('svg text'), node => node.textContent).filter(text => /^-?[\d.]+$/.test(text));
                return host.querySelectorAll('[data-cfx-category]').length + ' of ' + numbers.join();
              };
              const states = [];
              for (const [x, values] of [[[10, 20], [5, 40]], [[10, 20], [-30, 60]], [[-9, -8], [70, 80]]]) {
                chart.replaceSeries({ id, name: 'Load', x, values });
                states.push(read());
              }
              return states;
            }
            """);
        // The chosen ends stay, points beyond them aren't drawn, and the other ends follow the new points.
        Assert.Equal(new[] { "2 of 0,10,20,30,40,50,0,5,10,15,20", "1 of -40,-20,0,20,40,0,5,10,15,20", "0 of 20,30,40,50,0,0.2,0.4,0.6,0.8,1" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ReplacingASeriesKeepsTheEndsThePageChose() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererStreamingBrowserTests.Page);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), points = { id: 'a', name: 'A', x: [0, 5, 100], values: [0, 5, 100] };
              const marks = () => host.querySelectorAll('[data-cfx-category]').length + ':' + Array.from(host.querySelectorAll('svg text'), node => node.textContent).filter(text => /^\d+$/.test(text)).join();
              const base = { type: 'scatter', label: 'Points', series: [points] };
              const kept = ChartForgeXRenderer.create(host, { ...base, xDomain: [0, 10], valueDomain: [0, 10] }), before = marks();
              kept.replaceSeries({ ...points });
              const after = marks();
              kept.update({ ...base, valueDomain: [0, 10], valueLabels: ['a', 'b', 'c', 'd', 'e'] });
              const labels = Array.from(host.querySelectorAll('svg text'), node => node.textContent).filter(text => /^[a-e]$/.test(text)).join('');
              // A small group out of view doesn't make the points in view crowded.
              const ring = far => { kept.update({ type: 'scatter', label: 'Grid', xDomain: [0, 10], valueDomain: [0, 10], series: [
                { id: 'a', name: 'A', radius: 1, x: Array.from({ length: 100 }, (_, at) => at % 10 + .5), values: Array.from({ length: 100 }, (_, at) => Math.floor(at / 10) + .5) }].concat(far ? [{ id: 'b', name: 'B', radius: 100, x: [90], values: [90] }] : []) });
                return host.querySelectorAll('[data-cfx-ink][stroke]').length; };
              return [String(before === after), before.split(':')[0], labels, String(ring(false) === ring(true) && ring(true) > 0)];
            }
            """);
        Assert.Equal(new[] { "true", "2", "abcde", "true" }, state);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheKeyboardZoomsMovesReadsAndReturns() {
        if (!Enabled) return;
        var data = ChartDataScatterTests.Latency(3000);
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page(DataRendererLiveBrowserTests.Host(data, Zoom, "chart"), 700), 760, 700);
        var page = session.Page;
        await page.EvaluateAsync(Setup);
        await page.Locator("#chart .cfx-h-stop").FocusAsync();
        var spans = new List<double[]>();
        foreach (var key in new[] { "+", "Shift+ArrowRight", "Shift+ArrowUp", "-" }) {
            await page.Keyboard.PressAsync(key);
            spans.Add(await RangeAsync(page) ?? new[] { double.NaN, double.NaN, double.NaN, double.NaN });
        }
        var (zoomed, right, up) = (spans[0], spans[1], spans[2]);
        Assert.True(right[0] > zoomed[0] && right[1] > zoomed[1] && right[2] == zoomed[2] && right[3] == zoomed[3], string.Join(" ", right));
        Assert.True(up[2] > right[2] && up[3] > right[3] && up[0] == right[0] && up[1] == right[1], string.Join(" ", up));
        await page.EvaluateAsync("() => chart.setRange({ from: 20, to: 30, low: 80, high: 120 })");
        await page.Locator("#chart .cfx-h-stop").FocusAsync();
        // The keys read each series from left to right, one after the other.
        var inside = data.Series.Select(series => series.Points.Where(point => point.X is >= 20 and <= 30 && point.Y is >= 80 and <= 120).Select(point => point.X).ToArray()).ToArray();
        await page.Keyboard.PressAsync("Home");
        Assert.Equal(inside[0].Min().ToString("0.##", CultureInfo.InvariantCulture), (await page.EvaluateAsync<string[]>("() => tip()"))[0]);
        await page.Keyboard.PressAsync("End");
        Assert.Equal(inside[1].Max().ToString("0.##", CultureInfo.InvariantCulture), (await page.EvaluateAsync<string[]>("() => tip()"))[0]);
        await page.Keyboard.PressAsync("0");
        Assert.Null(await RangeAsync(page));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheRangeOfAScatterIsAnAreaOfNumbers() {
        if (!Enabled) return;
        await using var session = await OpenAsync(DataRendererLiveBrowserTests.Page("<div class=\"chart\" id=\"chart\"></div>"), 700, 700);
        var state = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const host = document.getElementById('chart'), selected = [];
              const chart = ChartForgeXRenderer.create(host, { type: 'scatter', label: 'Servers', series: [{ id: 'eu', name: 'Europe', x: [1, 2, 3, 40], values: [10, 20, 30, 400], ids: ['a', 'b', 'c', 'd'] }] },
                { range: { group: 'load' }, onSelect: mark => selected.push(mark.categoryId) });
              const refused = value => { try { chart.setRange(value); return 'taken'; } catch (error) { return error.name; } };
              const marks = () => Array.from(host.querySelectorAll('[data-cfx-category]'), node => node.dataset.cfxCategory).join();
              const all = marks();
              chart.setRange({ from: 1.5, to: 4, low: 5, high: 35 });
              const near = marks();
              host.querySelector('[data-cfx-category="c"]').dispatchEvent(new MouseEvent('click', { bubbles: true }));
              chart.setRange({ from: 0, to: 2.5 });
              const kept = chart.selection() && chart.selection().categoryId, across = marks(), part = chart.range();
              const errors = [refused({ from: 4, to: 1 }), refused({ from: 1 }), refused({}), refused({ from: 1, to: Infinity })].join();
              chart.setRange(null);
              return [all, near, String(kept), across, errors, String(chart.range())];
            }
            """);
        Assert.Equal(new[] { "a,b,c,d", "b,c", "c", "a,b", "RangeError,TypeError,TypeError,TypeError", "null" }, state);
        AssertNoConsoleErrors(session);
    }
}
