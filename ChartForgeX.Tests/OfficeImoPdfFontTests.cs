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
    public async Task HostFontBytesExportWithoutFetchingAnyFont(bool externalAssets) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(regular: ExternalCspBrowserHarness.AssetPath + "missing.ttf", externalAssets: externalAssets);
        var page = session.Page;
        await LoadHostFacesAsync(page);
        // The page keeps the faces until the PDF script arrives with the first download.
        if (externalAssets) Assert.Equal(0, await page.Locator("script[data-cfx-feature=pdf]").CountAsync());
        await page.EvaluateAsync("""
            () => {
                const frame = document.body.appendChild(document.createElement('iframe'));
                const foreign = frame.contentWindow;
                const regular = new foreign.Uint8Array(hostFaces.regular.length + 2).subarray(1, -1);
                regular.set(hostFaces.regular);
                const bold = new foreign.Uint8Array(hostFaces.bold).buffer;
                ChartForgeXCharts.setPdfFonts({ regular, bold });
                frame.remove();
            }
            """);
        for (var round = 0; round < 2; round++) {
            var pdf = await DownloadPdfAsync(page);
            Assert.Equal(new[] { "Archivo-Bold", "Archivo-Regular" }, EmbeddedFontNames(pdf).OrderBy(name => name, StringComparer.Ordinal));
            Assert.Contains(Title, ShownText(pdf));
        }
        Assert.Empty(await page.EvaluateAsync<string[]>("() => hostFetches"));
        // Both faces are prepared for the first download and reused by the second.
        Assert.Equal(2, await page.EvaluateAsync<int>("() => preparedFaces.length"));
        Assert.Empty(await Warnings(page));
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.cfxErrors.length"));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task ChartFacesReplacePageFacesWhichReplaceFontUrls() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(regular: ExternalCspBrowserHarness.AssetPath + "missing.ttf", bold: ExternalCspBrowserHarness.AssetPath + "missing-bold.ttf");
        var page = session.Page;
        await LoadHostFacesAsync(page);
        async Task<string> ExportedFaceAsync(string set) {
            await page.EvaluateAsync("set => { const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); new Map([ "
                + "['page', () => ChartForgeXCharts.setPdfFonts({ regular: hostFaces.bold })], ['chart', () => chart.setPdfFonts({ regular: hostFaces.regular })], "
                + "['clear', () => chart.setPdfFonts(null)] ]).get(set)(); }", set);
            return Assert.Single(EmbeddedFontNames(await DownloadPdfAsync(page)));
        }
        // Each override supplies the whole family, so no bold face joins it from a lower level.
        Assert.Equal("Archivo-Bold", await ExportedFaceAsync("page"));
        Assert.Equal("Archivo-Regular", await ExportedFaceAsync("chart"));
        // Chart faces outlive a content update.
        await page.EvaluateAsync("html => ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).update(new DOMParser().parseFromString(html, 'text/html').querySelector('.cfx-interactive-chart'))",
            ExternalCspBrowserHarness.Split(SampleChart().ToInteractiveHtmlFragmentWithoutAssets(options =>
                Options(options, ExternalCspBrowserHarness.AssetPath + "missing.ttf"))).Html);
        Assert.Equal("Archivo-Regular", Assert.Single(EmbeddedFontNames(await DownloadPdfAsync(page))));
        Assert.Equal("Archivo-Bold", await ExportedFaceAsync("clear"));
        Assert.Empty(await page.EvaluateAsync<string[]>("() => hostFetches"));

        await page.EvaluateAsync("() => ChartForgeXCharts.setPdfFonts(null)");
        Assert.False(await ExportPdfAsync(page));
        await AssertFontUnavailableAsync(page);

        var refused = await page.EvaluateAsync<int>("""
            () => [undefined, {}, { regular: 'a.ttf' }, { bold: hostFaces.bold }, { regular: hostFaces.regular, bold: 1 }, { regular: hostFaces.regular, italic: hostFaces.bold }]
                .filter(fonts => { try { ChartForgeXCharts.setPdfFonts(fonts); return false; } catch (error) { return error instanceof TypeError; } }).length
            """);
        Assert.Equal(6, refused);
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task OnePreparedFaceServesEveryChartAndChangedBytesPrepareANewOne() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenTwoChartsAsync();
        var page = session.Page;
        var result = await page.EvaluateAsync<JsonElement>("""
            async () => {
                const charts = [...document.querySelectorAll('.cfx-interactive-chart')].map(root => ChartForgeXCharts.get(root));
                const both = () => Promise.all(charts.map(chart => chart.exportData('pdf')));
                const counts = [], saved = [];
                let loads = 0;
                ChartForgeXCharts.setPdfFonts({ regular: async () => { loads++; await Promise.resolve(); return hostFaces.regular.slice().buffer; } });
                saved.push(await both(), await both());
                counts.push(preparedFaces.length);
                const bytes = hostFaces.regular.slice();
                charts.forEach(chart => chart.setPdfFonts({ regular: bytes }));
                saved.push(await both(), await both());
                counts.push(preparedFaces.length);
                // A new version copied over the same array is a new face.
                bytes.set(hostFaces.regular); bytes[bytes.length - 1] ^= 1;
                saved.push(await both());
                counts.push(preparedFaces.length);
                bytes.fill(0);
                saved.push(await both());
                bytes.set(hostFaces.regular);
                saved.push(await both());
                const before = preparedFaces.length;
                charts.forEach(chart => chart.setPdfFonts({ regular: window.sharedFace }));
                saved.push(await both());
                const shared = preparedFaces.length - before;
                const provider = { toBytes: () => bytes.slice() };
                charts.forEach(chart => chart.setPdfFonts({ regular: provider }));
                saved.push(await both(), await both());
                return { loads, counts, saved: saved.map(pair => pair.join()), shared, provider: preparedFaces.length - before };
            }
            """);
        Assert.Equal(1, result.GetProperty("loads").GetInt32());
        Assert.Equal(new[] { 1, 2, 3 }, result.GetProperty("counts").EnumerateArray().Select(item => item.GetInt32()));
        Assert.Equal(new[] { "true,true", "true,true", "true,true", "true,true", "true,true", "false,false", "true,true", "true,true", "true,true", "true,true" },
            result.GetProperty("saved").EnumerateArray().Select(item => item.GetString()));
        Assert.Equal(0, result.GetProperty("shared").GetInt32());
        Assert.Equal(1, result.GetProperty("provider").GetInt32());
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task FailedAndCanceledFaceLoadsRunAgainOnTheNextExport() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenTwoChartsAsync();
        var page = session.Page;
        await page.EvaluateAsync("""
            () => { const attempts = [() => { throw new Error('offline'); }, () => Promise.reject(new Error('refused')), () => 'not a font', () => new Uint8Array(64)];
                ChartForgeXCharts.setPdfFonts({ regular: () => attempts.length ? attempts.shift()() : hostFaces.regular }); }
            """);
        for (var attempt = 0; attempt < 4; attempt++) {
            Assert.False(await ExportPdfAsync(page));
            await AssertFontUnavailableAsync(page);
            var error = (await page.EvaluateAsync<JsonElement>("() => window.cfxErrors.splice(0)"))[0];
            var diagnostic = Assert.Single(error.GetProperty("diagnostics").EnumerateArray());
            Assert.Equal("regular", diagnostic.GetProperty("face").GetString());
            if (attempt < 2) Assert.Equal(attempt == 0 ? "offline" : "refused", diagnostic.GetProperty("message").GetString());
        }
        Assert.Equal("Archivo-Regular", Assert.Single(EmbeddedFontNames(await DownloadPdfAsync(page))));
        Assert.Equal(0, await page.Locator(".cfx-export-notice").CountAsync());

        var canceled = await page.EvaluateAsync<JsonElement>("""
            async () => {
                const roots = [...document.querySelectorAll('.cfx-interactive-chart')], signals = [];
                let started, finish;
                const next = () => new Promise(resolve => { started = resolve; });
                const face = ({ signal }) => { signals.push(signal); started(); return new Promise(resolve => { finish = resolve; }); };
                ChartForgeXCharts.setPdfFonts({ regular: face });
                // The other chart keeps a shared load alive.
                let loading = next();
                const first = ChartForgeXCharts.get(roots[0]).exportData('pdf'), second = ChartForgeXCharts.get(roots[1]).exportData('pdf');
                await loading;
                ChartForgeXCharts.get(roots[0]).dispose();
                const outcome = [await first, signals[0].aborted];
                // Canceling the last export stops it, even though the function never settles.
                ChartForgeXCharts.get(roots[1]).dispose();
                outcome.push(await second, signals[0].aborted);
                loading = next();
                const third = ChartForgeXCharts.mount(roots[1]).exportData('pdf');
                await loading;
                finish(hostFaces.regular);
                outcome.push(await third, signals.length);
                return { outcome, errors: window.cfxErrors.length };
            }
            """);
        Assert.Equal("[false,false,false,true,true,2]", JsonSerializer.Serialize(canceled.GetProperty("outcome")));
        Assert.Equal(0, canceled.GetProperty("errors").GetInt32());

        await page.EvaluateAsync("""
            () => {
                const chart = ChartForgeXCharts.mount(document.querySelector('.cfx-interactive-chart'));
                chart.setPdfFonts({ regular: ({ signal }) => {
                    window.disposeSignal = signal;
                    chart.dispose();
                    return new Promise(() => {});
                } });
                void chart.exportData('pdf').then(result => { window.disposedExport = result; });
            }
            """);
        await page.WaitForFunctionAsync("() => window.disposedExport === false && window.disposeSignal?.aborted");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.cfxErrors.length"));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task AFaultedFaceStopsTheExportWhileTheOtherFaceIsStillPending() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(externalAssets: true);
        var page = session.Page;
        await LoadHostFacesAsync(page);
        await page.EvaluateAsync("""
            () => {
                let regularAttempts = 0, boldAttempts = 0;
                const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                chart.setPdfFonts({
                    regular: ({ signal }) => {
                        if (regularAttempts++) return hostFaces.regular;
                        window.pendingRegular = signal;
                        return new Promise(() => {});
                    },
                    bold: async () => {
                        if (!boldAttempts++) throw new Error('Bold font unavailable');
                        return hostFaces.bold;
                    }
                });
                void chart.exportData('pdf');
            }
            """);

        await AssertFontUnavailableAsync(page);
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        var diagnostic = Assert.Single(error.GetProperty("diagnostics").EnumerateArray());
        Assert.Equal("bold", diagnostic.GetProperty("face").GetString());
        Assert.Equal("Bold font unavailable", diagnostic.GetProperty("message").GetString());
        Assert.True(await page.EvaluateAsync<bool>("() => pendingRegular.aborted"));
        Assert.Equal(new[] { "Archivo-Bold", "Archivo-Regular" },
            EmbeddedFontNames(await DownloadPdfAsync(page)).OrderBy(name => name, StringComparer.Ordinal));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserTheory]
    [InlineData("Ж")]
    [InlineData("Ǹ")] // A Latin letter must not lose its accent either.
    public async Task AGlyphMissingFromAHostFaceStopsThePdf(string character) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(title: "North " + character);
        var page = session.Page;
        await LoadHostFacesAsync(page);
        await page.EvaluateAsync("() => ChartForgeXCharts.setPdfFonts({ regular: hostFaces.regular })");
        Assert.False(await ExportPdfAsync(page));
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        Assert.Equal("PDF_FONT_REQUIRED", error.GetProperty("code").GetString());
        Assert.Equal(character, Assert.Single(error.GetProperty("characters").EnumerateArray()).GetString());
        await Assertions.Expect(page.Locator(".cfx-export-notice[role=alert]")).ToContainTextAsync("“" + character + "”");
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    [BrowserFact]
    public async Task ChartPicturesAppearInThePdf() {
        if (!InteractiveChartBrowser.Enabled) return;
        var chart = PictorialArtworkTests.Model(.5).Pictorial(p => p.Artwork(ChartPictorialArtwork.FromImage(PictorialArtworkTests.Image())));
        await using var session = await OpenAsync(chart: chart);
        var page = session.Page;
        Assert.True(await page.Locator(".cfx-stage image").CountAsync() > 0);
        var pdf = await DownloadPdfAsync(page);
        Assert.Contains(PdfObjects(pdf).Values, value => value.Contains("/Subtype /Image", StringComparison.Ordinal)
            && value.Contains("/Width 8", StringComparison.Ordinal) && value.Contains("/Height 4", StringComparison.Ordinal));
        Assert.DoesNotContain("IMAGE_SKIPPED", (await Warnings(page)).SelectMany(Codes));
        await ExternalCspBrowserHarness.AssertCleanAsync(page);
    }

    private static async Task<HtmlBrowserSession> OpenTwoChartsAsync() {
        var charts = new[] { "First chart", "Second chart" }.Select(title => SampleChart(title).ToInteractiveHtmlFragment(options => Options(options)));
        var session = await OpenOfficePageAsync("<!doctype html><html><head></head><body>" + string.Concat(charts) + "</body></html>");
        await ObserveExportAsync(session.Page);
        await LoadHostFacesAsync(session.Page);
        return session;
    }

    // Hands the page the bytes it would already hold, then records every later fetch and prepared face.
    private static Task LoadHostFacesAsync(IPage page) => page.EvaluateAsync("""
        fonts => {
            const bytes = text => Uint8Array.from(atob(text), character => character.charCodeAt(0));
            window.hostFaces = { regular: bytes(fonts[0]), bold: bytes(fonts[1]) };
            window.sharedFace = new OfficeIMO.PdfFont(hostFaces.regular);
            window.hostFetches = []; window.preparedFaces = [];
            const load = window.fetch, create = OfficeIMO.PdfFont.create;
            window.fetch = (...args) => { hostFetches.push(String(args[0]?.url ?? args[0])); return load(...args); };
            OfficeIMO.PdfFont.create = async (...args) => { const font = await create.apply(OfficeIMO.PdfFont, args); preparedFaces.push(font); return font; };
        }
        """, HtmlOfficeImoAssets.PdfFonts().Select(font => Convert.ToBase64String(font.GetBytes())).ToArray());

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
        await Assertions.Expect(page.Locator(".cfx-export-notice[role=alert]"))
            .ToHaveTextAsync("PDF export could not load its font. Serve the PDF font files over HTTP or specify another font.");
        var error = Assert.Single((await page.EvaluateAsync<JsonElement>("() => window.cfxErrors")).EnumerateArray());
        Assert.Equal("PDF_FONT_UNAVAILABLE", error.GetProperty("code").GetString());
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
