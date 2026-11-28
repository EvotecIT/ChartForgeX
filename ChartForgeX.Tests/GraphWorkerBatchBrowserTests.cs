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
              sent.length = 0;
              const count = active.state.nodes.length, paintsBefore = window.__cfxPaintFrames.length;
              const batch = round => {
                const positions = new Float64Array(count * 5);
                for (let index = 0; index < count; index++) { positions[index * 5] = round * 1000 + index; positions[index * 5 + 1] = -index; }
                return { type: 'progress', generation: active.generation, tick: 10 + round, maxVelocity: 5, positions };
              };
              for (let round = 1; round <= 6; round++) deliver({ data: batch(round) });
              await frame(); await frame();
              const first = ChartForgeXGraphExplorer.positions(root).find(node => node.id === active.state.nodes[0].id);
              const svg = root.querySelector(`[data-cfx-role="graph-node"][data-node-id="${active.state.nodes[0].id}"]`);
              const details = root.querySelector(`[data-cfx-role="graph-node-details"][data-node-details-for="${active.state.nodes[0].id}"]`);
              return { paints: window.__cfxPaintFrames.length - paintsBefore, continues: sent.filter(type => type === 'continue').length,
                x: first.x, y: first.y, transform: svg.getAttribute('transform'), detailsTransform: details.getAttribute('transform') };
            }
            """);
        Assert.Equal(1, facts.GetProperty("paints").GetInt32());
        // Every batch is acknowledged as it arrives, so the solver never waits for a paint.
        Assert.Equal(6, facts.GetProperty("continues").GetInt32());
        Assert.Equal(6000, facts.GetProperty("x").GetDouble());
        Assert.Equal(0, facts.GetProperty("y").GetDouble());
        Assert.Equal("translate(6000.000 0.000)", facts.GetProperty("transform").GetString());
        Assert.Equal("translate(6000.000 0.000)", facts.GetProperty("detailsTransform").GetString());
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
              // A bookmark far from the live layout, applied while worker batches keep arriving.
              const bookmark = api.captureState(root, 'test');
              bookmark.positions = bookmark.positions.map((position, index) => ({ ...position, x: 5000 + index, y: -3000 - index }));
              api.applyState(root, bookmark);
              const centroid = () => { const nodes = api.positions(root); return nodes.reduce((sum, node) => sum + node.x, 0) / nodes.length; };
              for (let index = 0; index < 20; index++) await frame();
              const kept = api.positions(root).every((node, index) => node.x === 5000 + index && node.y === -3000 - index);
              const state = root.dataset.cfxGraphPhysicsState, worker = !!root.__cfxGraphWorker;
              const painted = window.__cfxPaintFrames.length;
              api.physics(root, {});
              while (window.__cfxPaintFrames.length <= painted + 1) await frame();
              return { kept, state, worker, resumed: root.dataset.cfxGraphPhysicsState, centroid: centroid() };
            }
            """);
        Assert.True(facts.GetProperty("kept").GetBoolean(), facts.GetRawText());
        Assert.Equal("paused", facts.GetProperty("state").GetString());
        Assert.False(facts.GetProperty("worker").GetBoolean());
        // Resumed physics starts from the restored layout rather than the one the stopped worker had reached.
        Assert.Equal("running", facts.GetProperty("resumed").GetString());
        Assert.True(facts.GetProperty("centroid").GetDouble() > 4000, facts.GetRawText());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
}
