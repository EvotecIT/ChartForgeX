using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;
using static ChartForgeX.Tests.ChartDataFixtures;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Values at the pointer and for the keyboard on script-free width sets.</summary>
public sealed class ChartHoverBrowserTests {
    private readonly ITestOutputHelper _output;
    public ChartHoverBrowserTests(ITestOutputHelper output) => _output = output;

    private static string Page(string body, string script = "") => "<!doctype html><html><head><meta charset=\"utf-8\"><style>body{margin:0}</style></head><body>" + body
        + HtmlChartDataAssets.InlineMarkup() + script + "</body></html>";
    private static string Section(Chart chart, string id = "a", int width = 900) =>
        "<section id=\"" + id + "\" style=\"width:" + width + "px\">" + ChartDataBlockTests.Render(chart) + "</section>";
    private static Task<string> TipAsync(IPage page) => page.EvaluateAsync<string>("() => { const t = document.getElementById('cfx-e-tip'); return !t || t.hidden ? '' : t.innerText.replace(/\\s+/g, ' ').trim(); }");

    // The pointer position of a sample in the drawing the container shows, from that drawing's own line.
    private const string SamplePoint = """
        ([id, fraction]) => {
          const svg = [...document.querySelectorAll('#' + id + ' [data-cfx-width] svg')].find(s => s.getClientRects().length), box = svg.getBoundingClientRect();
          const width = svg.parentNode.dataset.cfxWidth, h = CfxEnhance.data(document.getElementById(id)).drawings.find(d => String(d[0]) === width);
          const scale = box.width / svg.viewBox.baseVal.width, ends = h[5];
          return [box.left + (ends[0] + (ends[ends.length - 1] - ends[0]) * fraction) * scale, box.top + (h[2] + h[4] / 2) * scale, +width, scale];
        }
        """;

