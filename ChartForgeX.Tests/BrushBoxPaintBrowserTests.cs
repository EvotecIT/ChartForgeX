using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>A finished brush tints the chart it covers and keeps a visible outline.</summary>
public sealed class BrushBoxPaintBrowserTests {
    [BrowserTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AFinishedBrushTintsTheChartBehindAVisibleBorder(bool dark, bool forcedColors) {
        if (!Enabled) return;
        await using var session = await OpenAsync(SeverityBars(dark).ToInteractiveHtmlPage(options => options.Interaction.Features = ChartInteractionFeatures.Brush | ChartInteractionFeatures.Selection), 900, 560);
        var page = session.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = dark ? ColorScheme.Dark : ColorScheme.Light, ForcedColors = forcedColors ? ForcedColors.Active : ForcedColors.None });
        await page.Locator(".cfx-stage").HoverAsync();
        await page.Locator("[data-cfx-mode-button=brush]").ClickAsync();
        var stage = await BoxAsync(page, ".cfx-stage");
        await page.Mouse.MoveAsync(stage.X + stage.Width * .3f, stage.Y + stage.Height * .4f);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(stage.X + stage.Width * .7f, stage.Y + stage.Height * .8f, new MouseMoveOptions { Steps = 5 });
        await page.Mouse.UpAsync();
        Assert.True(await page.Locator(".cfx-brush-box").IsVisibleAsync());
        // Canvas resolves any CSS colour syntax to its painted alpha.
        var alpha = await page.Locator(".cfx-brush-box").EvaluateAsync<double[]>("""
            node=>{const style=getComputedStyle(node),context=new OffscreenCanvas(1,1).getContext('2d',{willReadFrequently:true});
                return [style.backgroundColor,style.borderTopColor].map(color=>{context.clearRect(0,0,1,1);context.fillStyle=color;context.fillRect(0,0,1,1);return context.getImageData(0,0,1,1).data[3]/255;}).concat(parseFloat(style.borderTopWidth));}
            """);
        Assert.InRange(alpha[0], .05, .3);
        Assert.True(alpha[1] >= .5, "border alpha " + alpha[1]);
        Assert.True(alpha[2] >= 1);
        AssertNoConsoleErrors(session);
    }
}
