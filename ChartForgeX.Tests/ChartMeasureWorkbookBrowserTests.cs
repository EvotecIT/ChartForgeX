using System.Globalization;
using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ExcelDataReader;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Charts with several measures per observation download a workbook. The shipped OfficeIMO adapter writes it and an
/// independent reader opens it.</summary>
public sealed class ChartMeasureWorkbookBrowserTests {
    private static readonly DateTime Day = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    // ExcelDataReader's default configuration asks for code page 1252, which .NET only provides on request.
    static ChartMeasureWorkbookBrowserTests() => System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

    private sealed record Family(Action<Chart> Add, string[] Fields, string[] Headings, double[][] Values);

    private static readonly Dictionary<string, Family> Families = new() {
        ["Bubble"] = new(chart => chart.AddBubble("Load", new[] { new ChartBubble(Day, 4, 10), new ChartBubble(Day.AddDays(1), 6.5, 20) }),
            new[] { "value", "size" }, new[] { "Load Value", "Load Size" }, new[] { new double[] { 4, 10 }, new double[] { 6.5, 20 } }),
        ["Candlestick"] = new(chart => chart.AddCandlestick("Price", new[] { new ChartCandlestick(Day, 3, 7, 2, 6), new ChartCandlestick(Day.AddDays(1), 6, 9, 3, 4) }),
            new[] { "open", "high", "low", "close" }, new[] { "Price Open", "Price High", "Price Low", "Price Close" },
            new[] { new double[] { 3, 7, 2, 6 }, new double[] { 6, 9, 3, 4 } }),
        ["Ohlc"] = new(chart => chart.AddOhlc("Price", new[] { new ChartCandlestick(Day, 3, 7, 2, 6), new ChartCandlestick(Day.AddDays(1), 6, 9, 3, 4) }),
            new[] { "open", "high", "low", "close" }, new[] { "Price Open", "Price High", "Price Low", "Price Close" },
            new[] { new double[] { 3, 7, 2, 6 }, new double[] { 6, 9, 3, 4 } }),
        ["RangeBand"] = new(chart => chart.AddRangeBand("Range", new[] { new ChartRangeBand(Day, 3, 7), new ChartRangeBand(Day.AddDays(1), 4, 9) }),
            new[] { "lower", "upper" }, new[] { "Range Lower", "Range Upper" }, new[] { new double[] { 3, 7 }, new double[] { 4, 9 } }),
        ["RangeArea"] = new(chart => chart.AddRangeArea("Range", new[] { new ChartRangeBand(Day, 3, 7), new ChartRangeBand(Day.AddDays(1), 4, 9) }),
            new[] { "lower", "upper" }, new[] { "Range Lower", "Range Upper" }, new[] { new double[] { 3, 7 }, new double[] { 4, 9 } }),
        ["RangeBar"] = new(chart => chart.AddRangeBar("Window", new[] { new ChartInterval(Day, 3, 7), new ChartInterval(Day.AddDays(1), 4, 9) }),
            new[] { "start", "end" }, new[] { "Window Start", "Window End" }, new[] { new double[] { 3, 7 }, new double[] { 4, 9 } }),
        ["Dumbbell"] = new(chart => chart.AddDumbbell("Change", new[] { new ChartDumbbell(Day, 3, 7), new ChartDumbbell(Day.AddDays(1), 4, 9) }),
            new[] { "start", "end" }, new[] { "Change Start", "Change End" }, new[] { new double[] { 3, 7 }, new double[] { 4, 9 } }),
        ["DifferenceArea"] = new(chart => chart.AddDifferenceArea("Gap", new[] { new ChartDifferencePoint(Day, 3, 7), new ChartDifferencePoint(Day.AddDays(1), 9, 4) }),
            new[] { "first", "second" }, new[] { "Gap First", "Gap Second" }, new[] { new double[] { 3, 7 }, new double[] { 9, 4 } }),
        ["BoxPlot"] = new(chart => chart.AddBoxPlot("Latency", new[] { new ChartBoxPlot(Day, 1, 2, 3, 4, 5), new ChartBoxPlot(Day.AddDays(1), 2, 3, 5, 8, 13) }),
            new[] { "minimum", "q1", "median", "q3", "maximum" }, new[] { "Latency Minimum", "Latency Q1", "Latency Median", "Latency Q3", "Latency Maximum" },
            new[] { new double[] { 1, 2, 3, 4, 5 }, new double[] { 2, 3, 5, 8, 13 } }),
        ["ErrorBar"] = new(chart => chart.AddErrorBar("Reading", new[] {
                new ChartErrorBar(Day, 4, yBounds: new ChartErrorBounds(3, 5.5)), new ChartErrorBar(Day.AddDays(1), 6, yBounds: new ChartErrorBounds(5, 8)) }),
            new[] { "value", "yLower", "yUpper" }, new[] { "Reading Value", "Reading Y lower", "Reading Y upper" },
            new[] { new double[] { 4, 3, 5.5 }, new double[] { 6, 5, 8 } }),
    };

