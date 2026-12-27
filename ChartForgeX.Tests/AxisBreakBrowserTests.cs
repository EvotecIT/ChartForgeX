using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Hover, brushing and declined zoom on a page whose axes have breaks.</summary>
public sealed class AxisBreakBrowserTests {
    private const string Chart1 = ".cfx-interactive-chart";

    // Screen positions of source values, read from native projection rather than from the runtime under test.
    private static async Task<(float X, float Y)> ScreenAsync(IPage page, Chart chart, double x, double y) {
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var at = await page.Locator(Chart1).EvaluateAsync<double[]>("(root,p)=>{const q=new DOMPoint(p[0],p[1]).matrixTransform(root.querySelector('.cfx-stage svg').getScreenCTM());return [q.x,q.y]}",
            new[] { prepared.XProjection!.Project(x), prepared.YProjection!.Project(y) });
        return ((float)at[0], (float)at[1]);
    }

    private static Chart Broken(bool reversed) => Chart.Create().Size(700, 360).ShowHeader(false).Legend(false)
        .AddLine("Load", new[] { new ChartPoint(0, 10), new ChartPoint(10, 20), new ChartPoint(200, 900), new ChartPoint(210, 15) })
        .XAxis(axis => axis.Bounds(0, 210).Break(20, 190).Reversed(reversed)).YAxis(axis => axis.Bounds(0, 920).Break(40, 860));

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HoverReportsTheSampleBeyondTheBreak(bool reversed) {
        if (!Enabled) return;
        var chart = Broken(reversed);
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => options.Interaction.Enable(ChartInteractionFeatures.Tooltips)), 900, 560);
        var page = session.Page; var at = await ScreenAsync(page, chart, 200, 900);
        await page.Mouse.MoveAsync(at.X - 1, at.Y + 1);
        await page.WaitForFunctionAsync("()=>/900/.test(document.querySelector('.cfx-tooltip')?.innerText||'')");
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABrushAcrossTheBreakReturnsSourceValuesOnBothSides(bool reversed) {
        if (!Enabled) return;
        var chart = Broken(reversed);
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.Interaction.Enable(ChartInteractionFeatures.Brush); options.Interaction.BrushAxis = ChartBrushAxis.XY;
        }), 900, 560);
        var page = session.Page; var from = await ScreenAsync(page, chart, 5, 10); var to = await ScreenAsync(page, chart, 205, 890);
        await page.Locator(Chart1).HoverAsync(new LocatorHoverOptions { Position = new Position { X = 1, Y = 1 } });
        await page.Locator("[data-cfx-mode-button=brush]").ClickAsync();
        // The raw end values, before a brush widens to the enclosing ticks.
        await page.Locator(Chart1).EvaluateAsync("""
            root=>{root._cfxDataProjection.x.displayTicks=[];root._cfxDataProjection.y.displayTicks=[];root._cfxDataProjection.x.displayBounds=[];root._cfxDataProjection.y.displayBounds=[];
              root.addEventListener('cfxbrush',event=>window.broken=event.detail,{once:true})}
            """);
        await page.Mouse.MoveAsync(from.X, from.Y); await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(to.X, to.Y, new MouseMoveOptions { Steps = 4 }); await page.Mouse.UpAsync();
        var range = (await page.EvaluateAsync<JsonElement>("()=>JSON.parse(JSON.stringify(window.broken.range))"));
        Assert.Equal(5, range.GetProperty("x")[0].GetDouble(), .5); Assert.Equal(205, range.GetProperty("x")[1].GetDouble(), .5);
        Assert.Equal(10, range.GetProperty("y")[0].GetDouble(), .8); Assert.Equal(890, range.GetProperty("y")[1].GetDouble(), .8);
    }

    [BrowserFact]
    public async Task ASavedPageDeclinesZoomAndKeepsTheBreakVisible() {
        if (!Enabled) return;
        await using var session = await OpenAsync(Broken(false).ToInteractiveHtmlPage(options => options.Interaction.Enable(ChartInteractionFeatures.Zoom)), 900, 560);
        Assert.Equal("true", await session.Page.Locator(Chart1).GetAttributeAsync("data-cfx-zoom-declined"));
        Assert.Equal(2, await session.Page.Locator(".cfx-stage [data-cfx-role=axis-break]").CountAsync());
    }
}
