using System.Globalization;
using System.IO.Compression;
using System.Text;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;
using static ChartForgeX.Tests.DenseSeriesScaleFixtures;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>
/// Measures saved dense report charts opened from disk in headless Chromium: initial bytes, ready time, hover p95,
/// one toolbar zoom and the JavaScript heap, for raw and decimated line and scatter series at 1k, 10k and 50k points.
/// Category=Performance keeps it out of CI; the budgets are local evidence on a named host. Set
/// <c>CFX_DENSE_SERIES_REPORT</c> to a file path to keep the measured table, and <c>CFX_DENSE_SERIES_SIZES</c> (for example
/// <c>1000</c>) to measure fewer sizes.
/// </summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class DenseSeriesScaleBrowserTests {
    private const int Loads = 3;
    private const int HoverSamples = 40;
    private const double ReadyBudgetMs = 1000;
    private const double HoverBudgetMs = 50;

    // Ready is the first frame painted after the runtime marks the chart bound, in milliseconds since navigation.
    private const string ReadyProbe = """
        (() => {
          new MutationObserver((records, observer) => {
            if (!records.some(record => record.target.getAttribute('data-cfx-runtime-bound') === 'true')) return;
            observer.disconnect();
            requestAnimationFrame(() => requestAnimationFrame(() => { window.cfxDenseReady = performance.now(); }));
          }).observe(document, { subtree: true, attributes: true, attributeFilter: ['data-cfx-runtime-bound'] });
        })();
        """;

    // Hover is the time from the pointer event to the second animation-frame callback after it.
    private const string HoverProbe = """
        () => {
          window.cfxDenseHover = [];
          document.addEventListener('pointermove', event => {
            const start = event.timeStamp;
            requestAnimationFrame(() => requestAnimationFrame(() => window.cfxDenseHover.push(performance.now() - start)));
          }, { capture: true });
        }
        """;

    private const string Frames = "() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))";

    private readonly ITestOutputHelper _output;

    public DenseSeriesScaleBrowserTests(ITestOutputHelper output) => _output = output;

    [BrowserFact]
    [Trait("Category", "Performance")]
    public async Task DenseReportChartsReportBytesReadyHoverZoomAndMemory() {
        if (!Enabled) return;
        var folder = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cfx-dense-series-" + Guid.NewGuid().ToString("N"))).FullName;
        try {
            await using var session = await HtmlBrowser.OpenSessionForNavigationAsync(new HtmlBrowserLaunchOptions {
                Browser = HtmlBrowserEngine.Chromium, Headless = true, Timeout = 120_000, ViewportWidth = 1400, ViewportHeight = 900
            });
            var page = session.Page;
            // Reduced motion makes zoom apply its window at once, so the zoom figure is work rather than easing time.
            await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
            await page.AddInitScriptAsync(ReadyProbe);
            var rows = new List<Measurement>();
            foreach (var family in new[] { Family.Line, Family.Scatter })
            foreach (var count in SelectedSizes())
            foreach (var path in new[] { DenseSeriesScaleFixtures.Path.Raw, DenseSeriesScaleFixtures.Path.Decimated }) {
                var file = System.IO.Path.Combine(folder, $"{family}-{path}-{count}.html".ToLowerInvariant());
                File.WriteAllText(file, Page(family, path, count), new UTF8Encoding(false));
                var row = await MeasureAsync(page, family, path, count, file);
                rows.Add(row);
                _output.WriteLine(row.ToString());
                File.Delete(file);
            }
            var table = Table(rows);
            _output.WriteLine(table);
            var report = Environment.GetEnvironmentVariable("CFX_DENSE_SERIES_REPORT");
            if (!string.IsNullOrWhiteSpace(report)) File.WriteAllText(report, table);

            AssertNoConsoleErrors(session);
            Assert.All(rows, row => Assert.True(row.ZoomMs >= 0, $"Zoom on the {row.Source} {row.Path} {row.Family} chart never settled."));
            foreach (var row in rows.Where(row => row.Path == DenseSeriesScaleFixtures.Path.Decimated && row.Source == 10_000)) {
                Assert.True(row.ReadyMs <= ReadyBudgetMs, $"The decimated 10k {row.Family} report chart was ready in {row.ReadyMs:F0} ms (budget {ReadyBudgetMs} ms).");
                Assert.True(row.HoverP95Ms <= HoverBudgetMs, $"The decimated 10k {row.Family} report chart hovered at p95 {row.HoverP95Ms:F0} ms (budget {HoverBudgetMs} ms).");
            }
        } finally {
            Directory.Delete(folder, true);
        }
    }

    private static async Task<Measurement> MeasureAsync(IPage page, Family family, DenseSeriesScaleFixtures.Path path, int count, string file) {
        var bytes = new FileInfo(file).Length;
        var url = new Uri(file).AbsoluteUri;
        var ready = new List<double>();
        for (var load = 0; load < Loads; load++) {
            await page.GotoAsync("about:blank");
            Trace($"{file}: load {load}");
            await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.Load, Timeout = 120_000 });
            Trace($"{file}: loaded");
            await page.WaitForFunctionAsync("() => typeof window.cfxDenseReady === 'number'", null, new() { Timeout = 120_000 });
            ready.Add(await page.EvaluateAsync<double>("() => window.cfxDenseReady"));
        }
        Trace($"{file}: ready {Median(ready):F0} ms");
        var retained = await page.Locator(PointTarget).CountAsync();
        Assert.Equal(path == DenseSeriesScaleFixtures.Path.Raw ? count : Math.Min(count, Width * 2), retained);
        var elements = await page.EvaluateAsync<long>("() => document.getElementsByTagName('*').length");

        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync("HeapProfiler.collectGarbage");
        await cdp.SendAsync("Performance.enable");
        var metrics = (await cdp.SendAsync("Performance.getMetrics"))!.Value.GetProperty("metrics").EnumerateArray()
            .ToDictionary(metric => metric.GetProperty("name").GetString()!, metric => metric.GetProperty("value").GetDouble());
        await cdp.DetachAsync();

        var hover = await HoverAsync(page);
        Trace($"{file}: hover p95 {Percentile(hover, .95):F0} ms");
        var zoom = await page.EvaluateAsync<double>("""
            async () => {
              // Zoom has settled at the first painted frame after the drawing stops changing.
              const root = document.querySelector('.cfx-interactive-chart'), stage = root.querySelector('.cfx-stage');
              let changes = 0, seen = 0, settled = 0, viewportChanged = false;
              const observer = new MutationObserver(records => { changes += records.length; });
              observer.observe(stage, { subtree: true, attributes: true, childList: true, characterData: true });
              root.addEventListener('cfxviewport', () => { viewportChanged = true; }, { once: true });
              const start = performance.now();
              root.querySelector('[data-cfx-zoom=in]').click();
              await new Promise(done => {
                const frame = now => {
                  if (viewportChanged && changes > 0 && changes === seen) { settled = now; done(); return; }
                  seen = changes;
                  if (now - start > 30000) { settled = start - 1; done(); return; }
                  requestAnimationFrame(frame);
                };
                requestAnimationFrame(frame);
              });
              observer.disconnect();
              return settled - start;
            }
            """);
        return new Measurement(family, path, count, retained, bytes, GzipLength(file), elements,
            Median(ready), Percentile(hover, .5), Percentile(hover, .95), zoom, metrics["JSHeapUsedSize"] / (1024 * 1024));
    }

    // Alternates between a retained point and a position 160 px away.
    private static async Task<List<double>> HoverAsync(IPage page) {
        var centres = await page.EvaluateAsync<double[][]>("""
            samples => {
              const targets = [...document.querySelectorAll('g[data-cfx-role="point"]')];
              return Array.from({ length: samples }, (_, index) => {
                const box = targets[Math.floor((index + .5) * targets.length / samples)].getBoundingClientRect();
                return [box.left + box.width / 2, box.top + box.height / 2];
              });
            }
            """, HoverSamples);
        await page.Mouse.MoveAsync(5, 5);
        await page.EvaluateAsync(Frames);
        await page.EvaluateAsync(HoverProbe);
        for (var index = 0; index < centres.Length; index++) {
            var (x, y) = ((float)centres[index][0], (float)centres[index][1]);
            await page.Mouse.MoveAsync(x, y);
            await page.EvaluateAsync(Frames);
            if (index == 0) await page.WaitForFunctionAsync("() => { const tip = document.querySelector('.cfx-tooltip'); return !!tip && !tip.hidden && tip.textContent.trim().length > 0; }");
            await page.Mouse.MoveAsync(x, y > 450 ? y - 160 : y + 160);
            await page.EvaluateAsync(Frames);
        }
        await page.EvaluateAsync(Frames);
        var samples = await page.EvaluateAsync<double[]>("() => window.cfxDenseHover");
        Assert.Equal(HoverSamples * 2, samples.Length);
        await page.Mouse.MoveAsync(5, 5);
        await page.EvaluateAsync(Frames);
        return samples.ToList();
    }

    private static IEnumerable<int> SelectedSizes() {
        var selected = Environment.GetEnvironmentVariable("CFX_DENSE_SERIES_SIZES");
        return string.IsNullOrWhiteSpace(selected) ? Sizes
            : selected.Split(',').Select(size => int.Parse(size.Trim(), CultureInfo.InvariantCulture)).ToArray();
    }

    // A long run reports its progress to CFX_DENSE_SERIES_TRACE, because test output arrives only at the end.
    private static void Trace(string text) {
        var trace = Environment.GetEnvironmentVariable("CFX_DENSE_SERIES_TRACE");
        if (!string.IsNullOrWhiteSpace(trace)) File.AppendAllText(trace, DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + text + Environment.NewLine);
    }

    private static long GzipLength(string file) {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true))
        using (var input = File.OpenRead(file)) input.CopyTo(gzip);
        return output.Length;
    }

    private static double Median(List<double> values) => Percentile(values, .5);

    private static double Percentile(List<double> values, double fraction) {
        var sorted = values.OrderBy(value => value).ToArray();
        return sorted[Math.Min(sorted.Length - 1, (int)Math.Ceiling(fraction * sorted.Length) - 1)];
    }

    private static string Table(IEnumerable<Measurement> rows) {
        var text = new StringBuilder();
        text.AppendLine("| Series | Source | Rendered | HTML | Gzip | Elements | Ready | Hover p50 | Hover p95 | Zoom | JS heap |");
        text.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var row in rows) text.AppendLine(row.TableRow());
        return text.ToString();
    }

    private sealed record Measurement(Family Family, DenseSeriesScaleFixtures.Path Path, int Source, int Retained, long Bytes, long GzipBytes,
        long Elements, double ReadyMs, double HoverP50Ms, double HoverP95Ms, double ZoomMs, double HeapMiB) {
        public string TableRow() => string.Format(CultureInfo.InvariantCulture,
            "| {0}, {1} | {2:N0} | {3:N0} | {4} | {5} | {6:N0} | {7:N0} ms | {8:N0} ms | {9:N0} ms | {10:N0} ms | {11:N1} MiB |",
            Family.ToString().ToLowerInvariant(), Path.ToString().ToLowerInvariant(), Source, Retained, Size(Bytes), Size(GzipBytes), Elements,
            ReadyMs, HoverP50Ms, HoverP95Ms, ZoomMs, HeapMiB);

        public override string ToString() => TableRow();

        private static string Size(long bytes) => bytes >= 1024 * 1024
            ? (bytes / (1024d * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
            : (bytes / 1024d).ToString("0", CultureInfo.InvariantCulture) + " KB";
    }
}
