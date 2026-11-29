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
}
