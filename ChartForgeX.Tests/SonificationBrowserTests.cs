using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Rendering;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Plays charts into a recorded audio context whose clock the test moves, so nothing depends on sound hardware or on timing.</summary>
[Trait("Category", "Browser")]
public sealed class SonificationBrowserTests {
    private const string FakeAudio = """
        () => {
          const param = log => ({
            setValueAtTime: (value, at) => log.push({ value, at }), linearRampToValueAtTime: (value, at) => log.push({ value, at, ramp: true }),
            cancelScheduledValues: at => log.push({ cancel: at }) });
          window.audioContexts = [];
          window.AudioContext = class extends EventTarget {
            constructor() { super(); this.state = 'suspended'; this.currentTime = 0; this.destination = {}; this.voices = []; this.created = 0; audioContexts.push(this); }
            node(more) { return { connect() {}, ...more }; }
            createOscillator() {
              const voice = { frequency: [], start: null, stop: null }; this.voices.push(voice);
              return voice.node = this.node({ frequency: param(voice.frequency), start: at => voice.start = at, stop: at => voice.stop = at });
            }
            createGain() { const voice = this.voices.at(-1), log = []; (voice.gains ||= []).push(log); return this.node({ gain: param(log) }); }
            createStereoPanner() { const voice = this.voices.at(-1); voice.pan = []; return this.node({ pan: param(voice.pan) }); }
            async resume() { this.state = 'running'; this.dispatchEvent(new Event('statechange')); }
            async suspend() { this.state = 'suspended'; this.dispatchEvent(new Event('statechange')); }
          };
          delete window.webkitAudioContext;
          window.tones = () => audioContexts[0]?.voices.at(-1)?.frequency.map(item => Math.round(item.value)) ?? [];
          window.plays = () => audioContexts[0]?.voices.length ?? 0;
          window.moveClock = seconds => { audioContexts[0].currentTime = audioContexts[0].voices.at(-1).start + seconds; };
        }
        """;

    private const string Listen = "[data-cfx-sonify]";

    private static Task<HtmlBrowserSession> OpenPageAsync(string html, int width = 760, ReducedMotion motion = ReducedMotion.NoPreference) =>
        OpenAsync(html, width, 620, configurePageAsync: async page => {
            await page.EmulateMediaAsync(new() { ReducedMotion = motion });
            await page.EvaluateAsync(FakeAudio);
        });

    private static Chart Two() => Chart.Create().Size(640, 380).Title("Requests").XLabels("Mon", "Tue", "Wed", "Thu")
        .AddLine("Warsaw", ChartPoints.FromValues(10, 40, 20, 30)).AddLine("Berlin", ChartPoints.FromValues(5, 15, 25, 35));

    private static string Page(Chart chart, HtmlChartRuntime runtime = HtmlChartRuntime.Standalone) => chart.ToInteractiveHtmlPage(options => {
        options.Runtime = runtime;
        options.Interaction.Enable(ChartInteractionFeatures.Sonification).Enable(ChartInteractionFeatures.Zoom);
    });

    private static Task<string> LiveAsync(IPage page) => page.EvaluateAsync<string>("() => document.querySelector('[data-cfx-live]').textContent");
    private static Task<int[]> TonesAsync(IPage page) => page.EvaluateAsync<int[]>("() => tones()");
    private static Task PlayingAsync(IPage page, bool playing) =>
        page.WaitForFunctionAsync("playing => (document.querySelector('[data-cfx-sonify]').getAttribute('aria-label') === 'Stop listening') === playing", playing);
    private static async Task PressListenAsync(IPage page) {
        await page.Locator(".cfx-interactive-chart").First.HoverAsync();
        await page.Locator(Listen).First.ClickAsync();
    }

