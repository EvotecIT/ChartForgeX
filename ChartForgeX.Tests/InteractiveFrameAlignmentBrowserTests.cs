using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class InteractiveFrameAlignmentBrowserTests {
    [BrowserTheory]
    [InlineData(HtmlChartFrameAlignment.Center, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band)]
    [InlineData(HtmlChartFrameAlignment.Center, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Compact)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Compact)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Compact)]
    [InlineData(HtmlChartFrameAlignment.Center, HtmlChartResponsiveLayout.Adaptive, HtmlChartToolbarLayout.Compact)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Adaptive, HtmlChartToolbarLayout.Compact)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Adaptive, HtmlChartToolbarLayout.Compact)]
    public async Task FramePlacementFollowsTheOptionOnAWideHost(HtmlChartFrameAlignment alignment, HtmlChartResponsiveLayout layout, HtmlChartToolbarLayout toolbar) {
        if (!Enabled) return;
        var fragment = new HtmlInteractiveChartRenderer().RenderFragment(InteractiveFrameAlignmentTests.Chart(), options => {
            options.FrameAlignment = alignment; options.ResponsiveLayout = layout; options.Toolbar = toolbar;
        });
        // A layered host rule, as a design system ships it, loses to the unlayered chart stylesheet.
        var html = "<!doctype html><html><head><meta charset=\"utf-8\"><style>@layer host { body { margin: 0; } #host { width: 1400px; } .cfx-frame { margin-inline: 0; } }</style></head>"
            + "<body><div id=\"host\">" + fragment + "</div></body></html>";
        await using var session = await OpenAsync(html, 1500, 600);
        var edges = await session.Page.EvaluateAsync<double[]>("()=>{const host=document.querySelector('#host').getBoundingClientRect(),section=document.querySelector('.cfx-interactive-chart').getBoundingClientRect(),frame=document.querySelector('.cfx-frame').getBoundingClientRect();return [frame.left-host.left,host.right-frame.right,frame.width,(frame.left-section.left)-(section.right-frame.right)];}");
        double start = edges[0], end = edges[1];
        Assert.True(edges[2] < 1000, "The 480px chart frame should not fill the 1400px host.");
        switch (alignment) {
            case HtmlChartFrameAlignment.Start: Assert.InRange(start, -0.5, 0.5); Assert.True(end > 400); break;
            case HtmlChartFrameAlignment.End: Assert.InRange(end, -0.5, 0.5); Assert.True(start > 400); break;
            // Center keeps today's placement: the frame is centered in the chart section, which starts at the host's edge.
            default: Assert.InRange(edges[3], -1.0, 1.0); break;
        }
        AssertNoConsoleErrors(session);
    }
}
