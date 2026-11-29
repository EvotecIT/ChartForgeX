using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>
/// A drawing with 1,000 or more targets binds one listener per event type on its SVG and creates line hover markers on
/// demand. Below that it binds every target directly. Both paths must hover, select and navigate by keyboard alike.
/// </summary>
public sealed class DenseSeriesDelegatedTargetBrowserTests {
    private const string DataStop = "[data-cfx-keyboard-component='data'][tabindex='0']";

    [BrowserTheory]
    [InlineData(498, false)]
    [InlineData(500, true)]
    public async Task HoverSelectionAndKeyboardMatchOnBothBindingPaths(int pointsPerSeries, bool delegated) {
        if (!Enabled) return;
        await using var session = await OpenAsync(LineChart(pointsPerSeries).ToInteractiveHtmlPage(Configure), 1400, 900);
        var page = session.Page;
        await AssertInteractionsAsync(page, pointsPerSeries, delegated);

        await page.Keyboard.PressAsync("Escape");
        await page.EvaluateAsync("() => document.activeElement.blur()");
        await MoveAwayAsync(page);
        var updatedPoints = delegated ? 498 : 500;
        var section = LineChart(updatedPoints).ToInteractiveHtmlFragmentWithoutAssets(Configure);
        await page.EvaluateAsync("html => ChartForgeXCharts.mount('.cfx-interactive-chart').update(html)", section);
        await AssertInteractionsAsync(page, updatedPoints, !delegated);
        AssertNoConsoleErrors(session);
    }