    [BrowserTheory]
    [InlineData(HtmlChartRuntime.Standalone)]
    [InlineData(HtmlChartRuntime.Full)]
    public async Task ButtonPlaysEverySeriesThenAnnouncesTheEnd(HtmlChartRuntime runtime) {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two(), runtime));
        var page = session.Page;
        Assert.Equal(0, await page.EvaluateAsync<int>("() => audioContexts.length"));
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        await page.WaitForFunctionAsync("() => tones().length === 8");
        var tones = await TonesAsync(page);
        Assert.True(tones[1] > tones[3] && tones[3] > tones[2] && tones[2] > tones[0]);
        Assert.True(tones[4] < tones[5] && tones[5] < tones[6] && tones[6] < tones[7]);
        await page.EvaluateAsync("() => moveClock(0)");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-cfx-live]').textContent.startsWith('Warsaw')");
        Assert.Equal("Warsaw, points: 4, from Mon to Thu, lowest 10 at Mon, highest 40 at Tue.", await LiveAsync(page));

        // The guide stands on the point that sounds.
        await page.EvaluateAsync("() => moveClock(.3)");
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-hovered[data-cfx-series=\"0\"][data-cfx-point=\"1\"]') && !document.querySelector('.cfx-crosshair').hidden");
        await page.EvaluateAsync("() => moveClock(audioContexts[0].voices[0].pan[4].at - audioContexts[0].voices[0].start + .01)");
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-hovered[data-cfx-series=\"1\"][data-cfx-point=\"0\"]')");
        Assert.StartsWith("Berlin, points: 4", await LiveAsync(page));
        await page.EvaluateAsync("() => moveClock(60)");
        await PlayingAsync(page, false);
        Assert.Equal("Finished playing", await LiveAsync(page));
        Assert.Equal(0, await page.Locator(".cfx-hovered").CountAsync());
        Assert.True(await page.Locator(".cfx-crosshair").IsHiddenAsync());
        // Quiet, and silent at both ends of every tone.
        Assert.True(await page.EvaluateAsync<bool>("() => audioContexts[0].voices[0].gains[0].every(item => item.value <= .15) && audioContexts[0].voices[0].gains[0].at(-1).value === 0"));
        await page.WaitForFunctionAsync("() => audioContexts[0].state === 'suspended'");
    }

    [BrowserFact]
    public async Task KeyboardStartsStopsAndStepsToSingleValues() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        var mark = page.Locator(".cfx-stage [data-cfx-role=point][tabindex=\"0\"]");
        await mark.First.FocusAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.Equal(1, await page.Locator(".cfx-selected[data-cfx-point]").CountAsync());
        await page.Keyboard.PressAsync("s");
        await PlayingAsync(page, true);
        await page.Keyboard.PressAsync("Escape");
        await PlayingAsync(page, false);
        Assert.Equal("Stopped playing", await LiveAsync(page));
        // The first Escape belongs to the sound; the selection stays until the next one.
        Assert.Equal(1, await page.Locator(".cfx-selected[data-cfx-point]").CountAsync());
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(0, await page.Locator(".cfx-selected[data-cfx-point]").CountAsync());

        await page.Keyboard.PressAsync("s");
        await PlayingAsync(page, true);
        await page.Keyboard.PressAsync("s");
        await PlayingAsync(page, false);
        await page.Keyboard.PressAsync("s");
        await PlayingAsync(page, true);
        await page.Keyboard.PressAsync("ArrowRight");
        await PlayingAsync(page, false);
        Assert.Contains("40", await page.Locator(".cfx-tooltip").InnerTextAsync());
        Assert.Equal(3, await page.EvaluateAsync<int>("() => plays()"));

        // A script, a repeated key and a key typed with a modifier start nothing.
        await page.EvaluateAsync("""
            () => { const button = document.querySelector('[data-cfx-sonify]'); button.click();
              button.dispatchEvent(new KeyboardEvent('keydown', { key: 's', bubbles: true })); }
            """);
        await page.Keyboard.PressAsync("Alt+s");
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(resolve))");
        Assert.Equal(3, await page.EvaluateAsync<int>("() => plays()"));
    }

    [BrowserFact]
    public async Task ALongSeriesPlaysItsOnlySpikeBesideAShortOne() {
        if (!Enabled) return;
        const int count = 20_000, spike = 12_345;
        // The spike is the only value in the upper half of the axis.
        var chart = Chart.Create().Size(640, 380).YAxis(axis => axis.Bounds(0, 100))
            .AddLine("Load", Enumerable.Range(0, count).Select(index => new ChartPoint(index, index == spike ? 100 : 20 + 10 * Math.Sin(index / 40d))))
            .AddLine("Limit", new[] { new ChartPoint(0, 30), new ChartPoint(10_000, 40), new ChartPoint(19_999, 35) });
        var html = Page(chart);
        Assert.Contains($"data-cfx-marks=\"{count}\"", html);
        await using var session = await OpenPageAsync(html);
        var page = session.Page;
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 1");
        await page.EvaluateAsync("() => moveClock(.01)");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-cfx-live]').textContent.startsWith('Load')");
        var load = await LiveAsync(page);
        Assert.Contains("points: " + count, load);
        Assert.Contains("highest 100.000 at 12.3k", load);
        var tones = await TonesAsync(page);
        Assert.Equal(1, tones.Count(tone => tone == 1400));
        // 40 on the axis is 175 * 8^0.4 Hz, the highest tone of either series without the spike.
        Assert.All(tones.Where(tone => tone != 1400), tone => Assert.InRange(tone, 175, 403));
        Assert.InRange(tones.Length, 50, 130);

        await page.EvaluateAsync("() => moveClock(10.6)");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-cfx-live]').textContent.startsWith('Limit')");
        Assert.Contains("points: 3", await LiveAsync(page));
        // A legend click during playback still ends it.
        await page.Locator("[data-cfx-role=legend-item]").First.ClickAsync();
        await PlayingAsync(page, false);
    }

    [BrowserFact]
    public async Task TheMarkerMovesWithTheNoteInsteadOfFadingBehindIt() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        // The keyboard starts it, so no marker is still fading from a pointer.
        await page.Locator(Listen).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => tones().length === 8");
        // Read in the frame that moves the marker, before a fade could finish.
        var markers = await page.EvaluateAsync<string[]>("""
            async () => {
              const frame = () => new Promise(requestAnimationFrame), seen = [];
              const mark = () => document.querySelector('.cfx-hovered')?.dataset.cfxPoint;
              for (const [seconds, point] of [[0, '0'], [.3, '1'], [.55, '2']]) {
                moveClock(seconds);
                for (let count = 0; mark() !== point && count < 600; count++) await frame();
                seen.push([...document.querySelectorAll('[data-cfx-point] > .cfx-prepared-point-marker')]
                  .map(node => [node.parentNode.dataset.cfxPoint, getComputedStyle(node)])
                  .filter(([, style]) => style.visibility !== 'hidden' && Number(style.opacity) > 0)
                  .map(([index, style]) => index + ':' + style.opacity).join());
              }
              return seen;
            }
            """);
        Assert.Equal(new[] { "0:1", "1:1", "2:1" }, markers);
    }

    [BrowserFact]
    public async Task HiddenSeriesStaySilentAndOneSeriesCanBePicked() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        var all = await TonesAsync(page);
        // Hiding a series while it plays ends the playback.
        var legend = page.Locator("[data-cfx-role=legend-item]");
        await legend.Nth(0).ClickAsync();
        await PlayingAsync(page, false);
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 4");
        Assert.True(await page.Locator("[data-cfx-sonify-series] option").Nth(1).IsDisabledAsync());
        await page.Keyboard.PressAsync("Escape");
        await legend.Nth(0).ClickAsync();
        await page.Locator(".cfx-interactive-chart").HoverAsync();
        await page.Locator("[data-cfx-sonify-series]").SelectOptionAsync(new SelectOptionValue { Label = "Berlin" });
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        await page.WaitForFunctionAsync("() => plays() === 3");
        Assert.Equal(all.Skip(4), await TonesAsync(page));
        // Another choice restarts with it.
        await page.Locator("[data-cfx-sonify-series]").SelectOptionAsync(new SelectOptionValue { Label = "Warsaw" });
        await page.WaitForFunctionAsync("() => plays() === 4 && tones().length === 4");
        Assert.Equal(all.Take(4), await TonesAsync(page));
    }

    [BrowserFact]
    public async Task ListeningWhileTheAxisStillEasesPlaysTheWindowItMovesTo() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        await page.Locator(".cfx-interactive-chart").HoverAsync();
        // Hiding a series eases the value axis; the transition is held at its first frame.
        Assert.Equal(1, await page.EvaluateAsync<int>("""
            () => {
              document.querySelector('[data-cfx-role=legend-item]').dispatchEvent(new MouseEvent('click', { bubbles: true }));
              const easing = document.getAnimations().filter(item => item.id === 'cfx-window');
              easing.forEach(item => item.pause());
              return easing.length;
            }
            """));
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 4");
        var easing = await TonesAsync(page);
        await page.EvaluateAsync("() => { document.getAnimations().filter(item => item.id === 'cfx-window').forEach(item => item.finish()); return new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))); }");
        await PlayingAsync(page, true);

        await page.Keyboard.PressAsync("Escape");
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 2");
        Assert.Equal(await TonesAsync(page), easing);
    }

    [BrowserFact]
    public async Task StartingAgainWhileTheAudioIsStillSuspendingKeepsPlaying() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 1");
        await page.EvaluateAsync("""
            () => {
              const context = audioContexts[0], suspend = context.suspend;
              context.suspend = () => new Promise(done => window.finishSuspend = () => done(suspend.call(context)));
            }
            """);
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => window.finishSuspend");
        Assert.Equal("running", await page.EvaluateAsync<string>("() => audioContexts[0].state"));
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        await page.EvaluateAsync("() => finishSuspend()");
        await page.WaitForFunctionAsync("() => plays() === 2");
        await PlayingAsync(page, true);
        Assert.Equal("running", await page.EvaluateAsync<string>("() => audioContexts[0].state"));
    }

    [BrowserFact]
    public async Task EachSeriesFollowsItsOwnValueAxis() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 380).YAxis(axis => axis.Bounds(0, 100)).SecondaryYAxis(axis => axis.Bounds(0, 1))
            .AddLine("Requests", ChartPoints.FromValues(0, 50, 100)).AddLine("Rate", ChartPoints.FromValues(1, .5, 0));
        chart.Series[1].SecondaryAxis();
        await using var session = await OpenPageAsync(Page(chart));
        await PressListenAsync(session.Page);
        await session.Page.WaitForFunctionAsync("() => plays() === 1");
        Assert.Equal(new[] { 175, 495, 1400, 1400, 495, 175 }, await TonesAsync(session.Page));
    }

    [BrowserFact]
    public async Task HidingOnePointEndsThePlaybackAndLeavesThePointOut() {
        if (!Enabled) return;
        // The hidden value lies between the others, so the axis does not change.
        var chart = Chart.Create().Size(640, 380).XLabels("North", "South", "East", "West").Legend().Legend(legend => legend.ShowPoints())
            .AddScatter("Regions", ChartPoints.FromValues(0, 4, 5, 10));
        await using var session = await OpenPageAsync(Page(chart));
        var page = session.Page;
        var legend = page.Locator("[data-cfx-role^=legend][data-cfx-point]");
        await legend.Nth(1).ClickAsync();
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 3");
        await legend.Nth(2).ClickAsync();
        await PlayingAsync(page, false);
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 2 && tones().length === 2");
    }

    [BrowserFact]
    public async Task ThePickedSeriesStaysPickedWhenAnUpdateReordersTheSeriesAndABundleBindsTwice() {
        if (!Enabled) return;
        static Chart Sites(bool reversed) {
            var sites = new[] { new ChartSeries(new ChartSeriesId("warsaw"), "Warsaw", ChartSeriesKind.Line, ChartPoints.FromValues(10, 40, 20, 30)),
                new ChartSeries(new ChartSeriesId("berlin"), "Berlin", ChartSeriesKind.Line, ChartPoints.FromValues(5, 15, 25)) };
            var chart = Chart.Create().Size(640, 380);
            foreach (var site in reversed ? sites.Reverse() : sites) chart.AddSeries(site);
            return chart;
        }
        await using var session = await OpenPageAsync(Page(Sites(false), HtmlChartRuntime.Full));
        var page = session.Page;
        await page.Locator(".cfx-interactive-chart").HoverAsync();
        await page.Locator("[data-cfx-sonify-series]").SelectOptionAsync(new SelectOptionValue { Label = "Berlin" });
        // Two callbacks that waited for the same bundle bind the same new button.
        await page.Locator(".cfx-interactive-chart").EvaluateAsync("""
            (root, html) => {
              const features = window[Symbol.for('ChartForgeX.chartFeatures')], sound = features.sonification;
              features.sonification = { bind: (...chart) => { sound.bind(...chart); sound.bind(...chart); } };
              ChartForgeXCharts.get(root).update(html);
            }
            """, Sites(true).ToInteractiveHtmlFragmentWithoutAssets(options => options.Interaction.Enable(ChartInteractionFeatures.Sonification)));
        Assert.Equal(1, await page.Locator("[data-cfx-sonify-series]").CountAsync());
        Assert.Equal("Berlin", await page.EvaluateAsync<string>("() => document.querySelector('[data-cfx-sonify-series]').selectedOptions[0].textContent"));
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 3");
        await page.Locator(Listen).ClickAsync();
        await PlayingAsync(page, false);
    }

    [BrowserFact]
    public async Task TheFirstEscapeOnlyStopsTheSoundInsideAShadowRoot() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()));
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              const root = document.querySelector('.cfx-interactive-chart'), host = document.createElement('div');
              root.before(host);
              host.attachShadow({ mode: 'open' }).append(...[...document.querySelectorAll('style')].map(style => style.cloneNode(true)), root);
              window.selected = () => root.querySelectorAll('.cfx-stage .cfx-selected').length;
              window.listenLabel = () => root.querySelector('[data-cfx-sonify]').getAttribute('aria-label');
            }
            """);
        await page.Locator(".cfx-stage [data-cfx-role=point][data-cfx-series=\"0\"][data-cfx-point=\"0\"]").FocusAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.True(await page.EvaluateAsync<int>("() => selected()") > 0);
        await page.Keyboard.PressAsync("s");
        await page.WaitForFunctionAsync("() => listenLabel() === 'Stop listening'");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("Listen to chart", await page.EvaluateAsync<string>("() => listenLabel()"));
        Assert.True(await page.EvaluateAsync<int>("() => selected()") > 0);
    }

    [BrowserFact]
    public async Task ZoomedWindowIsWhatPlaysAndZoomingEndsThePlayback() {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 380).AddLine("Load", ChartPoints.FromValues(Enumerable.Range(0, 30).Select(value => (double)value)));
        await using var session = await OpenPageAsync(Page(chart));
        var page = session.Page;
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        Assert.Equal(30, (await TonesAsync(page)).Length);
        await page.Locator("[data-cfx-zoom=in]").ClickAsync();
        await PlayingAsync(page, false);
        await page.WaitForFunctionAsync("() => document.querySelectorAll('.cfx-stage [data-cfx-role=point][data-cfx-visible=\"false\"]').length > 0");
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 2");
        var visible = await page.EvaluateAsync<int>("() => document.querySelectorAll('.cfx-stage [data-cfx-role=point]:not([data-cfx-visible=\"false\"])').length");
        Assert.InRange(visible, 2, 29);
        Assert.Equal(visible, (await TonesAsync(page)).Length);
    }

    [BrowserFact]
    public async Task AChartThatStartsEmptyCanPlayOnceAnUpdateFillsIt() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Chart.Create().Size(640, 380).AddLine("Requests", Array.Empty<ChartPoint>()), HtmlChartRuntime.Full));
        var page = session.Page;
        Assert.Equal(0, await page.Locator(Listen).CountAsync());
        await page.Locator(".cfx-interactive-chart").EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)",
            Chart.Create().Size(640, 380).AddLine("Requests", ChartPoints.FromValues(2, 7, 4))
                .ToInteractiveHtmlFragmentWithoutAssets(options => options.Interaction.Enable(ChartInteractionFeatures.Sonification)));
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 3");
    }

    [BrowserTheory]
    [InlineData(false, "en")]
    [InlineData(true, "en")]
    [InlineData(false, "en_US")]
    public async Task ANormalizedStackAnnouncesTheSharesThatSound(bool area, string language) {
        if (!Enabled) return;
        // The larger value is the smaller share: 100 of 1000 against 2 of 2.
        var chart = Chart.Create().Size(640, 380).XLabels("Mon", "Tue");
        if (area) chart.AddStackedArea("A", ChartPoints.FromValues(100, 2)).AddStackedArea("B", ChartPoints.FromValues(900, 0));
        else chart.AddBar("A", ChartPoints.FromValues(100, 2)).AddBar("B", ChartPoints.FromValues(900, 0)).Bars(bars => bars.Mode = ChartBarMode.Stacked);
        foreach (var series in chart.Series) series.NormalizedTo = 100;
        await using var session = await OpenPageAsync(chart.ToInteractiveHtmlPage(options => {
            options.Localization.Language = language; // Intl rejects the underscore.
            options.Interaction.Enable(ChartInteractionFeatures.Sonification);
        }));
        await PressListenAsync(session.Page);
        await session.Page.WaitForFunctionAsync("() => tones().length >= 2");
        var tones = await TonesAsync(session.Page);
        Assert.True(tones[0] < tones[1]);
        await session.Page.EvaluateAsync("() => moveClock(0)");
        await session.Page.WaitForFunctionAsync("() => document.querySelector('[data-cfx-live]').textContent");
        Assert.Equal("A, points: 2, from Mon to Tue, lowest 10% (100) at Mon, highest 100% (2) at Tue.", await LiveAsync(session.Page));
    }

    [BrowserFact]
    public async Task HiddenPagesUpdatesDisposalAndInterruptionsEndThePlayback() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two(), HtmlChartRuntime.Full));
        var page = session.Page;
        async Task StartAsync() { await PressListenAsync(page); await PlayingAsync(page, true); await page.WaitForFunctionAsync("() => audioContexts[0].state === 'running'"); }
        async Task EndedAsync() => await page.WaitForFunctionAsync("() => audioContexts[0].voices.at(-1).gains[1].at(-1)?.value === 0");

        await StartAsync();
        await page.EvaluateAsync("""
            () => { Object.defineProperty(document, 'hidden', { value: true, configurable: true });
              document.dispatchEvent(new Event('visibilitychange')); delete document.hidden; }
            """);
        await EndedAsync(); await PlayingAsync(page, false);
        await StartAsync();
        await page.EvaluateAsync("() => { audioContexts[0].state = 'interrupted'; audioContexts[0].dispatchEvent(new Event('statechange')); }");
        await EndedAsync(); await PlayingAsync(page, false);
        await StartAsync();
        await page.Locator(".cfx-interactive-chart").EvaluateAsync("(root, html) => ChartForgeXCharts.get(root).update(html)",
            Two().ToInteractiveHtmlFragmentWithoutAssets(options => options.Interaction.Enable(ChartInteractionFeatures.Sonification)));
        await EndedAsync(); await PlayingAsync(page, false);
        Assert.Equal(1, await page.Locator("[data-cfx-sonify-series]").CountAsync());
        await StartAsync();
        await page.Locator(".cfx-interactive-chart").EvaluateAsync("root => ChartForgeXCharts.get(root).dispose()");
        await EndedAsync();
        Assert.Equal(0, await page.Locator("[data-cfx-sonify-series]").CountAsync());
        Assert.True(await page.Locator(Listen).IsHiddenAsync());
    }

    [BrowserFact]
    public async Task AnotherChartTakesOverAndUnsupportedChartsOfferNothing() {
        if (!Enabled) return;
        var pie = Chart.Create().Size(420, 280).XLabels("Open", "Closed").AddPie("Tickets", ChartPoints.FromValues(3, 7));
        await using var session = await OpenPageAsync(new[] { Two(), Two(), pie }.ToInteractiveHtmlDashboardPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Sonification)), 1200);
        var page = session.Page;
        var buttons = page.Locator(Listen);
        Assert.Equal(2, await buttons.CountAsync());
        await buttons.Nth(0).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => plays() === 1");
        await buttons.Nth(1).FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("() => plays() === 2");
        Assert.Equal(new[] { "Listen to chart", "Stop listening" }, await buttons.EvaluateAllAsync<string[]>("nodes => nodes.map(node => node.getAttribute('aria-label'))"));
        Assert.Equal(1, await page.EvaluateAsync<int>("() => audioContexts.length"));
    }

    [BrowserFact]
    public async Task ReducedMotionMovesTheGuideInFewSteps() {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()), motion: ReducedMotion.Reduce);
        var page = session.Page;
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 1");
        // Twenty points pass in twenty frames; the clock of the page decides how many of them the guide may show.
        var steps = await page.EvaluateAsync<double[]>("""
            async () => {
              const seen = new Set(), began = performance.now(), frame = () => new Promise(resolve => requestAnimationFrame(resolve));
              const times = audioContexts[0].voices[0].pan.map(item => item.at);
              for (let index = 0; index < 20; index++) {
                audioContexts[0].currentTime = times[index % times.length] + .001; await frame(); await frame();
                const node = document.querySelector('.cfx-hovered[data-cfx-point]'); if (node) seen.add(node);
              }
              return [seen.size, (performance.now() - began) / 500 + 1];
            }
            """);
        Assert.InRange(steps[0], 1, Math.Ceiling(steps[1]));
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HorizontalAndReversedChartsReadTheirOwnAxes(bool reversed) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(640, 380).XLabels("North", "East", "South").AddHorizontalBar("Change", ChartPoints.FromValues(12, -7, 4));
        if (reversed) chart.XAxis(axis => axis.Reversed = true).YAxis(axis => axis.Reversed = true);
        await using var session = await OpenPageAsync(Page(chart));
        var page = session.Page;
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => tones().length === 3");
        var tones = await TonesAsync(page);
        Assert.True(tones[0] > tones[2] && tones[2] > tones[1]);
        Assert.True(await page.EvaluateAsync<bool>("() => audioContexts[0].voices[0].pan.every(item => item.value === 0)"));
        await page.EvaluateAsync("() => moveClock(0)");
        await page.WaitForFunctionAsync("() => document.querySelector('[data-cfx-live]').textContent");
        Assert.Equal("Change, points: 3, from North to South, lowest -7 at East, highest 12 at North.", await LiveAsync(page));
    }

    [BrowserTheory]
    [InlineData(ColorScheme.Light)]
    [InlineData(ColorScheme.Dark)]
    public async Task ControlsFitAPhoneAndStayVisibleInForcedColors(ColorScheme scheme) {
        if (!Enabled) return;
        await using var session = await OpenPageAsync(Page(Two()), 375);
        var page = session.Page;
        await page.EmulateMediaAsync(new() { ColorScheme = scheme, ForcedColors = ForcedColors.Active });
        await PressListenAsync(page);
        await PlayingAsync(page, true);
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));
        Assert.True(await page.EvaluateAsync<bool>("""
            () => [...document.querySelectorAll('[data-cfx-sonify], [data-cfx-sonify-series]')].every(node => {
              const box = node.getBoundingClientRect(), style = getComputedStyle(node), behind = getComputedStyle(node.parentElement).backgroundColor;
              return box.width >= 24 && box.height >= 24 && box.left >= 0 && box.right <= innerWidth && style.color !== behind;
            })
            """));
        if (Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is { Length: > 0 } capture)
            await page.ScreenshotAsync(new() { Path = Path.Combine(capture, "listen-forced-" + scheme.ToString().ToLowerInvariant() + ".png") });
    }

    [BrowserFact]
    public async Task AHostReplyThatReplacesTheDrawingEndsThePlaybackAndKeepsThePickedSeries() {
        if (!Enabled) return;
        static HtmlChartSection Section(ChartCartesianViewport? window) => new HtmlInteractiveChartRenderer().PrepareSection(
            Chart.Create().Size(640, 380).AddLine("Warsaw", ChartPoints.FromValues(10, 40, 20, 30, 15, 35, 25, 5)).AddLine("Berlin", ChartPoints.FromValues(5, 15, 25, 35, 30, 20, 10, 0)),
            window, options => {
                options.IdScope = "listen-host"; options.Interaction.ChartId = "listen-host";
                options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Sonification);
            });
        await using var session = await OpenPageAsync("<!doctype html><html><head><style>" + HtmlInteractiveChartRenderer.StyleSheet + "</style></head><body>" + Section(null).Html
            + "<script>" + HtmlInteractiveChartRenderer.FeatureScript + "</script><script>" + HtmlInteractiveChartRenderer.Script + "</script></body></html>");
        var page = session.Page;
        await page.EvaluateAsync("""
            html => {
              window.chart = ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')); window.failures = []; window.changed = 0;
              chart.root.addEventListener('cfxviewportchange', () => changed++);
              chart.root.addEventListener('cfxviewporterror', event => failures.push(event.detail.message));
              chart.connectNative(() => new Promise(resolve => { window.reply = () => resolve({ html, basis: 'window' }); }), { basis: 'full', axes: ['x'] });
            }
            """, Section(new ChartCartesianViewport(new ChartAxisWindow(2, 6))).Html);
        await page.Locator(".cfx-interactive-chart").HoverAsync();
        await page.Locator("[data-cfx-sonify-series]").SelectOptionAsync(new SelectOptionValue { Label = "Berlin" });
        // A focused mark is the case where a stopped guide returns to the reader's own position.
        await page.Locator(".cfx-stage [data-cfx-role=point][tabindex=\"0\"]").First.FocusAsync();
        await page.Keyboard.PressAsync("s");
        await page.WaitForFunctionAsync("() => tones().length === 8");
        await page.EvaluateAsync("() => moveClock(.3)");
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-hovered[data-cfx-series=\"1\"][data-cfx-point=\"1\"]')");
        await page.EvaluateAsync("() => chart.setXWindow(2, 6)");
        await page.WaitForFunctionAsync("() => window.reply");
        await PlayingAsync(page, true);

        await page.EvaluateAsync("() => reply()");
        await page.WaitForFunctionAsync("() => changed || failures.length");
        Assert.Empty(await page.EvaluateAsync<string[]>("() => failures"));
        await PlayingAsync(page, false);
        Assert.True(await page.EvaluateAsync<bool>("() => audioContexts[0].voices[0].gains[1].at(-1).value === 0 && audioContexts[0].voices[0].stop <= audioContexts[0].currentTime + .1"));
        Assert.Equal(0, await page.Locator(".cfx-hovered[data-cfx-series=\"1\"]").CountAsync());
        Assert.Equal(1, await page.Locator(Listen).CountAsync());
        Assert.Equal(1, await page.Locator("[data-cfx-sonify-series]").CountAsync());
        Assert.Equal("", await page.EvaluateAsync<string>("() => document.querySelector('.cfx-toolbar').style.opacity"));
        await PressListenAsync(page);
        await page.WaitForFunctionAsync("() => plays() === 2");
        Assert.Equal(5, (await TonesAsync(page)).Length);
    }
}
