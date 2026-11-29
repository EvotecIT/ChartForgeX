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
                const dialog = document.getElementById('drawer'); dialog.close(); dialog.showModal();
                dialog.querySelector('.cfx-interactive-chart').scrollIntoView({ block: 'end' }); }
            """, popover);
        Assert.True(await page.EvaluateAsync<bool>("() => document.getElementById('drawer').scrollTop > 0"));

        var stage = page.Locator(".cfx-stage");
        var stageBounds = await stage.BoundingBoxAsync(); Assert.NotNull(stageBounds);
        await stage.ClickAsync(new LocatorClickOptions { Button = MouseButton.Right, Position = new Position { X = 60, Y = 40 } });
        var menu = page.Locator(".cfx-chart-context-menu");
        Assert.True(await menu.IsVisibleAsync());
        Assert.True(await menu.EvaluateAsync<bool>("node => node.parentElement === document.getElementById('drawer')"));
        Assert.Equal(popover, await menu.EvaluateAsync<bool>("node => node.matches('[popover]:popover-open')"));
        var box = await menu.BoundingBoxAsync(); Assert.NotNull(box);
        Assert.InRange(box!.X, stageBounds!.X + 59, stageBounds.X + 61);
        Assert.InRange(box.Y, stageBounds.Y + 39, stageBounds.Y + 41);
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
        Assert.Empty(errors); AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task EnhanceTooltipFollowsItsChartIntoModalDialogAndBack() {
        if (!Enabled) return;
        static string Svg(string id) => Chart.Create().AddBar("Updates", new[] { new ChartPoint(1, 3), new ChartPoint(2, 2), new ChartPoint(3, 4) })
            .Prepare(new VisualRenderContext(new VisualLayoutOptions(new VisualSize(520, 260), 8))).ToSvg(new VisualSvgOptions(id).WithEnhanceHooks());
        var html = "<!doctype html><html><head><meta charset=\"utf-8\">" + DialogStyle + "</head><body>"
            + "<section id=\"outside\">" + Svg("outside-chart") + "</section>"
            + "<dialog id=\"drawer\"><section id=\"inside\">" + Svg("inside-chart") + "</section></dialog>"
            + HtmlEnhanceAssets.InlineMarkup() + "</body></html>";
        await using var session = await OpenAsync(html, 900, 720);
        var page = session.Page;
        var errors = new List<string>(); page.PageError += (_, error) => errors.Add(error);
        var tip = page.Locator("#cfx-e-tip");

        await page.Locator("#outside [data-cfx-mark]").First.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("node => node.parentElement === document.body && !node.hasAttribute('popover')"));

        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync("() => document.getElementById('drawer').showModal()");
        await page.Locator("#inside [data-cfx-mark]").First.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("node => node.parentElement === document.getElementById('drawer') && node.matches(':popover-open')"));
        // The tip paints above the dialog: with hit testing enabled for the probe, the tip owns its own centre.
        Assert.True(await tip.EvaluateAsync<bool>("""
            node => { node.style.pointerEvents = 'auto'; const r = node.getBoundingClientRect();
                const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); node.style.pointerEvents = '';
                return node.contains(hit); }
            """));

        await page.EvaluateAsync("() => document.getElementById('drawer').close()");
        await page.Locator("#outside [data-cfx-mark]").First.HoverAsync();
        await tip.WaitForAsync();
        Assert.True(await tip.EvaluateAsync<bool>("node => node.parentElement === document.body && !node.hasAttribute('popover')"));
        Assert.Empty(errors); AssertNoConsoleErrors(session);
    }
}
