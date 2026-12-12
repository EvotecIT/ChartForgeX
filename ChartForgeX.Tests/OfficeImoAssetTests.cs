using System.Security.Cryptography;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The vendored OfficeIMO adapter is the recorded build, stays opt-in and runs under the files-only policy.</summary>
public sealed class OfficeImoAssetTests {
    private static readonly string Folder = Path.Combine(TestRepository.Root, "ChartForgeX.Interactivity.Html", "ThirdParty", "OfficeIMO");

    [Fact]
    public void EmbeddedFilesAreTheVendoredBundlesRecordedInTheReadme() {
        var readme = File.ReadAllText(Path.Combine(Folder, "README.md"));
        Assert.Matches(@"\| Commit \| `[0-9a-f]{40}` \|", readme);
        Assert.Matches(@"\| Package version \| `\d+\.\d+\.\d+` \|", readme);
        var recorded = Regex.Matches(readme, @"^\| `(?<file>[^`]+\.js)` \| `(?<hash>[0-9a-f]{64})` \|$", RegexOptions.Multiline)
            .ToDictionary(match => match.Groups["file"].Value, match => match.Groups["hash"].Value);
        Assert.Equal(new[] { "officeimo-chartforgex-adapter.min.js", "officeimo.min.js" },
            Directory.GetFiles(Folder, "*.js").Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal(recorded.Keys.OrderBy(name => name, StringComparer.Ordinal),
            Directory.GetFiles(Folder, "*.js").Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal));
        foreach (var (file, hash) in recorded)
            Assert.True(hash == Sha256(File.ReadAllBytes(Path.Combine(Folder, file))), file + " differs from the build recorded in README.md.");

        var embedded = new Dictionary<string, HtmlAssetFile> {
            ["officeimo.min.js"] = HtmlOfficeImoAssets.Core,
            ["officeimo-chartforgex-adapter.min.js"] = HtmlOfficeImoAssets.ChartForgeXAdapter
        };
        foreach (var (file, asset) in embedded) {
            var bytes = asset.GetBytes();
            Assert.Equal(recorded[file], Sha256(bytes));
            Assert.Equal("text/javascript", asset.ContentType);
            Assert.Equal(Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(file)) + "." + recorded[file].Substring(0, 12) + ".js", asset.FileName);
            Assert.Equal("sha384-" + Convert.ToBase64String(SHA384.HashData(bytes)), asset.Integrity);
            Assert.DoesNotMatch(@"\beval\s*\(|\bnew\s+Function\s*\(|</script", asset.Content);
        }
        Assert.Equal(new[] { HtmlOfficeImoAssets.Core, HtmlOfficeImoAssets.ChartForgeXAdapter }, HtmlOfficeImoAssets.Files());
        Assert.Contains("exportChartForgeX", HtmlOfficeImoAssets.ChartForgeXAdapter.Content, StringComparison.Ordinal);
        Assert.Equal(File.ReadAllText(Path.Combine(Folder, "LICENSE")), HtmlOfficeImoAssets.License);
        Assert.Contains("Permission is hereby granted, free of charge", HtmlOfficeImoAssets.License, StringComparison.Ordinal);
    }

    [Fact]
    public void ChartPagesDoNotLoadTheAdapterByDefault() {
        var html = SampleChart().ToInteractiveHtmlPage(Options);
        // The runtime only looks for OfficeIMO.exportChartForgeX; the writers stay out of the page.
        Assert.DoesNotContain("@evotecit/officeimo/modules", html, StringComparison.Ordinal);
        Assert.DoesNotContain(HtmlOfficeImoAssets.Core.FileName, html, StringComparison.Ordinal);
        Assert.DoesNotContain(HtmlOfficeImoAssets.Core, HtmlInteractiveAssetFiles.Charts());
    }

    [Fact]
    public void PublishingTheOfficeScriptsAlsoWritesTheDefaultPdfFonts() {
        var directory = Path.Combine(Path.GetTempPath(), "cfx-office-assets-" + Guid.NewGuid().ToString("N"));
        try {
            var paths = HtmlInteractiveAssetFiles.WriteTo(directory, HtmlOfficeImoAssets.Files());
            foreach (var font in HtmlOfficeImoAssets.PdfFonts()) {
                var path = Path.Combine(directory, font.FileName);
                Assert.Contains(path, paths);
                Assert.Equal(font.GetBytes(), File.ReadAllBytes(path));
            }
            var license = Assert.Single(paths, path => Path.GetFileName(path).StartsWith("archivo-ofl.", StringComparison.Ordinal));
            Assert.Equal(HtmlOfficeImoAssets.PdfFontLicense, File.ReadAllText(license));
        } finally {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoaderDescribesThePublishedScriptsAndStaysOptional() {
        var loader = HtmlOfficeImoAssets.Loader;
        Assert.DoesNotContain(loader, HtmlInteractiveAssetFiles.Charts());
        Assert.Equal(new[] { loader, HtmlOfficeImoAssets.Core, HtmlOfficeImoAssets.ChartForgeXAdapter }, HtmlOfficeImoAssets.OnDemandFiles());
        Assert.DoesNotContain("__CFX_", loader.Content, StringComparison.Ordinal);
        foreach (var file in HtmlOfficeImoAssets.Files()) {
            Assert.Contains(Sha256(file.GetBytes()), loader.Content, StringComparison.Ordinal);
            Assert.Contains(file.Integrity, loader.Content, StringComparison.Ordinal);
        }
    }

    private static HtmlExternalPage OfficePage(params HtmlAssetFile[] scripts) {
        var tags = string.Concat(scripts.Select(file =>
            $"<script src=\"{ExternalCspBrowserHarness.AssetPath}{file.FileName}\" integrity=\"{file.Integrity}\" crossorigin=\"anonymous\"></script>"));
        var html = SampleChart().ToInteractiveHtmlPage(Options);
        var page = ExternalCspBrowserHarness.Split(html.Replace("</body>", tags + "</body>", StringComparison.Ordinal));
        ExternalCspBrowserHarness.AssertSourceLoadsFilesOnly(page);
        return page;
    }

    [BrowserFact]
    public async Task FirstDownloadLoadsOfficeOnceUnderTheFilesOnlyPolicy() {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = OfficePage(HtmlOfficeImoAssets.Loader);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page, HtmlOfficeImoAssets.OnDemandFiles());
        var browser = session.Page;
        Assert.False(await browser.EvaluateAsync<bool>("() => !!window.OfficeIMO"));
        Assert.StartsWith("PK", await DownloadAsync(browser, "xlsx", ".xlsx"), StringComparison.Ordinal);
        Assert.StartsWith("%PDF-", await DownloadAsync(browser, "pdf", ".pdf"), StringComparison.Ordinal);
        foreach (var file in HtmlOfficeImoAssets.Files())
            Assert.Equal(1, await browser.Locator($"script[src$='{file.FileName}']").CountAsync());
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    [BrowserFact]
    public async Task DisposalSettlesTheExportWhileAnotherCallerStillNeedsTheLoader() {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = OfficePage(HtmlOfficeImoAssets.Core, HtmlOfficeImoAssets.Loader);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page, HtmlOfficeImoAssets.OnDemandFiles());
        var browser = session.Page;
        await browser.EvaluateAsync("""
            async () => {
                let started;
                const loading = new Promise(resolve => started = resolve);
                window.ChartForgeXOfficeLoader = () => new Promise(resolve => {
                    window.finishAdapter = () => {
                        window.OfficeIMO.exportChartForgeX = () => {};
                        resolve();
                    };
                    started();
                });
                const chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'));
                window.result = chart.exportData('xlsx').then(value => window.disposedResult = value);
                await loading;
                window.other = window[Symbol.for('ChartForgeX.chartFeatures')].office(new AbortController().signal);
                chart.dispose();
            }
            """);
        await browser.WaitForFunctionAsync("() => window.disposedResult === false");
        Assert.True(await browser.EvaluateAsync<bool>("async () => { finishAdapter(); return await other === OfficeIMO.exportChartForgeX; }"));
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    [BrowserFact]
    public async Task HostReusesCompatibleCoreAndRetriesOneSharedAdapterRequest() {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = OfficePage(HtmlOfficeImoAssets.Core, HtmlOfficeImoAssets.Loader);
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page, HtmlOfficeImoAssets.OnDemandFiles());
        var browser = session.Page;
        var requests = await browser.EvaluateAsync<string[]>("""
            async path => {
                const seen = [];
                window.ChartForgeXOfficeLoader = part => {
                    seen.push(part.name);
                    if (seen.length === 1) throw Error('retry');
                    return new Promise((resolve, reject) => {
                        const script = document.createElement('script');
                        script.src = path + part.fileName;
                        script.onload = resolve;
                        script.onerror = reject;
                        document.head.appendChild(script);
                    });
                };
                const root = document.querySelector('.cfx-interactive-chart');
                root.addEventListener('cfxexporterror', e => seen.push(e.detail.message));
                const chart = ChartForgeXCharts.get(root);
                const run = () => chart.exportData('xlsx');
                if (await run()) throw Error('unexpected download');
                if (!(await Promise.all([run(), run()])).every(Boolean)) throw Error('retry failed');
                return seen;
            }
            """, ExternalCspBrowserHarness.AssetPath);
        Assert.Equal(new[] { "officeimo-chartforgex-adapter", "retry", "officeimo-chartforgex-adapter" }, requests);
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    [BrowserFact]
    public async Task VendoredAdapterWritesExcelAndPdfUnderTheFilesOnlyPolicy() {
        if (!InteractiveChartBrowser.Enabled) return;
        var page = OfficePage(HtmlOfficeImoAssets.Files().ToArray());
        await using var session = await ExternalCspBrowserHarness.OpenAsync(page, HtmlOfficeImoAssets.Files());
        var browser = session.Page;
        Assert.True(await browser.EvaluateAsync<bool>("() => typeof window.OfficeIMO?.exportChartForgeX === 'function'"));

        Assert.StartsWith("PK", await DownloadAsync(browser, "xlsx", ".xlsx"), StringComparison.Ordinal);
        Assert.StartsWith("%PDF-", await DownloadAsync(browser, "pdf", ".pdf"), StringComparison.Ordinal);
        await ExternalCspBrowserHarness.AssertCleanAsync(browser);
    }

    private static async Task<string> DownloadAsync(IPage page, string action, string extension) {
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right, Position = new Position { X = 20, Y = 20 } });
        var menu = page.Locator(".cfx-chart-context-menu");
        await menu.WaitForAsync();
        var download = await page.RunAndWaitForDownloadAsync(() => menu.Locator($"[data-cfx-context-action={action}]").ClickAsync());
        Assert.EndsWith(extension, download.SuggestedFilename, StringComparison.Ordinal);
        await using var stream = await download.CreateReadStreamAsync();
        var header = new byte[5];
        var read = await stream.ReadAsync(header);
        return System.Text.Encoding.ASCII.GetString(header, 0, read);
    }

    private static Chart SampleChart() {
        var start = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc).ToOADate();
        var chart = Chart.Create().Size(640, 360).Title("Readings by day")
            .AddLine("Readings", new[] { new ChartPoint(start, 4), new ChartPoint(start + 1, 5.5), new ChartPoint(start + 2, 7) });
        chart.Options.XAxis.Scale = ChartScaleKind.Time;
        return chart;
    }

    private static void Options(HtmlChartInteractionOptions options) {
        options.IncludeContextMenu = true; options.ResponsiveLayout = HtmlChartResponsiveLayout.Fit;
        options.Interaction.Features |= ChartInteractionFeatures.Export;
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