    [BrowserTheory]
    [InlineData(900, 800)]
    [InlineData(700, 600)]
    [InlineData(380, 390)]
    public async Task ThePointerSnapsToTheNearestSampleOnEveryDrawing(int container, int drawing) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(Section(Lines(3, 25), width: container)), 1000, 700);
        var page = session.Page;
        var before = await page.EvaluateAsync<int>("() => document.querySelectorAll('*').length");
        var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "a", .5 });
        Assert.Equal(drawing, at[2]);
        await page.Mouse.MoveAsync((float)at[0] + 3, (float)at[1]);
        var tip = await TipAsync(page);
        Assert.StartsWith("2026-11-27 04:00 " + ZoneName, tip, StringComparison.Ordinal);
        var row = Lines(3, 25).ToDataTable().Rows[12];
        foreach (var cell in row.Cells) Assert.Contains(cell.Text!, tip, StringComparison.Ordinal);
        foreach (var name in new[] { "corp-dc001", "corp-dc002", "corp-dc003" }) Assert.Contains(name, tip, StringComparison.Ordinal);
        // The crosshair is at the sample, not at the pointer.
        var line = await page.Locator("#a .cfx-h-line").EvaluateAsync<double[]>("node => { const b = node.getBoundingClientRect(); return [b.left + b.width / 2, b.height]; }");
        Assert.Equal(at[0], line[0], 0.6);
        Assert.True(line[1] > 50);
        Assert.Equal(3, await page.EvaluateAsync<int>("() => new Set([...document.querySelectorAll('.cfx-e-tip-key rect')].map(k => getComputedStyle(k).fill)).size"));
        _output.WriteLine($"elements: {before} at rest, {await page.EvaluateAsync<int>("() => document.querySelectorAll('*').length")} while hovering");
        await page.Mouse.MoveAsync(5, 690);
        Assert.Equal(string.Empty, await TipAsync(page));
        Assert.Equal(0, await page.Locator(".cfx-h-line").CountAsync());
        Assert.Equal("Response", await page.Locator("#a svg > title").First.TextContentAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task TheNextDrawingTakesOverWhenTheContainerChanges() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(Section(Lines(2, 25))), 1000, 700);
        var page = session.Page;
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.Equal("800", await page.Locator(".cfx-h-line").EvaluateAsync<string>("node => node.closest('[data-cfx-width]').dataset.cfxWidth"));
        await page.EvaluateAsync("() => document.getElementById('a').style.width = '380px'");
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-h-line')?.closest('[data-cfx-width]').dataset.cfxWidth === '390'");
        Assert.Equal(1, await page.Locator(".cfx-h-line").CountAsync());
        Assert.StartsWith("2026-11-27 01:00", await TipAsync(page), StringComparison.Ordinal);
        var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "a", 1d });
        await page.Mouse.MoveAsync((float)at[0], (float)at[1]);
        Assert.StartsWith("2026-11-27 07:00", await TipAsync(page), StringComparison.Ordinal);
    }

    [BrowserFact]
    public async Task OneStopPerChartReadsEverySampleAndEscapeDismisses() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page("<button id=\"first\">x</button>" + Section(Lines(2, 4)) + Section(Lines(1, 3), "b") + "<button id=\"last\">x</button>"), 1000, 900);
        var page = session.Page;
        await page.Locator("#first").FocusAsync();
        // WebKit moves to non-text controls with Option+Tab by default.
        var tab = Environment.GetEnvironmentVariable(EngineVariable) == "webkit" ? "Alt+Tab" : "Tab";
        await page.Keyboard.PressAsync(tab);
        var stop = page.Locator("#a .cfx-h-stop");
        Assert.True(await stop.EvaluateAsync<bool>("node => node === document.activeElement"));
        Assert.Equal(("slider", "Response", "1", "4", "4"), (await stop.GetAttributeAsync("role"), await stop.GetAttributeAsync("aria-label"),
            await stop.GetAttributeAsync("aria-valuemin"), await stop.GetAttributeAsync("aria-valuemax"), await stop.GetAttributeAsync("aria-valuenow")));
        var rows = Lines(2, 4).ToDataTable().Rows.Reverse().ToArray();
        string Spoken(int index) => rows[index].Text + ", corp-dc001 " + rows[index].Cells[0].Text + ", corp-dc002 " + rows[index].Cells[1].Text;
        Assert.Equal(Spoken(3), await stop.GetAttributeAsync("aria-valuetext"));
        Assert.StartsWith(rows[3].Text, await TipAsync(page), StringComparison.Ordinal);
        Assert.Equal("solid", await stop.EvaluateAsync<string>("node => getComputedStyle(node).outlineStyle"));
        foreach (var (key, index) in new[] { ("ArrowLeft", 2), ("ArrowDown", 1), ("ArrowRight", 2), ("ArrowUp", 3), ("ArrowRight", 3), ("Home", 0), ("ArrowLeft", 0), ("End", 3) }) {
            await page.Keyboard.PressAsync(key);
            Assert.Equal(Spoken(index), await stop.GetAttributeAsync("aria-valuetext"));
            Assert.Equal((index + 1).ToString(), await stop.GetAttributeAsync("aria-valuenow"));
            Assert.StartsWith(rows[index].Text, await TipAsync(page), StringComparison.Ordinal);
        }
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(string.Empty, await TipAsync(page));
        Assert.True(await stop.EvaluateAsync<bool>("node => node === document.activeElement"));
        await page.Keyboard.PressAsync("Home");
        Assert.NotEqual(string.Empty, await TipAsync(page));
        await page.Keyboard.PressAsync(tab);
        Assert.True(await page.Locator("#b .cfx-h-stop").EvaluateAsync<bool>("node => node === document.activeElement"));
        Assert.Equal(1, await page.Locator(".cfx-h-line").CountAsync());
        await page.Keyboard.PressAsync(tab);
        Assert.True(await page.Locator("#last").EvaluateAsync<bool>("node => node === document.activeElement"));
        Assert.Equal(string.Empty, await TipAsync(page));
        Assert.Equal(0, await page.Locator(".cfx-h-line").CountAsync());
    }

    [BrowserFact]
    public async Task EscapeLeavesTheSurroundingDialogOpen() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page("<dialog id=\"d\">" + Section(Lines(1, 5)) + "</dialog>"), 1000, 700);
        var page = session.Page;
        await page.EvaluateAsync("() => { document.getElementById('d').showModal(); CfxEnhance.mount(document); }");
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('cfx-e-tip').closest('dialog') !== null"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(string.Empty, await TipAsync(page));
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('d').open"));
    }

    [BrowserFact]
    public async Task GapsAreEmptyReversedAxesFollowTheArrowsAndLogAxesSnapWhereTheyAreDrawn() {
        if (!Enabled) return;
        var x = Enumerable.Range(0, 4).Select(index => Start.AddHours(index).ToOADate()).ToArray();
        var gaps = Chart.Create().Title("Gaps").AddLine("Full", x.Select((value, index) => new ChartPoint(value, index + 1)))
            .AddLine("Gap", ChartPoints.FromXY(x, new double?[] { 5, null, 6, 7 }));
        gaps.Options.XAxis.TimeScale();
        gaps.Options.XAxis.Reversed = true;
        var log = Chart.Create().Title("Log").AddLine("Latency", new[] { 1d, 10, 100, 1000 }.Select((value, index) => new ChartPoint(value, index + 1)));
        log.Options.XAxis.Scale = ChartScaleKind.Logarithmic;
        await using var session = await OpenAsync(Page(Section(gaps) + Section(log, "b")), 1000, 1200);
        var page = session.Page;
        var stop = page.Locator("#a .cfx-h-stop");
        await stop.FocusAsync();
        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.Equal("2026-11-27 01:00 UTC, Full 2, Gap No data", await stop.GetAttributeAsync("aria-valuetext"));
        Assert.Equal("2026-11-27 01:00 UTC 2 Full Gap", await page.EvaluateAsync<string>("() => [...document.querySelectorAll('#cfx-e-tip .cfx-e-tip-head, #cfx-e-tip .cfx-e-tip-value, #cfx-e-tip .cfx-e-tip-name')].map(n => n.textContent).filter(Boolean).join(' ')"));
        var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "b", 1 / 3d });
        await page.Mouse.MoveAsync((float)at[0], (float)at[1]);
        Assert.Equal("10 2 Latency", await TipAsync(page));
    }

    [BrowserFact]
    public async Task KeyboardUsesOnlyVisibleSamplesAndTheReaderKeepsTheRest() {
        if (!Enabled) return;
        var chart = Chart.Create().AddLine("Log", ChartPoints.FromXY(new[] { 0d, 1, 10, 100, 1000, 10000 }, new double?[] { null, 1, 2, 3, 4, 5 }));
        chart.Options.XAxis.Scale = ChartScaleKind.Logarithmic;
        chart.Options.XAxis.Min = 10;
        chart.Options.XAxis.Max = 1000;
        chart.Options.XAxis.LabelFormatter = value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
        await using var session = await OpenAsync(Page(Section(chart)), 1000, 700);
        var page = session.Page;
        Assert.Equal(new[] { 0d, 1, 10, 100, 1000, 10000 }, await page.EvaluateAsync<double[]>("() => CfxEnhance.data(document.querySelector('#a')).rows().map(row => row.x)"));
        var stop = page.Locator(".cfx-h-stop");
        await stop.FocusAsync();
        Assert.Equal("3", await stop.GetAttributeAsync("aria-valuemax"));
        Assert.StartsWith("1000 ", await TipAsync(page), StringComparison.Ordinal);
        await page.Keyboard.PressAsync("Home");
        Assert.StartsWith("10 ", await TipAsync(page), StringComparison.Ordinal);
        await page.Keyboard.PressAsync("ArrowLeft");
        Assert.StartsWith("10 ", await TipAsync(page), StringComparison.Ordinal);
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.StartsWith("100 ", await TipAsync(page), StringComparison.Ordinal);
        await page.Keyboard.PressAsync("End");
        Assert.StartsWith("1000 ", await TipAsync(page), StringComparison.Ordinal);
    }

    [BrowserFact]
    public async Task MountIsIdempotentSkipsTemplatesAndDetachedNodesAndReadsLateContent() {
        if (!Enabled) return;
        var chart = ChartDataBlockTests.Render(Lines(1, 5));
        var body = Section(Lines(1, 5)) + "<template id=\"t\">" + chart + "</template><section id=\"late\" style=\"width:900px\"></section>"
            + "<section id=\"pie\">" + ChartDataBlockTests.Render(Chart.Create().AddPie("Share", new[] { new ChartPoint(1, 1), new ChartPoint(2, 2) })) + "</section>"
            + "<section id=\"plain\">" + new HtmlChartRenderer().RenderWidths(Lines(1, 5), "plain") + "</section>"
            + "<section id=\"data\">" + ChartDataBlockTests.Render(Lines(1, 5), hover: false) + "</section>";
        await using var session = await OpenAsync(Page(body), 1000, 900);
        var page = session.Page;
        Assert.Equal(new[] { 0, 1 }, await page.EvaluateAsync<int[]>("() => [CfxEnhance.mount(document), document.querySelectorAll('.cfx-h-stop').length]"));
        Assert.Equal(new[] { 0, 0 }, await page.EvaluateAsync<int[]>("() => { const c = document.getElementById('t').content, copy = document.importNode(c, true).querySelector('.chartforgex-widths'); return [CfxEnhance.mount(c), CfxEnhance.mount(copy)]; }"));
        // The block in an inert template is readable before anything is inserted.
        Assert.Equal(5, await page.EvaluateAsync<int>("() => CfxEnhance.data(document.getElementById('t').content).total"));
        // Lazily inserted content, and markup that arrives as text (a decompressed body), both hold an inert block.
        Assert.Equal(1, await page.EvaluateAsync<int>("() => { const late = document.getElementById('late'); late.append(document.importNode(document.getElementById('t').content, true)); return CfxEnhance.mount(late); }"));
        await page.Locator("#late .cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.StartsWith("2026-11-27 01:00", await TipAsync(page), StringComparison.Ordinal);
        Assert.Equal(1, await page.EvaluateAsync<int>("() => { const late = document.getElementById('late'); late.innerHTML = document.getElementById('t').innerHTML; return CfxEnhance.mount(late); }"));
        Assert.Equal(string.Empty, await TipAsync(page));
        // An active clone gets a fresh stop and no copy of the hover line.
        var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "a", .5 });
        await page.Mouse.MoveAsync((float)at[0], (float)at[1]);
        Assert.Equal(new[] { 1, 1, 0, 1, 1 }, await page.EvaluateAsync<int[]>("""
            () => { const late = document.getElementById('late'), original = document.querySelector('#a .chartforgex-widths');
              const copy = original.cloneNode(true); late.append(copy);
              return [CfxEnhance.mount(late), copy.querySelectorAll('.cfx-h-stop').length, copy.querySelectorAll('.cfx-h-line').length,
                original.querySelectorAll('.cfx-h-line').length, copy.querySelectorAll('[data-cfx-width="800"] svg > title').length]; }
            """));
        Assert.Equal(new[] { 1, 1 }, await page.EvaluateAsync<int[]>("() => { const a = document.querySelector('#a .chartforgex-widths'), old = a.querySelector('script'), next = old.cloneNode(true); old.replaceWith(next); return [CfxEnhance.mount(a), a.querySelectorAll('.cfx-h-stop').length]; }"));
        Assert.Equal(new[] { 1, 0, 1 }, await page.EvaluateAsync<int[]>("() => { const a = document.getElementById('a'); return [CfxEnhance.unmount(a), a.querySelectorAll('.cfx-h-stop, .cfx-h').length, CfxEnhance.mount(a)]; }"));
        Assert.Equal(new[] { 1, 1 }, await page.EvaluateAsync<int[]>("() => { const a = document.querySelector('#a .chartforgex-widths'), script = a.querySelector('[data-cfx-chart-data]'), block = JSON.parse(script.textContent); block.n = 'New title'; script.textContent = JSON.stringify(block); return [CfxEnhance.mount(a), a.querySelectorAll('.cfx-h-stop[aria-label=\"New title\"]').length]; }"));
        Assert.Equal(new[] { 0, 0 }, await page.EvaluateAsync<int[]>("() => { const a = document.querySelector('#a .chartforgex-widths'); a.querySelector('[data-cfx-chart-data]').remove(); return [CfxEnhance.mount(a), a.querySelectorAll('.cfx-h-stop').length]; }"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ARemovedChartLeavesNoPageListenersBehind() {
        if (!Enabled) return;
        const string counter = """
            <script>
              window.held = 0;
              for (const target of [document, window, document.documentElement, document.body]) {
                const add = target.addEventListener;
                target.addEventListener = function (type, handler, options) {
                  if (options && options.signal) { window.held++; options.signal.addEventListener('abort', () => window.held--); }
                  else if (!type.startsWith('__playwright')) (window.permanent = window.permanent || []).push(type);
                  return add.call(this, type, handler, options);
                };
              }
            </script>
            """;
        await using var session = await OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + counter + Section(Lines(2, 10)) + HtmlChartDataAssets.InlineMarkup() + "</body></html>", 1000, 700);
        var page = session.Page;
        // Playwright adds its own listeners with the first pointer move.
        await page.Mouse.MoveAsync(2, 690);
        string? permanent = null;
        Assert.Equal(0, await page.EvaluateAsync<int>("() => held"));
        for (var round = 0; round < 24; round++) {
            var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "a", .5 });
            await page.Mouse.MoveAsync((float)at[0] + round, (float)at[1]);
            Assert.True(await page.EvaluateAsync<int>("() => held") > 0);
            // A live update replaces the chart under the pointer.
            await page.EvaluateAsync("() => { const a = document.getElementById('a'), html = a.querySelector('.chartforgex-widths').cloneNode(true); window.gone = a.querySelector('.chartforgex-widths'); window.gone.remove(); window.next = html; }");
            await page.WaitForFunctionAsync("() => held === 0");
            Assert.Equal(string.Empty, await TipAsync(page));
            await page.Mouse.MoveAsync(2, 690);
            var listeners = await page.EvaluateAsync<string>("() => String(window.permanent)");
            Assert.Equal(permanent ??= listeners, listeners);
            Assert.Equal(1, await page.EvaluateAsync<int>("() => { document.getElementById('a').append(next); return CfxEnhance.mount(document); }"));
        }
        Assert.Equal(1, await page.EvaluateAsync<int>("() => document.querySelectorAll('.cfx-h-stop').length"));
    }

    // Playwright's desktop WebKit doesn't deliver touch-screen taps, so it gets the pointer events a tap makes.
    private static Task TapAsync(IPage page, double x, double y) => Engine == HtmlTinkerX.HtmlBrowserEngine.Chromium ? page.Touchscreen.TapAsync((float)x, (float)y)
        : page.EvaluateAsync("([x, y]) => { for (const type of ['pointerdown', 'pointerup', 'pointerleave']) document.elementFromPoint(x, y).dispatchEvent(new PointerEvent(type, { bubbles: true, pointerType: 'touch', clientX: x, clientY: y })); }", new[] { x, y });

    [BrowserFact]
    public async Task ATapShowsValuesAndThePageStillScrolls() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(Section(Lines(2, 25), width: 390) + "<div style=\"height:3000px\"></div>"), 390, 600, touch: true);
        var page = session.Page;
        Assert.Equal("auto", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.chartforgex-widths')).touchAction"));
        var at = await page.EvaluateAsync<double[]>(SamplePoint, new object[] { "a", .25 });
        await TapAsync(page, at[0], at[1]);
        Assert.StartsWith("2026-11-27 02:30", await TipAsync(page), StringComparison.Ordinal);
        await page.EvaluateAsync("() => scrollTo(0, 300)");
        await page.WaitForFunctionAsync("() => document.getElementById('cfx-e-tip').hidden");
        Assert.InRange(await page.EvaluateAsync<int>("() => Math.round(scrollY)"), 298, 301);
        await page.EvaluateAsync("() => scrollTo(0, 0)");
        await TapAsync(page, at[0], at[1]);
        Assert.NotEqual(string.Empty, await TipAsync(page));
        await TapAsync(page, 200, 560);
        Assert.Equal(string.Empty, await TipAsync(page));
    }

    [BrowserTheory]
    [InlineData(ColorScheme.Light)]
    [InlineData(ColorScheme.Dark)]
    public async Task KeysFollowTheSchemeAndForcedColorsReducedMotionAndPrintAreSafe(ColorScheme scheme) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page("<meta name=\"color-scheme\" content=\"light dark\">" + Section(Lines(2, 10))), 1000, 700,
            configurePageAsync: page => page.EmulateMediaAsync(new() { ColorScheme = scheme, ReducedMotion = ReducedMotion.Reduce }));
        var page = session.Page;
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        var look = await page.EvaluateAsync<string[]>("""
            () => { const tip = document.getElementById('cfx-e-tip'), style = getComputedStyle(tip);
              return [style.backgroundColor, style.color, style.transitionDuration, getComputedStyle(tip.querySelector('.cfx-e-tip-key rect')).fill, document.querySelector('.cfx-h-stop').style.color]; }
            """);
        double Light(string color) { var parts = System.Text.RegularExpressions.Regex.Matches(color, "[\\d.]+").Select(match => double.Parse(match.Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return parts.Take(3).Average(); }
        Assert.Equal(scheme == ColorScheme.Light, Light(look[0]) > Light(look[1]));
        Assert.True(Math.Abs(Light(look[0]) - Light(look[1])) > 120, look[0] + " / " + look[1]);
        Assert.Equal("0s", look[2]);
        Assert.StartsWith("rgb", look[3], StringComparison.Ordinal);
        Assert.Equal(string.Empty, look[4]);
        if (Environment.GetEnvironmentVariable(EngineVariable) is null or "" or "chromium") {
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            Assert.NotEqual("none", await page.Locator(".cfx-h-line").EvaluateAsync<string>("node => getComputedStyle(node).stroke"));
            Assert.NotEqual("rgba(0, 0, 0, 0)", await page.Locator("#cfx-e-tip").EvaluateAsync<string>("node => getComputedStyle(node).borderTopColor"));
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
        }
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.Equal("none none", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.cfx-h-line')).display + ' ' + getComputedStyle(document.querySelector('.cfx-h-stop')).outlineStyle"));
    }

    [BrowserFact]
    public async Task APageUnderAFilesOnlyPolicyReportsNoViolation() {
        if (!Enabled) return;
        var page = "<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + ChartDataBlockTests.Render(Lines(2, 25)) + ChartDataBlockTests.Render(Timeline(2, 24)).Replace("chartforgex-chart", "chartforgex-chart other")
            + HtmlChartDataAssets.ReferenceMarkup(new HtmlAssetReferences(ExternalCspBrowserHarness.AssetPath)) + "</body></html>";
        var split = ExternalCspBrowserHarness.Split(page);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split, HtmlChartDataAssets.Files());
        await session.Page.Locator(".cfx-h-stop").FocusAsync();
        await session.Page.Keyboard.PressAsync("Home");
        Assert.StartsWith("2026-11-27 01:00", await TipAsync(session.Page), StringComparison.Ordinal);
        Assert.Equal(48, await session.Page.EvaluateAsync<int>("() => CfxEnhance.data(document.querySelectorAll('.chartforgex-widths')[1]).periods().length"));
        Assert.Equal("[] [] []", await session.Page.EvaluateAsync<string>("() => [__cfxCsp.violations, __cfxCsp.inline, __cfxCsp.errors].map(list => JSON.stringify(list)).join(' ')"));
        Assert.Equal(0, await session.Page.Locator("[style]").CountAsync());
    }

    [BrowserFact]
    public async Task AReaderLoadedAfterHoverStillMountsThePage() {
        if (!Enabled) return;
        var html = "<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + Section(Lines(1, 4)) + "</body></html>";
        await using var session = await OpenAsync(html, 1000, 700);
        var page = session.Page;
        await page.AddScriptTagAsync(new() { Content = HtmlChartDataAssets.HoverScript });
        Assert.Equal(0, await page.Locator(".cfx-h-stop").CountAsync());
        await page.AddScriptTagAsync(new() { Content = HtmlChartDataAssets.ReaderScript });
        Assert.Equal(1, await page.Locator(".cfx-h-stop").CountAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task APageOpenedFromDiskWorks() {
        if (!Enabled) return;
        var folder = Path.Combine(Path.GetTempPath(), "cfx-hover-" + Guid.NewGuid().ToString("N"));
        try {
            HtmlInteractiveAssetFiles.WriteTo(Path.Combine(folder, "assets"), HtmlChartDataAssets.Files());
            var file = Path.Combine(folder, "page.html");
            File.WriteAllText(file, "<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + Section(Lines(2, 25))
                + HtmlChartDataAssets.ReferenceMarkup(new HtmlAssetReferences("assets/")) + "</body></html>");
            await using var session = await HtmlTinkerX.HtmlBrowser.OpenSessionForNavigationAsync(new HtmlTinkerX.HtmlBrowserLaunchOptions { Browser = Engine, Headless = true, Timeout = 20000, ViewportWidth = 1000, ViewportHeight = 700 });
            await session.Page.GotoAsync(new Uri(file).AbsoluteUri);
            await session.Page.Locator(".cfx-h-stop").FocusAsync();
            await session.Page.Keyboard.PressAsync("End");
            Assert.StartsWith("2026-11-27 07:00", await TipAsync(session.Page), StringComparison.Ordinal);
            Assert.Equal(25, await session.Page.EvaluateAsync<int>("() => CfxEnhance.data(document.getElementById('a')).rows().length"));
        } finally {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheEnhanceRuntimeWorksBesideItInEitherOrder(bool enhanceFirst) {
        if (!Enabled) return;
        var enhanced = Lines(2, 10).Prepare(new VisualRenderContext(new VisualLayoutOptions(new VisualSize(640, 300), 8))).ToSvg(new VisualSvgOptions("enhanced").WithEnhanceHooks(includeData: true));
        var body = Section(Lines(2, 25)) + "<section id=\"b\">" + enhanced + "</section>";
        await using var session = await OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + body
            + (enhanceFirst ? HtmlEnhanceAssets.InlineMarkup() + HtmlChartDataAssets.InlineMarkup() : HtmlChartDataAssets.InlineMarkup() + HtmlEnhanceAssets.InlineMarkup()) + "</body></html>", 1000, 900);
        var page = session.Page;
        Assert.True(await page.EvaluateAsync<bool>("() => ['data', 'mount', 'unmount', 'enhance', 'scan', 'get', 'behaviour', 'tooltip'].every(name => typeof CfxEnhance[name] === 'function')"));
        Assert.Equal("crosshair", await page.EvaluateAsync<string>("() => document.querySelector('#b svg').cfx.behaviours.join('+')"));
        await page.Locator("#a .cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.StartsWith("2026-11-27 01:00", await TipAsync(page), StringComparison.Ordinal);
        await page.Locator("#b [data-cfx-mark][tabindex='0']").First.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Contains("corp-dc002", await TipAsync(page), StringComparison.Ordinal);
        Assert.Equal(0, await page.Locator(".cfx-h-line").CountAsync());
        await page.Locator("#a .cfx-h-stop").FocusAsync();
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        Assert.StartsWith("2026-11-27 01:00", await TipAsync(page), StringComparison.Ordinal);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AMonitoringPageAddsOneElementPerChartAtRest() {
        if (!Enabled) return;
        var charts = ChartDataBlockTests.MonitoringPage(lines: true).Concat(ChartDataBlockTests.MonitoringPage(lines: false))
            .Concat(Enumerable.Range(0, 6).Select(_ => CompactWidthSetTests.Heatmap(20, 31))).ToArray();
        async Task<int[]> Count(Func<Chart, string> render, string assets) {
            await using var session = await OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + string.Concat(charts.Select(render)) + assets + "</body></html>", 1000, 700);
            var rest = await session.Page.EvaluateAsync<int>("() => document.body.querySelectorAll('*').length");
            if (assets.Length == 0) return new[] { rest, rest };
            await session.Page.Locator(".cfx-h-stop").First.FocusAsync();
            await session.Page.Keyboard.PressAsync("Home");
            return new[] { rest, await session.Page.EvaluateAsync<int>("() => document.body.querySelectorAll('*').length") };
        }
        var renderer = new HtmlChartRenderer();
        var off = (await Count(chart => renderer.RenderWidths(chart, "chart"), string.Empty))[0];
        var data = (await Count(chart => ChartDataBlockTests.Render(chart, hover: false), string.Empty))[0];
        var hover = await Count(chart => ChartDataBlockTests.Render(chart), HtmlChartDataAssets.InlineMarkup());
        _output.WriteLine($"elements: {off} off, {data} with data, {hover[0]} with hover, {hover[1]} while ten series are shown");
        Assert.Equal(off + 36, data);
        // The three runtime elements, and one keyboard stop for each line chart.
        Assert.Equal(data + 3 + 18, hover[0]);
        Assert.True(hover[1] - hover[0] < 60);
    }
}
