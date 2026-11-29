using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.GraphLayoutScaleBrowserTests;

namespace ChartForgeX.Tests;

/// <summary>Main-thread physics runs several solver ticks per animation frame without changing where the layout ends.</summary>
public sealed class GraphMainThreadLayoutBrowserTests {
    private const string TickProbe = """
        (() => {
          let now = performance.now();
          Object.defineProperty(performance, 'now', { value: () => now });
          const schedule = window.requestAnimationFrame.bind(window);
          let frame, timestamp = 0;
          // Each paint sees an 80 ms frame gap, which skips the next paint.
          window.requestAnimationFrame = callback => schedule(value => {
            if (value !== frame) { frame = value; timestamp += 80; }
            callback(timestamp);
          });
          const perFrame = new Map(), frameSamples = [];
          let firstPaint, pending, keptDisplayedPositions;
          const positions = root => JSON.stringify(ChartForgeXGraphExplorer.positions(root));
          document.addEventListener('cfxgraphperformance', event => {
            if (event.detail.mode === 'frame') {
              frameSamples.push(event.detail.summary.lastTick);
              if (event.detail.summary.lastTick === 16) {
                const displayed = positions(event.target);
                keptDisplayedPositions = displayed === firstPaint && displayed !== pending;
              }
            }
            if (event.detail.mode !== 'physics') return;
            // Charge one millisecond per solver tick and group ticks by the browser's animation frame.
            now++;
            perFrame.set(frame, (perFrame.get(frame) || 0) + 1);
            if (event.detail.tick === 8) firstPaint = positions(event.target);
            if (event.detail.tick === 16) pending = positions(event.target);
          });
          document.addEventListener('cfxgraphstabilized', event => {
            window.cfxTickResult = {
              thread: event.detail.thread, ticks: event.detail.ticks, perFrame: [...perFrame.values()], frameSamples, keptDisplayedPositions,
              positions: ChartForgeXGraphExplorer.positions(event.target)
            };
          });
        })();
        """;

    // Animation frames and long tasks from the first main-thread physics frame until the graph reports stabilization.
    private const string LongTaskProbe = """
        (() => {
          const log = window.cfxLongTaskResult = { frames: 0, longTasks: [], startedAt: 0, stabilizedAt: 0, thread: '' };
          try { new PerformanceObserver(list => list.getEntries().forEach(entry => log.longTasks.push({ start: entry.startTime, end: entry.startTime + entry.duration }))).observe({ type: 'longtask', buffered: true }); } catch {}
          document.addEventListener('cfxgraphstabilized', event => { log.stabilizedAt = performance.now(); log.thread = event.detail.thread; });
          const frame = now => {
            const root = document.querySelector('.cfx-graph-explorer');
            if (!log.startedAt && root?.dataset.cfxGraphPhysicsThread === 'main') log.startedAt = now;
            if (log.startedAt) log.frames++;
            if (!log.stabilizedAt) requestAnimationFrame(frame);
          };
          requestAnimationFrame(frame);
        })();
        """;

    private static GraphScene TickScene(int frameBudget, int iterations) {
        var scene = RandomTree(240);
        scene.Options.Enable(GraphSceneFeatures.PerformanceTelemetry);
        scene.Options.Performance.TelemetrySampleInterval = 1;
        scene.Options.Performance.WarmupFrameCount = 0;
        scene.Options.Performance.FrameBudgetMilliseconds = frameBudget;
        scene.Options.Physics.Stabilization.Iterations = iterations;
        return scene;
    }

    private static async Task<JsonElement> CountTicksAsync(int frameBudget, int iterations = 17) {
        var scene = TickScene(frameBudget, iterations);
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, TickProbe, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => !!window.cfxTickResult", null, new() { Timeout = 15_000 });
        var facts = await session.Page.EvaluateAsync<JsonElement>("() => window.cfxTickResult");
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
        return facts;
    }

