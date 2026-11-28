using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Excel and PDF menu entries delegate to an OfficeIMO ChartForgeX adapter on the page. A stub stands in for it here.</summary>
public sealed class ChartOfficeExportBrowserTests {
    // Records each capture and returns a small Blob, exactly like the adapter's exportChartForgeX(capture, format).
    private const string StubAdapter = """
        () => { window.officeCalls = [];
            window.OfficeIMO = { exportChartForgeX: async (capture, format) => {
                window.officeCalls.push({ format, capture: JSON.parse(JSON.stringify(capture)) });
                return new Blob([format], { type: format === 'pdf' ? 'application/pdf' : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }); } }; }
        """;

    [BrowserFact]
    public async Task ExcelAndPdfAppearOnlyWithTheAdapterAndSendTypedSeriesCaptionsAndSvg() {
        if (!Enabled) return;
        var start = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc).ToOADate();
        var chart = Chart.Create().Size(640, 360).Title("Readings by day")
            .AddLine("Readings", new[] { new ChartPoint(start, 4), new ChartPoint(start + 1, 5.5), new ChartPoint(start + 2, 7) })
            .AddLine("Baseline", new[] { new ChartPoint(start, 3), new ChartPoint(start + 2, 6) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options), 700, 480);
        var page = session.Page;
        var menu = page.Locator(".cfx-chart-context-menu");

        await OpenMenuAsync(page);
        Assert.DoesNotContain("xlsx", await Actions(menu));
        await page.Keyboard.PressAsync("Escape");

        await page.EvaluateAsync(StubAdapter);
        await OpenMenuAsync(page);
        var labels = await menu.Locator("[role=menuitem]").AllTextContentsAsync();
        Assert.Equal(new[] { "Download Excel (.xlsx)", "Download PDF" },
            labels.SkipWhile(label => label != "Download Excel (.xlsx)").Take(2));
        var download = await page.RunAndWaitForDownloadAsync(() => menu.Locator("[data-cfx-context-action=xlsx]").ClickAsync());
        Assert.EndsWith(".xlsx", download.SuggestedFilename, StringComparison.Ordinal);

        var call = (await page.EvaluateAsync<JsonElement>("() => window.officeCalls")).EnumerateArray().Single();
        Assert.Equal("xlsx", call.GetProperty("format").GetString());
        var capture = call.GetProperty("capture");
        Assert.Equal(1, capture.GetProperty("version").GetInt32());
        Assert.Equal("date", capture.GetProperty("x").GetProperty("kind").GetString());
        Assert.False(capture.TryGetProperty("svg", out _), "Excel needs no SVG serialization");
        var series = capture.GetProperty("series").EnumerateArray().ToArray();
        Assert.Equal(new[] { "Readings", "Baseline" }, series.Select(item => item.GetProperty("name").GetString()));
        Assert.Equal(2, series.Select(item => item.GetProperty("id").GetString()).Distinct().Count());
        var readings = series[0].GetProperty("points").EnumerateArray().ToArray();
        // Time-axis instants travel as ISO 8601 UTC strings, the form the adapter types as Excel dates.
        Assert.All(readings, point => Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z$", point.GetProperty("x").GetString()));
        Assert.Equal(new[] { new DateTime(2026, 3, 1), new DateTime(2026, 3, 2), new DateTime(2026, 3, 3) },
            readings.Select(point => DateTimeOffset.Parse(point.GetProperty("x").GetString()!, System.Globalization.CultureInfo.InvariantCulture).UtcDateTime));
        Assert.Equal(new[] { 4, 5.5, 7 }, readings.Select(point => point.GetProperty("y").GetDouble()));
        Assert.All(readings, point => Assert.Equal(JsonValueKind.Number, point.GetProperty("y").ValueKind));
        Assert.All(readings.Where(point => point.TryGetProperty("caption", out _)), point => Assert.Equal(JsonValueKind.String, point.GetProperty("caption").ValueKind));
        Assert.Equal(2, series[1].GetProperty("points").GetArrayLength());

        await OpenMenuAsync(page);
        await page.RunAndWaitForDownloadAsync(() => menu.Locator("[data-cfx-context-action=pdf]").ClickAsync());
        var pdf = (await page.EvaluateAsync<JsonElement>("() => window.officeCalls.at(-1)"));
        Assert.Equal("pdf", pdf.GetProperty("format").GetString());
        var svg = pdf.GetProperty("capture").GetProperty("svg").GetString()!;
        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("fill:", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-browser-hit-area", svg, StringComparison.Ordinal);
        Assert.Equal("Readings by day", pdf.GetProperty("capture").GetProperty("title").GetString());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task CategoriesKeepTheirOrderAndAdapterFailuresBecomeExportErrors() {
        if (!Enabled) return;
        await using var session = await OpenAsync(SeverityBars(false).ToInteractiveHtmlPage(Options), 900, 720);
        var page = session.Page;
        await page.EvaluateAsync(StubAdapter);
        var capture = await page.EvaluateAsync<JsonElement>("""
            async () => { const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                await chart.exportData('xlsx'); return window.officeCalls[0].capture; }
            """);
        Assert.Equal("category", capture.GetProperty("x").GetProperty("kind").GetString());
        var series = capture.GetProperty("series").EnumerateArray().ToArray();
        Assert.Equal(new[] { "Current", "Previous" }, series.Select(item => item.GetProperty("name").GetString()));
        Assert.Equal(new[] { "Critical", "High", "Medium", "Low", "Info" },
            series[0].GetProperty("points").EnumerateArray().Select(point => point.GetProperty("x").GetString()));
        Assert.Equal(new[] { 6d, 30, 82, 124, 208 }, series[0].GetProperty("points").EnumerateArray().Select(point => point.GetProperty("y").GetDouble()));

        var error = await page.EvaluateAsync<JsonElement>("""
            async () => { window.OfficeIMO.exportChartForgeX = async () => { throw new Error('writer refused'); };
                const root = document.querySelector('.cfx-interactive-chart'), events = [];
                root.addEventListener('cfxexporterror', event => events.push(event.detail));
                const result = await ChartForgeXCharts.get(root).exportData('pdf');
                return { result, events }; }
            """);
        Assert.False(error.GetProperty("result").GetBoolean());
        var detail = error.GetProperty("events").EnumerateArray().Single();
        Assert.Equal("pdf", detail.GetProperty("format").GetString());
        Assert.Equal("writer refused", detail.GetProperty("message").GetString());
        AssertNoConsoleErrors(session);
    }

    private static async Task OpenMenuAsync(IPage page) {
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right, Position = new Position { X = 20, Y = 20 } });
        await page.Locator(".cfx-chart-context-menu").WaitForAsync();
    }

    private static Task<string[]> Actions(ILocator menu) =>
        menu.Locator("[role=menuitem]").EvaluateAllAsync<string[]>("items => items.map(item => item.dataset.cfxContextAction)");

    private static void Options(HtmlChartInteractionOptions options) {
        options.IncludeContextMenu = true; options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
        options.Interaction.Features |= ChartInteractionFeatures.Export;
    }
}
