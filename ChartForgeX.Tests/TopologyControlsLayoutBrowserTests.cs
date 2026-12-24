using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class TopologyControlsLayoutBrowserTests {
    [BrowserTheory]
    // A drawing narrower than its controls, with and without the export buttons, on each side the controls can stand on.
    [InlineData(TopologyHtmlControlPlacement.TopLeft, false, 1440)]
    [InlineData(TopologyHtmlControlPlacement.TopLeft, true, 1440)]
    [InlineData(TopologyHtmlControlPlacement.TopLeft, true, 390)]
    [InlineData(TopologyHtmlControlPlacement.TopLeft, true, 180)]
    [InlineData(TopologyHtmlControlPlacement.TopRight, true, 390)]
    [InlineData(TopologyHtmlControlPlacement.BottomLeft, true, 390)]
    [InlineData(TopologyHtmlControlPlacement.BottomRight, true, 390)]
    [InlineData(TopologyHtmlControlPlacement.LeftRail, false, 390)]
    [InlineData(TopologyHtmlControlPlacement.RightRail, false, 390)]
    public async Task Controls_NarrowDrawing_StayOnOneLineBesideIt(TopologyHtmlControlPlacement placement, bool export, int width) {
        if (!Enabled) return;
        var chart = Chart();
        var options = new TopologyRenderOptions { IncludeLegend = false, Html = { ViewportControls = true, FullscreenControl = true, ExportControls = export, ControlPlacement = placement } };
        await using var session = await OpenAsync(new HtmlInteractiveTopologyRenderer().RenderPage(chart, options), width, 850);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>document.querySelector('[data-cfx-runtime-bound=true]')");

        string problems = await page.Locator(".cfx-topology-viewport").EvaluateAsync<string>(@"viewport=>{
            const box=e=>e.getBoundingClientRect(),controls=viewport.querySelector('.cfx-topology-controls'),bar=box(controls),drawing=box(viewport.querySelector(':scope>svg')),outer=box(viewport);
            const buttons=[...controls.querySelectorAll('button')],bounds=buttons.map(box),problems=[];
            if(bar.left<drawing.right-.5&&bar.right>drawing.left+.5&&bar.top<drawing.bottom-.5&&bar.bottom>drawing.top+.5)problems.push('the controls cover the drawing');
            if(new Set(bounds.map(b=>Math.round(b.top))).size>1&&new Set(bounds.map(b=>Math.round(b.left))).size>1)problems.push('the controls wrap');
            if(bounds.some(b=>b.left<outer.left||b.right>outer.right+.5||b.top<outer.top||b.bottom>outer.bottom+.5))problems.push('a control is outside');
            if(bounds.some(b=>b.width<16))problems.push('a control is too small');
            buttons.forEach((button,i)=>{const icon=box(button.querySelector('svg')),b=bounds[i];if(icon.left<b.left-.5||icon.right>b.right+.5||icon.top<b.top||icon.bottom>b.bottom)problems.push('an icon is cut off')});
            return problems.join('; ')}");
        Assert.True(problems.Length == 0, problems);
        Assert.DoesNotContain(session.ConsoleLog, entry => entry.Type == HtmlTinkerX.HtmlConsoleMessageType.Error);
    }

    [BrowserTheory]
    [InlineData(TopologyHtmlControlPlacement.TopLeft)]
    [InlineData(TopologyHtmlControlPlacement.TopRight)]
    [InlineData(TopologyHtmlControlPlacement.BottomLeft)]
    [InlineData(TopologyHtmlControlPlacement.BottomRight)]
    [InlineData(TopologyHtmlControlPlacement.LeftRail)]
    [InlineData(TopologyHtmlControlPlacement.RightRail)]
    public async Task Placement_WithoutControls_ReservesNoSpace(TopologyHtmlControlPlacement placement) {
        if (!Enabled) return;
        var options = new TopologyRenderOptions { IncludeLegend = false, Html = { Interactions = false, ViewportControls = true, ControlPlacement = placement } };
        await using var session = await OpenAsync(new TopologyHtmlRenderer().RenderPage(Chart(), options), 390, 850);

        Assert.Equal(0, await session.Page.Locator(".cfx-topology-controls").CountAsync());
        Assert.Equal("0px 0px 0px 0px", await session.Page.Locator(".cfx-topology-viewport").EvaluateAsync<string>(
            "e=>{const s=getComputedStyle(e);return [s.paddingTop,s.paddingRight,s.paddingBottom,s.paddingLeft].join(' ')}"));
    }

    private static TopologyChart Chart() => TopologyChart.Create().Id("narrow-controls").Viewport(new TopologyViewport(190, 420)).Legend((TopologyLegend?)null)
        .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.TopToBottom)
        .AddAutoNode("stopped", "Stopped").AddAutoNode("running", "Running").AddAutoNode("paused", "Paused")
        .AddEdge("start", "stopped", "running", "start").AddEdge("pause", "running", "paused", "pause");
}
