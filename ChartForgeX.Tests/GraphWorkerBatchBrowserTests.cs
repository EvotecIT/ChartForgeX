using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.GraphLayoutScaleBrowserTests;

namespace ChartForgeX.Tests;

/// <summary>Worker physics batches paint at most once per animation frame and never change where the layout ends.</summary>
public sealed class GraphWorkerBatchBrowserTests {
    // Positions after the first stabilization, with the runtime's paint count and the worker's final tick.
    private const string Settled = """
        async () => {
          const root = document.querySelector('.cfx-graph-explorer');
          if (root.dataset.cfxGraphPhysicsState !== 'stabilized') await new Promise(done => root.addEventListener('cfxgraphstabilized', done, { once: true }));
          return { positions: ChartForgeXGraphExplorer.positions(root).map(node => [node.id, Math.round(node.x * 1000), Math.round(node.y * 1000)]),
            paints: window.__cfxPaintFrames.length, frames: new Set(window.__cfxPaintFrames).size, batches: window.__cfxBatches,
            ticks: window.__cfxTicks || 0, thread: root.dataset.cfxGraphPhysicsThread };
        }
        """;

    // Records the frame each physics paint lands in and every batch the worker posts; the optional busy frame keeps the
    // main thread slower than the worker.
    private static string Counter(int busyMs) =>
        "(() => { const busy = " + busyMs + "; window.__cfxPaintFrames = []; window.__cfxBatches = 0;"
        + " const NativeWorker = window.Worker; window.Worker = class extends NativeWorker { constructor(...args) { super(...args); this.addEventListener('message', () => { window.__cfxBatches++; }); } };"
        + " document.addEventListener('cfxgraphperformance', event => { if (event.detail?.mode === 'physics') window.__cfxPaintFrames.push(document.timeline.currentTime); });"
        + " document.addEventListener('cfxgraphstabilized', event => { window.__cfxTicks = event.detail?.ticks || 0; });"
        + " if (busy > 0) { const frame = () => { const end = performance.now() + busy; while (performance.now() < end); requestAnimationFrame(frame); }; requestAnimationFrame(frame); }"
        + " })();";

    [BrowserTheory]
    [InlineData(HtmlGraphRenderBackend.Svg)]
    [InlineData(HtmlGraphRenderBackend.Canvas)]
    public async Task SlowFramesCoalesceWorkerBatchesWithoutChangingTheFinalLayout(HtmlGraphRenderBackend backend) {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = RandomTree(240);
        scene.Options.Enable(GraphSceneFeatures.PerformanceTelemetry);
        JsonElement free, throttled;
        await using (var session = await OpenWorkerPageAsync(scene, backend, Counter(0))) free = await session.Page.EvaluateAsync<JsonElement>(Settled);
        await using (var session = await OpenWorkerPageAsync(scene, backend, Counter(120))) {
            throttled = await session.Page.EvaluateAsync<JsonElement>(Settled);
            InteractiveChartBrowser.AssertNoConsoleErrors(session);
        }
        Assert.Equal("worker", free.GetProperty("thread").GetString());
        Assert.Equal(free.GetProperty("ticks").GetInt32(), throttled.GetProperty("ticks").GetInt32());
        Assert.Equal(free.GetProperty("positions").GetRawText(), throttled.GetProperty("positions").GetRawText());
        // No frame paints twice, and a frame slower than the solver paints only the latest of the batches it missed.
        Assert.Equal(throttled.GetProperty("paints").GetInt32(), throttled.GetProperty("frames").GetInt32());
        Assert.True(throttled.GetProperty("paints").GetInt32() < throttled.GetProperty("batches").GetInt32(), throttled.GetRawText());
    }

