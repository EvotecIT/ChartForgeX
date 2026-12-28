using System.Globalization;
using System.Text;
using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using Xunit.Abstractions;

namespace ChartForgeX.Tests;

/// <summary>
/// Measures the first stabilization of large Graph Explorer scenes while physics runs in the same-origin worker file, or
/// on the main thread with <c>CFX_GRAPH_LAYOUT_THREAD=main</c> (as on pages that can't use the worker):
/// main-thread long tasks, animation-frame gaps, layout time and the main thread's script, style and layout time for each renderer. The fixture is a seeded random tree
/// with about 1.5 edges per node and the Barnes-Hut solver. Category=Performance keeps it out of CI; the numbers are
/// local evidence on a named host. <c>CFX_GRAPH_LAYOUT_SIZES</c> picks renderers and sizes (default
/// <c>svg:1000,canvas:2500,webgl:5000</c>), <c>CFX_GRAPH_LAYOUT_HEADED=1</c> opens a visible browser, and
/// <c>CFX_GRAPH_LAYOUT_REPORT</c> keeps the measured table in a file.
/// </summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class GraphLayoutScaleBrowserTests {
    private const string Origin = "https://chartforgex.test";

    // Installed before the runtime: long tasks and frame gaps from navigation until the graph reports stabilization.
    private const string Probe = """
        (() => {
          const log = window.__cfxLayout = { longTasks: [], frames: [], stabilizedAt: 0, ticks: 0 };
          try { new PerformanceObserver(list => list.getEntries().forEach(entry => log.longTasks.push(entry.duration))).observe({ type: 'longtask', buffered: true }); } catch {}
          document.addEventListener('cfxgraphstabilized', event => { log.stabilizedAt = performance.now(); log.ticks = event.detail?.ticks || 0; });
          const frame = now => { log.frames.push(now); if (!log.stabilizedAt) requestAnimationFrame(frame); };
          requestAnimationFrame(frame);
        })();
        """;

    private readonly ITestOutputHelper _output;

    public GraphLayoutScaleBrowserTests(ITestOutputHelper output) => _output = output;

    [BrowserFact]
    [Trait("Category", "Performance")]
    public async Task LayoutReportsLongTasksFrameGapsAndLayoutTimePerRenderer() {
        if (!InteractiveChartBrowser.Enabled) return;
        var main = Environment.GetEnvironmentVariable("CFX_GRAPH_LAYOUT_THREAD") == "main";
        var rows = new List<Measurement>();
        foreach (var (backend, nodes) in SelectedCases()) {
            var row = await MeasureAsync(backend, nodes, main ? HtmlGraphPhysicsThread.Main : HtmlGraphPhysicsThread.Automatic);
            rows.Add(row);
            _output.WriteLine(row.ToString());
        }
        var table = Table(rows);
        _output.WriteLine(table);
        var report = Environment.GetEnvironmentVariable("CFX_GRAPH_LAYOUT_REPORT");
        if (!string.IsNullOrWhiteSpace(report)) File.WriteAllText(report, table);
        Assert.All(rows, row => Assert.Equal(main ? "main" : "worker", row.Thread));
    }

    /// <summary>A seeded random tree: every node after the first joins an earlier one, plus half as many extra links.</summary>
    internal static GraphScene RandomTree(int count, int seed = 484) {
        var random = new Random(seed);
        var scene = GraphScene.Create("layout-scale", "Layout scale");
        for (var index = 0; index < count; index++) scene.AddNode("n" + index, "Node " + index);
        for (var index = 1; index < count; index++) scene.AddEdge("t" + index, "n" + random.Next(index), "n" + index);
        var links = new HashSet<(int, int)>();
        while (links.Count < count / 2) {
            int source = random.Next(count), target = random.Next(count);
            if (source != target && links.Add((Math.Min(source, target), Math.Max(source, target))))
                scene.AddEdge("x" + links.Count, "n" + source, "n" + target);
        }
        scene.Options.Enable(GraphSceneFeatures.RuntimePhysics | GraphSceneFeatures.Stabilization);
        scene.Options.Physics.Solver = GraphPhysicsSolver.BarnesHut;
        return scene;
    }

    /// <summary>Opens the scene split into asset files on one origin, so physics runs in the shipped worker file.</summary>
    internal static async Task<HtmlBrowserSession> OpenWorkerPageAsync(GraphScene scene, HtmlGraphRenderBackend backend, string? initScript = null, bool headless = true, Func<IPage, Task>? beforeNavigation = null,
        HtmlGraphPhysicsThread thread = HtmlGraphPhysicsThread.Automatic, Action<HtmlGraphExplorerOptions>? configure = null) {
        var html = scene.ToGraphExplorerHtmlPage(options => {
            options.RenderBackend = backend;
            options.PhysicsThread = thread;
            options.AllowCanvasFallback = backend != HtmlGraphRenderBackend.Svg;
            options.PersistThemePreference = false;
            configure?.Invoke(options);
        });
        var page = HtmlExternalAssets.Split(html, new HtmlAssetReferences("assets/"));
        var files = page.Files.Concat(HtmlInteractiveAssetFiles.GraphExplorer()).GroupBy(file => file.FileName)
            .ToDictionary(group => "/assets/" + group.Key, group => group.First(), StringComparer.Ordinal);
        var session = await HtmlBrowser.OpenSessionForNavigationAsync(new HtmlBrowserLaunchOptions {
            Browser = InteractiveChartBrowser.Engine, Headless = headless, Timeout = 600_000, ViewportWidth = 1400, ViewportHeight = 900,
            BrowserExecutablePath = Environment.GetEnvironmentVariable("CFX_TEST_BROWSER_EXECUTABLE")
        });
        try {
            if (initScript != null) await session.Page.AddInitScriptAsync(initScript);
            await session.Page.Context.RouteAsync(Origin + "/**", route => {
                var path = new Uri(route.Request.Url).AbsolutePath;
                if (path == "/page.html") return route.FulfillAsync(new() { Body = page.Html, ContentType = "text/html; charset=utf-8" });
                return files.TryGetValue(path, out var file)
                    ? route.FulfillAsync(new() { Body = file.Content, ContentType = file.ContentType + "; charset=utf-8" })
                    : route.FulfillAsync(new() { Status = 404, Body = "missing" });
            });
            if (beforeNavigation != null) await beforeNavigation(session.Page);
            await session.Page.GotoAsync(Origin + "/page.html", new() { WaitUntil = WaitUntilState.Load, Timeout = 120_000 });
            return session;
        } catch {
            await session.DisposeAsync();
            throw;
        }
    }

    private static async Task<Measurement> MeasureAsync(HtmlGraphRenderBackend backend, int nodes, HtmlGraphPhysicsThread thread) {
        var limits = new GraphPerformanceOptions();
        var maximum = backend switch {
            HtmlGraphRenderBackend.Svg => limits.MaxInteractiveSvgNodes,
            HtmlGraphRenderBackend.Canvas => limits.MaxInteractiveCanvasNodes,
            HtmlGraphRenderBackend.WebGl => limits.MaxInteractiveWebGlNodes,
            _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, "Select SVG, Canvas or WebGL.")
        };
        if (nodes < 160 || nodes > maximum)
            throw new ArgumentOutOfRangeException(nameof(nodes), nodes, $"The {backend} layout benchmark requires 160 to {maximum} nodes.");
        var scene = RandomTree(nodes);
        var headless = Environment.GetEnvironmentVariable("CFX_GRAPH_LAYOUT_HEADED") != "1";
        var profile = Environment.GetEnvironmentVariable("CFX_GRAPH_LAYOUT_PROFILE");
        ICDPSession? cdp = null;
        await using var session = await OpenWorkerPageAsync(scene, backend, Probe, headless, async page => {
            cdp = await page.Context.NewCDPSessionAsync(page);
            await cdp.SendAsync("Performance.enable");
            if (string.IsNullOrWhiteSpace(profile)) return;
            await cdp.SendAsync("Profiler.enable");
            await cdp.SendAsync("Profiler.start");
        }, thread);
        var page = session.Page;
        var renderer = await page.Locator(".cfx-graph-explorer").GetAttributeAsync("data-cfx-graph-renderer-active");
        Assert.Equal(backend.ToString().ToLowerInvariant(), renderer);
        await page.WaitForFunctionAsync("() => window.__cfxLayout.stabilizedAt > 0", null, new() { Timeout = 1_200_000, PollingInterval = 500 });
        // Main-thread time split into script, style recalculation and layout, in seconds since navigation.
        var metrics = (await cdp!.SendAsync("Performance.getMetrics"))!.Value.GetProperty("metrics").EnumerateArray()
            .ToDictionary(metric => metric.GetProperty("name").GetString()!, metric => metric.GetProperty("value").GetDouble());
        if (!string.IsNullOrWhiteSpace(profile)) await WriteProfileAsync(cdp, Path.Combine(profile, $"{backend}-{nodes}.txt".ToLowerInvariant()));
        var facts = await page.EvaluateAsync<JsonElement>("""
            () => {
              const log = window.__cfxLayout, root = document.querySelector('.cfx-graph-explorer');
              const gaps = log.frames.slice(1).map((time, index) => time - log.frames[index]).sort((a, b) => a - b);
              return { longTasks: log.longTasks.length, longTaskMs: log.longTasks.reduce((sum, value) => sum + value, 0),
                gapMedian: gaps.length ? gaps[Math.floor(gaps.length / 2)] : 0, gapMax: gaps.length ? gaps[gaps.length - 1] : 0, frames: log.frames.length,
                layoutMs: log.stabilizedAt, ticks: log.ticks, renderer: root.dataset.cfxGraphRendererActive, thread: root.dataset.cfxGraphPhysicsThread,
                // A short fingerprint of the final positions, so runs of one seed can show they end in the same layout.
                positions: ChartForgeXGraphExplorer.positions(root).reduce((hash, node) => [...`${node.id}:${Math.round(node.x * 1000)}:${Math.round(node.y * 1000)};`]
                  .reduce((value, character) => Math.imul(value ^ character.charCodeAt(0), 16777619) >>> 0, hash), 2166136261).toString(16).padStart(8, '0') };
            }
            """);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
        return new Measurement(backend, nodes, scene.Edges.Count, facts.GetProperty("renderer").GetString()!, facts.GetProperty("thread").GetString()!,
            facts.GetProperty("ticks").GetInt32(), facts.GetProperty("layoutMs").GetDouble(), facts.GetProperty("longTasks").GetInt32(),
            facts.GetProperty("longTaskMs").GetDouble(), facts.GetProperty("frames").GetInt32(), facts.GetProperty("gapMedian").GetDouble(),
            facts.GetProperty("gapMax").GetDouble(), metrics["ScriptDuration"] * 1000, metrics["RecalcStyleDuration"] * 1000, metrics["LayoutDuration"] * 1000,
            facts.GetProperty("positions").GetString()!);
    }

    // Main-thread self time by function, so a run can name what the frames spend their time on.
    private static async Task WriteProfileAsync(ICDPSession cdp, string file) {
        var result = (await cdp.SendAsync("Profiler.stop"))!.Value.GetProperty("profile");
        var nodes = result.GetProperty("nodes").EnumerateArray().ToDictionary(node => node.GetProperty("id").GetInt32(), node => node.GetProperty("callFrame"));
        var samples = result.GetProperty("samples").EnumerateArray().Select(sample => sample.GetInt32()).ToArray();
        var deltas = result.GetProperty("timeDeltas").EnumerateArray().Select(delta => delta.GetDouble() / 1000).ToArray();
        var self = new Dictionary<string, double>();
        for (var index = 0; index < samples.Length; index++) {
            var frame = nodes[samples[index]];
            var name = frame.GetProperty("functionName").GetString();
            var key = (string.IsNullOrEmpty(name) ? "(anonymous)" : name) + " :" + frame.GetProperty("lineNumber").GetInt32();
            self[key] = self.GetValueOrDefault(key) + (index + 1 < deltas.Length ? deltas[index + 1] : 0);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllLines(file, self.OrderByDescending(pair => pair.Value).Take(40).Select(pair => string.Create(CultureInfo.InvariantCulture, $"{pair.Value,10:F0} ms  {pair.Key}")));
    }

    private static IEnumerable<(HtmlGraphRenderBackend Backend, int Nodes)> SelectedCases() {
        var value = Environment.GetEnvironmentVariable("CFX_GRAPH_LAYOUT_SIZES");
        if (string.IsNullOrWhiteSpace(value)) value = "svg:1000,canvas:2500,webgl:5000";
        foreach (var item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            var parts = item.Split(':');
            yield return (Enum.Parse<HtmlGraphRenderBackend>(parts[0], ignoreCase: true), int.Parse(parts[1], CultureInfo.InvariantCulture));
        }
    }

    private static string Table(IEnumerable<Measurement> rows) {
        var builder = new StringBuilder();
        builder.AppendLine("| Renderer | Thread | Nodes | Edges | Ticks | Layout | Long tasks | Long-task total | Frames | Frame gap median | Frame gap max | Script | Style | Layout work | Positions |");
        builder.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var row in rows)
            builder.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {row.Renderer} | {row.Thread} | {row.Nodes:N0} | {row.Edges:N0} | {row.Ticks:N0} | {row.LayoutMs / 1000:F1} s | {row.LongTasks:N0} | {row.LongTaskMs / 1000:F1} s | {row.Frames:N0} | {row.GapMedianMs:F1} ms | {row.GapMaxMs:F0} ms | {row.ScriptMs / 1000:F1} s | {row.StyleMs / 1000:F1} s | {row.LayoutWorkMs / 1000:F1} s | `{row.Positions}` |"));
        return builder.ToString();
    }

    private sealed record Measurement(HtmlGraphRenderBackend Backend, int Nodes, int Edges, string Renderer, string Thread, int Ticks, double LayoutMs,
        int LongTasks, double LongTaskMs, int Frames, double GapMedianMs, double GapMaxMs, double ScriptMs, double StyleMs, double LayoutWorkMs, string Positions) {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"{Backend} {Nodes} nodes on {Renderer}/{Thread}: layout {LayoutMs:F0} ms over {Ticks} ticks, {LongTasks} long tasks ({LongTaskMs:F0} ms), {Frames} frames, gap median {GapMedianMs:F1} ms, max {GapMaxMs:F0} ms, script {ScriptMs:F0} ms, style {StyleMs:F0} ms, layout work {LayoutWorkMs:F0} ms, positions {Positions}");
    }
}
