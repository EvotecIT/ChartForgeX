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
            document.querySelector('.cfx-interactive-chart').dataset.cfxPdfFont = 'data:font/ttf;base64,AA==';
            window.OfficeIMO = { PdfFont: class {}, preflightPdfText: () => ({ supported: true }), exportChartForgeX: async (capture, format) => {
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
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            Options(options);
            options.Localization[HtmlChartText.DownloadXlsx] = "Pobierz Excel";
            options.Localization[HtmlChartText.DownloadPdf] = "Pobierz PDF";
        }), 700, 480);
        var page = session.Page;
        var menu = page.Locator(".cfx-chart-context-menu");

        await OpenMenuAsync(page);
        Assert.DoesNotContain("xlsx", await Actions(menu));
        await page.Keyboard.PressAsync("Escape");

        await page.EvaluateAsync(StubAdapter);
        await OpenMenuAsync(page);
        var labels = await menu.Locator("[role=menuitem]").AllTextContentsAsync();
        Assert.Equal(new[] { "Pobierz Excel", "Pobierz PDF" },
            labels.SkipWhile(label => label != "Pobierz Excel").Take(2));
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
        Assert.All(readings, point => Assert.Equal(JsonValueKind.String, point.GetProperty("caption").ValueKind));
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
        var chart = SeverityBars(false).XLabels(new[] {
            new ChartAxisLabel(1, "001", "North"),
            new ChartAxisLabel(2, "001", "South"),
            new ChartAxisLabel(3, "002"),
            new ChartAxisLabel(4, "003"),
            new ChartAxisLabel(5, "004")
        });
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options), 900, 720);
        var page = session.Page;
        await page.EvaluateAsync(StubAdapter);
        var capture = await ExcelCaptureAsync(page);
        Assert.Equal("category", capture.GetProperty("x").GetProperty("kind").GetString());
        var series = capture.GetProperty("series").EnumerateArray().ToArray();
        Assert.Equal(new[] { "Current", "Previous" }, series.Select(item => item.GetProperty("name").GetString()));
        Assert.Equal(new[] { "North / 001", "South / 001", "002", "003", "004" },
            series[0].GetProperty("points").EnumerateArray().Select(point => point.GetProperty("x").GetString()));
        Assert.Equal(new[] { 6d, 30, 82, 124, 208 }, series[0].GetProperty("points").EnumerateArray().Select(point => point.GetProperty("y").GetDouble()));

        var error = await page.EvaluateAsync<JsonElement>("""
            async () => { window.OfficeIMO.exportChartForgeX = async (capture, format, options) => { options.onDiagnostic({ code: 'TEXT_SUBSTITUTED', element: 'text' }); throw new Error('writer refused'); };
                const root = document.querySelector('.cfx-interactive-chart'), events = [];
                root.addEventListener('cfxexporterror', event => events.push(event.detail));
                const result = await ChartForgeXCharts.get(root).exportData('pdf');
                return { result, events }; }
            """);
        Assert.False(error.GetProperty("result").GetBoolean());
        var detail = error.GetProperty("events").EnumerateArray().Single();
        Assert.Equal("pdf", detail.GetProperty("format").GetString());
        Assert.Equal("writer refused", detail.GetProperty("message").GetString());
        Assert.Equal("TEXT_SUBSTITUTED", Assert.Single(detail.GetProperty("diagnostics").EnumerateArray()).GetProperty("code").GetString());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task NumericAxesKeepRawCoordinatesAndCaptionsWithoutReferenceLines() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360)
            .XAxis(axis => axis.LabelFormatter = x => x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " ms")
            .AddSeries(new ChartSeries(new ChartSeriesId("observed"), "Latency", ChartSeriesKind.Scatter,
                new[] { new ChartPoint(1.25, 4), new ChartPoint(2.5, 7) }))
            .AddHorizontalLine(5, "Service target");
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options));
        await session.Page.EvaluateAsync(StubAdapter);
        var capture = await ExcelCaptureAsync(session.Page);
        Assert.Equal("number", capture.GetProperty("x").GetProperty("kind").GetString());
        var points = Assert.Single(capture.GetProperty("series").EnumerateArray()).GetProperty("points").EnumerateArray().ToArray();
        Assert.Equal(new[] { 1.25, 2.5 }, points.Select(point => point.GetProperty("x").GetDouble()));
        Assert.Equal(new[] { "1.25 ms", "2.50 ms" }, points.Select(point => point.GetProperty("xCaption").GetString()));
        Assert.Equal(new[] { 4d, 7d }, points.Select(point => point.GetProperty("y").GetDouble()));
    }

    [BrowserFact]
    public async Task FinancialChartsOfferPdfAndKeepAllFourPricesOutOfTheScalarWorkbook() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360)
            .AddCandlestick("Price", new[] { new ChartCandlestick(1, 3, 7, 2, 6), new ChartCandlestick(2, 6, 9, 3, 4) });
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options));
        var page = session.Page;
        await page.EvaluateAsync(StubAdapter);
        await OpenMenuAsync(page);
        var actions = await Actions(page.Locator(".cfx-chart-context-menu"));
        Assert.DoesNotContain("xlsx", actions);
        Assert.Contains("pdf", actions);
        Assert.False(await page.EvaluateAsync<bool>("() => ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).exportData('xlsx')"));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.officeCalls.length"));
    }

    [BrowserFact]
    public async Task PieSlicesKeepRenderedValueCaptionsBesideNumericValues() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).XLabels("North", "South").DataLabels()
            .FormatValuesBy(value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ms")
            .Pie(options => options.SliceLabelContent(ChartPieSliceLabelContent.Value))
            .AddPie("Latency", ChartPoints.FromValues(7, 3));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(Options));
        await session.Page.EvaluateAsync(StubAdapter);
        var capture = await ExcelCaptureAsync(session.Page);
        var points = Assert.Single(capture.GetProperty("series").EnumerateArray()).GetProperty("points").EnumerateArray().ToArray();
        Assert.Equal(new[] { 7d, 3d }, points.Select(point => point.GetProperty("y").GetDouble()));
        Assert.Equal(new[] { "7 ms", "3 ms" }, points.Select(point => point.GetProperty("caption").GetString()));
    }

    [BrowserFact]
    public async Task DisposingAConnectedChartCancelsItsPendingOfficeDownload() {
        if (!Enabled) return;
        await using var session = await OpenAsync(SeverityBars(false).ToInteractiveHtmlPage(Options), 900, 720);
        var result = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
                let started, finish;
                const writing = new Promise(resolve => { started = resolve; });
                window.OfficeIMO = { exportChartForgeX: () => new Promise(resolve => { finish = resolve; started(); }) };
                const root = document.querySelector('.cfx-interactive-chart'), chart = ChartForgeXCharts.get(root);
                const pending = chart.exportData('xlsx');
                await Promise.race([writing, pending]);
                if (!finish) throw Error("The adapter did not start");
                chart.dispose();
                finish(new Blob(['workbook']));
                return { connected: root.isConnected, downloaded: await pending };
            }
            """);
        Assert.True(result.GetProperty("connected").GetBoolean());
        Assert.False(result.GetProperty("downloaded").GetBoolean());
    }

    [BrowserFact]
    public async Task UpdatingAChartCancelsOfficeExportsQueuedForItsPreviousScene() {
        if (!Enabled) return;
        var before = SeverityBars(false);
        var after = SeverityBars(false).Title("Updated findings").ToInteractiveHtmlFragmentWithoutAssets(Options);
        await using var session = await OpenAsync(before.ToInteractiveHtmlPage(Options), 900, 720);
        await session.Page.EvaluateAsync(StubAdapter);
        var result = await session.Page.EvaluateAsync<JsonElement>("""
            async replacement => {
                const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                const previous = chart.exportData('xlsx');
                chart.update(replacement);
                const previousDownloaded = await previous;
                const currentDownloaded = await chart.exportData('xlsx');
                return { previousDownloaded, currentDownloaded, titles: window.officeCalls.map(call => call.capture.title) };
            }
            """, after);
        Assert.False(result.GetProperty("previousDownloaded").GetBoolean());
        Assert.True(result.GetProperty("currentDownloaded").GetBoolean());
        Assert.Equal("Updated findings", Assert.Single(result.GetProperty("titles").EnumerateArray()).GetString());
    }

    private static Task<JsonElement> ExcelCaptureAsync(IPage page) => page.EvaluateAsync<JsonElement>("""
        async () => {
            const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
            await chart.exportData('xlsx');
            return window.officeCalls[0]?.capture;
        }
        """);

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