    public static IEnumerable<object[]> FamilyNames => Families.Keys.Select(name => new object[] { name });

    [BrowserTheory]
    [MemberData(nameof(FamilyNames))]
    public async Task EveryMeasureGetsATypedColumnAndCaptionThatMatchesCsv(string name) {
        if (!Enabled) return;
        var family = Families[name];
        var chart = Chart.Create().Size(640, 360).Title("Readings")
            // Labelled measures use the value format; the others are read against the value axis.
            .FormatValuesBy(value => value.ToString("0.0", CultureInfo.InvariantCulture) + " u")
            .YAxis(axis => axis.LabelFormatter = value => value.ToString("0.0", CultureInfo.InvariantCulture) + " u");
        family.Add(chart);
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);

        Assert.Equal("Readings", sheet[0][0]);
        Assert.Equal(new object?[] { "X", "X (display)" }.Concat(family.Headings.SelectMany(heading => new[] { heading, heading + " (display)" })), sheet[1]);
        Assert.Equal(4, sheet.Count);
        var csv = await CsvAsync(session.Page);
        Assert.Equal(family.Fields, csv[0].Where(family.Fields.Contains));
        for (var row = 0; row < 2; row++) {
            var cells = sheet[row + 2];
            Assert.Equal(DateTime.SpecifyKind(Day.AddDays(row), DateTimeKind.Unspecified), Assert.IsType<DateTime>(cells[0]));
            Assert.False(string.IsNullOrEmpty(Assert.IsType<string>(cells[1])));
            for (var measure = 0; measure < family.Fields.Length; measure++) {
                var expected = family.Values[row][measure];
                var number = cells[2 + measure * 2];
                var text = csv[row + 1][Array.IndexOf(csv[0], family.Fields[measure])];
                Assert.Equal(expected, Assert.IsType<double>(number));
                Assert.Equal(expected, double.Parse(text, CultureInfo.InvariantCulture));
                Assert.Equal(expected.ToString("0.0", CultureInfo.InvariantCulture) + " u", cells[3 + measure * 2]);
            }
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RepeatedXValuesKeepEachObservationOnItsOwnRow() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddBubble("Hosts", new[] {
            new ChartBubble(Day.AddHours(6), 4, 10), new ChartBubble(Day.AddHours(6), 6, 20), new ChartBubble(Day.AddDays(1), 5, 15) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var header = sheet.FindIndex(row => Equals(row[0], "Observation"));
        Assert.Equal(new object?[] { "Observation", "X", "X (display)", "Hosts Value", "Hosts Value (display)", "Hosts Size", "Hosts Size (display)" }, sheet[header]);
        var rows = sheet.Skip(header + 1).ToArray();
        Assert.Equal(new object?[] { 1d, 2d, 3d }, rows.Select(row => row[0]));
        var six = new DateTime(2026, 3, 1, 6, 0, 0);
        Assert.Equal(new object?[] { six, six, new DateTime(2026, 3, 2) }, rows.Select(row => row[1]));
        Assert.Equal(new object?[] { 4d, 6d, 5d }, rows.Select(row => row[3]));
        Assert.Equal(new object?[] { 10d, 20d, 15d }, rows.Select(row => row[5]));
    }

    [BrowserFact]
    public async Task InstantsWithinOneMillisecondKeepEachObservationOnItsOwnRow() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddBubble("Hosts", new[] {
            new ChartBubble(Day.AddTicks(1000), 4, 10), new ChartBubble(Day.AddTicks(4000), 6, 20) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var header = sheet.First(row => Equals(row[0], "Observation")).ToList();
        Assert.Equal(new object?[] { 4d, 6d }, sheet.TakeLast(2).Select(row => row[header.IndexOf("Hosts Value")]));
        Assert.Equal(new object?[] { 10d, 20d }, sheet.TakeLast(2).Select(row => row[header.IndexOf("Hosts Size")]));
    }

    [BrowserFact]
    public async Task HorizontalErrorBoundsOnATimeAxisAreDates() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddErrorBar("Reading", new[] {
            new ChartErrorBar(Day.AddDays(2), 4, yBounds: new ChartErrorBounds(3, 5)),
            new ChartErrorBar(Day.AddDays(3), 6, new ChartErrorBounds(Day.AddHours(12).AddSeconds(1), Day.AddDays(4)), new ChartErrorBounds(5, 8)) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var header = sheet.First(row => Equals(row[0], "X"));
        var lower = header.ToList().IndexOf("Reading X lower");
        var upper = header.ToList().IndexOf("Reading X upper");
        Assert.Equal(new DateTime(2026, 3, 1, 12, 0, 1), sheet[^1][lower]);
        Assert.Equal(new DateTime(2026, 3, 5), sheet[^1][upper]);
        // The first reading has no horizontal bounds: its cells stay empty and the columns keep their order.
        Assert.Null(sheet[^2][lower]);
        Assert.Null(sheet[^2][upper]);
        Assert.Equal(new[] { "Reading Value", "Reading X lower", "Reading X upper", "Reading Y lower", "Reading Y upper" },
            header.OfType<string>().Where(name => name.StartsWith("Reading", StringComparison.Ordinal) && !name.EndsWith("(display)", StringComparison.Ordinal)));
        var csv = await CsvAsync(session.Page);
        var fields = new[] { "value", "xLower", "xUpper", "yLower", "yUpper" };
        Assert.Equal(fields, csv[0].Where(fields.Contains));
        Assert.Equal("2026-03-01T12:00:01.000Z", csv[2][Array.IndexOf(csv[0], "xLower")]);
        Assert.Equal("2026-03-05T00:00:00.000Z", csv[2][Array.IndexOf(csv[0], "xUpper")]);
    }

    [BrowserFact]
    public async Task CategoriesMixedSeriesAndOutliersShareOneSheet() {
        if (!Enabled) return;
        var samples = new[] { 1d, 2, 3, 4, 5, 6, 40, 60 };
        var boxes = Chart.Create().Size(640, 360).XLabels("North", "South")
            .AddBoxPlot("Latency", 1, samples);
        boxes.Series[0].BoxPlotStatistics(statistics => statistics.WhiskerPolicy = ChartBoxPlotWhiskerPolicy.Iqr);
        await using (var session = await OpenWithOfficeAsync(boxes)) {
            var sheet = await DownloadWorkbookAsync(session.Page);
            var at = sheet.FindIndex(row => Equals(row[0], "Observation"));
            var header = sheet[at].ToList();
            Assert.Contains("Latency Lower whisker", header);
            Assert.Contains("Latency Upper whisker", header);
            Assert.Equal(new object?[] { "North", "North", "North" }, sheet.Skip(at + 1).Select(row => row[1]));
            Assert.Equal(new object?[] { 40d, 60d }, sheet.Skip(at + 2).Select(row => row[header.IndexOf("Latency Outlier")]));
        }

        var mixed = Chart.Create().Size(640, 360).XLabels("Mon", "Tue")
            .AddCandlestick("Price", new[] { new ChartCandlestick(1, 3, 7, 2, 6), new ChartCandlestick(2, 6, 9, 3, 4) })
            .AddLine("Average", ChartPoints.FromValues(5, 6));
        await using (var session = await OpenWithOfficeAsync(mixed)) {
            var sheet = await DownloadWorkbookAsync(session.Page);
            var at = sheet.FindIndex(row => Equals(row[0], "X"));
            var header = sheet[at].ToList();
            Assert.Equal(new object?[] { "Mon", "Tue" }, sheet.Skip(at + 1).Select(row => row[0]));
            Assert.Equal(new object?[] { 5d, 6d }, sheet.Skip(at + 1).Select(row => row[header.IndexOf("Average")]));
            Assert.Equal(new object?[] { 6d, 4d }, sheet.Skip(at + 1).Select(row => row[header.IndexOf("Price Close")]));
        }
    }

    [BrowserFact]
    public async Task WaterfallStepsKeepTheirChangeAndRunningBounds() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).XLabels("New", "Closed")
            .AddWaterfall("Tickets", new[] { new ChartPoint(1, 8), new ChartPoint(2, -3) });
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "X"));
        var header = sheet[at].ToList();
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { "New", "Closed", "Total" }, rows.Select(row => row[0]));
        Assert.Equal(new object?[] { 8d, -3d, 5d }, rows.Select(row => row[header.IndexOf("Tickets Value")]));
        Assert.Equal(new object?[] { 0d, 8d, 0d }, rows.Select(row => row[header.IndexOf("Tickets Start")]));
        Assert.Equal(new object?[] { 8d, 5d, 5d }, rows.Select(row => row[header.IndexOf("Tickets End")]));
    }

    [BrowserFact]
    public async Task PositionsSharingACategoryLabelKeepTheirOwnRows() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360)
            .XLabels(new[] { new ChartAxisLabel(1, "Mon"), new ChartAxisLabel(2, "Tue"), new ChartAxisLabel(8, "Mon"), new ChartAxisLabel(9, "Tue") })
            .AddCandlestick("Price", new[] { new ChartCandlestick(1, 3, 7, 2, 6), new ChartCandlestick(2, 6, 9, 3, 4) })
            .AddLine("Average", new[] { new ChartPoint(8, 5), new ChartPoint(9, 6) });
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "Observation"));
        Assert.True(at >= 0, "Expected one numbered row for each observation.");
        var header = sheet[at].ToList();
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { "Mon", "Tue", "Mon", "Tue" }, rows.Select(row => row[1]));
        Assert.Equal(new object?[] { 6d, 4d, null, null }, rows.Select(row => row[header.IndexOf("Price Close")]));
        Assert.Equal(new object?[] { null, null, 5d, 6d }, rows.Select(row => row[header.IndexOf("Average")]));
    }

    [BrowserFact]
    public async Task SeriesSharingANameKeepReadableHeadingsOnANumericAxis() {
        if (!Enabled) return;
        ChartSeries Prices(string id, double start) => ChartSeries.CreateRangeBand(new ChartSeriesId(id), "Price",
            new[] { new ChartRangeBand(1.5, start, start + 2), new ChartRangeBand(2.5, start + 1, start + 4) });
        var chart = Chart.Create().Size(640, 360).AddSeries(Prices("north", 3)).AddSeries(Prices("south", 5));
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "X"));
        var header = sheet[at].ToList();
        Assert.Equal(new[] { "Price Lower [north]", "Price Upper [north]", "Price Lower [south]", "Price Upper [south]" },
            header.OfType<string>().Where(name => name.StartsWith("Price", StringComparison.Ordinal) && !name.EndsWith("(display)", StringComparison.Ordinal)));
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { 1.5, 2.5 }, rows.Select(row => row[0]));
        Assert.Equal(new object?[] { 5d, 7d }, rows.Select(row => row[header.IndexOf("Price Upper [north]")]));
        Assert.Equal(new object?[] { 7d, 9d }, rows.Select(row => row[header.IndexOf("Price Upper [south]")]));
    }

    [BrowserFact]
    public async Task ASingleOutlierKeepsItsOwnRowLikeSeveralDo() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddBoxPlot("Latency", 1, new[] { 1d, 2, 3, 4, 5, 6, 40 });
        chart.Series[0].BoxPlotStatistics(statistics => statistics.WhiskerPolicy = ChartBoxPlotWhiskerPolicy.Iqr);
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "Observation"));
        var header = sheet[at].ToList();
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { 4d, null }, rows.Select(row => row[header.IndexOf("Latency Median")]));
        Assert.Equal(new object?[] { null, 40d }, rows.Select(row => row[header.IndexOf("Latency Outlier")]));
    }

    [BrowserFact]
    public async Task MeasuresSharingALabelKeepDifferentHeadings() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).Labels(labels => labels.Size = "Value")
            .AddSeries(ChartSeries.CreateBubble(new ChartSeriesId("load"), "Load", new[] { new ChartBubble(1.5, 4, 10), new ChartBubble(2.5, 6, 20) }));
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "X"));
        var header = sheet[at].ToList();
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { 4d, 6d }, rows.Select(row => row[header.IndexOf("Load Value [load]")]));
        Assert.Equal(new object?[] { 10d, 20d }, rows.Select(row => row[header.IndexOf("Load Value [load size]")]));
    }

    [BrowserFact]
    public async Task ScatterColourMeasurementsGetTheirOwnColumn() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddScatter("Hosts", new[] { new ChartPoint(1.5, 4).WithColorValue(10), new ChartPoint(2.5, 6).WithColorValue(20) });
        chart.Series[0].ColorScale(ChartColorScale.Sequential(ChartColor.FromHex("#DBEAFE"), ChartColor.FromHex("#1D4ED8")));
        await using var session = await OpenWithOfficeAsync(chart);
        var sheet = await DownloadWorkbookAsync(session.Page);
        var at = sheet.FindIndex(row => Equals(row[0], "X"));
        var header = sheet[at].ToList();
        var rows = sheet.Skip(at + 1).ToArray();
        Assert.Equal(new object?[] { 4d, 6d }, rows.Select(row => row[header.IndexOf("Hosts")]));
        Assert.Equal(new object?[] { 10d, 20d }, rows.Select(row => row[header.IndexOf("Hosts Color")]));
    }

    [BrowserFact]
    public async Task HorizontalBoundsBefore1900ReportAnErrorInsteadOfAWrongDate() {
        if (!Enabled) return;
        var old = new DateTime(1899, 12, 30, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(640, 360).AddErrorBar("Reading", new[] {
            new ChartErrorBar(old.AddDays(4), 4, new ChartErrorBounds(old.AddDays(1), old.AddDays(6)), new ChartErrorBounds(3, 5)) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        var error = await session.Page.EvaluateAsync<JsonElement>("""
            async () => { const root = document.querySelector('.cfx-interactive-chart'), events = [];
                root.addEventListener('cfxexporterror', event => events.push(event.detail.message));
                return { result: await ChartForgeXCharts.get(root).exportData('xlsx'), events }; }
            """);
        Assert.False(error.GetProperty("result").GetBoolean());
        Assert.Equal("Excel dates start in 1900.", Assert.Single(error.GetProperty("events").EnumerateArray()).GetString());
    }

    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenWithOfficeAsync(Chart chart) {
        var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.IncludeContextMenu = true;
            options.Interaction.Features |= ChartInteractionFeatures.Export;
        }), 900, 720);
        foreach (var file in HtmlOfficeImoAssets.Files())
            await session.Page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = file.Content });
        return session;
    }

    [BrowserFact]
    public async Task DateColumnsAreWideEnoughWhenObservationsShareADate() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 360).AddBubble("Hosts", new[] {
            new ChartBubble(Day.AddHours(6), 4, 10), new ChartBubble(Day.AddHours(6), 6, 20), new ChartBubble(Day.AddDays(1), 5, 15) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        await using var session = await OpenWithOfficeAsync(chart);
        using var memory = await WorkbookBytesAsync(session.Page);
        using var reader = ExcelReaderFactory.CreateOpenXmlReader(memory);
        do Assert.True(reader.Read()); while (!Equals(reader.GetValue(0), "Observation"));
        Assert.True(reader.Read());
        Assert.IsType<DateTime>(reader.GetValue(1));
        // Excel shows ##### when a date does not fit its column.
        Assert.InRange(reader.GetColumnWidth(1), "2026-03-01 06:00".Length, 30);
    }

    private static async Task<List<object?[]>> DownloadWorkbookAsync(IPage page) {
        using var memory = await WorkbookBytesAsync(page);
        using var reader = ExcelReaderFactory.CreateOpenXmlReader(memory);
        var rows = new List<object?[]>();
        while (reader.Read()) rows.Add(Enumerable.Range(0, reader.FieldCount).Select(index => (object?)reader.GetValue(index)).ToArray());
        return rows;
    }

    private static async Task<MemoryStream> WorkbookBytesAsync(IPage page) {
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right, Position = new Position { X = 20, Y = 20 } });
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-context-action=xlsx]").ClickAsync());
        Assert.EndsWith(".xlsx", download.SuggestedFilename, StringComparison.Ordinal);
        return await BytesAsync(download);
    }

    private static async Task<string[][]> CsvAsync(IPage page) {
        var download = await page.RunAndWaitForDownloadAsync(() => page.EvaluateAsync("() => ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).exportData('csv')"));
        using var memory = await BytesAsync(download);
        var text = System.Text.Encoding.UTF8.GetString(memory.ToArray());
        // Every cell is quoted and the fixtures contain no line breaks.
        return text.Split("\r\n").Select(line => System.Text.RegularExpressions.Regex.Matches(line, "\"((?:[^\"]|\"\")*)\"(?:,|$)")
            .Select(match => match.Groups[1].Value.Replace("\"\"", "\"")).ToArray()).ToArray();
    }

    private static async Task<MemoryStream> BytesAsync(IDownload download) {
        await using var stream = await download.CreateReadStreamAsync();
        var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        memory.Position = 0;
        return memory;
    }
}