    [BrowserFact]
    public async Task ABatchFloodPaintsOnceInTheNextFrameWithTheLatestPositions() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = RandomTree(240);
        scene.Options.Enable(GraphSceneFeatures.PerformanceTelemetry);
        scene.Options.Physics.Stabilization.Iterations = 100_000;
        scene.Options.Physics.MinVelocity = 0.000001;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, Counter(0));
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
              const root = document.querySelector('.cfx-graph-explorer'), frame = () => new Promise(done => requestAnimationFrame(done));
              while (!(root.__cfxGraphWorker && root.dataset.cfxGraphPhysicsState === 'running')) await frame();
              const active = root.__cfxGraphWorker, sent = [], deliver = active.worker.onmessage;
              // Detach the real worker: its batches are ignored and its continues recorded, so only the flood below paints.
              active.worker.onmessage = null;
              active.worker.postMessage = message => sent.push(message.type);
              while (active.frame) await frame();
              // A paint slower than 50 ms makes the next one wait, which a busy machine can run into before the flood.
              active.paintMs = 0;
              sent.length = 0;
              const before = ChartForgeXGraphExplorer.get(root).performance;
              const count = active.state.nodes.length, paintsBefore = window.__cfxPaintFrames.length;
              const batch = round => {
                const positions = new Float64Array(count * 5);
                for (let index = 0; index < count; index++) { positions[index * 5] = round * 1000 + index; positions[index * 5 + 1] = -index; }
                return { type: 'progress', generation: active.generation - (round === 1 ? 1 : 0), tick: 10 + round, maxVelocity: 5, positions };
              };
              for (let round = 1; round <= 6; round++) deliver({ data: batch(round) });
              await frame(); await frame();
              const first = ChartForgeXGraphExplorer.positions(root).find(node => node.id === active.state.nodes[0].id);
              const svg = root.querySelector(`[data-cfx-role="graph-node"][data-node-id="${active.state.nodes[0].id}"]`);
              const details = root.querySelector(`[data-cfx-role="graph-node-details"][data-node-details-for="${active.state.nodes[0].id}"]`);
              const after = ChartForgeXGraphExplorer.get(root).performance;
              return { paints: window.__cfxPaintFrames.length - paintsBefore, continues: sent.filter(type => type === 'continue').length,
                transferred: after.workerTransferBytes - before.workerTransferBytes, stale: after.staleWorkerUpdates - before.staleWorkerUpdates,
                x: first.x, y: first.y, transform: svg.getAttribute('transform'), detailsTransform: details.getAttribute('transform') };
            }
            """);
        Assert.Equal(1, facts.GetProperty("paints").GetInt32());
        // Every batch is acknowledged as it arrives, so the solver never waits for a paint.
        Assert.Equal(6, facts.GetProperty("continues").GetInt32());
        Assert.Equal(6 * 240 * 5 * sizeof(double), facts.GetProperty("transferred").GetInt32());
        Assert.Equal(1, facts.GetProperty("stale").GetInt32());
        Assert.Equal(6000, facts.GetProperty("x").GetDouble());
        Assert.Equal(0, facts.GetProperty("y").GetDouble());
        Assert.Equal("translate(6000.000 0.000)", facts.GetProperty("transform").GetString());
        Assert.Equal("translate(6000.000 0.000)", facts.GetProperty("detailsTransform").GetString());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task MovingNodeRepositionsCaptionOnAnEdgeWithFixedEndpoints() {
        var scene = RandomTree(240);
        scene.Options.Physics.Stabilization.Iterations = 100_000;
        scene.Options.Physics.MinVelocity = 0.000001;
        scene.Options.LevelOfDetail.HideEdgeLabelsThreshold = 1000;
        scene.AddEdge("caption-probe", "n0", "n1", "Replication");
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg);
        Assert.True(await session.Page.EvaluateAsync<bool>("""
            async () => {
              const root = document.querySelector('.cfx-graph-explorer'), frame = () => new Promise(done => requestAnimationFrame(done));
              const active = root.__cfxGraphWorker, deliver = active.worker.onmessage;
              active.worker.onmessage = null;
              const positions = new Float64Array(active.state.nodes.length * 5);
              active.state.nodes.forEach((node, index) => {
                positions[index * 5] = node.id === 'n0' ? 100 : node.id === 'n1' ? 500 : 1000 + index * 50;
                positions[index * 5 + 1] = node.id === 'n0' || node.id === 'n1' ? 200 : 1000;
                positions[index * 5 + 4] = node.id === 'n0' || node.id === 'n1' ? 1 : 0;
              });
              const paint = async () => {
                deliver({ data: { type: 'progress', generation: active.generation, positions: positions.slice() } });
                while (active.pending) await frame();
              };
              await paint();
              const caption = root.querySelector('[data-edge-label-for="caption-probe"]'), path = root.querySelector('[data-edge-id="caption-probe"]');
              const geometry = path.getAttribute('d'), x = caption.getAttribute('x'), y = caption.getAttribute('y');
              const obstacle = active.state.nodes.findIndex(node => node.id === 'n2') * 5;
              positions[obstacle] = Number(x);
              positions[obstacle + 1] = Number(y);
              await paint();
              return getComputedStyle(caption).display !== 'none' && path.getAttribute('d') === geometry
                && (caption.getAttribute('x') !== x || caption.getAttribute('y') !== y);
            }
            """));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task StateAppliedDuringWorkerLayoutKeepsItsPositionsAndPhysicsResumesFromThem() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = RandomTree(240);
        scene.Options.Enable(GraphSceneFeatures.PerformanceTelemetry);
        scene.Options.Physics.Stabilization.Iterations = 100_000;
        scene.Options.Physics.MinVelocity = 0.000001;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, Counter(0));
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
              const root = document.querySelector('.cfx-graph-explorer'), api = ChartForgeXGraphExplorer, frame = () => new Promise(done => requestAnimationFrame(done));
              while (!(root.__cfxGraphWorker && root.dataset.cfxGraphPhysicsState === 'running' && window.__cfxPaintFrames.length > 2)) await frame();
              api.applyState(root, { version: 1, positions: [{ id: 'removed-node', x: 5000, y: -3000 }] });
              const ignoredUnknownPosition = root.dataset.cfxGraphPhysicsState === 'running' && !!root.__cfxGraphWorker;
              // A bookmark far from the live layout, applied while worker batches keep arriving.
              const bookmark = api.captureState(root, 'test');
              bookmark.positions = bookmark.positions.map((position, index) => ({ ...position, x: 5000 + index, y: -3000 - index }));
              const kept = () => api.positions(root).every((node, index) => node.x === 5000 + index && node.y === -3000 - index);
              let keptAtProgressEnd = false;
              root.addEventListener('cfxgraphlayoutprogress', event => { if (event.detail.done) keptAtProgressEnd = kept(); });
              api.applyState(root, bookmark);
              const centroid = () => { const nodes = api.positions(root); return nodes.reduce((sum, node) => sum + node.x, 0) / nodes.length; };
              for (let index = 0; index < 20; index++) await frame();
              const keptUntilResume = kept();
              const state = root.dataset.cfxGraphPhysicsState, worker = !!root.__cfxGraphWorker;
              const painted = window.__cfxPaintFrames.length;
              api.physics(root, {});
              while (window.__cfxPaintFrames.length <= painted + 1) await frame();
              return { keptUntilResume, keptAtProgressEnd, state, worker, resumed: root.dataset.cfxGraphPhysicsState, centroid: centroid(), ignoredUnknownPosition };
            }
            """);
        Assert.True(facts.GetProperty("keptUntilResume").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("keptAtProgressEnd").GetBoolean(), facts.GetRawText());
        Assert.True(facts.GetProperty("ignoredUnknownPosition").GetBoolean());
        Assert.Equal("paused", facts.GetProperty("state").GetString());
        Assert.False(facts.GetProperty("worker").GetBoolean());
        // Resumed physics starts from the restored layout rather than the one the stopped worker had reached.
        Assert.Equal("running", facts.GetProperty("resumed").GetString());
        Assert.True(facts.GetProperty("centroid").GetDouble() > 4000, facts.GetRawText());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task RestoringPositionsFromTheLastProgressEventCancelsWorkerCompletion() {
        var scene = RandomTree(240);
        scene.Options.Physics.Stabilization.Iterations = 4;
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, """
            document.addEventListener('cfxgraphlayoutprogress', event => {
              if (event.detail.done || event.detail.progress < .99) return;
              const root = event.target, api = ChartForgeXGraphExplorer;
              const positions = api.positions(root).map((node, index) => ({ ...node, x: 5000 + index, y: -3000 - index }));
              window.restoredFromProgress = api.applyState(root, { version: 1, positions });
            });
            """);
        await session.Page.WaitForFunctionAsync("() => window.restoredFromProgress === true", null, new() { Timeout = 15_000 });
        Assert.True(await session.Page.EvaluateAsync<bool>("""
            () => {
              const root = document.querySelector('.cfx-graph-explorer');
              return root.dataset.cfxGraphPhysicsState === 'paused'
                && ChartForgeXGraphExplorer.positions(root).every((node, index) => node.x === 5000 + index && node.y === -3000 - index);
            }
            """));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
}
