using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Long mark runs travel as columns; nothing a reader sees or a script reads may change because of it.</summary>
public sealed class PackedMarksTests {
    [Theory]
    [InlineData("line")]
    [InlineData("time")]
    [InlineData("precise")]
    [InlineData("scatter")]
    [InlineData("bars")]
    [InlineData("log")]
    [InlineData("identified")]
    public void PackedRunsRestoreTheWriterMarkupAndRegions(string fixture) {
        var prepared = Fixture(fixture).Prepare(VisualExportRequest.ForChart(Fixture(fixture)).Context);
        var svg = prepared.ToSvg(new VisualSvgOptions("cfx").WithoutProductFonts());
        var packed = HtmlPackedMarks.Pack(svg, prepared.Regions, new Dictionary<string, List<ChartRect>>());

        Assert.Contains("<g data-cfx-marks=", packed.Svg);
        Assert.True(packed.Svg.Length < svg.Length * 2 / 3, $"{fixture}: {packed.Svg.Length} of {svg.Length} characters.");
        Assert.Equal(svg, PackedMarks.Expand(packed.Svg));

        var html = Fixture(fixture).ToInteractiveHtmlFragment();
        var regions = Metadata(PackedMarks.Expand(html)).GetProperty("regions").EnumerateArray().ToArray();
        Assert.Equal(prepared.Regions.Count, regions.Length);
        Assert.All(prepared.Regions.Zip(regions), pair => {
            Assert.Equal((pair.First.Id, pair.First.Label ?? string.Empty), (pair.Second.GetProperty("id").GetString(), pair.Second.GetProperty("label").GetString()));
            Assert.Equal(pair.First.Bounds.X, pair.Second.GetProperty("x").GetDouble(), 1e-4);
            Assert.Equal(pair.First.Bounds.Y, pair.Second.GetProperty("y").GetDouble(), 1e-4);
        });
        Assert.Equal(html, Fixture(fixture).ToInteractiveHtmlFragment());
    }

