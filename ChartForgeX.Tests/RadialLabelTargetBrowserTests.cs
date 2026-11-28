using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class RadialLabelTargetBrowserTests {
    [BrowserTheory]
    [InlineData(ChartSeriesKind.Pie, false)]
    [InlineData(ChartSeriesKind.Pie, true)]
    [InlineData(ChartSeriesKind.Donut, false)]
    [InlineData(ChartSeriesKind.Donut, true)]
    [InlineData(ChartSeriesKind.RadialBar, false)]
    [InlineData(ChartSeriesKind.RadialBar, true)]
    [InlineData(ChartSeriesKind.RadialColumn, false)]
    [InlineData(ChartSeriesKind.RadialColumn, true)]
    [InlineData(ChartSeriesKind.Polar, false)]
    [InlineData(ChartSeriesKind.Polar, true)]
    [InlineData(ChartSeriesKind.Radar, false)]
    [InlineData(ChartSeriesKind.Radar, true)]
    [InlineData(ChartSeriesKind.PolarArea, false)]
    [InlineData(ChartSeriesKind.PolarArea, true)]
    public async Task PaintedCaptionUsesItsNativeObservationWithoutAddingAnObservationOrInferringEmptySpace(ChartSeriesKind kind, bool outside) {
        if (!Enabled) return;
        var chart = Create(kind, outside);
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(), outside ? 720 : 430, 510);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.cfxLabelEvents=[]; const root=document.querySelector('.cfx-interactive-chart'); for(const type of ['cfxhover','cfxselect']) root.addEventListener(type,event=>window.cfxLabelEvents.push({type,detail:event.detail})); }");
        var (x, y, markId) = await PaintedPointAsync(page.Locator(".cfx-interactive-chart"), "[data-cfx-role='data-label'],[data-cfx-role='radial-data-label'],[data-cfx-role='polar-data-label'],[data-cfx-role='radar-data-label']");
        await page.Mouse.MoveAsync((float)x, (float)y, new MouseMoveOptions { Steps = 4 });
        var hover = await page.Locator(".cfx-interactive-chart").GetAttributeAsync("data-cfx-hover-key");
        var tooltip = await TooltipTextAsync(page);
        await CaptureAsync(page, chart, kind, outside, new { hover, tooltip, hit = await page.EvaluateAsync<string>("p => { const hit=document.elementFromPoint(p.x,p.y); return hit?.closest('[data-cfx-role]')?.getAttribute('data-cfx-role') || hit?.tagName || ''; }", new { x, y }) });
        Assert.False(string.IsNullOrEmpty(tooltip));
        Assert.Matches("^series-0-point-[0-2]$", markId);
        var sourcePoint = markId["series-0-point-".Length..];
        var native = page.Locator($"[data-cfx-point='{sourcePoint}'][data-cfx-target-kind='point']");
        var value = await native.GetAttributeAsync("data-cfx-y") ?? await native.GetAttributeAsync("data-cfx-value");
        Assert.False(string.IsNullOrEmpty(value));
        Assert.Contains(value!, tooltip.Replace(",", string.Empty, StringComparison.Ordinal));
        var nativeIdentity = await native.GetAttributeAsync("data-cfx-target-id");
        Assert.False(string.IsNullOrEmpty(nativeIdentity));
        Assert.Contains(nativeIdentity!, hover!);
        Assert.False(string.IsNullOrEmpty(hover));
        // A caption may hand its observation to the polar guide; other radial families keep none.
        Assert.True(await page.Locator(".cfx-crosshair").EvaluateAsync<bool>(kind is ChartSeriesKind.Radar or ChartSeriesKind.Polar
            ? "node=>node.hidden||node.dataset.cfxCrosshairShape==='polar'" : "node=>node.hidden"));

        await MoveAwayAsync(page);
        var empty = await page.EvaluateAsync<double[]>("() => { const svg=document.querySelector('.cfx-stage svg'); const p=svg.createSVGPoint(); p.x=35; p.y=35; const screen=p.matrixTransform(svg.getScreenCTM()); return [screen.x,screen.y]; }");
        await page.Mouse.MoveAsync((float)empty[0], (float)empty[1]);
        Assert.Equal(string.Empty, await TooltipTextAsync(page));
        Assert.Null(await page.Locator(".cfx-interactive-chart").GetAttributeAsync("data-cfx-hover-key"));

        await page.Mouse.ClickAsync((float)x, (float)y);
        Assert.Equal("true", await native.GetAttributeAsync("aria-selected"));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.cfxLabelEvents.filter(event=>event.type==='cfxselect').length"));
        Assert.Equal(nativeIdentity, await page.EvaluateAsync<string>("() => window.cfxLabelEvents.find(event=>event.type==='cfxselect').detail.target.targetId"));
        Assert.Equal(3, await page.Locator("[data-cfx-point]").CountAsync());
        Assert.Equal(0, await page.Locator("[data-cfx-label-for][tabindex],[data-cfx-label-for][data-cfx-target-kind]").CountAsync());
        await native.FocusAsync(); await page.Keyboard.PressAsync("Space");
        Assert.Equal("false", await native.GetAttributeAsync("aria-selected"));
        Assert.Equal(2, await page.EvaluateAsync<int>("() => window.cfxLabelEvents.filter(event=>event.type==='cfxselect').length"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DashboardCaptionsResolveRepeatedPointIdsWithinTheirOwnScopedChart() {
        if (!Enabled) return;
        var first = Create(ChartSeriesKind.Pie, true).Title("First chart");
        var second = Create(ChartSeriesKind.Pie, true).Title("Second chart");
        second.Series[0].Points[0] = new ChartPoint(1, 850);
        var html = new[] { first, second }.ToInteractiveHtmlDashboardPage(options => {
            options.IdScope = "caption-dashboard";
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
        });
        await using var session = await OpenAsync(html, 1440, 760);
        var page = session.Page;
        await page.EvaluateAsync("() => { window.cfxLabelEvents=[]; document.querySelectorAll('.cfx-interactive-chart').forEach(root=>{ for(const type of ['cfxhover','cfxselect']) root.addEventListener(type,event=>window.cfxLabelEvents.push({type,chart:root.dataset.cfxChartId,detail:event.detail})); }); }");
        var roots = page.Locator(".cfx-interactive-chart");
        Assert.Equal(2, await roots.CountAsync());
        var ids = await page.EvaluateAsync<string[][]>("() => Array.from(document.querySelectorAll('.cfx-stage svg')).map(svg=>Array.from(svg.querySelectorAll('[id]')).map(node=>node.id))");
        Assert.Empty(ids[0].Intersect(ids[1], StringComparer.Ordinal));
        for (var index = 0; index < 2; index++) {
            await MoveAwayAsync(page);
            var root = roots.Nth(index); var peer = roots.Nth(1 - index);
            var peerSelection = await peer.Locator("[data-cfx-point='0'][data-cfx-target-kind='point']").GetAttributeAsync("aria-selected");
            var peerTip = await peer.Locator(".cfx-tooltip").EvaluateAsync<string>("tip=>JSON.stringify({hidden:tip.hidden,text:tip.innerText})");
            Assert.Equal("caption-dashboard-" + (index + 1), await root.GetAttributeAsync("data-cfx-chart-id"));
            var native = root.Locator("[data-cfx-point='0'][data-cfx-target-kind='point']");
            var nativeIdentity = await native.GetAttributeAsync("data-cfx-target-id");
            var (x, y, _) = await PaintedPointAsync(root, "[data-cfx-label-for='series-0-point-0']");
            await page.Mouse.MoveAsync((float)x, (float)y, new MouseMoveOptions { Steps = 4 });
            var tooltip = await root.EvaluateAsync<string>("root=>{const tip=root.querySelector('.cfx-tooltip');return tip&&!tip.hidden?tip.innerText:'';}");
            Assert.Contains(index == 0 ? "1200" : "850", tooltip.Replace(",", string.Empty, StringComparison.Ordinal));
            Assert.Contains(nativeIdentity!, (await root.GetAttributeAsync("data-cfx-hover-key"))!);
            Assert.Null(await peer.GetAttributeAsync("data-cfx-hover-key"));
            Assert.Equal(peerTip, await peer.Locator(".cfx-tooltip").EvaluateAsync<string>("tip=>JSON.stringify({hidden:tip.hidden,text:tip.innerText})"));
            await page.Mouse.ClickAsync((float)x, (float)y);
            Assert.Equal("true", await native.GetAttributeAsync("aria-selected"));
            Assert.Equal(index + 1, await page.EvaluateAsync<int>("() => window.cfxLabelEvents.filter(event=>event.type==='cfxselect').length"));
            Assert.Equal(3, await root.Locator("[data-cfx-point][data-cfx-target-kind='point']").CountAsync());
            Assert.Equal(0, await root.Locator("[data-cfx-label-for][tabindex]").CountAsync());
            Assert.Equal(peerSelection, await peer.Locator("[data-cfx-point='0'][data-cfx-target-kind='point']").GetAttributeAsync("aria-selected"));
        }
        var capture = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(capture)) {
            Directory.CreateDirectory(capture);
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(capture, "scoped-dashboard.png") });
            await File.WriteAllTextAsync(Path.Combine(capture, "scoped-dashboard.json"), JsonSerializer.Serialize(new { ids,
                events = await page.EvaluateAsync<JsonElement>("() => window.cfxLabelEvents") }, new JsonSerializerOptions { WriteIndented = true }));
        }
        AssertNoConsoleErrors(session);
    }

    internal static Chart Create(ChartSeriesKind kind, bool outside) {
        var chart = Chart.Create().Size(outside ? 640 : 360, outside ? 420 : 360)
            .Theme(VisualTheme.Graphite()).ThemeMode(outside ? ThemeMode.Light : ThemeMode.Dark)
            .FontFamily("Carlito").Legend(false).XLabels("North", "South", "East")
            .DataLabels().DataLabels(d => d.Placement(outside ? ChartDataLabelPlacement.Outside : ChartDataLabelPlacement.Inside));
        chart.Options.Raster.FontPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Fonts", "Carlito", "Carlito-Regular.ttf");
        chart.Options.ShowAxes = false; chart.Options.ShowGrid = false;
        // A full column's radial end can leave no collision-free room for a centred Outside candidate.
        if (outside && kind == ChartSeriesKind.RadialColumn) chart.DataLabels(d => d.Placement(ChartDataLabelPlacement.Right));
        var points = new[] { new ChartPoint(1, 1200), new ChartPoint(2, 300), new ChartPoint(3, 750) };
        chart.AddSeries(new ChartSeries(new ChartSeriesId("requests"), "Requests", kind, points));
        return chart.YAxis(y => y.Bounds(0, 1500));
    }

    // A fixed spot inside the first visible caption's box, which may fall between glyphs: the caption's hit area takes it.
    private static async Task<(double X, double Y, string MarkId)> PaintedPointAsync(ILocator root, string captions) {
        var hit = await root.EvaluateAsync<JsonElement>("""
            (root, captions) => {
                for (const caption of root.querySelectorAll(captions)) {
                    for (const ink of caption.querySelectorAll('[data-cfx-native-text-ink], text')) {
                        const box = ink.getBoundingClientRect();
                        if (!box.width || !box.height) continue;
                        return { x: box.x + box.width * .35, y: box.y + box.height * .45, mark: caption.closest('[data-cfx-label-for]')?.dataset.cfxLabelFor || '' };
                    }
                }
                return null;
            }
            """, captions);
        if (hit.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Caption was not painted.");
        return (hit.GetProperty("x").GetDouble(), hit.GetProperty("y").GetDouble(), hit.GetProperty("mark").GetString() ?? string.Empty);
    }

    // Finds, inside one outside caption's box, a spot on a painted glyph and a spot between glyphs that only the caption's
    // transparent hit area receives.
    private static async Task<JsonElement> GlyphAndGapPointsAsync(IPage page) => await page.EvaluateAsync<JsonElement>(@"() => {
        for (const area of document.querySelectorAll('.cfx-stage [data-cfx-label-for] > [data-cfx-role$=""data-label-hit""]')) {
            const source = area.closest('[data-cfx-label-for]'), ink = source.querySelector('[data-cfx-native-text-ink]');
            if (!ink) continue;
            const box = ink.getBoundingClientRect(); let glyph = null, gap = null;
            for (let row = 1; row < 8 && !(glyph && gap); row++) for (let column = 1; column < 24 && !(glyph && gap); column++) {
                const x = box.x + box.width * column / 24, y = box.y + box.height * row / 8, hit = document.elementFromPoint(x, y);
                if (!glyph && ink.contains(hit)) glyph = { x, y };
                if (!gap && hit === area) gap = { x, y };
            }
            if (glyph && gap) return { glyph, gap, mark: source.dataset.cfxLabelFor };
        }
        return null;
    }");

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Pie)]
    [InlineData(ChartSeriesKind.RadialBar)]
    [InlineData(ChartSeriesKind.RadialColumn)]
    [InlineData(ChartSeriesKind.Polar)]
    [InlineData(ChartSeriesKind.Radar)]
    public async Task PointerBetweenCaptionGlyphsShowsTheSameHoverAsAGlyph(ChartSeriesKind kind) {
        if (!Enabled) return;
        // Native contours keep the glyph ink on screen; an owned font would replace it with browser text.
        var html = Create(kind, true).ToInteractiveHtmlPage(options => options.TextPresentation = HtmlChartTextPresentation.NativeContours);
        await using var session = await OpenAsync(html, 720, 510);
        var page = session.Page; var root = page.Locator(".cfx-interactive-chart");
        var points = await GlyphAndGapPointsAsync(page);
        Assert.Equal(JsonValueKind.Object, points.ValueKind);
        async Task<(string? Hover, string Tooltip)> HoverAsync(string name) {
            await MoveAwayAsync(page);
            var point = points.GetProperty(name);
            await page.Mouse.MoveAsync((float)point.GetProperty("x").GetDouble(), (float)point.GetProperty("y").GetDouble(), new MouseMoveOptions { Steps = 4 });
            return (await root.GetAttributeAsync("data-cfx-hover-key"), await TooltipTextAsync(page));
        }
        var glyph = await HoverAsync("glyph");
        var gap = await HoverAsync("gap");
        Assert.False(string.IsNullOrEmpty(glyph.Hover));
        Assert.False(string.IsNullOrEmpty(glyph.Tooltip));
        Assert.Equal(glyph, gap);
        var native = page.Locator($"[data-cfx-point='{points.GetProperty("mark").GetString()!["series-0-point-".Length..]}'][data-cfx-target-kind='point']");
        Assert.Contains((await native.GetAttributeAsync("data-cfx-target-id"))!, gap.Hover!);
        // The hit area takes the pointer only: it is neither a tab stop nor announced.
        Assert.Equal(0, await page.Locator("[data-cfx-role$='data-label-hit'][tabindex],[data-cfx-role$='data-label-hit'][role],[data-cfx-role$='data-label-hit'][aria-label]").CountAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RadarCaptionGapHoversAndSelectsItsOwnPointWhenAnotherSeriesIsCloser() {
        if (!Enabled) return;
        var chart = Create(ChartSeriesKind.Radar, true).DataLabels(labels => labels.Placement(ChartDataLabelPlacement.Auto));
        chart.Options.ShowGrid = true;
        chart.AddRadar("Nearby", new[] { new ChartPoint(1, 1140), new ChartPoint(2, 340), new ChartPoint(3, 710) });
        chart.Series[1].ShowDataLabels(false);
        var html = chart.ToInteractiveHtmlPage(options => options.TextPresentation = HtmlChartTextPresentation.NativeContours);
        await using var session = await OpenAsync(html, 720, 510);
        var page = session.Page;
        var root = page.Locator(".cfx-interactive-chart");
        var gap = await root.EvaluateAsync<JsonElement>("""
            root => {
                const area = root.querySelector('[data-cfx-label-for="series-0-point-0"] > [data-cfx-role="radar-data-label-hit"]');
                if (!area) return null;
                const point = series => {
                    const box = root.querySelector(`[data-cfx-role="radar-point-source"][data-cfx-series="${series}"][data-cfx-point="0"]`).getBoundingClientRect();
                    return { x: box.x + box.width / 2, y: box.y + box.height / 2 };
                };
                const own = point(0), nearby = point(1), box = area.getBoundingClientRect();
                for (let row = 1; row < 8; row++) for (let column = 1; column < 16; column++) {
                    const x = box.x + box.width * column / 16, y = box.y + box.height * row / 8;
                    if (document.elementFromPoint(x, y) === area && Math.hypot(x - nearby.x, y - nearby.y) + 1 < Math.hypot(x - own.x, y - own.y))
                        return { x, y };
                }
                return null;
            }
            """);
        Assert.Equal(JsonValueKind.Object, gap.ValueKind);
        var x = gap.GetProperty("x").GetSingle(); var y = gap.GetProperty("y").GetSingle();
        var own = root.Locator("[data-cfx-role=radar-point-source][data-cfx-series='0'][data-cfx-point='0']");
        var nearby = root.Locator("[data-cfx-role=radar-point-source][data-cfx-series='1'][data-cfx-point='0']");
        await page.Mouse.MoveAsync(x, y);
        Assert.Contains("Requests", await TooltipTextAsync(page));
        Assert.Contains((await own.GetAttributeAsync("data-cfx-target-id"))!, (await root.GetAttributeAsync("data-cfx-hover-key"))!);
        await page.Mouse.ClickAsync(x, y);
        Assert.Equal("true", await own.GetAttributeAsync("aria-selected"));
        Assert.NotEqual("true", await nearby.GetAttributeAsync("aria-selected"));
        AssertNoConsoleErrors(session);
    }

    private static async Task CaptureAsync(IPage page, Chart chart, ChartSeriesKind kind, bool outside, object state) {
        var capture = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(capture)) return;
        Directory.CreateDirectory(capture);
        var stem = Path.Combine(capture, kind + (outside ? "-outside" : "-inside"));
        await File.WriteAllTextAsync(stem + ".svg", chart.ToSvg());
        await File.WriteAllBytesAsync(stem + "-native.png", chart.ToPng());
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = stem + ".png" });
        await File.WriteAllTextAsync(stem + ".json", JsonSerializer.Serialize(new { state,
            events = await page.EvaluateAsync<JsonElement>("() => window.cfxLabelEvents") }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
