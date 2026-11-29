using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The default Archivo PDF fonts are the recorded static builds, and the chart menu embeds them in PDF downloads.</summary>
[Collection(nameof(FontRegistryCollection))]
public sealed class OfficeImoPdfFontTests {
    private const string Title = "Łódź — Zażółć gęślą jaźń";
    private static readonly string Folder = Path.Combine(TestRepository.Root, "ChartForgeX.Interactivity.Html", "Fonts");

    [Fact]
    public void PdfFontsAreTheRecordedStaticArchivoBuilds() {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));
        var recorded = Regex.Matches(readme, @"^\| `(?<file>Archivo-\w+\.ttf)` \| (?<weight>\d+) \| (?<bytes>\d+) \| `(?<hash>[0-9a-f]{64})` \|\r?$", RegexOptions.Multiline)
            .ToDictionary(match => match.Groups["file"].Value);
        Assert.Equal(new[] { "Archivo-Bold.ttf", "Archivo-Regular.ttf" },
            Directory.GetFiles(Folder, "*.ttf").Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal));
        // The source is the variable face the core ships; the build script refuses any other.
        Assert.Contains(Sha256(File.ReadAllBytes(Path.Combine(TestRepository.Root, "ChartForgeX", "Typography", "Fonts", "Archivo.ttf"))), readme, StringComparison.Ordinal);

        var fonts = new Dictionary<string, HtmlBinaryAssetFile> {
            ["Archivo-Regular.ttf"] = HtmlOfficeImoAssets.PdfFontRegular,
            ["Archivo-Bold.ttf"] = HtmlOfficeImoAssets.PdfFontBold
        };
        foreach (var (file, asset) in fonts) {
            var bytes = asset.GetBytes();
            var record = recorded[file];
            var expectedHash = record.Groups["hash"].Value;
            Assert.Equal(expectedHash, Sha256(bytes));
            Assert.Equal(expectedHash, Sha256(File.ReadAllBytes(Path.Combine(Folder, file))));
            Assert.Equal(int.Parse(record.Groups["bytes"].Value, CultureInfo.InvariantCulture), asset.Length);
            Assert.Equal(file.Replace(".ttf", "", StringComparison.Ordinal).ToLowerInvariant() + "." + expectedHash.Substring(0, 12) + ".ttf", asset.FileName);
            Assert.Equal("font/ttf", asset.ContentType);
            Assert.Equal("sha384-" + Convert.ToBase64String(SHA384.HashData(bytes)), asset.Integrity);
            var tables = Tables(bytes);
            // OfficeIMO embeds static TrueType outlines only.
            Assert.DoesNotContain("fvar", tables.Keys);
            Assert.Contains("glyf", tables.Keys);
            var os2 = tables["OS/2"];
            var bold = file == "Archivo-Bold.ttf";
            Assert.Equal(int.Parse(record.Groups["weight"].Value, CultureInfo.InvariantCulture),
                BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(os2 + 4)));
            Assert.Equal(bold ? 0xA0 : 0xC0, BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(os2 + 62)));
            Assert.Equal(bold ? 1 : 0, BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(tables["head"] + 44)));
            bytes[0] ^= 1;
            Assert.NotEqual(bytes, asset.GetBytes());
        }
        Assert.Equal(new[] { HtmlOfficeImoAssets.PdfFontRegular, HtmlOfficeImoAssets.PdfFontBold }, HtmlOfficeImoAssets.PdfFonts());
        Assert.Equal(File.ReadAllText(Path.Combine(Folder, "OFL-Archivo.txt")), HtmlOfficeImoAssets.PdfFontLicense);
        Assert.Contains("SIL OPEN FONT LICENSE", HtmlOfficeImoAssets.PdfFontLicense, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ChartMarkupOnlyNamesExplicitPdfFontOverrides() {
        var plain = SampleChart().ToInteractiveHtmlPage(options => Options(options));
        Assert.DoesNotContain("data-cfx-pdf-font=", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-pdf-font-bold=", plain, StringComparison.Ordinal);

        var html = SampleChart().ToInteractiveHtmlPage(options => Options(options, "assets/a.ttf", "assets/b.ttf"));
        Assert.Contains("data-cfx-pdf-font=\"assets/a.ttf\"", html, StringComparison.Ordinal);
        Assert.Contains("data-cfx-pdf-font-bold=\"assets/b.ttf\"", html, StringComparison.Ordinal);
    }

    [BrowserTheory]
    [InlineData(HtmlChartTextPresentation.Browser)]
    [InlineData(HtmlChartTextPresentation.NativeContours)]
    public async Task PdfDownloadsEmbedTheFontsAndMapTextBackToUnicodeUnderTheStrictPolicy(HtmlChartTextPresentation presentation) {
        if (!InteractiveChartBrowser.Enabled) return;
        var path = ExternalCspBrowserHarness.AssetPath;
        await using var session = await OpenAsync(textPresentation: presentation);
        var page = session.Page;
        var fontRequests = new List<string>();
        page.Request += (_, request) => { if (request.Url.EndsWith(".ttf", StringComparison.Ordinal)) fontRequests.Add(request.Url); };

        // OfficeIMO's own coverage check for the shipped faces.
        var preflight = await page.EvaluateAsync<JsonElement>("""
            async fonts => {
                const load = async url => new OfficeIMO.PdfFont(new Uint8Array(await (await fetch(url)).arrayBuffer()));
                return await OfficeIMO.preflightPdfText('Łódź Zażółć gęślą jaźń Plzeň Győr Șiret – „cytat” €',
                    { fonts: { regular: await load(fonts[0]), bold: await load(fonts[1]) } });
            }
            """, new[] { path + HtmlOfficeImoAssets.PdfFontRegular.FileName, path + HtmlOfficeImoAssets.PdfFontBold.FileName });
        Assert.True(preflight.GetProperty("supported").GetBoolean(), preflight.ToString());
        fontRequests.Clear();

        for (var round = 0; round < 2; round++) {
            var pdf = await DownloadPdfAsync(page);
            // The bold title and the regular labels each embed their own subset.
            Assert.Equal(new[] { "Archivo-Bold", "Archivo-Regular" }, EmbeddedFontNames(pdf).OrderBy(name => name, StringComparer.Ordinal));
            var shown = ShownText(pdf);
            Assert.Contains(Title, shown);
            Assert.Contains("Kraków", shown);
            Assert.Contains("Gdańsk", shown);
        }
        Assert.Empty(await Warnings(page));
        // Each font is fetched once per page and reused by later downloads.
        Assert.Equal(2, fontRequests.Count);
        Assert.Equal(2, fontRequests.Distinct().Count());
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task TextOutsideTheDefaultFontStopsWithATranslatedMessage() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(title: "North Ж and λ", fontRequired: "Eksport PDF wymaga czcionki dla {characters}.");
        var page = session.Page;
        var downloads = 0;
        page.Download += (_, _) => downloads++;

        Assert.False(await ExportPdfAsync(page));
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        Assert.Equal("pdf", error.GetProperty("format").GetString());
        Assert.Equal("PDF_FONT_REQUIRED", error.GetProperty("code").GetString());
        Assert.Equal(new[] { "Ж", "λ" }, error.GetProperty("characters").EnumerateArray().Select(item => item.GetString()));
        const string message = "Eksport PDF wymaga czcionki dla “Ж”, “λ”.";
        Assert.Equal(message, error.GetProperty("message").GetString());
        await Assertions.Expect(page.Locator(".cfx-export-notice[role=alert]")).ToHaveTextAsync(message);
        Assert.Equal(0, downloads);
        Assert.Empty(await Warnings(page));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task AnUncoveredNativeContourLabelStopsThePdf() {
        if (!InteractiveChartBrowser.Enabled) return;
        var chart = SampleChart("Readings by day").XLabels("North", "λ")
            .Theme(VisualTheme.Graphite().WithFontFamily("JetBrains Mono"));
        await using var session = await OpenAsync(chart: chart, textPresentation: HtmlChartTextPresentation.NativeContours);
        var page = session.Page;
        Assert.True(await page.Locator("[data-cfx-ink-line=λ][data-cfx-pdf-x]").CountAsync() > 0);
        Assert.False(await ExportPdfAsync(page));
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        Assert.Equal("PDF_FONT_REQUIRED", error.GetProperty("code").GetString());
        Assert.Equal("λ", Assert.Single(error.GetProperty("characters").EnumerateArray()).GetString());
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task ARegularOverrideReplacesBothDefaultFaces() {
        if (!InteractiveChartBrowser.Enabled) return;
        var custom = new HtmlBinaryAssetFile("custom-face", "ttf", "font/ttf", HtmlOfficeImoAssets.PdfFontBold.GetBytes());
        await using var session = await OpenAsync(regular: ExternalCspBrowserHarness.AssetPath + custom.FileName,
            additionalFont: custom, textPresentation: HtmlChartTextPresentation.Browser);
        var page = session.Page;
        await page.Locator("body").EvaluateAsync("body => { body.dataset.cfxPdfFont = 'outer.ttf'; body.dataset.cfxPdfFontBold = 'outer-bold.ttf'; }");
        var requests = new List<string>();
        page.Request += (_, request) => requests.Add(request.Url);
        var pdf = await DownloadPdfAsync(page);
        Assert.Equal("Archivo-Bold", Assert.Single(EmbeddedFontNames(pdf)));
        Assert.Contains(Title, ShownText(pdf));
        Assert.EndsWith("/" + custom.FileName, Assert.Single(requests, url => url.EndsWith(".ttf", StringComparison.Ordinal)), StringComparison.Ordinal);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task AnUnavailableOverrideNeverFallsBackToArchivoOrAStandardFont() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(regular: ExternalCspBrowserHarness.AssetPath + "missing.ttf", title: "ASCII title");
        var page = session.Page;
        var requests = new List<string>();
        page.Request += (_, request) => requests.Add(request.Url);
        Assert.False(await ExportPdfAsync(page));
        await AssertFontUnavailableAsync(page);
        Assert.EndsWith("/missing.ttf", Assert.Single(requests, url => url.EndsWith(".ttf", StringComparison.Ordinal)), StringComparison.Ordinal);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OfficeMenuLoadsThePdfScriptAndDefaultFontsOnlyWhenRequested(bool externalAssets) {
        if (!InteractiveChartBrowser.Enabled) return;
        const string title = "Readings by day — café";
        await using var session = await OpenAsync(null, null, title, externalAssets: externalAssets);
        var page = session.Page;
        var requests = new List<string>();
        page.Request += (_, request) => requests.Add(request.Url);

        // The menu and CSV can run without downloading the PDF feature.
        await page.Locator(".cfx-stage").ClickAsync(new() { Button = MouseButton.Right, Position = new() { X = 20, Y = 20 } });
        var menu = page.Locator(".cfx-chart-context-menu");
        await page.RunAndWaitForDownloadAsync(() => menu.Locator("[data-cfx-context-action=csv]").ClickAsync());
        Assert.DoesNotContain(requests, IsPdfFeature);
        await page.Locator(".cfx-stage").ClickAsync(new() { Button = MouseButton.Right, Position = new() { X = 20, Y = 20 } });
        Assert.DoesNotContain(requests, IsPdfFeature);
        Assert.DoesNotContain(requests, url => url.EndsWith(".ttf", StringComparison.Ordinal));

        var pdf = await DownloadPdfAsync(page, () => menu.Locator("[data-cfx-context-action=pdf]").ClickAsync());
        Assert.Single(requests, IsPdfFeature);
        Assert.True(PdfStreams(pdf).Sum(stream => Regex.Matches(stream, @" re W n").Count) > 1,
            "The chart's own rectangular clips must be written alongside the PDF drawing's outer clip.");
        Assert.Contains("Archivo-Regular", EmbeddedFontNames(pdf));
        Assert.Equal(2, requests.Count(url => url.EndsWith(".ttf", StringComparison.Ordinal)));
        Assert.Empty(await Warnings(page));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.cfxErrors.length"));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserTheory]
    [InlineData("rx: 12px; ry: 12px;")]
    [InlineData("transform: rotate(5deg);")]
    public async Task DrawingPreflightSkipsRemovedLabelsButReportsUnsupportedClipShapes(string clipCss) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(title: "Readings by day",
            extraCss: ".cfx-stage svg clipPath > rect { " + clipCss + " }");
        var page = session.Page;
        await page.Locator(".cfx-stage svg").EvaluateAsync("""
            svg => {
                // The viewport painter marks excluded captions this way before serialization removes them.
                const label = svg.querySelector('text');
                label.dataset.cfxWindowLabelHidden = '';
                label.textContent = 'Ж';
            }
            """);
        await DownloadPdfAsync(page);
        var warning = Assert.Single(await Warnings(page));
        Assert.Equal(new[] { "CLIP_IGNORED" }, Codes(warning));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task InlineOfficeScriptsReportMissingFontAssets() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scripts = string.Concat(HtmlOfficeImoAssets.Files().Select(file => "<script>" + file.Content + "</script>"));
        var html = SampleChart("Readings by day").ToInteractiveHtmlPage(options => Options(options));
        await using var session = await InteractiveChartBrowser.OpenAsync(html.Replace("</body>", scripts + "</body>", StringComparison.Ordinal));
        await ObserveExportAsync(session.Page);
        Assert.False(await ExportPdfAsync(session.Page));
        await AssertFontUnavailableAsync(session.Page);
    }

    [BrowserFact]
    public async Task SplitInlineOfficeScriptsRetainTheDefaultFontAssets() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scripts = string.Concat(HtmlOfficeImoAssets.Files().Select(file => "<script>" + file.Content + "</script>"));
        var html = SampleChart().ToInteractiveHtmlPage(options => Options(options));
        var page = ExternalCspBrowserHarness.Split(html.Replace("</body>", scripts + "</body>", StringComparison.Ordinal));
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(page);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page);
        Assert.Contains("Archivo-Regular", EmbeddedFontNames(await DownloadPdfAsync(session.Page)));
        await ExternalCspBrowserHarness.AssertCleanAsync(session.Page);
    }

    private static async Task AssertFontUnavailableAsync(IPage page) {
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        Assert.Equal("PDF_FONT_UNAVAILABLE", error.GetProperty("code").GetString());
        await Assertions.Expect(page.Locator(".cfx-export-notice[role=alert]"))
            .ToHaveTextAsync("PDF export could not load its font. Serve the PDF font files over HTTP or specify another font.");
    }

    [BrowserFact]
    public async Task CompactSubtitleKeepsItsUnicodeTextInThePdf() {
        if (!InteractiveChartBrowser.Enabled) return;
        var chart = SampleChart("Readings by day").Subtitle(Title);
        await using var session = await OpenAsync(chart: chart, width: 480);
        var page = session.Page;
        await page.Locator(".cfx-responsive-heading[data-cfx-shown] .cfx-responsive-heading__subtitle").WaitForAsync();

        Assert.Contains(Title, ShownText(await DownloadPdfAsync(page)));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserTheory]
    [InlineData("color-cbdt1", false)]
    [InlineData("bitmap-1-1-1", true)]
    public async Task RasterBackedTextNeedsCoverageAndUsesTheOriginalCaption(string fixture, bool supported) {
        if (!InteractiveChartBrowser.Enabled) return;
        try {
            await using var session = await OpenAsync(null, null, chart: HtmlNativeLineInkTests.Model(fixture),
                textPresentation: HtmlChartTextPresentation.Automatic);
            var page = session.Page;
            Assert.True(await page.Locator(".cfx-stage [data-cfx-native-raster-text-ink] image").CountAsync() > 0);
            if (supported) {
                var pdf = await DownloadPdfAsync(page);
                Assert.Contains("A", ShownText(pdf));
                Assert.Empty(await Warnings(page));
            } else {
                Assert.False(await ExportPdfAsync(page));
                var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
                Assert.Equal("PDF_FONT_REQUIRED", error.GetProperty("code").GetString());
                Assert.Equal("😀", Assert.Single(error.GetProperty("characters").EnumerateArray()).GetString());
            }
            await ExternalCspBrowserHarness.AssertCleanAsync(page);
        } finally { FontRegistry.Clear(); }
    }

    [BrowserFact]
    public async Task SplitFragmentsKeepPdfAvailableWhenOnlyTheSecondChartCanExport() {
        if (!InteractiveChartBrowser.Enabled) return;
        var first = SampleChart("First chart").ToInteractiveHtmlFragment(options => {
            Options(options);
            options.Interaction.Features &= ~ChartInteractionFeatures.Export;
        });
        var second = SampleChart("Second chart").ToInteractiveHtmlFragment(options => Options(options));
        await using var session = await OpenOfficePageAsync("<!doctype html><html><head></head><body>" + first + second + "</body></html>");
        var page = session.Page;
        var chart = page.Locator(".cfx-interactive-chart").Last;
        var pdf = await DownloadPdfAsync(page, () => chart.EvaluateAsync("root => ChartForgeXCharts.get(root).exportData('pdf')"));
        Assert.StartsWith("%PDF-", pdf, StringComparison.Ordinal);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    private static bool IsPdfFeature(string url) => url.Contains("/cfx-feature-pdf.", StringComparison.Ordinal);

    private static async Task<HtmlBrowserSession> OpenAsync(string? regular = null, string? bold = null, string title = Title, string? fontRequired = null,
        Chart? chart = null, int width = 1100, bool externalAssets = false, string? extraCss = null,
        HtmlChartTextPresentation? textPresentation = null, HtmlBinaryAssetFile? additionalFont = null) {
        var html = (chart ?? SampleChart(title)).ToInteractiveHtmlPage(options => {
            Options(options, regular, bold);
            if (externalAssets) options.ExternalAssets = new HtmlAssetReferences(ExternalCspBrowserHarness.AssetPath);
            if (textPresentation.HasValue) options.TextPresentation = textPresentation.Value;
            if (fontRequired != null) options.Localization[HtmlChartText.PdfFontRequired] = fontRequired;
        });
        if (extraCss != null) html = html.Replace("</head>", "<style>" + extraCss + "</style></head>", StringComparison.Ordinal);
        var session = await OpenOfficePageAsync(html, width, additionalFont);
        await ObserveExportAsync(session.Page);
        return session;
    }

    private static Task ObserveExportAsync(IPage page) => page.EvaluateAsync("""
            () => { window.cfxWarnings = []; window.cfxErrors = [];
                const root = document.querySelector('.cfx-interactive-chart');
                root.addEventListener('cfxexportwarning', event => window.cfxWarnings.push(event.detail));
                root.addEventListener('cfxexporterror', event => window.cfxErrors.push(event.detail)); }
            """);

    private static async Task<HtmlBrowserSession> OpenOfficePageAsync(string html, int width = 1100, HtmlBinaryAssetFile? additionalFont = null) {
        var scripts = string.Concat(HtmlOfficeImoAssets.Files().Select(file =>
            $"<script src=\"{ExternalCspBrowserHarness.AssetPath}{file.FileName}\" integrity=\"{file.Integrity}\" crossorigin=\"anonymous\"></script>"));
        var page = ExternalCspBrowserHarness.Split(html.Replace("</body>", scripts + "</body>", StringComparison.Ordinal));
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(page);
        var files = HtmlInteractiveAssetFiles.Charts().Concat(HtmlOfficeImoAssets.Files());
        return await ExternalCspBrowserHarness.OpenAsync(page, files, width: width, binary: additionalFont == null ? null : new[] { additionalFont });
    }

    private static Task<bool> ExportPdfAsync(IPage page) =>
        page.EvaluateAsync<bool>("() => ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).exportData('pdf')");

    private static IEnumerable<string?> Codes(JsonElement warning) =>
        warning.GetProperty("diagnostics").EnumerateArray().Select(item => item.GetProperty("code").GetString());

    private static async Task<JsonElement[]> Warnings(IPage page) =>
        (await page.EvaluateAsync<JsonElement>("() => window.cfxWarnings")).EnumerateArray().ToArray();

    private static async Task<string> DownloadPdfAsync(IPage page, Func<Task>? export = null) {
        var download = await page.RunAndWaitForDownloadAsync(export ?? (() => ExportPdfAsync(page)));
        await using var stream = await download.CreateReadStreamAsync();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return Encoding.Latin1.GetString(memory.ToArray());
    }

    // The fixture PDFs use generation zero.
    private static Dictionary<string, string> PdfObjects(string pdf) =>
        Regex.Matches(pdf, @"^(?<id>\d+) 0 obj\r?\n(?<body>.*?)\r?\nendobj", RegexOptions.Multiline | RegexOptions.Singleline)
            .ToDictionary(match => match.Groups["id"].Value, match => match.Groups["body"].Value);

    private static string? PdfStream(string value, IReadOnlyDictionary<string, string> objects) {
        var header = Regex.Match(value, @"^<<(?<dictionary>.*?)>>\s*stream\r?\n", RegexOptions.Singleline);
        if (!header.Success) return null;
        var dictionary = header.Groups["dictionary"].Value;
        var lengthEntry = Regex.Match(dictionary, @"/Length\s+(\d+)( 0 R)?");
        var lengthValue = lengthEntry.Groups[1].Value;
        if (lengthEntry.Groups[2].Success) lengthValue = objects[lengthValue];
        var length = int.Parse(lengthValue, CultureInfo.InvariantCulture);
        if (!dictionary.Contains("/FlateDecode", StringComparison.Ordinal)) return value.Substring(header.Length, length);
        var bytes = Encoding.Latin1.GetBytes(value.Substring(header.Length, length));
        using var input = new ZLibStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return Encoding.Latin1.GetString(output.ToArray());
    }

    private static IEnumerable<string> PdfStreams(string pdf) => PdfStreams(PdfObjects(pdf));

    private static IEnumerable<string> PdfStreams(IReadOnlyDictionary<string, string> objects) =>
        objects.Values.Select(value => PdfStream(value, objects)).OfType<string>();

    // Resolve each Tf resource to its own ToUnicode stream before decoding the Tj run.
    private static HashSet<string> ShownText(string pdf) {
        var objects = PdfObjects(pdf);
        var fontResources = Assert.Single(objects.Values, value => value.Contains("/Font <<", StringComparison.Ordinal));
        var maps = Regex.Matches(fontResources, @"/(?<name>F\d+)\s+(?<font>\d+) 0 R").ToDictionary(
            match => match.Groups["name"].Value, match => {
                var font = objects[match.Groups["font"].Value];
                var reference = Regex.Match(font, @"/ToUnicode\s+(\d+) 0 R");
                var cmap = PdfStream(objects[reference.Groups[1].Value], objects)!;
                return Regex.Matches(cmap, @"<(?<code>[0-9a-fA-F]{4})>\s*<(?<unicode>[0-9a-fA-F]+)>").ToDictionary(
                    entry => entry.Groups["code"].Value, entry => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(entry.Groups["unicode"].Value)),
                    StringComparer.OrdinalIgnoreCase);
            });
        Assert.NotEmpty(maps);
        var shown = new HashSet<string>(StringComparer.Ordinal);
        foreach (var stream in PdfStreams(objects)) {
            Dictionary<string, string>? currentMap = null;
            foreach (Match item in Regex.Matches(stream, @"/(?<name>F\d+)\s+[\d.]+\s+Tf|<(?<hex>(?:[0-9a-fA-F]{4})+)>\s*Tj")) {
                if (item.Groups["name"].Success) {
                    currentMap = maps.GetValueOrDefault(item.Groups["name"].Value);
                } else if (currentMap != null) {
                    var hex = item.Groups["hex"].Value;
                    var text = new StringBuilder();
                    for (var i = 0; i < hex.Length; i += 4) text.Append(currentMap[hex.Substring(i, 4)]);
                    shown.Add(text.ToString());
                }
            }
        }
        return shown;
    }

    // The writer uses generic PDF resource names. Read the PostScript name from the embedded TrueType name table.
    private static IEnumerable<string> EmbeddedFontNames(string pdf) {
        var objects = PdfObjects(pdf);
        foreach (Match match in Regex.Matches(pdf, @"/FontFile2 (\d+) 0 R")) {
            var bytes = Encoding.Latin1.GetBytes(PdfStream(objects[match.Groups[1].Value], objects)!);
            var table = Tables(bytes)["name"];
            int Read(int offset) => BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset));
            var record = Assert.Single(Enumerable.Range(0, Read(table + 2)).Select(i => table + 6 + 12 * i),
                offset => Read(offset) == 3 && Read(offset + 2) == 1 && Read(offset + 4) == 0x409 && Read(offset + 6) == 6);
            yield return Encoding.BigEndianUnicode.GetString(bytes, table + Read(table + 4) + Read(record + 10), Read(record + 8));
        }
    }

    private static Dictionary<string, int> Tables(byte[] font) {
        var count = (font[4] << 8) | font[5];
        return Enumerable.Range(0, count).ToDictionary(index => Encoding.ASCII.GetString(font, 12 + index * 16, 4),
            index => (font[20 + index * 16] << 24) | (font[21 + index * 16] << 16) | (font[22 + index * 16] << 8) | font[23 + index * 16]);
    }

    // Polish labels unless the title is Windows-1252 text, which keeps the whole chart within it.
    private static Chart SampleChart(string title = Title) => title == Title
        ? Chart.Create().Size(640, 360).Title(title).XLabels("Kraków", "Gdańsk").AddBar("Średnia", ChartPoints.FromValues(4, 7))
        : Chart.Create().Size(640, 360).Title(title).XLabels("North", "South").AddBar("Average", ChartPoints.FromValues(4, 7));

    private static void Options(HtmlChartInteractionOptions options, string? regular = null, string? bold = null) {
        options.IncludeContextMenu = true; options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
        options.Interaction.Features |= ChartInteractionFeatures.Export;
        options.PdfFontUrl = regular; options.PdfBoldFontUrl = bold;
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