    [Fact]
    public void AnUnusualIdIsWrittenAsText() {
        var chart = Line(16);
        chart.Series[0].ObservationIds(Enumerable.Range(0, 16).Select(index => new ChartObservationId(index == 0 ? long.MinValue.ToString(System.Globalization.CultureInfo.InvariantCulture) : index.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Contains("-9223372036854775808", PackedMarks.Expand(chart.ToInteractiveHtmlFragment()));
    }

    // Each zero in the name is a place where the first value could have been written.
    [Fact]
    public void ANameFullOfValuesIsWrittenAsTextAfterAShortSearch() {
        string[] Rows(Func<int, string> row) => Enumerable.Range(0, 16).Select(row).ToArray();
        var zeroes = new string('0', 200_000);
        var columns = new HtmlPackedColumns(16); var json = new StringBuilder();
        columns.Append(json, Rows(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        columns.Append(json, Rows(index => (index * index).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        columns.Append(json, Rows(index => zeroes + (index % 3)));
        Assert.Contains(zeroes, json.ToString());
    }

    [Fact]
    public void ShortRunsKeepTheirMarkup() =>
        Assert.DoesNotContain("<g data-cfx-marks=", Line(HtmlPackedMarks.MinimumRun - 1).ToInteractiveHtmlFragment());

    // Sizes of one embedded chart, without the runtime and styles a page carries once.
    [Theory]
    [InlineData(200, true, 105, 26)] // two drawings, their navigator images and the interface text
    [InlineData(5_000, false, 850, 270)] // two 5,000-point lines: 85 bytes for each point, narrow drawing included
    public void EmbeddedChartsStayWithinTheirSizeBudget(int points, bool navigator, int rawBudget, int gzipBudget) {
        var bytes = Encoding.UTF8.GetBytes(Embed(Lines(points), options => options.XNavigation.Enabled = options.XNavigation.IncludeScrollbar = navigator));
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(bytes.Length <= rawBudget * 1000, $"{bytes.Length} raw bytes exceeds {rawBudget} KB.");
        Assert.True(output.Length <= gzipBudget * 1000, $"{output.Length} gzip bytes exceeds {gzipBudget} KB.");
    }

    [Fact]
    public void NavigatorImagesCarryNoTextOrFonts() {
        var html = Embed(Lines(200), options => options.XNavigation.Enabled = true);
        var images = Regex.Matches(html, "data:image/svg\\+xml;charset=utf-8,([^\"]*)\"").Select(match => Uri.UnescapeDataString(match.Groups[1].Value)).ToArray();
        Assert.Equal(2, images.Length);
        Assert.All(images, image => {
            Assert.DoesNotContain("<text", image);
            Assert.DoesNotContain("@font-face", image);
            Assert.Equal(2, System.Xml.Linq.XDocument.Parse(image).Descendants().Count(node => node.Name.LocalName == "path"));
        });
    }

    // The same chart, packed and literal, driven the same way: every element, readout, zoomed axis and export must agree.
    [BrowserTheory]
    [InlineData("line", 1000)]
    [InlineData("time", 1000)]
    [InlineData("precise", 1000)]
    [InlineData("scatter", 1000)]
    [InlineData("bars", 1000)]
    [InlineData("identified", 1000)]
    [InlineData("time", 390)]
    public async Task ThePackedChartBehavesLikeItsLiteralMarkup(string fixture, int width) {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = Fixture(fixture).ToInteractiveHtmlPage(options => {
            options.Interaction.Features |= ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan | ChartInteractionFeatures.Export;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
        });
        var literal = PackedMarks.Expand(page);
        Assert.Contains("<g data-cfx-marks=", page);
        Assert.DoesNotContain("<g data-cfx-marks=", literal);
        var expected = await DriveAsync(literal, width);
        var actual = await DriveAsync(page, width);
        Assert.Contains(expected, line => line.StartsWith("hover ", StringComparison.Ordinal) && line.Length > 8);
        Assert.Equal(expected.Length, actual.Length);
        for (var index = 0; index < expected.Length; index++) Assert.True(Same(expected[index], actual[index]), $"{expected[index]}\n---\n{actual[index]}");
    }

    private static async Task<string[]> DriveAsync(string html, int width) {
        await using var session = await InteractiveChartBrowser.OpenAsync(html, width, 700);
        var page = session.Page;
        var log = new List<string>();
        await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        // The chart records its toolbar's height a frame after the toolbar takes its size, and a narrow chart changes its drawing first.
        await page.WaitForFunctionAsync("""
            () => {
              const height = document.querySelector('.cfx-toolbar').offsetHeight;
              return height > 0 && document.querySelector('.cfx-interactive-chart').style.getPropertyValue('--cfx-toolbar-height') === height + 'px';
            }
            """);
        var stage = await InteractiveChartBrowser.BoxAsync(page, ".cfx-stage svg");
        async Task Hover(double at) {
            await page.Mouse.MoveAsync((float)(stage.X + stage.Width * at), (float)(stage.Y + stage.Height * .6));
            await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
            log.Add("hover " + await InteractiveChartBrowser.TooltipTextAsync(page));
        }
        // Where a pinned tooltip sits depends on the frame that read it, so its position is left out.
        async Task Snapshot() => log.AddRange(await page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('.cfx-interactive-chart, .cfx-interactive-chart *')].map(node =>
                node.localName + ' ' + [...node.attributes].filter(item => item.name !== 'style' || !node.matches('.cfx-tooltip')).map(item => item.name + '=' + (item.name === 'data-cfx-prepared-chart' ? JSON.stringify(JSON.parse(item.value)) : item.name === 'class' ? item.value.split(' ').sort().join(' ') : item.value)).join(' ') + (node.children.length ? '' : ' ' + node.textContent))
            """));
        await Snapshot();
        foreach (var at in new[] { .3, .5, .7 }) await Hover(at);
        await page.Mouse.ClickAsync((float)(stage.X + stage.Width * .5), (float)(stage.Y + stage.Height * .6));
        foreach (var key in new[] { "ArrowRight", "ArrowRight", "Home", "End" }) {
            await page.Keyboard.PressAsync(key);
            log.Add("key " + await InteractiveChartBrowser.TooltipTextAsync(page));
        }
        await page.EvaluateAsync("() => document.querySelector('[data-cfx-zoom=in]').click()");
        await page.EvaluateAsync("() => new Promise(done => setTimeout(done, 300))");
        await Hover(.4);
        await Snapshot();
        var download = await page.RunAndWaitForDownloadAsync(() => page.EvaluateAsync("() => document.querySelector('[data-cfx-export=svg]').click()"));
        log.Add(await File.ReadAllTextAsync(await download.PathAsync()));
        return log.ToArray();
    }

    // Region positions on a straight axis are restored to within a ten-millionth of a pixel.
    private static bool Same(string expected, string actual) {
        const string number = "(?<=\"(?:x|y|width|height)\":)-?\\d+(?:\\.\\d+)?(?:e-?\\d+)?";
        if (expected == actual) return true;
        if (Regex.Replace(expected, number, "#") != Regex.Replace(actual, number, "#")) return false;
        return Regex.Matches(expected, number).Zip(Regex.Matches(actual, number)).All(pair => pair.First.Value == pair.Second.Value
            || pair.First.Value.Contains('.') && Math.Abs(double.Parse(pair.First.Value, System.Globalization.CultureInfo.InvariantCulture) - double.Parse(pair.Second.Value, System.Globalization.CultureInfo.InvariantCulture)) < 1e-4);
    }

    private static JsonElement Metadata(string html) =>
        JsonDocument.Parse(System.Net.WebUtility.HtmlDecode(Regex.Match(html, "data-cfx-prepared-chart=\"([^\"]*)\"").Groups[1].Value)).RootElement;

    private static string Embed(Chart chart, Action<HtmlChartInteractionOptions> configure) =>
        new HtmlInteractiveChartRenderer().RenderFragmentWithoutAssets(chart, options => {
            options.TextPresentation = HtmlChartTextPresentation.Browser;
            options.ResponsiveLayout = HtmlChartResponsiveLayout.Adaptive;
            options.Interaction.Features |= ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan;
            configure(options);
        });

    private static double Wave(int index) => Math.Round(50 + 30 * Math.Sin(index / 9d) + index * 37 % 11, 2);
    private static Chart Frame() => Chart.Create().Title("Latency").Size(800, 320);
    private static Chart Line(int count) => Frame().AddLine("dc1", Enumerable.Range(0, count).Select(index => new ChartPoint(index, Wave(index))));
    private static Chart Lines(int count) => Line(count).AddLine("dc2", Enumerable.Range(0, count).Select(index => new ChartPoint(index, Wave(index * 3 + 5))));

    private static Chart Fixture(string name) {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToOADate();
        IEnumerable<ChartPoint> Points(Func<int, double> x, Func<int, double> y) => Enumerable.Range(0, 60).Select(index => new ChartPoint(x(index), y(index)));
        switch (name) {
            case "line": return Lines(60);
            case "time": return Frame().XAxis(axis => axis.TimeScale()).AddLine("dc1", Points(index => start + index / 288d, Wave));
            // Values with all 17 digits, negative values and a crossing of zero.
            case "precise": return Frame().AddLine("dc1", Points(index => index / 7d, index => Math.Sin(index / 5d) / 3));
            case "scatter": return Frame().AddScatter("dc1", Points(index => index * index % 97 / 4d, Wave));
            // Labels that carry the column separators, markup, and pairs that share half a character.
            case "bars": return Frame().XLabels(Enumerable.Range(0, 40).Select(index => (index % 2 == 0 ? "\U0001F600|a<b> & \"" : "\U0001F601\u017C'") + index).ToArray())
                .AddBar("dc1", Enumerable.Range(0, 40).Select(index => new ChartPoint(index + 1, Wave(index))));
            case "log": return Frame().YAxis(axis => axis.Scale(ChartScaleKind.Logarithmic)).AddLine("dc1", Points(index => index, index => Math.Pow(10, index % 13 / 3d)));
            case "identified":
                var chart = Lines(60);
                chart.Series[0].ObservationIds(Enumerable.Range(0, 60).Select(index => new ChartObservationId("host-" + index * 7 % 60)));
                return chart;
            default: throw new ArgumentOutOfRangeException(nameof(name));
        }
    }
}
