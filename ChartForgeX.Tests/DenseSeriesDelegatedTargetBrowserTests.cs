using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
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
    [InlineData(400, false)]
    [InlineData(600, true)]
    public async Task HoverSelectionAndKeyboardMatchOnBothBindingPaths(int pointsPerSeries, bool delegated) {
        if (!Enabled) return;
        await using var session = await OpenAsync(Page(pointsPerSeries), 1400, 900);
        var page = session.Page;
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

    private static async Task AssertActivePointAsync(IPage page, int series, int point) {
        var actual = await page.EvaluateAsync<string[]>("() => { const node = document.activeElement.closest('[data-cfx-point]'); return node ? [node.dataset.cfxSeries, node.dataset.cfxPoint] : []; }");
        Assert.Equal(new[] { series.ToString(), point.ToString() }, actual);
    }

    private static string Page(int points) => Chart.Create().Size(1200, 600).Legend(false)
        .AddLine("North", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Sin(index * .02) * 30 + 60)))
        .AddLine("South", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Cos(index * .02) * 30 + 20)))
        .ToInteractiveHtmlPage(options => options.Interaction.Features =
            ChartInteractionFeatures.ReportReview | ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan);
}
