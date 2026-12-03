using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Rendering;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class DataTableNumberBrowserTests {
    // A reader opening "View chart data" and a host building its table from the data block both see every digit, grouped.
    [BrowserFact]
    public async Task ShowDataReadsLargeBarValuesInFullUnderTheCategoryHeading() {
        if (!Enabled) return;
        var chart = HtmlDataTableTests.LargeCategoryBars("bar");
        var fragment = new HtmlChartRenderer().RenderFragment(chart, new VisualSvgOptions("visits"), ChartDataTableMode.Details);
        var block = ChartDataBlockTests.Render(chart, hover: false);
        await using var session = await OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + fragment
            + "<section id=\"block\">" + block + "</section>" + HtmlChartDataAssets.InlineMarkup(hover: false) + "</body></html>", 600, 600);
        var page = session.Page;
        await page.Locator("summary").ClickAsync();
        Assert.True(await page.Locator("table").IsVisibleAsync());
        Assert.Equal("Browser", await page.Locator("thead th").First.InnerTextAsync());
        Assert.Equal(new[] { "15,618", "512", "1,234,567" }, await page.Locator("tbody td:nth-child(2)").AllInnerTextsAsync());
        Assert.Equal(new[] { "15,618", "512", "1,234,567" }, await page.EvaluateAsync<string[]>(
            "() => CfxEnhance.data(document.getElementById('block')).rows().map(row => row.cells[0].text)"));
        AssertNoConsoleErrors(session);
    }
}
