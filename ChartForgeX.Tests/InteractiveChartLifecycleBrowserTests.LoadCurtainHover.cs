using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class InteractiveChartLifecycleBrowserTests {
    // The load reveal's curtain sits beside the stage and never moves a mark, so removing it keeps the measured places.
    [BrowserFact]
    public async Task LoadCurtainRemovalKeepsMeasuredHoverPlaces() {
        if (!Enabled) return;
        await using var session = await OpenAsync("<!doctype html><html><body></body></html>", 1300, 760, configurePage: _ => { });
        var page = session.Page;
        // Holds the curtain's animation, so the first hover lands during the reveal however slowly the host runs.
        await page.EvaluateAsync("""
            () => { const animate = Element.prototype.animate;
              Element.prototype.animate = function (...args) { const motion = animate.apply(this, args);
                if (this.dataset?.cfxMotionCurtain !== undefined) { motion.pause(); window.curtainMotion = motion; } return motion; }; }
            """);
        var chart = Chart.Create().Size(1200, 600).Legend(false)
            .AddLine("Signal", Enumerable.Range(0, 2000).Select(index => new ChartPoint(index, Math.Sin(index / 60.0) * 40 + 100)));
        await page.SetContentAsync(chart.ToInteractiveHtmlPage(options => options.Interaction.Enable(ChartInteractionFeatures.Tooltips)), new() { Timeout = 60000 });
        await page.WaitForSelectorAsync(Root + "[data-cfx-runtime-bound=\"true\"]", new() { Timeout = 60000 });
        Assert.Equal("paused", await page.EvaluateAsync<string>("() => window.curtainMotion?.playState ?? 'none'"));

        await HoverPointAsync(page, 1000);
        await page.EvaluateAsync("""
            () => { const measure = Element.prototype.getBoundingClientRect; window.curtainPointMeasures = 0;
              Element.prototype.getBoundingClientRect = function () { if (this.matches('[data-cfx-point]')) window.curtainPointMeasures++; return measure.call(this); }; }
            """);
        await page.EvaluateAsync("() => window.curtainMotion.finish()");
        await page.WaitForFunctionAsync("() => !document.querySelector('[data-cfx-motion-curtain]')");
        await HoverPointAsync(page, 1001);
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        Assert.InRange(await page.EvaluateAsync<int>("() => window.curtainPointMeasures"), 0, 50);
        // The hover reads the point under the pointer, not a place measured before the curtain left.
        Assert.Equal(1, await page.Locator(PointTarget + "[data-cfx-point=\"1001\"].cfx-hovered").CountAsync());
    }

    [BrowserFact]
    public async Task NearestHoverFollowsBarGrowthWhileTheLoadCurtainIsStillPresent() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(800, 500).ShowHeader(false).Legend(false).DataLabels(false)
            .XAxis(x => x.Bounds(0, 10)).YAxis(y => y.Bounds(0, 100))
            .AddBar("Capacity", Enumerable.Range(1, 9).Select(x => new ChartPoint(x, 90)))
            .AddScatter("Comparison", new[] { new ChartPoint(5, 35), new ChartPoint(6, 35) });
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
            options.Tooltip.Range = HtmlChartTooltipRange.Nearest;
            options.Tooltip.Mode = HtmlChartTooltipMode.Single;
        }), 1000, 720, configurePageAsync: page => page.EvaluateAsync("""
            () => {
                const animate = Element.prototype.animate;
                window.barGrowth = [];
                Element.prototype.animate = function (frames, options) {
                    const animation = animate.call(this, frames, options);
                    if (options?.id === 'cfx-enter' && this.matches('[data-cfx-point],[data-cfx-motion-curtain]')) {
                        animation.pause();
                        animation.currentTime = 0;
                        if (this.hasAttribute('data-cfx-point')) window.barGrowth.push(animation);
                    }
                    return animation;
                };
            }
            """));
        var page = session.Page;
        var curtain = page.Locator("[data-cfx-motion-curtain]");
        Assert.Equal(9, await page.EvaluateAsync<int>("() => window.barGrowth.length"));
        var bar = Point(0, 4);
        var growingHeight = (await BoxAsync(page, bar)).Height;
        await HoverBesideBarAsync(Point(0, 3));

        await page.EvaluateAsync("""
            () => window.barGrowth.forEach(animation => {
                const { delay, duration } = animation.effect.getTiming();
                animation.currentTime = delay + duration / 4;
            })
            """);
        Assert.True((await BoxAsync(page, bar)).Height > growingHeight);
        await HoverBesideBarAsync(Point(0, 5));

        await page.EvaluateAsync("""
            async () => {
                window.barGrowth.forEach(animation => animation.finish());
                await Promise.all(window.barGrowth.map(animation => animation.finished));
            }
            """);
        Assert.Equal(1, await curtain.CountAsync());
        Assert.True((await BoxAsync(page, bar)).Height > growingHeight);
        await HoverBesideBarAsync(bar);
        AssertNoConsoleErrors(session);

        async Task HoverBesideBarAsync(string point) {
            var box = await BoxAsync(page, point + " [data-cfx-role='bar']");
            var position = new[] { (double)box.X + box.Width + 3, box.Y + box.Height / 2d };
            Assert.True(await page.EvaluateAsync<bool>("""
                ([x, y]) => {
                    const hit = document.elementFromPoint(x, y);
                    return !!hit?.closest('.cfx-stage') && !hit.closest('[data-cfx-target-kind]');
                }
                """, position));
            await page.Mouse.MoveAsync((float)position[0], (float)position[1]);
            await page.WaitForFunctionAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true))))");
            Assert.Contains("Capacity", await TooltipTextAsync(page), StringComparison.Ordinal);
            Assert.Equal(1, await page.Locator(point + ".cfx-hovered").CountAsync());
        }
    }
}
