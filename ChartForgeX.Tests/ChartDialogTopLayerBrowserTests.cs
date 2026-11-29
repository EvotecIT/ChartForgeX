using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Chart-owned floating UI stays usable when the chart sits in a modal dialog (the top layer).</summary>
public sealed class ChartDialogTopLayerBrowserTests {
    // A scrolled, transformed drawer: fixed coordinates only line up when the menu escapes the dialog's containing block.
    private const string DialogStyle = "<style>#drawer{transform:translateX(40px);width:760px;max-width:none;max-height:560px;overflow:auto;padding:24px}"
        + "#drawer .spacer{height:320px}</style>";

    private static string InDialog(string page) {
        var opened = Regex.Replace(page, "<body([^>]*)>", "<body$1>" + DialogStyle + "<dialog id=\"drawer\" open><div class=\"spacer\"></div>", RegexOptions.None, TimeSpan.FromSeconds(1));
        return opened.Replace("</body>", "</dialog></body>", StringComparison.Ordinal);
    }

    [BrowserTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContextMenuOpensAboveModalDialogAndKeepsKeyboardInsideIt(bool popover) {
        if (!Enabled) return;
        var html = InDialog(SeverityBars(false).ToInteractiveHtmlPage(options => {
            options.IncludeContextMenu = true; options.Interaction.Features |= ChartInteractionFeatures.Export; options.Tooltip.PinOnSelect = false;
        }));
        await using var session = await OpenAsync(html, 900, 720);
        var page = session.Page;
        var errors = new List<string>(); page.PageError += (_, error) => errors.Add(error);
        await page.EvaluateAsync("""
            popover => { if (!popover) delete HTMLElement.prototype.showPopover;
                const dialog = document.getElementById('drawer');
                if (!popover) dialog.style.transform = 'translateX(40px) scale(.9)';
                dialog.close(); dialog.showModal();
                dialog.addEventListener('contextmenu', event => window.chartMenuPointer = [event.clientX, event.clientY], true);
                dialog.querySelector('.cfx-interactive-chart').scrollIntoView({ block: 'end' }); }
            """, popover);
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('drawer').scrollTop > 0"));

        var stage = page.Locator(".cfx-stage");
        await stage.ClickAsync(new LocatorClickOptions { Button = MouseButton.Right, Position = new Position { X = 60, Y = 40 } });
        var menu = page.Locator(".cfx-chart-context-menu");
        Assert.True(await menu.IsVisibleAsync());
        Assert.True(await menu.EvaluateAsync<bool>("node => node.parentElement === document.getElementById('drawer')"));
        Assert.Equal(popover, await menu.EvaluateAsync<bool>("node => node.matches('[popover]:popover-open')"));
        var box = await menu.BoundingBoxAsync(); Assert.NotNull(box);
        var pointer = await page.EvaluateAsync<float[]>("() => window.chartMenuPointer");
        Assert.InRange(box!.X, pointer[0] - 1, pointer[0] + 1);
        Assert.InRange(box.Y, pointer[1] - 1, pointer[1] + 1);
        // Hit testing reaches the menu, not the dialog or the inert page under it.
        Assert.True(await menu.EvaluateAsync<bool>("""
            node => { const item = node.querySelector('[data-cfx-context-action=svg]'), r = item.getBoundingClientRect();
                return document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2) === item; }
            """));
        var download = await page.RunAndWaitForDownloadAsync(() => menu.Locator("[data-cfx-context-action=svg]").ClickAsync());
        var path = await download.PathAsync(); Assert.NotNull(path);
        Assert.Contains(XDocument.Load(path!).Descendants(), node => (string?)node.Attribute("data-cfx-role") == "bar");
        Assert.Equal(0, await menu.CountAsync());
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('drawer').open"));

        await FocusWithKeyboardAsync(page, page.Locator(Point(0, 0)));
        var focus = await page.EvaluateAsync<string>("() => document.activeElement.dataset.cfxTargetId");
        await page.Keyboard.PressAsync("Shift+F10");
        Assert.True(await menu.IsVisibleAsync());
        Assert.Equal("menuitem", await page.EvaluateAsync<string>("() => document.activeElement.getAttribute('role')"));
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.True(await menu.EvaluateAsync<bool>("node => node.contains(document.activeElement)"));
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal(0, await menu.CountAsync());
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('drawer').open"));
        Assert.Equal(focus, await page.EvaluateAsync<string>("() => document.activeElement.dataset.cfxTargetId"));
        if (!popover) {
            var edge = await stage.EvaluateAsync<float[]>("""
                async stage => {
                    const dialog = stage.closest('dialog');
                    dialog.style.maxHeight = '220px'; stage.scrollIntoView({ block: 'start', behavior: 'instant' });
                    // Let native scroll and resize events finish before opening the menu they would dismiss.
                    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
                    const chart = stage.getBoundingClientRect(), drawer = dialog.getBoundingClientRect();
                    const x = Math.min(chart.right, drawer.right) - 30, y = Math.max(chart.top, drawer.top) + 45;
                    if (!stage.contains(document.elementFromPoint(x, y))) throw new Error('The chart edge is outside the visible drawer');
                    return [x, y];
                }
                """);
            await page.Mouse.ClickAsync(edge[0], edge[1], new() { Button = MouseButton.Right });
            Assert.True(await menu.EvaluateAsync<bool>("""
                node => {
                    const menu = node.getBoundingClientRect(), drawer = node.parentElement.getBoundingClientRect();
                    if (menu.right > drawer.right || menu.bottom > drawer.bottom || node.scrollHeight <= node.clientHeight) return false;
                    node.scrollTop = node.scrollHeight;
                    const item = node.querySelector('[data-cfx-context-action=copy-json]'), box = item.getBoundingClientRect();
                    return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2) === item;
                }
                """));
        }
        Assert.Empty(errors); AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("close")]
    [InlineData("reopen")]
    [InlineData("reopen-outer")]
    [InlineData("repeat-open")]
    public async Task DeferredMenuOpensOnlyIfItsDialogsStayedOpen(string change) {
        if (!Enabled) return;
        const string assetsPath = "http://127.0.0.1/late-menu-assets/";
        var html = InDialog(SeverityBars(false).ToInteractiveHtmlPage(options => {
            options.ExternalAssets = new(assetsPath);
            options.IncludeContextMenu = true; options.Interaction.Features |= ChartInteractionFeatures.Export;
        }));
        var dataRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseData = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var assets = HtmlInteractiveAssetFiles.Charts().ToDictionary(file => file.FileName, StringComparer.Ordinal);
        await using var session = await OpenAsync("<!doctype html><html><body></body></html>");
        var page = session.Page;
        await page.RouteAsync(assetsPath + "**", async route => {
            var asset = assets[new Uri(route.Request.Url).Segments[^1]];
            if (asset.FileName.StartsWith("cfx-feature-data.", StringComparison.Ordinal)) {
                dataRequested.TrySetResult();
                await releaseData.Task;
            }
            await route.FulfillAsync(new() { ContentType = asset.ContentType, Body = asset.Content });
        });
        try {
            await page.SetContentAsync(html, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
            await page.EvaluateAsync("""
                change => {
                    const dialog = document.getElementById('drawer');
                    if (change === 'reopen-outer') {
                        const inner = document.createElement('dialog');
                        inner.id = 'inner-drawer'; inner.open = true;
                        inner.style.cssText = 'position:static;width:auto;max-width:none;margin:0;padding:0;border:0';
                        inner.append(...dialog.childNodes); dialog.append(inner);
                    }
                    dialog.removeAttribute('open'); dialog.showModal();
                    new MutationObserver(records => {
                        if (records.some(record => Array.from(record.addedNodes).some(node => node.matches?.('.cfx-chart-context-menu'))))
                            window.menuWasMounted = true;
                    }).observe(document.body, { childList: true, subtree: true });
                    if (change !== 'close') document.addEventListener('load', event => {
                        if (event.target.dataset?.cfxFeature !== 'data') return;
                        if (change === 'repeat-open') dialog.open = true;
                        else { dialog.close(); dialog.showModal(); }
                        window.dialogChangeApplied = true;
                    }, true);
                }
                """, change);
            await page.Locator(".cfx-stage").ClickAsync(new() { Button = MouseButton.Right });
            await dataRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (change == "close") await page.EvaluateAsync("() => document.getElementById('drawer').close()");
        } finally {
            releaseData.TrySetResult();
        }
        await page.WaitForFunctionAsync("() => window[Symbol.for('ChartForgeX.chartFeatures')]?.data");
        await page.EvaluateAsync("() => new Promise(requestAnimationFrame)");
        Assert.Equal(change != "close", await page.Locator("#drawer").EvaluateAsync<bool>("dialog => dialog.open"));
        Assert.Equal(change != "close", await page.EvaluateAsync<bool>("() => !!window.dialogChangeApplied"));
        if (change == "reopen-outer") Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('inner-drawer').open"));
        Assert.Equal(change == "repeat-open", await page.EvaluateAsync<bool>("() => !!window.menuWasMounted"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SlottedChartMenuCopiesWithTheModalSelectionAndClosesWithTheDialog() {
        if (!Enabled) return;
        var html = SeverityBars(false).ToInteractiveHtmlPage(options => {
            options.IncludeContextMenu = true; options.Interaction.Features |= ChartInteractionFeatures.Export;
        });
        await using var session = await OpenAsync(html, 900, 720);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
                const root = document.querySelector('.cfx-interactive-chart'), host = document.createElement('section');
                root.before(host);
                const dialog = document.createElement('dialog'), slot = document.createElement('slot');
                dialog.append(slot); host.attachShadow({ mode: 'open' }).append(dialog);
                root.slot = slot.name = 'chart'; host.append(root); dialog.showModal();
                Object.defineProperty(navigator, 'clipboard', { value: undefined });
                // Observe the native selection at the system clipboard boundary without changing the workstation clipboard.
                document.execCommand = command => {
                    const input = document.activeElement;
                    window.copiedChartData = input instanceof HTMLTextAreaElement && input.assignedSlot === slot &&
                        !input.hasAttribute('style') && getComputedStyle(input).position === 'fixed' &&
                        input.value.slice(input.selectionStart, input.selectionEnd);
                    return command === 'copy' && !!window.copiedChartData;
                };
            }
            """);
        var stage = page.Locator(".cfx-stage");
        var menu = page.GetByRole(AriaRole.Menu);
        await stage.ClickAsync(new() { Button = MouseButton.Right });
        await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Copy CSV" }).ClickAsync();
        Assert.Contains("Critical", await page.EvaluateAsync<string>("() => window.copiedChartData"));

        await stage.ClickAsync(new() { Button = MouseButton.Right });
        await menu.WaitForAsync();
        await page.Locator("dialog").EvaluateAsync("dialog => dialog.close()");
        await page.Locator(".cfx-chart-context-menu").WaitForAsync(new() { State = WaitForSelectorState.Detached });
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task EnhanceTooltipFollowsItsChartIntoModalDialogAndBack(bool popover, bool slotted) {
        if (!Enabled) return;
        var html = "<!doctype html><html><head><meta charset=\"utf-8\">" + DialogStyle + "</head><body>"
            + "<section id=\"outside\">" + EnhancedSvg("outside-chart") + "</section>"
            + "<dialog id=\"drawer\"><section id=\"inside\">" + EnhancedSvg("inside-chart") + "</section></dialog>"
            + HtmlEnhanceAssets.InlineMarkup() + "</body></html>";
        await using var session = await OpenAsync(html, 900, 720);
        var page = session.Page;
        var errors = new List<string>(); page.PageError += (_, error) => errors.Add(error);
        var tip = page.Locator("#cfx-e-tip");

        await page.Locator("#outside [data-cfx-mark]").First.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("node => node.parentElement === document.body && !node.hasAttribute('popover')"));

        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync("""
            ({popover, slotted}) => {
                if (!popover) delete HTMLElement.prototype.showPopover;
                const dialog = window.testDrawer = document.getElementById('drawer');
                if (slotted) {
                    const host = document.createElement('section'), inside = dialog.firstElementChild;
                    dialog.before(host); host.id = 'drawer-host';
                    const slot = document.createElement('slot');
                    slot.name = inside.slot = 'chart';
                    dialog.append(slot); host.attachShadow({mode:'open'}).append(dialog); host.append(inside);
                }
                dialog.showModal();
            }
            """, new { popover, slotted });
        var mark = page.Locator("#inside [data-cfx-mark]").First;
        await mark.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("(node, slotted) => (slotted ? node.assignedSlot?.parentElement : node.parentElement) === window.testDrawer", slotted));
        Assert.Equal(popover, await tip.EvaluateAsync<bool>("node => node.matches('[popover]:popover-open')"));
        Assert.Equal("fixed", await tip.EvaluateAsync<string>("node => getComputedStyle(node).position"));
        var markBox = await mark.BoundingBoxAsync(); Assert.NotNull(markBox);
        var tipBox = await tip.BoundingBoxAsync(); Assert.NotNull(tipBox);
        Assert.InRange(tipBox!.X - (markBox!.X + markBox.Width / 2), 13, 15);
        // The tip paints above the dialog: with hit testing enabled for the probe, the tip owns its own centre.
        Assert.True(await tip.EvaluateAsync<bool>("""
            node => { node.style.pointerEvents = 'auto'; const r = node.getBoundingClientRect();
                const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); node.style.pointerEvents = '';
                return node.contains(hit); }
            """));

        if (slotted) {
            await mark.PressAsync("Space");
            var status = page.Locator("#drawer-host > .cfx-e-live[slot='chart']");
            await Assertions.Expect(status).ToHaveTextAsync(new Regex(@".+ selected$"));
            Assert.True(await status.EvaluateAsync<bool>("node => node.assignedSlot?.parentElement === window.testDrawer && getComputedStyle(node).clipPath !== 'none'"));
        }
        if (popover && !slotted) {
            await page.EvaluateAsync("""
                () => {
                    const dialog = window.testDrawer;
                    const closed = new Promise(resolve => dialog.addEventListener('close', resolve, { once: true }));
                    dialog.close(); dialog.showModal();
                    CfxShared.tip.show({head:'Reopened drawer'}, 250, 200, null, dialog.querySelector('svg'));
                    return closed;
                }
                """);
            Assert.True(await tip.IsVisibleAsync());
            Assert.Contains("Reopened drawer", await tip.InnerTextAsync());
        }
        await page.EvaluateAsync("() => window.testDrawer.close()");
        await Assertions.Expect(tip).ToHaveAttributeAsync("hidden", "");
        await page.Locator("#outside [data-cfx-mark]").First.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("node => node.parentElement === document.body && !node.hasAttribute('popover')"));
        Assert.Empty(errors); AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EnhanceKeyboardSelectionAnnouncesThroughTheModalAccessibilityTree() {
        if (!Enabled) return;
        var html = "<!doctype html><html><body><dialog id=\"drawer\">" + EnhancedSvg("inside-chart")
            + "</dialog>" + HtmlEnhanceAssets.InlineMarkup() + "</body></html>";
        await using var session = await OpenAsync(html, 900, 720);
        var page = session.Page;
        await page.EvaluateAsync("() => document.getElementById('drawer').showModal()");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var mark = dialog.Locator("[data-cfx-mark][tabindex='0']").First;
        await mark.PressAsync("Space");

        var status = dialog.GetByRole(AriaRole.Status);
        Assert.Equal(1, await status.CountAsync());
        await Assertions.Expect(status).ToHaveAttributeAsync("aria-live", "polite");
        await Assertions.Expect(status).ToHaveTextAsync(new Regex(@".+ selected$"));
        Assert.Contains("selected", await status.AriaSnapshotAsync());
        AssertNoConsoleErrors(session);
    }

    private static string EnhancedSvg(string id) => Chart.Create()
        .AddBar("Updates", new[] { new ChartPoint(1, 3), new ChartPoint(2, 2), new ChartPoint(3, 4) })
        .Prepare(new VisualRenderContext(new VisualLayoutOptions(new VisualSize(520, 260), 8)))
        .ToSvg(new VisualSvgOptions(id).WithEnhanceHooks());
}