    [BrowserFact]
    public async Task FrameBudgetBoundsSolverTicksWithoutChangingFinalPositions() {
        if (!InteractiveChartBrowser.Enabled) return;
        var batched = await CountTicksAsync(16);
        var stepped = await CountTicksAsync(2);
        var firstFrame = await CountTicksAsync(16, 2);
        Assert.Equal("main", batched.GetProperty("thread").GetString());
        Assert.Equal("main", stepped.GetProperty("thread").GetString());
        Assert.Equal(17, batched.GetProperty("ticks").GetInt32());
        Assert.Equal(17, stepped.GetProperty("ticks").GetInt32());
        Assert.Equal(new[] { 8, 8, 1 }, batched.GetProperty("perFrame").Deserialize<int[]>());
        Assert.Equal(Enumerable.Repeat(1, 17), stepped.GetProperty("perFrame").Deserialize<int[]>());
        Assert.Equal(new[] { 16, 17 }, batched.GetProperty("frameSamples").Deserialize<int[]>());
        Assert.True(batched.GetProperty("keptDisplayedPositions").GetBoolean(), batched.GetRawText());
        Assert.Equal(new[] { 2 }, firstFrame.GetProperty("frameSamples").Deserialize<int[]>());
        Assert.Equal(stepped.GetProperty("positions").GetRawText(), batched.GetProperty("positions").GetRawText());
    }

