using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>The crosshair reads a bar at its value end, for the pointer and for keyboard focus.</summary>
public sealed class BarCrosshairBrowserTests {
    // Expected is the axis position the guide must mark, one per bar.
    [BrowserTheory]
    [InlineData("vertical", false, new double[] { 124, -60, 90 })]
    [InlineData("vertical", true, new double[] { 124, -60, 90 })]
    [InlineData("horizontal", false, new double[] { 124, -60, 90 })]
    [InlineData("horizontal", true, new double[] { 124, -60, 90 })]
    [InlineData("secondary", true, new double[] { 124, -60, 90 })]
    [InlineData("lollipop", false, new double[] { 124, -60, 90 })]
    [InlineData("unmarked lollipop", false, new double[] { 124, -60, 90 })]
    // A stacked segment is marked at its own outer end: 40 on top of 30, and -30 below the baseline.
    [InlineData("stacked", false, new double[] { 70, -30, 60 })]
    // A waterfall step is marked at the running level it reaches.
    [InlineData("waterfall", false, new double[] { 50, 80, 60 })]
    // A range bar's pill names its start.
    [InlineData("range", false, new double[] { 10, 20, 35 })]
    [InlineData("range", true, new double[] { 10, 20, 35 })]
    public async Task GuideMarksTheValueEndForPointerAndKeyboard(string shape, bool reversed, double[] expected) {
        if (!Enabled) return;
        var chart = Shape(shape);
        var axis = shape == "horizontal" ? chart.Options.XAxis : shape == "secondary" ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
        axis.Reversed = reversed; axis.Min = -100; axis.Max = 150;
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.Crosshair | ChartInteractionFeatures.KeyboardNavigation;
        }), 900, 560, waitForOwnedFonts: false);
        var page = session.Page;
        var series = shape == "stacked" ? 1 : 0;
        for (var index = 0; index < expected.Length; index++) {
            var mark = "[data-cfx-target-id][data-cfx-series=\"" + series + "\"][data-cfx-point=\"" + index + "\"]:not([data-cfx-role=legend-item])";
            await MoveToAsync(page, mark);
            AssertAt(expected[index], await GuideAsync(page, shape == "horizontal", reversed));
            Assert.NotEqual("", await TooltipTextAsync(page));
            await MoveAwayAsync(page);
            await page.Locator(mark).First.EvaluateAsync("node=>node.focus({focusVisible:true})");
            AssertAt(expected[index], await GuideAsync(page, shape == "horizontal", reversed));
            await page.EvaluateAsync("()=>document.activeElement.blur()");
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ABarCutByAZoomedWindowKeepsItsGuideAtThePlotEdge() {
        if (!Enabled) return;
        var chart = Shape("vertical").YAxis(y => y.Bounds(-100, 150));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.Crosshair | ChartInteractionFeatures.Zoom;
        }), 900, 560);
        var page = session.Page;
        await page.EvaluateAsync("()=>ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).setYWindow(0,100)");
        var bar = await BoxAsync(page, Point(0, 0));
        await page.Mouse.MoveAsync(bar.X + bar.Width / 2, bar.Y + bar.Height * .6f, new MouseMoveOptions { Steps = 4 });
        Assert.Equal(0, await page.Locator(".cfx-crosshair").EvaluateAsync<double>("node=>parseFloat(node.style.getPropertyValue('--cfx-crosshair-y'))"), 1);
        Assert.Equal("124", await page.Locator("[data-cfx-axis-value=y].cfx-crosshair__axis-value").TextContentAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ABarStillGrowingInIsReadAtItsFinalEnd() {
        if (!Enabled) return;
        var chart = Shape("vertical").YAxis(y => y.Bounds(-100, 150));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.Crosshair | ChartInteractionFeatures.KeyboardNavigation;
        }), 900, 560, waitForOwnedFonts: false);
        var page = session.Page;
        await page.Locator(Point(0, 0)).First.EvaluateAsync("""
            node=>{
                // The entrance grows a bar from its baseline.
                const box=node.getBBox(),origin={transformBox:'view-box',transformOrigin:'0 '+(box.y+box.height)+'px'};
                node.animate([{...origin,transform:'scaleY(.04)'},{...origin,transform:'none'}],{id:'cfx-enter',duration:60000});
                node.focus({focusVisible:true});
            }
            """);
        AssertAt(124, await GuideAsync(page, false, false));
        AssertNoConsoleErrors(session);
    }

    private static void AssertAt(double expected, double actual) => Assert.InRange(actual, expected - 1.5, expected + 1.5);

    // Reads the guide's value coordinate back through the fixed -100..150 axis.
    private static Task<double> GuideAsync(IPage page, bool horizontal, bool reversed) => page.EvaluateAsync<double>("""
        ({horizontal,reversed})=>{
            const guide=document.querySelector('.cfx-crosshair');
            if(guide.hidden) throw new Error('The guide is hidden');
            const at=parseFloat(guide.style.getPropertyValue(horizontal?'--cfx-crosshair-x':'--cfx-crosshair-y'));
            let ratio=at/(horizontal?guide.clientWidth:guide.clientHeight);
            if(!horizontal) ratio=1-ratio;
            if(reversed) ratio=1-ratio;
            return -100+ratio*250;
        }
        """, new { horizontal, reversed });

    private static Chart Shape(string shape) {
        var chart = Chart.Create().Size(800, 440).Legend(false);
        ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();
        switch (shape) {
            case "horizontal": return chart.AddHorizontalBar("Readings", Points(124, -60, 90));
            case "lollipop": return chart.AddLollipop("Readings", Points(124, -60, 90));
            case "unmarked lollipop":
                chart.AddLollipop("Readings", Points(124, -60, 90));
                chart.Series[0].Markers.Enabled = false;
                return chart;
            case "waterfall": return chart.AddWaterfall("Steps", Points(50, 30, -20));
            case "range": return chart.AddRangeBar("Ranges", new[] { new ChartInterval(1, 10, 30), new ChartInterval(2, 20, 60), new ChartInterval(3, 35, 90) });
            case "stacked":
                chart.Options.Bars.Mode = ChartBarMode.Stacked;
                return chart.AddBar("First", Points(30, 40, 20)).AddBar("Second", Points(40, -30, 40));
            case "secondary":
                chart.AddBar("Readings", Points(124, -60, 90));
                chart.Series[0].ValueAxis = ChartAxisSide.Secondary;
                return chart;
            default: return chart.AddBar("Readings", Points(124, -60, 90));
        }
    }
}
