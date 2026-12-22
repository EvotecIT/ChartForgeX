using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class StandaloneViewportBrowserTests {
    [BrowserTheory]
    [InlineData(false, 980)]
    [InlineData(true, 375)]
    public async Task WrappedLegendButtonsOwnTheirLabelAndDoNotOverlap(bool dark, int width) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(400, 400).Legend(l => l.ShowPoints()).DataLabels(false)
            .Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .XLabels("Subscriptions", "Professional services", "Platform support", "Other")
            .AddSeries(new ChartSeries(new ChartSeriesId("revenue"), "Revenue", ChartSeriesKind.Donut, ChartPoints.FromValues(55, 25, 15, 5)));
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(), width, 812);
        var page = session.Page;
        var subscriptions = page.Locator("[data-cfx-role=legend-item]:visible[data-cfx-label='Subscriptions']");
        var other = page.Locator("[data-cfx-role=legend-item]:visible[data-cfx-label='Other']");
        Assert.Equal("Subscriptions", await BrowserProofCaptions.TextAsync(subscriptions));
        Assert.Equal("Other", await BrowserProofCaptions.TextAsync(other));
        Assert.Equal("button", await subscriptions.GetAttributeAsync("role"));
        await subscriptions.ClickAsync();
        Assert.Equal("false", await subscriptions.GetAttributeAsync("aria-pressed"));
        Assert.Equal("true", await other.GetAttributeAsync("aria-pressed"));
        var boxes = await page.Locator("[data-cfx-role=legend-item]:visible").EvaluateAllAsync<JsonElement>("nodes=>nodes.map(node=>{const b=node.getBoundingClientRect();return{x:b.x,y:b.y,right:b.right,bottom:b.bottom,width:b.width,height:b.height}})");
        var entries = boxes.EnumerateArray().ToArray();
        Assert.All(entries, box => Assert.True(box.GetProperty("height").GetDouble() >= (width < 560 ? 44 : 24) - .1));
        for (var first = 0; first < entries.Length; first++) for (var second = first + 1; second < entries.Length; second++) {
            var a = entries[first]; var b = entries[second];
            Assert.False(a.GetProperty("x").GetDouble() < b.GetProperty("right").GetDouble() - .1
                && a.GetProperty("right").GetDouble() > b.GetProperty("x").GetDouble() + .1
                && a.GetProperty("y").GetDouble() < b.GetProperty("bottom").GetDouble() - .1
                && a.GetProperty("bottom").GetDouble() > b.GetProperty("y").GetDouble() + .1, "Legend buttons must have disjoint hit boxes.");
        }
        await CaptureAsync(page, "ux-wrapped-legend-" + width + "-" + dark);
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedHierarchyDrillsIntoABranchAndBackRestoresTheOriginalDrawing(bool sunburst) {
        if (!Enabled) return;
        var items = new[] { new ChartHierarchyItem("all", "All teams"), new ChartHierarchyItem("engineering", "Engineering", "all"),
            new ChartHierarchyItem("platform", "Support", "engineering", .2), new ChartHierarchyItem("support", "Support", "engineering", .3),
            new ChartHierarchyItem("operations", "Operations", "all", .5) };
        var series = sunburst ? ChartSeries.CreateSunburst(new ChartSeriesId("work"), "Allocation", items)
            : ChartSeries.CreateTreemap(new ChartSeriesId("work"), "Allocation", items);
        var chart = Chart.Create().Size(800, 440).Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Light).AddSeries(series);
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(), 980, 800);
        var page = session.Page;
        await MountAsync(page);
        var original = await page.Locator(".cfx-stage > svg").GetAttributeAsync("viewBox");
        var mark = sunburst ? "[data-cfx-role=sunburst-segment-mark]" : "[data-cfx-role=treemap-group-mark]";
        var branch = page.Locator("[data-cfx-node=engineering]").Locator(mark).First;
        await branch.ScrollIntoViewIfNeededAsync();
        var hit = await NativeInteriorPointAsync(page, "[data-cfx-node=engineering]", mark, 2);
        Assert.Equal("engineering", await page.EvaluateAsync<string>("p=>document.elementFromPoint(p[0],p[1]).closest('[data-cfx-node]')?.dataset.cfxNode", hit));
        await page.EvaluateAsync("""
            ()=>{window.cfxActivationTrace=[];for(const kind of ['pointerdown','pointerup','mousedown','mouseup','click','focusin']){
                document.addEventListener(kind,event=>{const target=event.target,root=document.querySelector('.cfx-interactive-chart');
                    cfxActivationTrace.push({kind,time:event.timeStamp,now:performance.now(),node:target.closest?.('[data-cfx-node]')?.dataset.cfxNode,
                        role:target.dataset?.cfxRole,suppress:root._cfxSuppressPlotActivation,prevented:event.defaultPrevented,
                        active:document.activeElement?.outerHTML.slice(0,200),scroll:[scrollX,scrollY]});},true);}}
            """);
        await ClickNativePointAsync(branch, hit);
        var visible = await page.Locator("svg[data-cfx-standalone-hierarchy=engineering]").IsVisibleAsync();
        Assert.True(visible, visible ? null : await page.EvaluateAsync<string>("""
            async()=>{
                const root=document.querySelector('.cfx-interactive-chart');
                const snapshot=()=>{const svg=root.querySelector('svg[data-cfx-standalone-hierarchy=engineering]'),box=svg?.getBoundingClientRect();
                    return {rootId:root._cfxStandaloneHierarchy?.rootId,present:!!svg,box:box&&[box.x,box.y,box.width,box.height],
                        display:svg&&getComputedStyle(svg).display,visibility:svg&&getComputedStyle(svg).visibility};};
                const before=snapshot();await new Promise(requestAnimationFrame);
                return JSON.stringify({trace:cfxActivationTrace,selection:controller.getSelection(),suppress:root._cfxSuppressPlotActivation,before,after:snapshot()});
            }
            """));
        Assert.Contains("Engineering", await page.Locator(".cfx-hierarchy-breadcrumb").InnerTextAsync());
        await MoveToAsync(page, "svg[data-cfx-standalone-hierarchy] [data-cfx-node=platform]");
        Assert.Contains("Engineering", await TooltipTextAsync(page));
        Assert.Contains("% of parent", await TooltipTextAsync(page));
        if (sunburst) {
            var box = await page.Locator("svg[data-cfx-standalone-hierarchy] [data-cfx-node=platform] path").BoundingBoxAsync();
            Assert.NotNull(box);
            // A 40% arc spans the right side of its ring and finishes below the centre.
            var view = await page.Locator("svg[data-cfx-standalone-hierarchy]").BoundingBoxAsync();
            Assert.True(box!.Y + box.Height > view!.Y + view.Height / 2);
        }
        await page.Locator("svg[data-cfx-standalone-hierarchy] [data-cfx-node=platform]").FocusAsync();
        await page.Keyboard.PressAsync("Space");
        Assert.Equal("platform", await page.EvaluateAsync<string>("()=>controller.getSelection()[0].targetId"));
        await CaptureAsync(page, "ux-hierarchy-" + sunburst);
        await page.Locator(".cfx-hierarchy-breadcrumb button").First.ClickAsync();
        Assert.Equal(0, await page.Locator("svg[data-cfx-standalone-hierarchy]").CountAsync());
        Assert.True(await page.Locator(".cfx-stage > svg").IsVisibleAsync());
        Assert.Equal(original, await page.Locator(".cfx-stage > svg").GetAttributeAsync("viewBox"));
        Assert.Equal("platform", await page.EvaluateAsync<string>("()=>controller.getSelection()[0].targetId"));
        Assert.Contains("Engineering", await page.Locator("[data-cfx-compare-tray]").InnerTextAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Treemap)]
    [InlineData(ChartSeriesKind.Sunburst)]
    public async Task AnOpenedHierarchyLevelFollowsAThemeSwitch(ChartSeriesKind kind) {
        if (!Enabled) return;
        var html = HierarchyViewPreparationTests.Source(kind, dark: false).ThemeMode(ThemeMode.Auto)
            .ToInteractiveHtmlPage(options => options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.HierarchyNavigation));
        await using var session = await OpenAsync(html, 980, 800);
        var page = session.Page;
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        await page.Locator("[data-cfx-node=services]").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        await page.Locator("svg[data-cfx-standalone-hierarchy=services]").WaitForAsync();
        const string opened = """
            () => Object.fromEntries([...document.querySelectorAll('svg[data-cfx-standalone-hierarchy] [data-cfx-node]')].map(node =>
              [node.dataset.cfxNode, getComputedStyle(node.firstElementChild).fill]))
            """;
        var before = await page.EvaluateAsync<Dictionary<string, string>>(opened);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        var after = await page.EvaluateAsync<Dictionary<string, string>>(opened);
        Assert.NotEqual(before, after);

        // Each opened mark stands for one in the whole drawing, which is hidden until the reader goes back to it.
        // An item without a value has no mark there.
        await page.Locator(".cfx-hierarchy-breadcrumb button").First.ClickAsync();
        var whole = await page.EvaluateAsync<Dictionary<string, string>>("""
            () => Object.fromEntries([...document.querySelectorAll('.cfx-stage > svg [data-cfx-node]')].flatMap(node => {
              const mark = node.querySelector('[data-cfx-role$="-mark"]'); return mark ? [[node.dataset.cfxNode, getComputedStyle(mark).fill]] : []; }))
            """);
        var shared = after.Keys.Where(whole.ContainsKey).ToArray();
        Assert.NotEmpty(shared);
        Assert.Equal(shared.Select(node => whole[node]), shared.Select(node => after[node]));
    }

    [BrowserTheory]
    [InlineData(ChartSeriesKind.Treemap)]
    [InlineData(ChartSeriesKind.Sunburst)]
    public async Task AnOpenedHierarchyLevelKeepsAHostStylesheetsColor(ChartSeriesKind kind) {
        if (!Enabled) return;
        var html = HierarchyViewPreparationTests.Source(kind, dark: false).ThemeMode(ThemeMode.Auto)
            .ToInteractiveHtmlPage(options => options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.HierarchyNavigation))
            .Replace("</head>", "<style>[data-cfx-role$='-mark'] { fill: #7b61e8; }</style></head>", StringComparison.Ordinal);
        await using var session = await OpenAsync(html, 980, 800);
        var page = session.Page;
        await page.Locator("[data-cfx-node=services]").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        var opened = page.Locator("svg[data-cfx-standalone-hierarchy=services]");
        await opened.WaitForAsync();
        var colors = await opened.EvaluateAsync<string[]>("svg => [...svg.querySelectorAll('[data-cfx-node]')].map(node => getComputedStyle(node.firstElementChild).fill)");
        Assert.Contains("rgb(123, 97, 232)", colors);
        Assert.False(await page.Locator(".cfx-stage > svg:not([data-cfx-standalone-hierarchy])").First.IsVisibleAsync());
    }

    [BrowserFact]
    public async Task DataMenuDownloadsBothFormatsAndInvokesHostActionsWithData() {
        if (!Enabled) return;
        var series = new ChartSeries(new ChartSeriesId("requests"), "=Requests", ChartSeriesKind.Line, ChartPoints.FromValues(-2, 7, 4));
        series.ObservationId(1, new ChartObservationId("tuesday"));
        var chart = Chart.Create().Size(640, 360).XLabels("=1+1", "\t@Tuesday", "-Wednesday").AddSeries(series);
        await using var session = await OpenAsync(chart.ToInteractiveHtmlPage(options => {
            options.IncludeContextMenu = true; options.Interaction.Enable(ChartInteractionFeatures.Export | ChartInteractionFeatures.Zoom);
        }), 980, 800);
        var page = session.Page;
        await MountAsync(page);
        await page.EvaluateAsync("()=>controller.setContextMenuItems([{id:'inspect',label:'Inspect selected data',action:context=>window.inspectedRows=context.data}])");
        var next = chart.ToInteractiveHtmlFragmentWithoutAssets(options => {
            options.IncludeContextMenu = true; options.Interaction.Enable(ChartInteractionFeatures.Export | ChartInteractionFeatures.Zoom);
        });
        await page.EvaluateAsync("html=>controller.update(html)", next);
        await page.EvaluateAsync("()=>controller.setXWindow(1.75,2.25)");
        Assert.Equal("false", await page.Locator("[data-cfx-point='0'][data-cfx-series='0']").GetAttributeAsync("data-cfx-visible"));
        foreach (var format in new[] { "csv", "json" }) {
            await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
            var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-context-action=" + format + "]").ClickAsync());
            Assert.EndsWith("." + format, download.SuggestedFilename);
            var path = await download.PathAsync();
            Assert.NotNull(path);
            var content = await File.ReadAllTextAsync(path!);
            Assert.Contains("Requests", content);
            if (format == "json") {
                var rows = JsonDocument.Parse(content).RootElement;
                Assert.Equal(3, rows.GetArrayLength());
                Assert.Equal(7, rows[1].GetProperty("value").GetDouble());
                Assert.Equal("=1+1", rows[0].GetProperty("category").GetString());
                Assert.Equal("requests", rows[1].GetProperty("seriesKey").GetString());
                Assert.Equal("tuesday", rows[1].GetProperty("observationId").GetString());
            } else {
                Assert.Contains("\"7\"", content); Assert.Contains("\"-2\"", content);
                Assert.Contains("\"'=1+1\"", content); Assert.Contains("\"'\t@Tuesday\"", content);
                Assert.Contains("\"'-Wednesday\"", content); Assert.Contains("\"'=Requests\"", content);
            }
        }
        // Clipboard is an OS boundary shared with the workstation. Capture the
        // browser write here while exercising the real menu and export formatter.
        await page.EvaluateAsync("()=>Object.defineProperty(navigator,'clipboard',{configurable:true,value:{writeText:async value=>{window.copiedChartData=value;}}})");
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await page.Locator("[data-cfx-context-action=copy-json]").ClickAsync();
        var copied = JsonDocument.Parse(await page.EvaluateAsync<string>("()=>window.copiedChartData")).RootElement;
        Assert.Equal(3, copied.GetArrayLength());
        Assert.Equal(7, copied[1].GetProperty("value").GetDouble());
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await page.Locator("[data-cfx-context-action=inspect]").ClickAsync();
        Assert.Equal(3, await page.EvaluateAsync<int>("()=>window.inspectedRows.length"));
        await page.EvaluateAsync("()=>controller.dispose()");
        await MountAsync(page);
        await page.Locator(".cfx-stage").ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        Assert.Equal(0, await page.Locator("[data-cfx-context-action=inspect]").CountAsync());
        AssertNoConsoleErrors(session);
    }
}
