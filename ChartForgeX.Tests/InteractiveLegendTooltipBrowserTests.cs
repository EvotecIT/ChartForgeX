using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class InteractiveLegendTooltipBrowserTests {
    private static readonly string[] InternalFields = { "Role", "Kind", "legend item", "Series" };

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegendTooltip_FocusAndHover_SummarizesSeriesWithoutInternalFields(bool dark) {
        if (!Enabled) return;
        await using var session = await OpenAsync(StatusLines(dark).ToInteractiveHtmlPage());
        var page = session.Page;

        await page.Locator(Legend(1)).FocusAsync();
        AssertSummary(await TooltipTextAsync(page), "Warnings", "Latest (Sun)", "72");
        var colours = await page.EvaluateAsync<string[]>("() => [getComputedStyle(document.querySelector('.cfx-tooltip__swatch')).backgroundColor, getComputedStyle(document.querySelector('[data-cfx-role=\"series\"][data-cfx-series=\"1\"] [data-cfx-role=\"line\"]')).stroke]");
        await AssertCssColorsEqualAsync(page, colours[1], colours[0]);
        await page.Locator(Legend(1)).BlurAsync();

        // Moving across the legend must keep its summary instead of handing over to the plot crosshair.
        await MoveToAsync(page, Legend(2));
        await MoveToAsync(page, Legend(2), 3);
        AssertSummary(await TooltipTextAsync(page), "Failed", "Latest (Sun)", "11");
        Assert.True(await page.Locator(".cfx-crosshair").IsHiddenAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegendTooltip_BarSeries_SummarizesTotal(bool dark) {
        if (!Enabled) return;
        await using var session = await OpenAsync(SeverityBars(dark).ToInteractiveHtmlPage());
        var page = session.Page;
        await MoveToAsync(page, Legend(0));
        await MoveToAsync(page, Legend(0), 3);
        AssertSummary(await TooltipTextAsync(page), "Current", "Total", "450");
    }

    [BrowserTheory]
    [InlineData(4)]
    [InlineData(6_000)]
    public async Task LegendTooltip_ScatterSeries_CountsEveryPoint(int count) {
        if (!Enabled) return;
        var points = Enumerable.Range(0, count).Select(index => new ChartPoint(index, index * 37 % 101)).ToArray();
        var chart = Chart.Create().Size(640, 360).AddScatter("Findings", points)
            .AddScatter("Resolved", new[] { new ChartPoint(1, 3), new ChartPoint(2, 6) });
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage());
        var page = session.Page;
        await page.Locator(Legend(0)).FocusAsync();
        AssertSummary(await TooltipTextAsync(page), "Findings", "Points", count == 4 ? "4" : "6,000");
        await page.Locator(Legend(1)).FocusAsync();
        AssertSummary(await TooltipTextAsync(page), "Resolved", "Points", "2");
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task LegendTooltip_Summaries_UseTheTranslatedWords() {
        if (!Enabled) return;
        static void Polish(HtmlChartInteractionOptions options) {
            options.Localization[HtmlChartText.LegendTotal] = "Razem";
            options.Localization[HtmlChartText.LegendLatestAt] = "Ostatnia ({label})";
            options.Localization[HtmlChartText.LegendPoints] = "Punkty";
        }
        var scatter = Chart.Create().Size(640, 360).AddScatter("Wyniki", new[] { new ChartPoint(1, 3), new ChartPoint(2, 6) }).AddScatter("Plan", new[] { new ChartPoint(1, 5) });
        foreach (var (chart, name, label, value) in new[] {
            (SeverityBars(false), "Current", "Razem", "450"), (StatusLines(false), "Warnings", "Ostatnia (Sun)", "72"), (scatter, "Wyniki", "Punkty", "2") }) {
            await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Polish));
            await session.Page.Locator(Legend(name == "Warnings" ? 1 : 0)).FocusAsync();
            AssertSummary(await TooltipTextAsync(session.Page), name, label, value);
        }
    }

    private static void AssertSummary(string tooltip, string name, string label, string value) {
        var lines = tooltip.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(new[] { name, label, value }, lines);
        foreach (var field in InternalFields) Assert.DoesNotContain(field, tooltip, StringComparison.Ordinal);
    }
}
