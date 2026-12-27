using System.Text.Json;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.GraphLayoutScaleBrowserTests;

namespace ChartForgeX.Tests;

/// <summary>A seed, the data and the physics settings decide where a layout starts and, on one stage size, where it ends.</summary>
public sealed class GraphRepeatableLayoutBrowserTests {
    // Physics takes its first step in an animation frame, so the ready event still sees the starting layout.
    private const string Probe = """
        (() => {
          const log = window.cfxLayout = { runs: 0 };
          const positions = root => JSON.stringify(ChartForgeXGraphExplorer.positions(root));
          document.addEventListener('cfxgraphready', event => { log.start = positions(event.target); });
          document.addEventListener('cfxgraphstabilized', event => { log.runs++; log.thread = event.detail.thread; log.end = positions(event.target); });
        })();
        """;

    private static GraphScene Scene(int? seed, int nodes = 200) {
        var scene = RandomTree(nodes);
        scene.Options.Enable(GraphSceneFeatures.IncrementalUpdates | GraphSceneFeatures.History | GraphSceneFeatures.StateSnapshots);
        scene.Options.Layout.Seed = seed;
        scene.Options.Physics.Stabilization.Iterations = 30;
        scene.Options.Physics.BarnesHut.SpringConstant = 0.01234;
        return scene;
    }

    private static Task<HtmlBrowserSession> OpenAsync(GraphScene scene, HtmlGraphPhysicsThread thread, bool persist = false, string probe = Probe) =>
        OpenWorkerPageAsync(scene, HtmlGraphRenderBackend.Svg, probe, thread: thread, configure: options => { options.PersistInteractionState = persist; options.IncludePhysicsConfigurator = true; });

    private static async Task<(string Start, string End, string Thread)> SettleAsync(HtmlBrowserSession session, int runs = 1) {
        await session.Page.WaitForFunctionAsync("runs => window.cfxLayout?.runs >= runs", runs, new() { Timeout = 30_000 });
        var log = await session.Page.EvaluateAsync<JsonElement>("() => window.cfxLayout");
        return (log.GetProperty("start").GetString()!, log.GetProperty("end").GetString()!, log.GetProperty("thread").GetString()!);
    }