    private static async Task AssertInteractionsAsync(IPage page, int pointsPerSeries, bool delegated) {
        Assert.Equal(delegated, await page.EvaluateAsync<bool>("() => document.querySelector('.cfx-interactive-chart')._cfxDelegatedTargets === true"));
        // On demand, a dense line holds no markers until an observation needs one.
        Assert.Equal(delegated ? 0 : pointsPerSeries * 2, await page.Locator(".cfx-prepared-point-marker").CountAsync());

        var target = Point(0, pointsPerSeries / 2);
        var label = await page.Locator(target).GetAttributeAsync("data-cfx-label");
        await MoveToAsync(page, target);
        await page.WaitForFunctionAsync("label => { const tip = document.querySelector('.cfx-tooltip'); return !!tip && !tip.hidden && tip.textContent.includes(label); }", label);
        Assert.Contains("cfx-hovered", await page.Locator(target).GetAttributeAsync("class") ?? string.Empty);
        await page.WaitForFunctionAsync("selector => { const marker = document.querySelector(selector + ' > .cfx-prepared-point-marker'); return !!marker && getComputedStyle(marker).opacity === '1'; }", target);

        await MoveAwayAsync(page);
        await page.WaitForFunctionAsync("() => !document.querySelector('[data-cfx-point].cfx-hovered') && document.querySelector('.cfx-tooltip').hidden");

        await page.Locator(target).ClickAsync(new() { Force = true });
        Assert.Equal("true", await page.Locator(target).GetAttributeAsync("aria-selected"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(0, await page.Locator("[data-cfx-point][aria-selected='true']").CountAsync());

        // The data stop follows the clicked observation, on either path.
        await page.Locator(DataStop).FocusAsync();
        var start = int.Parse(await page.Locator(DataStop).GetAttributeAsync("data-cfx-point") ?? "-1");
        Assert.InRange(start, pointsPerSeries / 2 - 5, pointsPerSeries / 2 + 5);
        await AssertActivePointAsync(page, 0, start);
        await page.Keyboard.PressAsync("ArrowRight");
        await AssertActivePointAsync(page, 0, start + 1);
        await page.Keyboard.PressAsync("ArrowDown");
        await AssertActivePointAsync(page, 1, start + 1);
        var next = Point(1, start + 1);
        var focused = await page.Locator(next).GetAttributeAsync("data-cfx-label");
        await page.WaitForFunctionAsync("label => { const tip = document.querySelector('.cfx-tooltip'); return !!tip && !tip.hidden && tip.textContent.includes(label); }", focused);
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("true", await page.Locator(next).GetAttributeAsync("aria-selected"));
        Assert.Equal(1, await page.Locator(next + " > .cfx-prepared-point-marker").CountAsync());
    }

    [BrowserFact]
    public async Task FirstSelectionOnDenseStackedAreaUsesTheZoomedMarkerPosition() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(1200, 600).Legend(false).YAxis(axis => axis.Bounds(0, 40))
            .AddStackedArea("North", Enumerable.Range(0, 500).Select(index => new ChartPoint(index, 10)))
            .AddStackedArea("South", Enumerable.Range(0, 500).Select(index => new ChartPoint(index, 20)));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            Configure(options);
            options.Motion.Enabled = false;
        }), 1400, 900);
        var page = session.Page;
        var target = Point(1, 220);
        var hit = target + " > [data-cfx-browser-hit-area]";
        var before = await BoxAsync(page, hit);
        await page.Locator(target).EvaluateAsync("""
            point => {
              const controller = ChartForgeXCharts.mount(point.closest('.cfx-interactive-chart'));
              controller.setXWindow(200, 240);
              controller.select({ sourcePoints: [{ seriesKey: point.dataset.cfxSeriesKey, index: 220 }] });
            }
            """);
        var projected = await BoxAsync(page, hit);
        var projectedX = projected.X + projected.Width / 2;
        Assert.True(Math.Abs(projectedX - (before.X + before.Width / 2)) > 10, "The viewport moved the observation.");
        var marker = page.Locator(target + " > .cfx-prepared-point-marker");
        await Assertions.Expect(marker).ToBeVisibleAsync();
        var box = await marker.BoundingBoxAsync();
        Assert.NotNull(box);
        Assert.InRange(Math.Abs((box.X + box.Width / 2) - projectedX), 0, 1);
        Assert.InRange(Math.Abs((box.Y + box.Height / 2) - (projected.Y + projected.Height / 2)), 0, 1);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ImmediateExportIncludesNewSelectionAndOmitsPreviouslyHoveredMarkers() {
        if (!Enabled) return;
        await using var session = await OpenAsync(LineChart(500).ToInteractiveHtmlPage(options => {
            Configure(options);
            options.Interaction.Enable(ChartInteractionFeatures.Export);
        }), 1400, 900);
        var page = session.Page;
        var hovered = Point(0, 150);
        await MoveToAsync(page, hovered);
        await Assertions.Expect(page.Locator(hovered + " > .cfx-prepared-point-marker")).ToBeVisibleAsync();
        await MoveAwayAsync(page);

        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator(Point(0, 250)).EvaluateAsync("""
            point => {
              const root = point.closest('.cfx-interactive-chart');
              const sourcePoint = { seriesKey: point.dataset.cfxSeriesKey, index: 250 };
              ChartForgeXCharts.mount(root).select({ sourcePoints: [sourcePoint] });
              root.querySelector('[data-cfx-export=svg]').click();
            }
            """));
        var svg = XDocument.Load(await download.PathAsync() ?? throw new InvalidOperationException("No exported SVG."));
        var markerPoints = svg.Descendants().Where(node => (string?)node.Attribute("class") == "cfx-prepared-point-marker")
            .Select(node => (string?)node.Parent?.Attribute("data-cfx-point"));
        Assert.Equal(new[] { "250" }, markerPoints);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DisposeClearsObservationDimmingDuringTheCall() {
        if (!Enabled) return;
        await using var session = await OpenAsync(LineChart(500).ToInteractiveHtmlPage(Configure), 1400, 900);
        var page = session.Page;
        // The graphite look fades no observation, so it never sets this flag.
        await page.EvaluateAsync("() => document.querySelector('.cfx-interactive-chart').removeAttribute('data-cfx-look')");
        await MoveToAsync(page, Point(0, 250));
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-interactive-chart').hasAttribute('data-cfx-hover-fade')");
        Assert.False(await page.EvaluateAsync<bool>("""
            () => {
              const root = document.querySelector('.cfx-interactive-chart');
              ChartForgeXCharts.mount(root).dispose();
              return root.hasAttribute('data-cfx-hover-fade');
            }
            """));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DenseTooltipReaderDelegatesAndReleasesPaintWhenDetached() {
        if (!Enabled) return;
        await using var session = await OpenAsync(LineChart(500).ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation;
            options.TextPresentation = HtmlChartTextPresentation.Browser;
        }), 1400, 900);
        var page = session.Page;
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('.cfx-interactive-chart')._cfxDelegatedTargets === true"));
        var point = Point(0, 250);
        await MoveToAsync(page, point);
        await Assertions.Expect(page.Locator(point + " > .cfx-prepared-point-marker")).ToBeVisibleAsync();
        var stop = page.Locator(DataStop);
        var series = int.Parse(await stop.GetAttributeAsync("data-cfx-series") ?? "-1");
        var index = int.Parse(await stop.GetAttributeAsync("data-cfx-point") ?? "-1");
        await stop.FocusAsync();
        await page.Keyboard.PressAsync("ArrowRight");
        await AssertActivePointAsync(page, series, index + 1);
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.Locator(".cfx-tooltip")).ToBeHiddenAsync();

        await page.EvaluateAsync("""
            () => {
              window.detachedChart = document.querySelector('.cfx-interactive-chart');
              window.detachedChart.remove();
            }
            """);
        await page.WaitForFunctionAsync("() => !window.detachedChart.hasAttribute('data-cfx-runtime-bound')");
        Assert.False(await page.EvaluateAsync<bool>("() => !!window.detachedChart.querySelector('.cfx-prepared-point-marker')"));
        AssertNoConsoleErrors(session);
    }

    // A dense scatter switches between series and shared hover on every crossing; the observation dimming flags must not.
    [BrowserFact]
    public async Task CrossingADenseScatterLeavesTheDimmingFlagsAlone() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Chart.Create().Size(1200, 600).Legend(false)
            .AddScatter("Signal", DenseSeriesScaleFixtures.Signal(2_000))
            .ToInteractiveHtmlPage(options => options.Interaction.Features = ChartInteractionFeatures.ReportReview), 1400, 900);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              const root = document.querySelector('.cfx-interactive-chart');
              window.denseFlags = { modes: new Set(), flags: 0 };
              new MutationObserver(records => records.forEach(record => {
                if (record.attributeName === 'data-cfx-hover-mode') window.denseFlags.modes.add(root.getAttribute('data-cfx-hover-mode'));
                else window.denseFlags.flags++;
              })).observe(root, { attributes: true, attributeFilter: ['data-cfx-hover-mode', 'data-cfx-hover-point-dim', 'data-cfx-hover-series-dim', 'data-cfx-hover-root-branch'] });
            }
            """);
        for (var index = 200; index < 2_000; index += 450) {
            var box = await BoxAsync(page, Point(0, index));
            var (x, y) = ((float)(box.X + box.Width / 2), (float)(box.Y + box.Height / 2));
            await page.Mouse.MoveAsync(x, y);
            await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
            await page.Mouse.MoveAsync(x, y > 450 ? y - 160 : y + 160);
            await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        }
        Assert.Contains("series", await page.EvaluateAsync<string[]>("() => [...window.denseFlags.modes]"));
        Assert.Contains("shared", await page.EvaluateAsync<string[]>("() => [...window.denseFlags.modes]"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.denseFlags.flags"));
        AssertNoConsoleErrors(session);
    }

    // Leaving the plot clears the hover and coming back sets it again. Neither may restyle the whole series.
    [BrowserFact]
    public async Task LeavingAndReenteringADenseScatterRestylesOnlyTheObservationsItReads() {
        if (!Enabled || Engine != HtmlBrowserEngine.Chromium) return; // Restyle counts come from the Chromium trace.
        const int points = 2_000;
        await using var session = await OpenAsync(Chart.Create().Size(1200, 600).Legend(false)
            .AddScatter("Signal", DenseSeriesScaleFixtures.Signal(points))
            .ToInteractiveHtmlPage(options => options.Interaction.Features = ChartInteractionFeatures.ReportReview), 1400, 900);
        var page = session.Page;
        var box = await BoxAsync(page, Point(0, 650));
        await page.Mouse.MoveAsync(5, 5);
        await FramesAsync(page);

        var cdp = await page.Context.NewCDPSessionAsync(page);
        var restyled = new List<int>();
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        cdp.Event("Tracing.dataCollected").OnEvent += (_, data) => {
            foreach (var entry in data!.Value.GetProperty("value").EnumerateArray())
                if (entry.GetProperty("name").GetString() == "UpdateLayoutTree" && entry.GetProperty("args").TryGetProperty("elementCount", out var count))
                    lock (restyled) restyled.Add(count.GetInt32());
        };
        cdp.Event("Tracing.tracingComplete").OnEvent += (_, _) => complete.TrySetResult();
        await cdp.SendAsync("Tracing.start", new Dictionary<string, object> { ["transferMode"] = "ReportEvents", ["categories"] = "devtools.timeline" });
        for (var crossing = 0; crossing < 2; crossing++) {
            await page.Mouse.MoveAsync((float)(box.X + box.Width / 2), (float)(box.Y + box.Height / 2));
            await page.WaitForFunctionAsync("() => document.querySelector('.cfx-interactive-chart').dataset.cfxHovering === 'true' && !!document.querySelector('[data-cfx-point].cfx-hovered')");
            await FramesAsync(page);
            await page.Mouse.MoveAsync(5, 5);
            await page.WaitForFunctionAsync("() => !document.querySelector('.cfx-interactive-chart').hasAttribute('data-cfx-hovering') && !document.querySelector('.cfx-hovered')");
            await FramesAsync(page);
        }
        await cdp.SendAsync("Tracing.end");
        await complete.Task.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.NotEmpty(restyled);
        Assert.True(restyled.Max() < points / 4, $"One style update restyled {restyled.Max()} elements of a {points}-point scatter.");
        AssertNoConsoleErrors(session);
    }

    private static Task FramesAsync(IPage page) =>
        page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");

    private static async Task AssertActivePointAsync(IPage page, int series, int point) {
        var actual = await page.EvaluateAsync<string[]>("() => { const node = document.activeElement.closest('[data-cfx-point]'); return node ? [node.dataset.cfxSeries, node.dataset.cfxPoint] : []; }");
        Assert.Equal(new[] { series.ToString(), point.ToString() }, actual);
    }

    private static Chart LineChart(int points) => Chart.Create().Size(1200, 600).Legend(false)
        .AddLine("North", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Sin(index * .02) * 30 + 60)))
        .AddLine("South", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Cos(index * .02) * 30 + 20)));

    private static void Configure(HtmlChartInteractionOptions options) => options.Interaction.Features =
        ChartInteractionFeatures.ReportReview | ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan;
}