    [BrowserFact]
    public async Task APatchBetweenPaintsStartsFromTheDisplayedPositions() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = TickScene(16, 17);
        scene.Options.Enable(GraphSceneFeatures.IncrementalUpdates);
        scene.Options.Features &= ~GraphSceneFeatures.Clustering;
        scene.Options.Interaction.ReheatAfterGraphChange = false;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, TickProbe + """
            let hostPaint;
            document.addEventListener('cfxgraphperformance', event => {
              const { mode, tick, summary } = event.detail, root = event.target, api = ChartForgeXGraphExplorer;
              if (mode === 'physics' && tick === 9) {
                api.update(root, { fit: true });
                hostPaint = api.positions(root);
              }
              if (mode === 'frame' && summary.lastTick === 16) {
                const positions = api.positions(root), byId = new Map(positions.map(node => [node.id, node]));
                const displayed = [...root.querySelectorAll('[data-cfx-role="graph-node"]')].every(element => {
                  const node = byId.get(element.getAttribute('data-node-id'));
                  return Number(element.getAttribute('data-node-x')) === node.x && Number(element.getAttribute('data-node-y')) === node.y;
                });
                const before = JSON.stringify(positions);
                api.update(root, { upsertEdges: [{ id: 'host-edge', sourceNodeId: 'n0', targetNodeId: 'n239' }] });
                window.cfxKeptHostPaint = displayed && before === JSON.stringify(hostPaint) && before === JSON.stringify(api.positions(root));
              }
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => typeof window.cfxKeptHostPaint === 'boolean'", null, new() { Timeout = 15_000 });
        Assert.True(await session.Page.EvaluateAsync<bool>("() => window.cfxKeptHostPaint === true"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SelectionPaintDuringASkippedCanvasFrameRefreshesPicking() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenWorkerPageAsync(TickScene(16, 17), HtmlGraphRenderBackend.Canvas, TickProbe + """
            let buildsBeforeSelection;
            const pickOutside = root => root.querySelector('.cfx-graph-stage').dispatchEvent(
              new PointerEvent('pointermove', { bubbles: true, clientX: -10000, clientY: -10000 }));
            document.addEventListener('cfxgraphperformance', event => {
              const { mode, tick, summary } = event.detail, root = event.target;
              if (mode === 'physics' && tick === 9) {
                pickOutside(root);
                buildsBeforeSelection = Number(root.dataset.cfxGraphEdgeHitBuilds);
                ChartForgeXGraphExplorer.select(root, [{ id: 'n0', role: 'graph-node' }]);
              }
              if (mode === 'frame' && summary.lastTick === 16) {
                pickOutside(root);
                window.cfxRefreshedPicking = buildsBeforeSelection > 0 &&
                  Number(root.dataset.cfxGraphEdgeHitBuilds) > buildsBeforeSelection;
              }
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => !!window.cfxTickResult", null, new() { Timeout = 15_000 });
        Assert.True(await session.Page.EvaluateAsync<bool>("() => window.cfxRefreshedPicking === true"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ClusteringAndPatchingFromProgressKeepPositionsReachedBeforeThePaint() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = RandomTree(240);
        scene.Options.Enable(GraphSceneFeatures.IncrementalUpdates | GraphSceneFeatures.Viewport);
        scene.Options.Physics.Stabilization.Iterations = 40;
        scene.AddCluster("host-cluster", "Host cluster", new[] { "n1", "n2" });
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, """
            document.addEventListener('cfxgraphready', event => {
              const root = event.target, api = ChartForgeXGraphExplorer;
              window.cfxInitialPositions = JSON.stringify(api.positions(root));
              api.update(root, { fit: true });
            });
            document.addEventListener('cfxgraphlayoutprogress', event => {
              if (event.detail.done || event.detail.progress <= 0 || window.cfxPatchedPositions) return;
              const root = event.target, api = ChartForgeXGraphExplorer;
              const before = JSON.stringify(api.positions(root));
              const collapsed = api.cluster(root, 'host-cluster', true).collapsed;
              const keptAfterCollapse = JSON.stringify(api.positions(root)) === before;
              const patch = api.update(root, { upsertEdges: [{ id: 'host-edge', sourceNodeId: 'n0', targetNodeId: 'n239' }] });
              window.cfxPatchedPositions = { moved: before !== window.cfxInitialPositions,
                collapsed, keptAfterCollapse, kept: JSON.stringify(api.positions(root)) === before, edges: patch.edgeCount };
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => !!window.cfxPatchedPositions", null, new() { Timeout = 15_000 });
        var facts = await session.Page.EvaluateAsync<JsonElement>("() => window.cfxPatchedPositions");
        Assert.True(facts.GetProperty("moved").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("collapsed").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("keptAfterCollapse").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("kept").GetBoolean(), facts.GetRawText());
        Assert.Equal(scene.Edges.Count + 1, facts.GetProperty("edges").GetInt32());
        Assert.True(await session.Page.EvaluateAsync<bool>("""
            async () => {
              const root = document.querySelector('.cfx-graph-explorer');
              await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
              ChartForgeXGraphExplorer.update(root, {});
              return root.querySelector('[data-cluster-id="host-cluster"]').getAttribute('data-cluster-collapsed') === 'true';
            }
            """));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task DisposingFromTerminalFrameTelemetrySuppressesStabilization() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenWorkerPageAsync(TickScene(16, 2), HtmlGraphRenderBackend.Svg, TickProbe + """
            document.addEventListener('cfxgraphperformance', event => {
              if (event.detail.mode === 'frame' && event.detail.summary.lastTick === 2) {
                window.cfxDisposed = ChartForgeXGraphExplorer.dispose(event.target);
              }
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => window.cfxDisposed === true", null, new() { Timeout = 15_000 });
        Assert.False(await session.Page.EvaluateAsync<bool>("() => !!window.cfxTickResult"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ReplacingTheGraphFromTerminalFrameTelemetrySuppressesStabilization() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = TickScene(16, 2);
        scene.Options.Enable(GraphSceneFeatures.IncrementalUpdates);
        scene.Options.Interaction.ReheatAfterGraphChange = false;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, TickProbe + """
            document.addEventListener('cfxgraphperformance', event => {
              if (event.detail.mode === 'frame' && event.detail.summary.lastTick === 2) {
                window.cfxReplacement = ChartForgeXGraphExplorer.update(event.target, {
                  upsertEdges: [{ id: 'host-edge', sourceNodeId: 'n0', targetNodeId: 'n239' }]
                });
              }
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => !!window.cfxReplacement", null, new() { Timeout = 15_000 });
        Assert.Equal(scene.Edges.Count + 1, await session.Page.EvaluateAsync<int>("() => window.cfxReplacement.edgeCount"));
        Assert.False(await session.Page.EvaluateAsync<bool>("() => !!window.cfxTickResult"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RestoringAViewportFromTerminalFrameTelemetryKeepsItsCamera() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenWorkerPageAsync(TickScene(16, 2), HtmlGraphRenderBackend.Svg, TickProbe + """
            document.addEventListener('cfxgraphperformance', event => {
              if (event.detail.mode === 'frame' && event.detail.summary.lastTick === 2) {
                window.cfxRestoredCamera = ChartForgeXGraphExplorer.applyState(event.target, {
                  version: 1, viewport: { x: 123, y: -456, scale: 2 }
                });
              }
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => !!window.cfxTickResult", null, new() { Timeout = 15_000 });
        Assert.True(await session.Page.EvaluateAsync<bool>("""
            () => {
              const root = document.querySelector('.cfx-graph-explorer');
              const { x, y, scale } = ChartForgeXGraphExplorer.captureState(root).viewport;
              return window.cfxRestoredCamera && x === 123 && y === -456 && scale === 2;
            }
            """));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    [Trait("Category", "Performance")]
    public async Task SmallLayoutKeepsEveryFrameShorterThanALongTask() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenWorkerPageAsync(RandomTree(80), HtmlGraphRenderBackend.Svg, LongTaskProbe, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => window.cfxLongTaskResult.stabilizedAt > 0", null, new() { Timeout = 60_000 });
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const { thread, frames, longTasks, startedAt, stabilizedAt } = window.cfxLongTaskResult;
              // Exclude the frame with the final full layout.
              const during = longTasks.filter(task => task.start >= startedAt && task.end <= stabilizedAt);
              return { thread, frames, longTasks: during.length,
                longestTask: during.reduce((longest, task) => Math.max(longest, task.end - task.start), 0) };
            }
            """);
        Assert.Equal("main", facts.GetProperty("thread").GetString());
        Assert.True(facts.GetProperty("frames").GetInt32() > 1, facts.GetRawText());
        Assert.True(facts.GetProperty("longTasks").GetInt32() == 0, facts.GetProperty("longestTask").GetRawText() + " ms, " + facts.GetProperty("longTasks").GetRawText() + " tasks, " + facts.GetProperty("frames").GetRawText() + " frames");
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RestoringPositionsFromAProgressEventStopsTheMainThreadLayoutThere() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = RandomTree(240);
        scene.Options.Physics.Stabilization.Iterations = 40;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, """
            document.addEventListener('cfxgraphlayoutprogress', event => {
              if (event.detail.done || event.detail.progress < .5 || window.restoredFromProgress) return;
              const root = event.target, api = ChartForgeXGraphExplorer;
              const positions = api.positions(root).map((node, index) => ({ ...node, x: 5000 + index, y: -3000 - index }));
              window.restoredFromProgress = api.applyState(root, { version: 1, positions });
            });
            """, thread: HtmlGraphPhysicsThread.Main);
        await session.Page.WaitForFunctionAsync("() => window.restoredFromProgress === true", null, new() { Timeout = 15_000 });
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
              const root = document.querySelector('.cfx-graph-explorer'), frame = () => new Promise(done => requestAnimationFrame(done));
              for (let index = 0; index < 5; index++) await frame();
              const positions = ChartForgeXGraphExplorer.positions(root);
              const kept = positions.length === 240 && positions.every((node, index) => node.x === 5000 + index && node.y === -3000 - index);
              const nodes = [...root.querySelectorAll('[data-cfx-role="graph-node"]')];
              const byId = new Map(positions.map(node => [node.id, node]));
              const painted = nodes.length === positions.length && nodes.every(element => {
                const node = byId.get(element.getAttribute('data-node-id'));
                return element.getAttribute('transform') === `translate(${node.x.toFixed(3)} ${node.y.toFixed(3)})`;
              });
              return { kept, painted, state: root.dataset.cfxGraphPhysicsState, thread: root.dataset.cfxGraphPhysicsThread };
            }
            """);
        Assert.True(facts.GetProperty("kept").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("painted").GetBoolean(), facts.GetRawText());
        Assert.Equal("paused", facts.GetProperty("state").GetString());
        Assert.Equal("main", facts.GetProperty("thread").GetString());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
}
