using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Saved and connected latency/volume reports mount, read out both value axes and keep overlay captions readable.</summary>
public sealed class MixedReportChartBrowserTests {
    private const string Root = ".cfx-interactive-chart";

    [BrowserFact]
    public async Task SavedViewportKeepsALabelLeaderAttachedAtTheEdgeOfThePlot() {
        var chart = Chart.Create().Size(800, 300).Padding(64, 14, 20, 50).ShowHeader(false).Legend().DataLabels(false)
            .YAxis(y => y.Title("Y").Bounds(0, 10))
            .AddBar("Observed", Enumerable.Range(0, 20).Select(index => new ChartPoint(index, 10)))
            .AddHorizontalLine(5, "A detailed service level objective for every selected region and its monitored production services, "
                + "including all regional availability targets, response-time budgets and error-rate requirements");
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Zoom)), 980, 700);
        var endpoints = await session.Page.EvaluateAsync<double[]>("""
            () => {
                const root = document.querySelector('.cfx-interactive-chart');
                ChartForgeXCharts.mount(root).setViewport({y:{minimum:0,maximum:5.01}});
                const line = root.querySelector('[data-cfx-role=annotation-line]');
                const leader = root.querySelector('[data-cfx-role=annotation-label-leader]');
                return [line.getPointAtLength(0).y, leader.getPointAtLength(0).y];
            }
            """);
        Assert.Equal(endpoints[0], endpoints[1], 3);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedViewportClipsEventRangesAndReprojectsSecondaryThresholds() {
        var chart = MixedReportRecipe.Create("secondary-thresholds").Size(900, 460).SecondaryYAxis(y => y.Bounds(0, 300));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Zoom)), 980, 700);
        var page = session.Page;
        var start = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);
        var eventLine = page.Locator("[data-cfx-kind=VerticalLine][data-cfx-role=annotation]");
        var eventBand = page.Locator("[data-cfx-kind=VerticalBand] [data-cfx-role=annotation-band]");
        var threshold = page.Locator("[data-cfx-value-axis=Secondary] [data-cfx-role=annotation-line]");
        var fullThreshold = await threshold.GetAttributeAsync("d");
        var fullBand = await eventBand.GetAttributeAsync("width");
        Assert.True(await eventLine.IsVisibleAsync());
        await page.EvaluateAsync("""
            ([minimum, maximum]) => {
                const chart = ChartForgeXCharts.mount(document.querySelector('.cfx-interactive-chart'));
                chart.setViewport({ x: { minimum, maximum }, secondaryY: { minimum: 50, maximum: 250 } });
            }
            """, new[] { start.AddHours(32).ToOADate(), start.AddHours(44).ToOADate() });
        Assert.False(await eventLine.IsVisibleAsync());
        var positions = await page.EvaluateAsync<double[]>("""
            () => {
                const root = document.querySelector('.cfx-interactive-chart');
                const plot = JSON.parse(root.dataset.cfxPreparedChart).dataProjection.plotBounds;
                const band = root.querySelector('[data-cfx-kind=VerticalBand] [data-cfx-role=annotation-band]').getBBox();
                const line = root.querySelector('[data-cfx-value-axis=Secondary] [data-cfx-role=annotation-line]').getBBox();
                return [(band.x - plot.x) / plot.width, band.width / plot.width, (line.y - plot.y) / plot.height];
            }
            """);
        Assert.Equal(0, positions[0], 4);
        Assert.Equal(2d / 12, positions[1], 4);
        Assert.Equal(.75, positions[2], 4);
        await page.EmulateMediaAsync(new() { ReducedMotion = Microsoft.Playwright.ReducedMotion.Reduce });
        await page.Locator("[data-cfx-reset],[data-cfx-zoom-reset]").ClickAsync();
        Assert.True(await eventLine.IsVisibleAsync());
        Assert.Equal(fullThreshold, await threshold.GetAttributeAsync("d"));
        Assert.Equal(fullBand, await eventBand.GetAttributeAsync("width"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("latency-volume", false, 980)]
    [InlineData("secondary-thresholds", true, 980)]
    [InlineData("secondary-thresholds", false, 380)]
    public async Task SavedReportHoversBothAxesKeepsCaptionsApartAndAcceptsAConnectedWindow(string shape, bool dark, int width) {
        if (!Enabled) return;
        var mode = dark ? ThemeMode.Dark : ThemeMode.Light;
        Chart Create() => MixedReportRecipe.Create(shape, mode).Size(900, 460).Theme(VisualTheme.Graphite()).ThemeMode(mode);
        static void Configure(HtmlChartInteractionOptions options) {
            options.Interaction.Enable(ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan);
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
        }
        await using var session = await OpenAsync(Create().ToInteractiveHtmlPage(Configure), width, 700);
        var page = session.Page;
        Assert.Equal(1, await page.Locator(Root).CountAsync());
        Assert.Equal(shape == "secondary-thresholds" ? 2 : 0, await page.Locator("[data-cfx-role=annotation][data-cfx-value-axis=Secondary]").CountAsync());

        // One readout per value axis: the columns and the latency line.
        await MoveToAsync(page, "g[data-cfx-role=point][data-cfx-series-key=requests] >> nth=20");
        Assert.Contains("Requests", await TooltipTextAsync(page), StringComparison.Ordinal);
        await MoveAwayAsync(page);
        await MoveToAsync(page, "g[data-cfx-role=point][data-cfx-series-key=latency] >> nth=8");
        Assert.Contains("Latency", await TooltipTextAsync(page), StringComparison.Ordinal);
        await MoveAwayAsync(page);
        await AssertReadableAsync(page);

        // A connected host answers the zoom request with a native window of the same chart.
        await page.EvaluateAsync("""
            ()=>{window.chartController=ChartForgeXCharts.mount(document.querySelector('.cfx-interactive-chart'));
                window.controlled=[];window.nativeChanges=[];
                chartController.root.addEventListener('cfxviewportchange',event=>nativeChanges.push(event.detail));
                chartController.connectXViewport((request,signal)=>new Promise((resolve,reject)=>controlled.push({request,signal,resolve,reject})));}
            """);
        await page.Locator(Root).HoverAsync();
        await page.Locator("[data-cfx-zoom=in]").ClickAsync();
        await page.WaitForFunctionAsync("()=>controlled.length===1");
        var start = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);
        var window = new HtmlInteractiveChartRenderer().PrepareSection(Create(),
            new ChartCartesianViewport(x: new ChartAxisWindow(start.AddHours(8).ToOADate(), start.AddHours(36).ToOADate())), Configure);
        await page.EvaluateAsync("html=>controlled[0].resolve(html)", window.Html);
        await page.WaitForFunctionAsync("()=>nativeChanges.length===1");
        await SettlePresentationAsync(page);
        Assert.Equal(shape == "secondary-thresholds" ? 2 : 0, await page.Locator("[data-cfx-role=annotation][data-cfx-value-axis=Secondary]").CountAsync());
        await MoveToAsync(page, "g[data-cfx-role=point][data-cfx-series-key=latency] >> nth=12");
        Assert.Contains("Latency", await TooltipTextAsync(page), StringComparison.Ordinal);
        await MoveAwayAsync(page);
        await AssertReadableAsync(page);
        AssertNoConsoleErrors(session);
    }

    // Overlay captions stay apart from each other and from every axis caption, and inside the stage.
    private static async Task AssertReadableAsync(Microsoft.Playwright.IPage page) {
        var overlaps = await page.EvaluateAsync<string[]>("""
            ()=>{
                const box=node=>node.getBoundingClientRect(),stage=box(document.querySelector('.cfx-stage svg'));
                const plates=[...document.querySelectorAll('[data-cfx-role=annotation-label-backplate]')].filter(node=>getComputedStyle(node).visibility!=='hidden').map(box);
                const axes=[...document.querySelectorAll('[data-cfx-role=axis-y-label],[data-cfx-role=axis-secondary-y-label],[data-cfx-role=axis-x-label]')].map(box);
                const hit=(a,b)=>a.left<b.right-.5&&a.right>b.left+.5&&a.top<b.bottom-.5&&a.bottom>b.top+.5;
                const problems=[];
                plates.forEach((plate,index)=>{
                    if(plate.left<stage.left-.5||plate.right>stage.right+.5)problems.push('caption '+index+' leaves the stage');
                    plates.slice(index+1).forEach((other,offset)=>{if(hit(plate,other))problems.push('captions '+index+'/'+(index+offset+1)+' overlap');});
                    axes.forEach((axis,axisIndex)=>{if(hit(plate,axis))problems.push('caption '+index+' covers axis caption '+axisIndex);});
                });
                return problems;
            }
            """);
        Assert.Empty(overlaps);
    }
}
