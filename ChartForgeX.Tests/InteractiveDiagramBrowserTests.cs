using System.Text.Json;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Flow and sequence live pages: keyboard traversal, hover highlight, the readout and Escape over the gallery models.</summary>
[Trait("BrowserSuite", "Compatibility")]
public sealed class InteractiveDiagramBrowserTests {
    [BrowserTheory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public async Task FlowStepsAndConnectorsAreExploredByKeyboardAndPointer(ThemeMode mode) {
        if (!Enabled) return;
        var html = FlowRecipe.Create("expanded").ToInteractiveHtml(Context(mode, "Assessment workflow", "Typed lanes, decisions and branched routes", 900, 600));
        await using var session = await OpenDiagramAsync(html);
        var page = session.Page; var root = page.Locator(".cfx-diagram");

        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("received", await Focused(page));
        Assert.Equal(new[] { "decision", "received-decision-1" }, await Marked(root, "related"));
        Assert.True(await Opacity(root, "manual") < .5, "Steps outside the focused step's connections recede.");
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("received-decision-1", await Focused(page));
        Assert.Contains("Evaluate · Request received → Automatic checks pass?", await Readout(root));
        await page.Keyboard.PressAsync("End");
        Assert.Equal("complete", await Focused(page));
        Assert.Contains("From Automatic checks pass? (Passed), Review observations (Accepted)", await Readout(root));
        await page.Keyboard.PressAsync("Escape");
        Assert.Null(await root.GetAttributeAsync("data-cfx-diagram-active"));
        Assert.True(await page.Locator(".cfx-diagram-tooltip").IsHiddenAsync());

        await Hover(page, "manual");
        Assert.Equal("manual", await root.GetAttributeAsync("data-cfx-diagram-active"));
        await AssertTooltip(page, mode, "Review observations", "To Assessment complete (Accepted)");
        await CaptureAsync(page, "flow-" + mode.ToString().ToLowerInvariant());
        AssertNoErrors(session);
    }

    [BrowserTheory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public async Task SequenceMessagesHighlightTheirParticipantsAndPlayInOrder(ThemeMode mode) {
        if (!Enabled) return;
        var html = SequenceRecipe.Create("expanded").ToInteractiveHtml(Context(mode, "Request processing sequence", "Participant notation, self calls, fragments and activation", 960, 760));
        await using var session = await OpenDiagramAsync(html);
        var page = session.Page; var root = page.Locator(".cfx-diagram");
        var progress = root.Locator("[data-cfx-diagram-progress]");
        Assert.Equal("5 steps", await progress.TextContentAsync());

        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("client", await Focused(page));
        Assert.Contains("Client · 1 sent · 1 received", await Readout(root));
        for (var index = 0; index < 4; index++) await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("message-1", await Focused(page));
        Assert.Contains("Submit request · Message 1 of 5 · Client → Service", await Readout(root));
        Assert.Equal(new[] { "client", "service" }, await Marked(root, "related"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Null(await root.GetAttributeAsync("data-cfx-diagram-active"));

        var next = root.Locator("[data-cfx-diagram-step=\"next\"]");
        await next.ClickAsync(); await next.ClickAsync();
        Assert.Equal("Step 2 / 5", await progress.TextContentAsync());
        Assert.Equal("message-2", await root.GetAttributeAsync("data-cfx-diagram-active"));
        await root.Locator("[data-cfx-diagram-step=\"previous\"]").ClickAsync();
        Assert.Equal("message-1", await root.GetAttributeAsync("data-cfx-diagram-active"));
        var play = root.Locator("[data-cfx-diagram-step=\"play\"]");
        // Playback runs on the page's clock and can end before a slow reader looks, so the page keeps what it showed.
        await root.EvaluateAsync("""
            root => {
              const play = root.querySelector('[data-cfx-diagram-step="play"]'), progress = root.querySelector('[data-cfx-diagram-progress]');
              const shown = () => [root.getAttribute('data-cfx-diagram-active'), progress.textContent, play.getAttribute('aria-pressed')].join(' | ');
              window.playbackStates = [shown()];
              new MutationObserver(() => { const state = shown(); if (state !== playbackStates[playbackStates.length - 1]) playbackStates.push(state); })
                .observe(root, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['aria-pressed', 'data-cfx-diagram-active'] });
            }
            """);
        await play.ClickAsync();
        await Assertions.Expect(progress).ToHaveTextAsync("Step 5 / 5", new() { Timeout = 8000 });
        await Assertions.Expect(play).ToHaveAttributeAsync("aria-pressed", "false");
        Assert.Equal(new[] { "message-1 | Step 1 / 5 | false", "message-2 | Step 2 / 5 | true", "message-3 | Step 3 / 5 | true",
            "message-4 | Step 4 / 5 | true", "message-5 | Step 5 / 5 | false" }, await page.EvaluateAsync<string[]>("() => playbackStates"));
        Assert.Equal("message-5", await root.GetAttributeAsync("data-cfx-diagram-active"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("5 steps", await progress.TextContentAsync());

        await Hover(page, "message-3");
        Assert.Equal(new[] { "service", "store" }, await Marked(root, "related"));
        Assert.True(await Opacity(root, "queue") < .5, "Participants outside the hovered message recede.");
        await AssertTooltip(page, mode, "Persist result", "Service → Store");
        await CaptureAsync(page, "sequence-" + mode.ToString().ToLowerInvariant());
        AssertNoErrors(session);
    }

    [BrowserFact]
    public async Task AnAutoSequenceFollowsTheViewerAndTheHostPage() {
        if (!Enabled) return;
        await using var session = await OpenDiagramAsync(Reset(numbered: true).ToInteractiveHtml());
        var page = session.Page; var svg = page.Locator(".cfx-diagram svg");
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light, ReducedMotion = ReducedMotion.Reduce });
        Assert.Equal(new[] { "rgb(37, 87, 214)", "rgb(22, 24, 28)" }, await Paint(svg));
        await page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark, ReducedMotion = ReducedMotion.Reduce });
        var dark = VisualTheme.Graphite().Resolve(ThemeMode.Dark);
        Assert.Equal(new[] { Rgb(dark.Accent), Rgb(dark.Foreground) }, await Paint(svg));
        await CaptureAsync(page, "sequence-auto-dark");
        await page.EvaluateAsync("() => { const root = document.documentElement.style; root.setProperty('--hfx-color-accent-base', 'rgb(1, 130, 90)'); root.setProperty('--hfx-color-text-primary', 'rgb(200, 210, 220)'); }");
        Assert.Equal(new[] { "rgb(1, 130, 90)", "rgb(200, 210, 220)" }, await Paint(svg));
        AssertNoErrors(session);
    }

    [BrowserFact]
    public async Task TheKeyboardReachesANoteBesideTheLastParticipant() {
        if (!Enabled) return;
        var sequence = new SequenceArtifact("note").Participant("api", "API").Participant("mail", "Mail")
            .Note(SequenceArtifactNotePlacement.RightOf, new[] { "mail" }, "Messages wait here until the mailbox accepts them again");
        sequence.Title = "Mail delivery";
        await using var session = await OpenDiagramAsync(sequence.ToInteractiveHtml());
        var page = session.Page; var root = page.Locator(".cfx-diagram");
        await page.SetViewportSizeAsync(240, 700);
        var right = root.Locator("[data-cfx-diagram-side=\"right\"]");
        await page.Keyboard.PressAsync("Tab");
        await page.Keyboard.PressAsync("End");
        Assert.Equal("mail", await Focused(page));
        await Assertions.Expect(right).ToBeVisibleAsync();
        for (var index = 0; index < 4; index++) await page.Keyboard.PressAsync("ArrowRight");
        await Assertions.Expect(right).ToBeHiddenAsync();
        Assert.Equal("mail", await Focused(page));
        await root.Locator("[data-cfx-diagram-stage]").EvaluateAsync("stage => stage.scrollLeft = 0");
        Assert.False(await Inside(root, "mail"));
        await page.Keyboard.PressAsync("End");
        Assert.True(await Inside(root, "mail"), "End brings the last participant back into view.");
        for (var index = 0; index < 4; index++) await page.Keyboard.PressAsync("ArrowLeft");
        await Assertions.Expect(root.Locator("[data-cfx-diagram-side=\"left\"]")).ToBeHiddenAsync();
        Assert.Equal("api", await Focused(page));
    }

    [BrowserFact]
    public async Task ANarrowSequenceStaysReadableAndScrollsToTheItemsReachedByKeyboard() {
        if (!Enabled) return;
        await using var session = await OpenDiagramAsync(Reset(numbered: true).ToInteractiveHtml());
        var page = session.Page; var root = page.Locator(".cfx-diagram");
        await page.SetViewportSizeAsync(390, 844);
        var left = root.Locator("[data-cfx-diagram-side=\"left\"]"); var right = root.Locator("[data-cfx-diagram-side=\"right\"]");
        await Assertions.Expect(right).ToBeVisibleAsync();
        await Assertions.Expect(left).ToBeHiddenAsync();
        var scale = await root.EvaluateAsync<double>("root => { const svg = root.querySelector('svg'); return svg.getBoundingClientRect().width / svg.viewBox.baseVal.width; }");
        Assert.True(scale > .85, "Text keeps its size; the scale was " + scale + ".");

        await page.Keyboard.PressAsync("Tab");
        for (var index = 0; index < 2; index++) await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("mail", await Focused(page));
        await Assertions.Expect(left).ToBeVisibleAsync();
        Assert.True(await Inside(root, "mail"), "The focused participant is scrolled into view.");
        // The tooltip fits the visible part: it is not squeezed to one word a line and adds no vertical scrolling.
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        var tooltip = await root.Locator(".cfx-diagram-tooltip").BoundingBoxAsync(); var stage = await root.Locator("[data-cfx-diagram-stage]").BoundingBoxAsync();
        Assert.NotNull(tooltip); Assert.NotNull(stage);
        Assert.True(tooltip!.X >= stage!.X && tooltip.X + tooltip.Width <= stage.X + stage.Width && tooltip.Y >= stage.Y && tooltip.Y + tooltip.Height <= stage.Y + stage.Height,
            $"tooltip {tooltip.X},{tooltip.Y} {tooltip.Width}x{tooltip.Height}; stage {stage.X},{stage.Y} {stage.Width}x{stage.Height}");
        Assert.True(tooltip.Width > tooltip.Height, "The tooltip measures " + tooltip.Width + " by " + tooltip.Height + ".");
        Assert.True(await root.Locator("[data-cfx-diagram-stage]").EvaluateAsync<bool>("stage => stage.offsetWidth === stage.clientWidth"));
        await page.Keyboard.PressAsync("Home");
        await Assertions.Expect(left).ToBeHiddenAsync();
        Assert.True(await Inside(root, "user"));
        await page.Keyboard.PressAsync("Escape");

        // Playback brings its steps into view, and no control leaves the card.
        var next = root.Locator("[data-cfx-diagram-step=\"next\"]");
        await next.ClickAsync(); await next.ClickAsync();
        Assert.Equal("message-2", await root.GetAttributeAsync("data-cfx-diagram-active"));
        await Assertions.Expect(left).ToBeVisibleAsync();
        Assert.Empty(await root.EvaluateAsync<string[]>("""
            root => { const card = root.getBoundingClientRect();
              return [...root.querySelectorAll('button, .cfx-diagram-progress, .cfx-diagram-readout, .cfx-diagram-title')]
                .filter(node => { const box = node.getBoundingClientRect(); return box.left < card.left || box.right > card.right || node.scrollWidth > node.clientWidth + 1 && getComputedStyle(node).display !== 'inline'; })
                .map(node => node.className || node.textContent); }
            """));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"));

        await page.SetViewportSizeAsync(1280, 844);
        await Assertions.Expect(left).ToBeHiddenAsync();
        await Assertions.Expect(right).ToBeHiddenAsync();
        AssertNoErrors(session);
    }

    private static SequenceArtifact Reset(bool numbered = false) {
        var sequence = new SequenceArtifact("reset").Participant("user", "User").Participant("portal", "Portal").Participant("mail", "Mail")
            .Message("user", "portal", "Forgot password").Message("portal", "mail", "Send link").Message("mail", "user", "Reset link");
        sequence.Title = "Password reset";
        if (numbered) sequence.Layout = new SequenceLayoutPolicy().WithNumberPresentation(SequenceNumberPresentation.Badge);
        return sequence;
    }

    private static string Rgb(ChartColor color) => $"rgb({color.R}, {color.G}, {color.B})";
    private static Task<string[]> Paint(ILocator svg) => svg.EvaluateAsync<string[]>(
        "svg => [getComputedStyle(svg.querySelector('[data-cfx-role=\"sequence-message\"] path[data-cfx-role$=\"-line\"]:not([data-cfx-diagram-hit])')).stroke, getComputedStyle(svg.querySelector('[data-cfx-role=\"sequence-participant\"] [data-cfx-ink-line], [data-cfx-role=\"sequence-participant\"] text')).fill]");
    private static Task<bool> Inside(ILocator root, string id) => root.EvaluateAsync<bool>("""
        (root, id) => { const stage = root.querySelector('[data-cfx-diagram-stage]').getBoundingClientRect(), box = root.querySelector(`[data-cfx-diagram-item="${id}"]`).getBoundingClientRect();
          return box.left >= stage.left - 1 && box.right <= stage.right + 1; }
        """, id);

    private static VisualRenderContext Context(ThemeMode mode, string title, string subtitle, int width, int height) =>
        new(new VisualLayoutOptions(new VisualSize(width, height), fitHeightToContent: true), VisualTheme.Graphite(), mode,
            new VisualFrame(title, subtitle, showLegend: false));

    private static async Task<HtmlTinkerX.HtmlBrowserSession> OpenDiagramAsync(string html) {
        var session = await OpenAsync(html, 1280, 900);
        // Reduced motion removes the highlight fade so computed opacity is final when it is read.
        await session.Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await session.Page.WaitForSelectorAsync(".cfx-diagram[data-cfx-runtime-bound=\"true\"]");
        var facts = await session.Page.EvaluateAsync<JsonElement>("""
            () => ({ svgRole: document.querySelector('.cfx-diagram svg').getAttribute('role'),
              unnamed: [...document.querySelectorAll('.cfx-diagram [role="button"][data-cfx-diagram-item]')].filter(node => !node.getAttribute('aria-label')).length,
              readout: !document.querySelector('[data-cfx-diagram-readout]').hidden,
              heading: document.querySelector('.cfx-diagram-title')?.textContent ?? null,
              nativeHeading: !!document.querySelector('.cfx-diagram svg [data-cfx-role="frame-heading"]') })
            """);
        Assert.Equal("group", facts.GetProperty("svgRole").GetString());
        Assert.Equal(0, facts.GetProperty("unnamed").GetInt32());
        Assert.True(facts.GetProperty("readout").GetBoolean());
        // The card carries the frame title once, as HTML; the drawing does not repeat it.
        Assert.False(string.IsNullOrEmpty(facts.GetProperty("heading").GetString()));
        Assert.False(facts.GetProperty("nativeHeading").GetBoolean());
        return session;
    }

    private static Task<string> Focused(IPage page) => page.EvaluateAsync<string>("() => document.activeElement?.getAttribute('data-cfx-diagram-item') ?? null");
    private static Task<string> Readout(ILocator root) => root.Locator("[data-cfx-diagram-readout]").InnerTextAsync();
    private static Task<string[]> Marked(ILocator root, string state) => root.EvaluateAsync<string[]>(
        "(root, state) => [...new Set([...root.querySelectorAll(`[data-cfx-diagram-state=\"${state}\"]`)].map(node => node.getAttribute('data-cfx-diagram-item')))].sort()", state);
    private static Task<double> Opacity(ILocator root, string id) => root.EvaluateAsync<double>(
        "(root, id) => Number(getComputedStyle(root.querySelector(`[data-cfx-diagram-item=\"${id}\"]`)).opacity)", id);

    private static async Task Hover(IPage page, string id) {
        // Lines are hovered on their pointer band; shapes at their centre.
        var item = page.Locator($".cfx-diagram [data-cfx-source-id=\"{id}\"][data-cfx-diagram-item]").First;
        var band = item.Locator("[data-cfx-diagram-hit]");
        var box = await (await band.CountAsync() > 0 ? band.First : item).BoundingBoxAsync();
        Assert.NotNull(box);
        await page.Mouse.MoveAsync(box!.X + box.Width / 2, box.Y + box.Height / 2);
    }

    // The tooltip carries the target's own text, stays inside the stage and uses the page's light or dark chrome.
    private static async Task AssertTooltip(IPage page, ThemeMode mode, params string[] text) {
        var tooltip = page.Locator(".cfx-diagram-tooltip");
        await Assertions.Expect(tooltip).ToBeVisibleAsync();
        foreach (var value in text) await Assertions.Expect(tooltip).ToContainTextAsync(value);
        var facts = await tooltip.EvaluateAsync<JsonElement>("""
            tip => { const box = tip.getBoundingClientRect(), stage = tip.parentElement.getBoundingClientRect();
              const [r, g, b] = getComputedStyle(tip).backgroundColor.match(/\d+(\.\d+)?/g).map(Number);
              return { inside: box.left >= stage.left && box.right <= stage.right, luminance: (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255 }; }
            """);
        Assert.True(facts.GetProperty("inside").GetBoolean(), facts.GetRawText());
        var luminance = facts.GetProperty("luminance").GetDouble();
        Assert.True(mode == ThemeMode.Dark ? luminance < .5 : luminance > .5, facts.GetRawText());
    }

    private static void AssertNoErrors(HtmlTinkerX.HtmlBrowserSession session) =>
        Assert.Empty(session.ConsoleLog.Where(entry => entry.Type == HtmlTinkerX.HtmlConsoleMessageType.Error).Select(entry => entry.Text));

    private static async Task CaptureAsync(IPage page, string name) {
        var folder = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(folder)) return;
        Directory.CreateDirectory(folder);
        foreach (var width in new[] { 1280, 375 }) {
            await page.SetViewportSizeAsync(width, 900);
            await page.EvaluateAsync("() => { dispatchEvent(new Event('resize')); return new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))); }");
            Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"), name + " scrolls sideways at " + width + "px.");
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, "diagram-" + name + "-" + width + ".png"), FullPage = true });
        }
    }
}
