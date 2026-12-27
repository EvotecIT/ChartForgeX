using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Xunit;
using Xunit.Abstractions;
using static ChartForgeX.Tests.ChartDataFixtures;

namespace ChartForgeX.Tests;

/// <summary>The inert data block of a width set: when it is written, what it holds, and what it costs.</summary>
public sealed class ChartDataBlockTests {
    private const string Open = "<script type=\"application/json\" data-cfx-chart-data>";
    private readonly ITestOutputHelper _output;
    public ChartDataBlockTests(ITestOutputHelper output) => _output = output;

    internal static string Render(Chart chart, bool hover = true, int? maxRows = null, string? nonce = null) =>
        new HtmlChartRenderer { Nonce = nonce }.RenderWidths(chart, new HtmlWidthSetOptions { IncludeData = true, Hover = hover, MaxRows = maxRows }, "chart");

    internal static string Block(string html) {
        var match = Assert.Single(Regex.Matches(html, Regex.Escape(Open) + "(.*?)</script>", RegexOptions.Singleline));
        return match.Groups[1].Value;
    }

    internal static int Gzip(string text) {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(Encoding.UTF8.GetBytes(text));
        return (int)output.Length;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDrawingsAreTheSameWithAndWithoutTheBlock(bool hover) {
        foreach (var chart in new[] { Lines(3, 40), Timeline(2, 24), Incidents(), Chart.Create().AddPie("Share", Points(1, 2)) }) {
            var plain = new HtmlChartRenderer().RenderWidths(chart, "chart");
            Assert.DoesNotContain("data-cfx-chart-data", plain, StringComparison.Ordinal);
            Assert.Equal(plain, new HtmlChartRenderer().RenderWidths(chart, "chart", null!));
            Assert.Equal(plain, new HtmlChartRenderer().RenderWidths(chart, new HtmlWidthSetOptions(), "chart"));
            var html = Render(chart, hover);
            Assert.Equal(plain, html.Replace(Open + Block(html) + "</script>", string.Empty));
            // One copy of the data, last in the fragment's own element, and no enhance island beside it.
            Assert.EndsWith("</script></div>", html, StringComparison.Ordinal);
            Assert.DoesNotContain("data-cfx-enhance", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<metadata", html, StringComparison.Ordinal);
        }
        Assert.Throws<ArgumentNullException>(() => new HtmlChartRenderer().RenderWidths(Lines(1, 2), null!, "chart"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlWidthSetOptions { MaxRows = -1 });
    }

    [Fact]
    public void TheFormatHasAVersionTheZoneSharedInstantsAndNoTextPerPoint() {
        using var json = JsonDocument.Parse(Block(Render(Lines(10, 95))));
        var root = json.RootElement;
        Assert.Equal((1, "series", "Response", 95), (root.GetProperty("v").GetInt32(), root.GetProperty("k").GetString(), root.GetProperty("n").GetString(), root.GetProperty("total").GetInt32()));
        Assert.Equal(ZoneName, root.GetProperty("x").GetProperty("zone").GetString());
        var vector = Assert.Single(root.GetProperty("xs").EnumerateArray());
        Assert.Equal((1795737600000, 900000), (vector.GetProperty("s").GetInt64(), vector.GetProperty("u").GetInt32()));
        Assert.Equal("[[1,94]]", vector.GetProperty("d").GetRawText());
        Assert.Equal(10, root.GetProperty("s").GetArrayLength());
        Assert.All(root.GetProperty("s").EnumerateArray(), series => Assert.StartsWith("var(--cfx-auto-", series.GetProperty("c").GetString(), StringComparison.Ordinal));
        Assert.DoesNotContain(" ms\"", root.GetProperty("s").GetRawText(), StringComparison.Ordinal);
        Assert.Equal(3, root.GetProperty("h").GetArrayLength());
        // Without hover the block carries neither positions nor paints.
        using var data = JsonDocument.Parse(Block(Render(Lines(10, 95), hover: false)));
        Assert.False(data.RootElement.TryGetProperty("h", out _));
        Assert.False(data.RootElement.GetProperty("s")[0].TryGetProperty("c", out _));
    }

    [Fact]
    public void HostileTextStaysData() {
        const string hostile = "</script><script>alert(1)</script><!-- \"'&\\ \u2028 \ud800 ok \U0001F600";
        var chart = Chart.Create().Title(hostile).AddLine(hostile, Points(1, 2, 3));
        chart.Options.XAxis.Title = hostile;
        chart.Options.YAxis.LabelFormatter = value => value + hostile;
        var html = Render(chart);
        var block = Block(html);
        Assert.DoesNotContain("<", block, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(block.Replace("\\ud800", string.Empty));
        Assert.Equal(hostile.Replace("\ud800", string.Empty), json.RootElement.GetProperty("s")[0].GetProperty("name").GetString());
        Assert.Contains("\\ud800 ok \U0001F600", block, StringComparison.Ordinal);
        var lane = Chart.Create().AddStateTimelineLane(hostile, new[] { new ChartStateTimelineSegment(Start, Start.AddHours(1), hostile, hostile) }, hostile);
        Assert.DoesNotContain("<", Block(Render(lane)), StringComparison.Ordinal);
    }

    [Fact]
    public void StrictStylesAndExternalAssetsLeaveTheBlockInPlace() {
        var block = Block(Render(Lines(2, 20)));
        Assert.Equal(block, Block(Render(Lines(2, 20), nonce: "r4nd0m")));
        var page = "<!doctype html><html><head></head><body>" + Render(Lines(2, 20)) + HtmlChartDataAssets.InlineMarkup() + "</body></html>";
        var split = HtmlExternalAssets.Split(page, new HtmlAssetReferences("assets/"));
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(split);
        Assert.Equal(block, Block(split.Html));
        Assert.Equal(2, split.Files.Count(file => file.ContentType == "text/javascript"));
    }

    [Fact]
    public void TheRowLimitKeepsTheNewestAndReportsTheRest() {
        using var lines = JsonDocument.Parse(Block(Render(Lines(2, 100), maxRows: 10)));
        Assert.Equal((100, 90), (lines.RootElement.GetProperty("total").GetInt32(), lines.RootElement.GetProperty("omitted").GetInt32()));
        Assert.Equal(new DateTimeOffset(Start).ToUnixTimeMilliseconds() + 90 * 900000L, lines.RootElement.GetProperty("xs")[0].GetProperty("s").GetInt64());
        using var periods = JsonDocument.Parse(Block(Render(Timeline(2, 100), maxRows: 10)));
        Assert.Equal((200, 190), (periods.RootElement.GetProperty("total").GetInt32(), periods.RootElement.GetProperty("omitted").GetInt32()));
        Assert.Empty(JsonDocument.Parse(Block(Render(Lines(1, 5), maxRows: 0))).RootElement.GetProperty("xs")[0].EnumerateObject());
    }

    [Fact]
    public void EveryFamilyWritesABlockAndUnsupportedOnesSayWhich() {
        foreach (var family in ExampleRecipes.ChartFamilies) {
            using var json = JsonDocument.Parse(Block(Render((Chart)family.Value.Create())));
            if (json.RootElement.GetProperty("k").GetString() == "unsupported") Assert.NotEmpty(json.RootElement.GetProperty("u").EnumerateArray());
        }
    }

    /// <summary>The line and timeline charts of a monitoring page: 18 line charts with 50 series and 4,764 points, 12 timelines of 960 segments.</summary>
    internal static IEnumerable<Chart> MonitoringPage(bool lines) {
        if (!lines) { for (var index = 0; index < 12; index++) yield return Timeline(10, 96); yield break; }
        var points = 4764;
        for (var index = 0; index < 18; index++) {
            var series = index == 0 ? 10 : index < 7 ? 3 : 2;
            var count = index == 0 ? 95 : index == 17 ? points / 2 : 95;
            points -= series * count;
            yield return Lines(series, count, seed: index + 1);
        }
    }

    [Fact]
    public void TheBlockStaysSmall() {
        // Formatted texts are written from rules, so they cost almost nothing beside the values.
        var thousand = Block(Render(Lines(1, 1000)));
        _output.WriteLine($"1,000 points: {Encoding.UTF8.GetByteCount(thousand)} bytes, {Gzip(thousand)} gzip");
        Assert.True(Encoding.UTF8.GetByteCount(thousand) < 5 * 1000, thousand.Length + " bytes for 1,000 points.");
        var precise = Chart.Create().AddLine("Precise", Enumerable.Range(0, 1000).Select(index => new ChartPoint(Start.AddMinutes(index), Math.Sqrt(index + 1) * 7)));
        precise.Options.XAxis.TimeScale();
        precise.Options.ValueFormat = ChartValueFormat.Number("0.0");
        _output.WriteLine($"1,000 points with 15 digits: {Encoding.UTF8.GetByteCount(Block(Render(precise)))} bytes, {Gzip(Block(Render(precise)))} gzip");
        var charts = MonitoringPage(lines: true).ToArray();
        Assert.Equal((18, 50, 4764), (charts.Length, charts.Sum(chart => chart.Series.Count), charts.Sum(chart => chart.Series.Sum(series => series.Points.Count))));
        foreach (var hover in new[] { false, true }) {
            var lines = string.Concat(charts.Select(chart => Block(Render(chart, hover))));
            _output.WriteLine($"18 line charts, hover {hover}: {Encoding.UTF8.GetByteCount(lines)} bytes, {Gzip(lines)} gzip");
            if (!hover) Assert.True(Encoding.UTF8.GetByteCount(lines) < 19831, lines.Length + " bytes for the line charts.");
        }
        var timelines = string.Concat(MonitoringPage(lines: false).Select(chart => Block(Render(chart))));
        _output.WriteLine($"12 timelines: {Encoding.UTF8.GetByteCount(timelines)} bytes, {Gzip(timelines)} gzip");
        Assert.True(timelines.Length < 12 * 960 * 20, timelines.Length + " bytes for the timelines.");
        _output.WriteLine($"reader {HtmlChartDataAssets.ReaderScript.Length} bytes, {Gzip(HtmlChartDataAssets.ReaderScript)} gzip; hover {HtmlChartDataAssets.HoverScript.Length} bytes, {Gzip(HtmlChartDataAssets.HoverScript)} gzip; hover style {HtmlChartDataAssets.HoverStyleSheet.Length} bytes, {Gzip(HtmlChartDataAssets.HoverStyleSheet)} gzip");
        Assert.True(Gzip(HtmlChartDataAssets.ReaderScript) <= 4.5 * 1024);
        Assert.True(Gzip(HtmlChartDataAssets.HoverScript) <= 8 * 1024);
        Assert.True(Gzip(HtmlChartDataAssets.HoverStyleSheet) <= 2 * 1024);
    }

    [Fact]
    public void TheScriptsNeverParseMarkupOrRunText() {
        foreach (var script in new[] { HtmlChartDataAssets.ReaderScript, HtmlChartDataAssets.HoverScript })
            foreach (var forbidden in new[] { "eval(", "new Function", "innerHTML", "outerHTML", "insertAdjacentHTML", "document.write", "setAttribute(\"style\"", "import(", "MutationObserver" })
                Assert.DoesNotContain(forbidden, script, StringComparison.Ordinal);
        foreach (var dom in new[] { "createElement", "appendChild", "document" }) Assert.DoesNotContain(dom, HtmlChartDataAssets.ReaderScript, StringComparison.Ordinal);
        Assert.Equal(new[] { HtmlChartDataAssets.ReaderScriptFile }, HtmlChartDataAssets.Files(hover: false));
        Assert.Equal(3, HtmlChartDataAssets.Files().Count);
        Assert.Single(Regex.Matches(HtmlChartDataAssets.InlineMarkup("n0nce", hover: false), "<script nonce=\"n0nce\">"));
        Assert.DoesNotContain("<style", HtmlChartDataAssets.InlineMarkup(hover: false), StringComparison.Ordinal);
        var references = HtmlChartDataAssets.ReferenceMarkup(new HtmlAssetReferences("assets/") { IncludeIntegrity = true }, "n0nce");
        foreach (var file in HtmlChartDataAssets.Files()) {
            Assert.Contains("assets/" + file.FileName, references, StringComparison.Ordinal);
            Assert.Contains(file.Integrity, references, StringComparison.Ordinal);
        }
    }

    private static ChartPoint[] Points(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();
}
