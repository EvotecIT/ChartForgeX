using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class InteractiveFrameAlignmentBrowserTests {
    [BrowserTheory]
    [InlineData(HtmlChartFrameAlignment.Center, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band, false)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band, false)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Band, false)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Compact, true)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Readable, HtmlChartToolbarLayout.Compact, true)]
    [InlineData(HtmlChartFrameAlignment.Start, HtmlChartResponsiveLayout.Adaptive, HtmlChartToolbarLayout.Compact, false)]
    [InlineData(HtmlChartFrameAlignment.End, HtmlChartResponsiveLayout.Adaptive, HtmlChartToolbarLayout.Compact, false)]
    public async Task SplitFragmentAlignsItsFrameOnAWideHost(HtmlChartFrameAlignment alignment, HtmlChartResponsiveLayout layout,
        HtmlChartToolbarLayout toolbar, bool rightToLeft) {
        var renderer = new HtmlInteractiveChartRenderer();
        var fragment = renderer.RenderFragment(InteractiveFrameAlignmentTests.Chart(), options => {
            options.FrameAlignment = alignment;
            options.ResponsiveLayout = layout;
            options.Toolbar = toolbar;
            options.Localization.Direction = rightToLeft ? HtmlChartTextDirection.RightToLeft : HtmlChartTextDirection.LeftToRight;
        });
        var following = renderer.RenderFragment(InteractiveFrameAlignmentTests.Chart(), options => options.IdScope = "following-chart");
        // A later self-contained fragment repeats the base stylesheet. The host stays LTR for all charts.
        var html = """
            <!doctype html><html dir="ltr"><head><meta charset="utf-8">
            <style>@layer host { body { margin: 0; } #host { width: 1400px; } .cfx-frame { margin-inline: 0; } }</style></head>
            <body><div id="host">
            """ + fragment + following + "</div></body></html>";
        var split = ExternalCspBrowserHarness.Split(html);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split, width: 1500, height: 600);
        var edges = await session.Page.EvaluateAsync<double[]>("""
            () => {
                const host = document.querySelector('#host').getBoundingClientRect();
                const section = document.querySelector('.cfx-interactive-chart').getBoundingClientRect();
                const frame = document.querySelector('.cfx-frame').getBoundingClientRect();
                return [frame.left - host.left, host.right - frame.right, (frame.left - section.left) - (section.right - frame.right)];
            }
            """);
        var (start, end) = rightToLeft ? (edges[1], edges[0]) : (edges[0], edges[1]);
        switch (alignment) {
            case HtmlChartFrameAlignment.Start:
                Assert.InRange(start, -0.5, 0.5);
                Assert.True(end > 400);
                break;
            case HtmlChartFrameAlignment.End:
                Assert.InRange(end, -0.5, 0.5);
                Assert.True(start > 400);
                break;
            default:
                Assert.InRange(edges[2], -1, 1);
                break;
        }
        await ExternalCspBrowserHarness.AssertCleanAsync(session.Page);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SplitPageLoadsSharedAlignmentForAnExplicitlyAlignedDrilldown(bool onDemand) {
        var assets = new HtmlAssetReferences(ExternalCspBrowserHarness.AssetPath) { IncludeIntegrity = true };
        HtmlChartInteractionOptions options = null!;
        var renderer = new HtmlInteractiveChartRenderer();
        var regions = InteractiveDrilldownTests.Regions("Q1");
        void Align(HtmlChartInteractionOptions chart) => chart.FrameAlignment = HtmlChartFrameAlignment.Start;
        var html = renderer.RenderPage(InteractiveDrilldownTests.Quarters(), configured => {
            options = configured;
            options.ExternalAssets = assets;
            if (onDemand) options.Drilldown.AddOnDemand("Q1");
            else options.Drilldown.Add("Q1", regions, configure: Align);
        });
        if (onDemand) {
            var style = HtmlInteractiveAssetFiles.ChartFrameAlignmentStyle;
            var section = renderer.PrepareSection(regions, configure: Align);
            html = html.Replace("</head>", $"<link rel=\"stylesheet\" href=\"{assets.BasePath}{style.FileName}\"></head>", StringComparison.Ordinal)
                .Replace("</body>", $"<template id=\"response\">{section.Html}</template></body>", StringComparison.Ordinal);
        }
        var split = HtmlExternalAssets.Split(html, assets);
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(split, HtmlInteractiveAssetFiles.Charts(options), width: 1500);
        var page = session.Page;
        if (onDemand) {
            await page.Locator("section.cfx-interactive-chart").EvaluateAsync("""
                root => root.addEventListener('cfxdrillrequest', event => {
                    const section = document.querySelector('#response').content.firstElementChild;
                    event.detail.respond(section.cloneNode(true));
                })
                """);
        }
        await page.Locator(".cfx-stage [data-cfx-drillable][data-cfx-x='1']").First.ClickAsync();
        var child = page.Locator("section[data-cfx-drill-level='1']");
        Assert.Equal("start", await child.GetAttributeAsync("data-cfx-frame-align"));
        double inset = await child.EvaluateAsync<double>("""
            child => child.querySelector('.cfx-frame').getBoundingClientRect().left
                - child.parentElement.getBoundingClientRect().left - parseFloat(getComputedStyle(child.parentElement).paddingLeft)
            """);
        Assert.InRange(inset, -0.5, 0.5);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }
}