    [BrowserFact]
    public async Task PhysicsLabFieldsStayInsideTheirColumns() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(Scene(null, 12), HtmlGraphPhysicsThread.Main);
        await session.Page.SetViewportSizeAsync(1024, 768);
        var overflow = await session.Page.EvaluateAsync<double[]>("""
            () => {
              const lab = document.querySelector('[data-cfx-role=graph-physics-configurator]');
              lab.open = true;
              return Array.from(lab.querySelectorAll('label > input:not([type=checkbox]), label > select'),
                field => field.getBoundingClientRect().right - field.parentElement.getBoundingClientRect().right);
            }
            """);
        Assert.NotEmpty(overflow);
        Assert.All(overflow, value => Assert.InRange(value, -0.5, 0.5));
    }

    [BrowserFact]
    public async Task OneSeedStartsAndSettlesTheSameOnBothThreadsAndAfterReload() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var worker = await OpenAsync(Scene(7), HtmlGraphPhysicsThread.Automatic);
        var first = await SettleAsync(worker);
        await worker.Page.ReloadAsync();
        var reloaded = await SettleAsync(worker);
        await using var main = await OpenAsync(Scene(7), HtmlGraphPhysicsThread.Main);
        var onMain = await SettleAsync(main);
        await using var other = await OpenAsync(Scene(8), HtmlGraphPhysicsThread.Automatic);
        var another = await SettleAsync(other);

        Assert.Equal(("worker", "worker", "main"), (first.Thread, reloaded.Thread, onMain.Thread));
        Assert.NotEqual(first.Start, first.End);
        Assert.Equal(first, reloaded);
        Assert.Equal((first.Start, first.End), (onMain.Start, onMain.End));
        Assert.NotEqual(first.Start, another.Start);
        Assert.Equal(7, await worker.Page.EvaluateAsync<int>("() => ChartForgeXGraphExplorer.getSeed('layout-scale')"));
        InteractiveChartBrowser.AssertNoConsoleErrors(worker);
        InteractiveChartBrowser.AssertNoConsoleErrors(main);
    }

    [BrowserTheory]
    [InlineData(HtmlGraphPhysicsThread.Automatic)]
    [InlineData(HtmlGraphPhysicsThread.Main)]
    public async Task ResettingLayoutAndSettingsRepeatsTheFirstRun(HtmlGraphPhysicsThread thread) {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(3);
        await using var session = await OpenAsync(scene, thread);
        var first = await SettleAsync(session);
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', log = window.cfxLayout;
              const settled = action => new Promise(resolve => { document.addEventListener('cfxgraphstabilized', () => resolve(log.end), { once: true }); action(); });
              const page = JSON.stringify(api.capturePhysics(id));
              const tuned = await settled(() => api.physics(id, { solver: 'ForceAtlas2', springLength: 140, damping: 0.3 }));
              const saved = JSON.stringify(api.capturePhysics(id));
              await settled(() => api.resetPhysics(id));
              const settingsReset = JSON.stringify(api.capturePhysics(id)) === page;
              const again = await settled(() => api.resetLayout(id));
              const start = [];
              document.addEventListener('cfxgraphlayoutreset', () => start.push(JSON.stringify(api.positions(id))), { once: true });
              await settled(() => { api.applyPhysics(id, JSON.parse(saved)); api.resetLayout(id); });
              const fromSaved = log.end;
              await settled(() => api.resetLayout(id));
              return { page, saved, tuned, settingsReset, again, start: start[0], repeated: fromSaved === log.end, keptSettings: JSON.stringify(api.capturePhysics(id)) === saved, fromSaved };
            }
            """);
        Assert.Equal(scene.Options.Physics.ToJson(), Normalized(facts, "page"));
        Assert.NotEqual(first.End, facts.GetProperty("tuned").GetString());
        Assert.True(facts.GetProperty("settingsReset").GetBoolean());
        Assert.Equal(first.End, facts.GetProperty("again").GetString());
        Assert.Equal(first.Start, facts.GetProperty("start").GetString());
        Assert.True(facts.GetProperty("repeated").GetBoolean());
        Assert.True(facts.GetProperty("keptSettings").GetBoolean());

        // Settings saved in the browser give a page generated with them the same run.
        var generated = Scene(3);
        generated.Options.Physics.ApplyJson(facts.GetProperty("saved").GetString()!);
        await using var regenerated = await OpenAsync(generated, thread);
        Assert.Equal(facts.GetProperty("fromSaved").GetString(), (await SettleAsync(regenerated)).End);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);

        static string Normalized(JsonElement facts, string name) {
            var physics = new GraphPhysicsOptions();
            physics.ApplyJson(facts.GetProperty(name).GetString()!);
            return physics.ToJson();
        }
    }

    [BrowserFact]
    public async Task InvalidSettingsAreRefusedWithoutChangingTheGraph() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(Scene(null, 12), HtmlGraphPhysicsThread.Main);
        await SettleAsync(session);
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', before = JSON.stringify(api.captureState(id).physics) + JSON.stringify(api.positions(id));
              const refuse = action => { try { action(); return 'accepted'; } catch (error) { return error.message; } };
              const view = physics => () => api.applyState(id, { ...api.captureState(id), positions: [{ id: 'n0', x: 1, y: 1 }], physics });
              const messages = [
                refuse(() => api.applyPhysics(id, null)), refuse(() => api.applyPhysics(id, { solver: 'BarnesHut' })),
                refuse(() => api.applyPhysics(id, { version: 1, timestep: 2, barnesHut: { damping: 4 } })),
                refuse(() => api.applyPhysics(id, { version: 1, barnesHut: { toString: 4 } })),
                refuse(() => api.physics(id, { solver: 'Magnetic' })), refuse(() => api.physics(id, { solver: 'toString' })),
                ...[false, '', 0, null].map(solver => refuse(() => api.physics(id, { solver }))), refuse(() => api.physics(id, { springLenght: 90 })),
                refuse(() => api.physics(id, { springLength: 'wide' })), refuse(() => api.physics(id, { minVelocity: 500 })),
                refuse(view({ version: 9 })), refuse(view(false)), refuse(view({ version: 1, stabilization: { iterations: 0 } }))
              ];
              const input = document.querySelector('[data-cfx-physics-field="damping"]');
              input.value = '7'; input.dispatchEvent(new Event('change', { bubbles: true }));
              const after = JSON.stringify(api.captureState(id).physics) + JSON.stringify(api.positions(id));
              return { messages, unchanged: before === after, field: input.value, status: document.querySelector('[data-cfx-role="graph-physics-status"]').textContent, seed: api.getSeed(id) };
            }
            """);
        var messages = facts.GetProperty("messages").Deserialize<string[]>()!;
        var expected = new[] { "must be an object", "version 1", "barnesHut.damping", "unknown setting", "'solver' must be one of", "'solver' must be one of",
            "'solver' must be one of", "'solver' must be one of", "'solver' must be one of", "'solver' must be one of", "'springLenght'", "'springLength' must be", "'maxVelocity' must not", "version 1", "must be an object", "stabilization.iterations" };
        for (var index = 0; index < expected.Length; index++) Assert.Contains(expected[index], messages[index]);
        Assert.True(facts.GetProperty("unchanged").GetBoolean());
        Assert.Equal("0.09", facts.GetProperty("field").GetString());
        Assert.Contains("'damping'", facts.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, facts.GetProperty("seed").ValueKind);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HostCoordinatesMoveTheStartAndReaderEditsDoNot() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(4, 12);
        scene.Options.Enable(GraphSceneFeatures.Manipulation);
        scene.Options.Manipulation.CanEditNodes = true;
        scene.Options.Physics.Stabilization.Enabled = false;
        scene.Options.Interaction.ReheatAfterGraphChange = false;
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main);
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', at = name => { const node = api.positions(id).find(item => item.id === name); return node && [node.x, node.y]; };
              const start = JSON.stringify(api.positions(id)), authored = at('n2');
              api.change(id, { upsertNodes: [{ id: 'n2', label: 'Moved', x: 5, y: 6 }] });
              const edited = at('n2');
              api.resetLayout(id);
              const reader = JSON.stringify(api.positions(id)) === start;
              api.undo(id);
              const undone = at('n2');
              api.update(id, { upsertNodes: [{ id: 'n2', label: 'Host', x: '300', y: '310' }, { id: 'new', label: 'New', x: 40, y: 50 }], removeNodeIds: ['n5'] });
              api.applyState(id, { version: 1, positions: [{ id: 'n2', x: 1, y: 1 }, { id: 'new', x: 2, y: 2 }] });
              api.resetLayout(id);
              return { authored, edited, reader, undone, host: at('n2'), added: at('new'), removed: at('n5') ?? null, others: at('n3'), startOthers: JSON.parse(start).find(item => item.id === 'n3') };
            }
            """);
        Assert.Equal(new[] { 5d, 6 }, facts.GetProperty("edited").Deserialize<double[]>());
        Assert.True(facts.GetProperty("reader").GetBoolean());
        Assert.Equal(new[] { 5d, 6 }, facts.GetProperty("undone").Deserialize<double[]>());
        Assert.Equal(new[] { 300d, 310 }, facts.GetProperty("host").Deserialize<double[]>());
        Assert.Equal(new[] { 40d, 50 }, facts.GetProperty("added").Deserialize<double[]>());
        Assert.Equal(JsonValueKind.Null, facts.GetProperty("removed").ValueKind);
        Assert.Equal(facts.GetProperty("startOthers").GetProperty("x").GetDouble(), facts.GetProperty("others")[0].GetDouble());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task ASavedViewRestoresPhysicsAfterReloadAndUndoLeavesItAlone() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(Scene(5, 20), HtmlGraphPhysicsThread.Main, persist: true);
        await SettleAsync(session);
        const string stored = "JSON.parse(localStorage.getItem('cfx-graph-state:layout-scale') || 'null')";
        // Settings that match the page aren't stored, so a page generated with new settings uses its own.
        await session.Page.EvaluateAsync("() => ChartForgeXGraphExplorer.select('layout-scale', [{ role: 'graph-node', id: 'n3' }], { emit: true })");
        await session.Page.WaitForFunctionAsync("() => { const view = " + stored + "; return view && view.physics === null && JSON.stringify(view.positions) === window.cfxLayout.end; }");
        await session.Page.EvaluateAsync("() => ChartForgeXGraphExplorer.physics('layout-scale', { springLength: 133 })");
        var tuned = await SettleAsync(session, 2);
        await session.Page.WaitForFunctionAsync("() => { const view = " + stored + "; return JSON.stringify(view?.physics) === '{\"version\":1,\"barnesHut\":{\"springLength\":133}}' && JSON.stringify(view.positions) === window.cfxLayout.end; }");
        await session.Page.ReloadAsync();
        await session.Page.WaitForFunctionAsync("() => !!window.cfxLayout?.start");
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', spring = () => api.capturePhysics(id).barnesHut.springLength;
              const reloaded = { start: window.cfxLayout.start, spring: spring(), field: document.querySelector('[data-cfx-physics-field="springLength"]').value };
              const view = api.captureState(id);
              api.resetLayout(id);
              api.physics(id, { springLength: 77 });
              api.undo(id);
              const afterUndo = spring();
              api.applyState(id, view);
              const restored = { spring: spring(), positions: JSON.stringify(api.positions(id)) };
              api.resetPhysics(id);
              return { reloaded, afterUndo, restored, page: spring() };
            }
            """);
        var reloaded = facts.GetProperty("reloaded");
        Assert.Equal(tuned.End, reloaded.GetProperty("start").GetString());
        Assert.Equal(133, reloaded.GetProperty("spring").GetDouble());
        Assert.Equal("133", reloaded.GetProperty("field").GetString());
        Assert.Equal(77, facts.GetProperty("afterUndo").GetDouble());
        Assert.Equal(133, facts.GetProperty("restored").GetProperty("spring").GetDouble());
        Assert.Equal(tuned.End, facts.GetProperty("restored").GetProperty("positions").GetString());
        Assert.Equal(95, facts.GetProperty("page").GetDouble());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
    [BrowserTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AStoredViewSurvivesSettingsThePageCannotUse(bool runtimePhysics) {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(5, 12);
        scene.Options.Physics.Stabilization.Enabled = false;
        if (!runtimePhysics) scene.Options.Disable(GraphSceneFeatures.RuntimePhysics | GraphSceneFeatures.Stabilization);
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main, persist: true);
        await session.Page.EvaluateAsync("""
            () => localStorage.setItem('cfx-graph-state:layout-scale', JSON.stringify({ version: 1, positions: [{ id: 'n2', x: 12, y: 34 }],
              physics: { version: 1, minVelocity: 80 } }))
            """);
        await session.Page.ReloadAsync();
        await session.Page.WaitForFunctionAsync("() => !!window.cfxLayout?.start");
        const string stored = "JSON.parse(localStorage.getItem('cfx-graph-state:layout-scale'))";
        Assert.Equal(new[] { 12d, 34 }, await session.Page.EvaluateAsync<double[]>("() => { const node = ChartForgeXGraphExplorer.positions('layout-scale').find(item => item.id === 'n2'); return [node.x, node.y]; }"));
        // Saving the view again keeps the settings for a page that can use them.
        await session.Page.EvaluateAsync("(physics) => { const api = ChartForgeXGraphExplorer; if (physics) api.applyPhysics('layout-scale', api.capturePhysics('layout-scale')); api.select('layout-scale', [{ role: 'graph-node', id: 'n3' }], { emit: true }); }", runtimePhysics);
        await session.Page.WaitForFunctionAsync("() => { const view = " + stored + "; return view.selection?.[0]?.id === 'n3' && view.physics?.minVelocity === 80; }");
        if (!runtimePhysics) return;
        await session.Page.EvaluateAsync("() => ChartForgeXGraphExplorer.resetPhysics('layout-scale')");
        await session.Page.WaitForFunctionAsync("() => " + stored + ".physics === null");
    }

    // Holds the main-thread solver partway through its run by handing out only a few animation frames.
    private const string HeldProbe = Probe + """

        (() => {
          const frame = window.requestAnimationFrame.bind(window), held = [];
          window.cfxFrames = 4;
          try { if (sessionStorage.getItem('release') === '1') window.cfxFrames = Infinity; } catch { }
          window.requestAnimationFrame = callback => window.cfxFrames-- > 0 ? frame(callback) : (held.push(callback), 0);
          window.cfxRelease = () => { window.cfxFrames = Infinity; held.splice(0).forEach(callback => frame(callback)); };
        })();
        """;
    private const string Running = "() => window.cfxFrames <= 0 && document.querySelector('.cfx-graph-explorer').dataset.cfxGraphPhysicsState === 'running'";
    // Playwright polls on animation frames by default, and the probe holds those back.
    private static readonly PageWaitForFunctionOptions WhileHeld = new() { PollingInterval = 50, Timeout = 30_000 };
    private const string StoredView = "JSON.parse(localStorage.getItem('cfx-graph-state:layout-scale') || 'null')";

    private static GraphScene LongRun() {
        var scene = Scene(6, 60);
        // Far more steps than the held frames can run, so the layout is always caught unfinished.
        scene.Options.Physics.Stabilization.Iterations = 3000;
        scene.Options.Physics.MinVelocity = 0.000001;
        return scene;
    }

    private static async Task ReleaseAndReloadAsync(HtmlBrowserSession session) {
        await session.Page.EvaluateAsync("() => sessionStorage.setItem('release', '1')");
        await session.Page.ReloadAsync();
    }

    [BrowserTheory]
    [InlineData(HtmlGraphPhysicsThread.Main)]
    [InlineData(HtmlGraphPhysicsThread.Automatic)]
    public async Task ReloadingDuringTheFirstLayoutStillFinishesIt(HtmlGraphPhysicsThread thread) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var undisturbed = await OpenAsync(LongRun(), thread);
        var expected = await SettleAsync(undisturbed);
        await using var session = await OpenAsync(LongRun(), thread, persist: true, probe: HeldProbe);
        await session.Page.WaitForFunctionAsync(Running, null, WhileHeld);
        // Saves wait 80 ms after an event; the pan test shows that this page does save.
        await session.Page.WaitForTimeoutAsync(400);
        Assert.True(await session.Page.EvaluateAsync<bool>("() => " + StoredView + " === null"));
        await ReleaseAndReloadAsync(session);
        Assert.Equal(expected, await SettleAsync(session));
        await session.Page.WaitForTimeoutAsync(400);
        Assert.True(await session.Page.EvaluateAsync<bool>("() => " + StoredView + " === null"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task AViewSavedWhileALayoutRunsKeepsThePanAndLetsTheNextLoadFinish() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var undisturbed = await OpenAsync(LongRun(), HtmlGraphPhysicsThread.Main);
        var expected = await SettleAsync(undisturbed);
        await using var session = await OpenAsync(LongRun(), HtmlGraphPhysicsThread.Main, persist: true, probe: HeldProbe);
        var page = session.Page;
        await page.WaitForFunctionAsync(Running, null, WhileHeld);
        var stage = await page.Locator(".cfx-graph-stage").BoundingBoxAsync() ?? throw new InvalidOperationException("The graph stage has no layout box.");
        await page.Mouse.MoveAsync(stage.X + 14, stage.Y + stage.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(stage.X + 74, stage.Y + stage.Height / 2 + 30, new() { Steps = 4 });
        await page.Mouse.UpAsync();
        const string camera = "(() => { const root = document.querySelector('.cfx-graph-explorer'); return ['x', 'y', 'scale'].map(name => root.getAttribute('data-cfx-viewport-' + name)).join(); })()";
        var panned = await page.EvaluateAsync<string>("() => " + camera);
        await page.WaitForFunctionAsync("panned => { const view = " + StoredView + "; return view?.unsettled && view.positions.length === 0 && [view.viewport.x, view.viewport.y, view.viewport.scale].map(value => value.toFixed(3)).join() === panned; }", panned, WhileHeld);
        await ReleaseAndReloadAsync(session);
        Assert.Equal(expected, await SettleAsync(session));
        Assert.Equal(panned, await page.EvaluateAsync<string>("() => " + camera));

        // A later run keeps the positions it had reached, so it doesn't lose the arrangement it started from.
        await page.EvaluateAsync("() => { window.cfxFrames = 4; ChartForgeXGraphExplorer.physics('layout-scale', { springLength: 160 }); }");
        await page.WaitForFunctionAsync("() => { const view = " + StoredView + "; return view?.unsettled && view.positions.length === 60 && view.physics?.barnesHut.springLength === 160; }", null, WhileHeld);
        await page.ReloadAsync();
        var finished = await SettleAsync(session);
        Assert.NotEqual(expected.End, finished.Start);
        Assert.NotEqual(expected.Start, finished.Start);
        Assert.NotEqual(finished.Start, finished.End);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SettlingAfterLoadDoesNotReplaceAViewSavedElsewhere() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(5, 12);
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main, persist: true);
        await SettleAsync(session);
        // The save is delayed by a timer. A view saved after a settings change shows that the wait covers it.
        var saves = await session.Page.EvaluateAsync<string[]>("""
            async () => {
              const saves = [], wait = () => new Promise(resolve => setTimeout(resolve, 400));
              document.addEventListener('cfxgraphstate', event => saves.push(event.detail.source));
              await wait();
              const loaded = localStorage.getItem('cfx-graph-state:layout-scale') === null ? 'none' : 'saved';
              ChartForgeXGraphExplorer.physics('layout-scale', { springLength: 90 });
              await new Promise(resolve => document.addEventListener('cfxgraphstabilized', resolve, { once: true }));
              await wait();
              return [loaded, saves.at(-1)];
            }
            """);
        Assert.Equal(new[] { "none", "cfxgraphstabilized" }, saves);
    }

    [BrowserFact]
    public async Task OnlyALayoutTheReaderStartedSavesTheViewWhenItSettles() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(5, 12);
        scene.Options.Enable(GraphSceneFeatures.Manipulation);
        scene.Options.Manipulation.EnableEditing();
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main, persist: true);
        await SettleAsync(session);
        var saves = await session.Page.EvaluateAsync<string[]>("""
            async () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', key = 'cfx-graph-state:layout-scale', other = '{"from":"another tab"}';
              const wait = () => new Promise(resolve => setTimeout(resolve, 400));
              let source = 'none';
              document.addEventListener('cfxgraphstate', event => { source = event.detail.source; });
              const after = async change => {
                localStorage.setItem(key, other); source = 'none';
                const settled = new Promise(resolve => document.addEventListener('cfxgraphstabilized', resolve, { once: true }));
                change(); await settled; await wait();
                return localStorage.getItem(key) === other ? 'kept' : source;
              };
              const edge = name => ({ upsertEdges: [{ id: name, sourceNodeId: 'n2', targetNodeId: 'n9' }] });
              return [
                await after(() => api.update(id, edge('host'))),
                await after(() => api.resetLayout(id)),
                await after(() => { api.resetLayout(id); api.update(id, edge('during')); }),
                await after(() => api.change(id, edge('reader'))),
                await after(() => api.update(id, edge('later')))
              ];
            }
            """);
        Assert.Equal(new[] { "kept", "cfxgraphstabilized", "cfxgraphstabilized", "cfxgraphstabilized", "kept" }, saves);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task PhysicsLabShowsThatARestoredViewPausedTheLayout() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(LongRun(), HtmlGraphPhysicsThread.Main, probe: HeldProbe);
        await session.Page.WaitForFunctionAsync(Running, null, WhileHeld);
        var states = await session.Page.EvaluateAsync<string[]>("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', status = () => document.querySelector('[data-cfx-role=graph-physics-status]').textContent;
              const view = api.captureState(id), before = status();
              // Restoring the document would pause the layout before the settings are read.
              delete view.document;
              view.physics.timestep = 0.25;
              api.applyState(id, view);
              return [before, status()];
            }
            """);
        Assert.Contains("running", states[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("paused", states[1], StringComparison.OrdinalIgnoreCase);
    }

    [BrowserFact]
    public async Task TheSolverUsesSmallSettingsAsWritten() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await OpenAsync(Scene(null, 12), HtmlGraphPhysicsThread.Main);
        var used = await session.Page.EvaluateAsync<double[]>("""
            () => {
              let settings;
              document.addEventListener('cfxgraphphysicschange', event => { settings = event.detail.settings; }, { once: true });
              ChartForgeXGraphExplorer.applyPhysics('layout-scale', { version: 1, solver: 'BarnesHut', timestep: 0.001, minVelocity: 0.0001,
                barnesHut: { springLength: 0.5, springConstant: 0.00001, theta: 0.01, gravitationalConstant: -0.001 } });
              return [settings.timestep, settings.minVelocity, settings.springLength, settings.springConstant, settings.theta, settings.gravitationalConstant];
            }
            """);
        Assert.Equal(new[] { 0.001, 0.0001, 0.5, 0.00001, 0.01, -0.001 }, used);
    }

    [BrowserFact]
    public async Task UndoBringsBackTheStartOfAReplacedNodeAndHostRemovalsLeaveNothing() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(4, 12);
        scene.Options.Enable(GraphSceneFeatures.Manipulation);
        scene.Options.Manipulation.EnableEditing();
        scene.Options.Physics.Stabilization.Enabled = false;
        scene.Options.Interaction.ReheatAfterGraphChange = false;
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main);
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale', at = name => { const node = api.positions(id).find(item => item.id === name); return node && [node.x, node.y]; };
              const start = at('n11');
              api.change(id, { removeNodeIds: ['n11'] });
              api.change(id, { upsertNodes: [{ id: 'n11', label: 'Replacement', x: 700, y: 20 }] });
              api.resetLayout(id);
              const replacement = at('n11');
              api.undo(id); api.undo(id); api.undo(id);
              api.resetLayout(id);
              const original = at('n11');
              api.undo(id); api.redo(id); api.redo(id); api.redo(id);
              for (let index = 0; index < 50; index++) api.update(id, { upsertNodes: [{ id: `x${index}`, label: 'Live', x: index, y: 1 }], removeNodeIds: index ? [`x${index - 1}`] : [] });
              const root = document.querySelector('.cfx-graph-explorer');
              return { start, replacement, original, starts: root.__cfxGraphLayoutStart.size, nodes: api.positions(id).length };
            }
            """);
        Assert.Equal(new[] { 700d, 20 }, facts.GetProperty("replacement").Deserialize<double[]>());
        Assert.Equal(facts.GetProperty("start").Deserialize<double[]>(), facts.GetProperty("original").Deserialize<double[]>());
        Assert.Equal(facts.GetProperty("nodes").GetInt32(), facts.GetProperty("starts").GetInt32());
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
    [BrowserFact]
    public async Task UndoingADragBringsBackTheStartOfANodeTheHostReplacedMeanwhile() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = Scene(4, 12);
        scene.Options.Physics.Stabilization.Enabled = false;
        scene.Options.Interaction.ReheatAfterGraphChange = false;
        scene.Options.Interaction.ReheatAfterDrag = false;
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main);
        var page = session.Page;
        const string at = "() => { const node = ChartForgeXGraphExplorer.positions('layout-scale').find(item => item.id === 'n11'); return [node.x, node.y]; }";
        await page.EvaluateAsync("() => ChartForgeXGraphExplorer.resetLayout('layout-scale')");
        var start = await page.EvaluateAsync<double[]>(at);
        var box = await page.Locator("[data-cfx-role=graph-node][data-node-id=n11]").BoundingBoxAsync() ?? throw new InvalidOperationException("The node has no layout box.");
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width / 2 + 60, box.Y + box.Height / 2 + 40, new() { Steps = 4 });
        Assert.NotEqual(start, await page.EvaluateAsync<double[]>(at));
        await page.EvaluateAsync("""
            () => {
              const api = ChartForgeXGraphExplorer, id = 'layout-scale';
              api.update(id, { removeNodeIds: ['n11'] });
              api.update(id, { upsertNodes: [{ id: 'n11', label: 'Successor', x: 700, y: 20 }] });
            }
            """);
        await page.Mouse.UpAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => ChartForgeXGraphExplorer.undo('layout-scale')"));
        await page.EvaluateAsync("() => ChartForgeXGraphExplorer.resetLayout('layout-scale')");
        Assert.Equal(start, await page.EvaluateAsync<double[]>(at));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
    [BrowserFact]
    public async Task AGroupDraggedDuringTheFirstLayoutIsSavedAgainWhenItSettles() {
        if (!InteractiveChartBrowser.Enabled) return;
        var scene = LongRun();
        scene.Options.Enable(GraphSceneFeatures.Clustering | GraphSceneFeatures.Manipulation);
        scene.Options.Manipulation.CanDragGroups = true;
        scene.AddCluster("group", "Group", new[] { "n57", "n58", "n59" }, cluster => cluster.Collapsed = true);
        await using var session = await OpenAsync(scene, HtmlGraphPhysicsThread.Main, persist: true, probe: HeldProbe);
        var page = session.Page;
        await page.WaitForFunctionAsync(Running, null, WhileHeld);
        var box = await page.Locator("[data-cfx-role=graph-cluster]").BoundingBoxAsync() ?? throw new InvalidOperationException("The group has no layout box.");
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + box.Width / 2 + 70, box.Y + box.Height / 2 + 50, new() { Steps = 4 });
        await page.Mouse.UpAsync();
        await page.WaitForFunctionAsync("() => { const view = " + StoredView + "; return view?.unsettled && view.positions.length === 60; }", null, WhileHeld);
        await page.EvaluateAsync("() => window.cfxRelease()");
        await SettleAsync(session);
        await page.WaitForFunctionAsync("() => { const view = " + StoredView + "; return !view.unsettled && JSON.stringify(view.positions) === window.cfxLayout.end; }", null, WhileHeld);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }
}
