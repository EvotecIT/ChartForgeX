using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;
using static ChartForgeX.Tests.GraphLayoutScaleBrowserTests;

namespace ChartForgeX.Tests;

/// <summary>Main-thread physics runs several solver ticks per animation frame without changing where the layout ends.</summary>
public sealed class GraphMainThreadLayoutBrowserTests {
    // Animation frames and long tasks from the first main-thread physics frame until the graph reports stabilization.
    private const string Probe = """
        (() => {
          const log = window.__cfxMain = { frames: 0, longTasks: [], startedAt: 0, stabilizedAt: 0, ticks: 0, thread: '' };
          try { new PerformanceObserver(list => list.getEntries().forEach(entry => log.longTasks.push({ start: entry.startTime, end: entry.startTime + entry.duration }))).observe({ type: 'longtask', buffered: true }); } catch {}
          document.addEventListener('cfxgraphstabilized', event => { log.stabilizedAt = performance.now(); log.ticks = event.detail?.ticks || 0; log.thread = event.detail?.thread || ''; });
          const frame = now => {
            const root = document.querySelector('.cfx-graph-explorer');
            if (!log.startedAt && root?.dataset.cfxGraphPhysicsThread === 'main') log.startedAt = now;
            if (log.startedAt) log.frames++;
            if (!log.stabilizedAt) requestAnimationFrame(frame);
          };
          requestAnimationFrame(frame);
        })();
        """;

    private const string Settled = """
        async () => {
          const root = document.querySelector('.cfx-graph-explorer'), log = window.__cfxMain;
          if (!log.stabilizedAt) await new Promise(done => document.addEventListener('cfxgraphstabilized', done, { once: true }));
          // Tasks that end after stabilization belong to the final full layout, not to a solver frame.
          const during = log.longTasks.filter(task => task.start >= log.startedAt && task.end <= log.stabilizedAt);
          return { positions: ChartForgeXGraphExplorer.positions(root).map(node => [node.id, Math.round(node.x * 1000), Math.round(node.y * 1000)]),
            ticks: log.ticks, thread: log.thread, frames: log.frames, longTasks: during.length,
            longestTask: during.reduce((longest, task) => Math.max(longest, task.end - task.start), 0) };
        }
        """;

    private static async Task<JsonElement> SettleAsync(GraphScene scene) {
        await using var session = await OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, Probe, thread: HtmlGraphPhysicsThread.Main);
        var facts = await session.Page.EvaluateAsync<JsonElement>(Settled);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
        return facts;
    }

    [BrowserFact]
    public async Task SeveralTicksPerFrameEndWhereFewerTicksPerFrameEnd() {
        if (!InteractiveChartBrowser.Enabled) return;
        var batched = await SettleAsync(RandomTree(240));
        // The solver gets half the frame budget, so a one-millisecond frame budget runs about one tick per frame.
        var paced = RandomTree(240);
        paced.Options.Performance.FrameBudgetMilliseconds = 1;
        var stepped = await SettleAsync(paced);
        Assert.Equal("main", batched.GetProperty("thread").GetString());
        Assert.Equal("main", stepped.GetProperty("thread").GetString());
        Assert.True(batched.GetProperty("ticks").GetInt32() > 0, batched.GetRawText());
        Assert.Equal(stepped.GetProperty("ticks").GetInt32(), batched.GetProperty("ticks").GetInt32());
        Assert.Equal(stepped.GetProperty("positions").GetRawText(), batched.GetProperty("positions").GetRawText());
        Assert.True(batched.GetProperty("frames").GetInt32() < batched.GetProperty("ticks").GetInt32() / 2, batched.GetRawText());
        Assert.True(batched.GetProperty("frames").GetInt32() < stepped.GetProperty("frames").GetInt32(), stepped.GetRawText());
    }

    [BrowserFact]
    public async Task SmallLayoutKeepsEveryFrameShorterThanALongTask() {
        if (!InteractiveChartBrowser.Enabled) return;
        var facts = await SettleAsync(RandomTree(80));
        Assert.Equal("main", facts.GetProperty("thread").GetString());
        Assert.True(facts.GetProperty("frames").GetInt32() > 1, facts.GetRawText());
        Assert.True(facts.GetProperty("longTasks").GetInt32() == 0, facts.GetProperty("longestTask").GetRawText() + " ms, " + facts.GetProperty("longTasks").GetRawText() + " tasks, " + facts.GetProperty("frames").GetRawText() + " frames");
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
              const kept = ChartForgeXGraphExplorer.positions(root).every((node, index) => node.x === 5000 + index && node.y === -3000 - index);
              const painted = [...root.querySelectorAll('[data-cfx-role="graph-node"]')].every(element => {
                const node = ChartForgeXGraphExplorer.positions(root).find(item => item.id === element.getAttribute('data-node-id'));
                return Number(element.getAttribute('data-node-x')) === node.x && Number(element.getAttribute('data-node-y')) === node.y;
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
