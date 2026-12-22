using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Checks standalone page framing and the native chart's print presentation in Chromium.</summary>
public sealed class InteractiveHtmlPagePolishBrowserTests {
    [BrowserTheory]
    [InlineData(380, false)]
    [InlineData(980, false)]
    [InlineData(380, true)]
    [InlineData(980, true)]
    public async Task EveryColorFollowsAThemeSwitchWhileThePageIsOpen(int width, bool byHost) {
        if (!Enabled) return;
        var html = StatusLines(dark: false).ThemeMode(ThemeMode.Auto).ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan));
        const string hostDark = """
            :root { --hfx-color-surface-card: #102030; --hfx-color-surface-line: #405060;
              --hfx-color-text-muted: #A0B0C0; --hfx-color-text-secondary: #B0C0D0; --hfx-color-chart-series-1: #70D0F0; }
            """;
        await using var session = await OpenAsync("<!doctype html><html><body></body></html>", width, 620);
        await using var fresh = await OpenAsync("<!doctype html><html><body></body></html>", width, 620);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        await session.Page.SetContentAsync(html);
        await fresh.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = byHost ? ColorScheme.Light : ColorScheme.Dark });
        await fresh.Page.SetContentAsync(byHost ? html.Replace("<head>", "<head><style>" + hostDark + "</style>", StringComparison.Ordinal) : html);
        var before = await PaintsAsync(session.Page);
        // Neither switch changes the chart's size, so nothing may wait for the next layout.
        if (byHost) await session.Page.AddStyleTagAsync(new PageAddStyleTagOptions { Content = hostDark });
        else await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });

        var expected = await PaintsAsync(fresh.Page);
        Assert.NotEqual(expected, before);
        Assert.Equal(expected, await PaintsAsync(session.Page));

        static async Task<string[]> PaintsAsync(IPage page) {
            await page.Locator(".cfx-frame[data-cfx-card-head]").WaitForAsync();
            await page.WaitForFunctionAsync("() => document.getAnimations().every(animation => animation.playState !== 'running')");
            return await page.EvaluateAsync<string[]>("""
                () => [...document.querySelectorAll('.cfx-interactive-chart, .cfx-interactive-chart *')].flatMap((node, index) =>
                  [null, '::before'].map(part => { const style = getComputedStyle(node, part);
                    return [index, node.localName, node.dataset.cfxRole || node.getAttribute('class') || '', part || '', style.fill, style.stroke, style.color,
                      style.backgroundColor, style.borderTopColor].join(' '); }))
                """);
        }
    }

    [BrowserFact]
    public async Task TheFrameMatchesACardWhoseColorsAreDefinedOnlyInsideTheDrawing() {
        if (!Enabled) return;
        var html = StatusLines(dark: false).ThemeMode(ThemeMode.Auto).ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan));
        html = html.Replace("</head>", "<style>.cfx-stage svg { --cfx-auto-color-surface-card: #102030; --cfx-auto-color-surface-line: #405060; }</style></head>", StringComparison.Ordinal);
        await using var session = await OpenAsync(html, 380, 620);
        await session.Page.Locator(".cfx-frame[data-cfx-card-head]").WaitForAsync();
        Assert.Equal(new[] { "rgb(16, 32, 48)", "rgb(16, 32, 48)", "rgb(64, 80, 96)", "rgb(64, 80, 96)" }, await session.Page.EvaluateAsync<string[]>("""
            () => { const card = getComputedStyle(document.querySelector('[data-cfx-role="frame-card"]')),
                frame = getComputedStyle(document.querySelector('.cfx-frame'), '::before');
              return [card.fill, frame.backgroundColor, card.stroke, frame.borderTopColor]; }
            """));
    }

    [BrowserFact]
    public async Task CopiedColorsKeepWhatAHostStylesheetSetsOnTheDrawing() {
        if (!Enabled) return;
        var html = StatusLines(dark: false).ThemeMode(ThemeMode.Auto).ToInteractiveHtmlPage(options =>
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan));
        html = html.Replace("</head>", """
            <style>.cfx-stage svg { --cfx-auto-color-surface-line: #405060; } [data-cfx-role="line"] { stroke: #7b61e8; }
              [data-cfx-role="axis-x-label"] text, text[data-cfx-role="axis-x-label"] { fill: #a01040; }</style></head>
            """, StringComparison.Ordinal);
        await using var session = await OpenAsync(html, 380, 620);
        await session.Page.Locator(".cfx-frame[data-cfx-card-head]").WaitForAsync();
        Assert.Equal(new[] { "rgb(64, 80, 96)", "rgb(123, 97, 232)", "rgb(160, 16, 64)" }, await session.Page.EvaluateAsync<string[]>("""
            () => [getComputedStyle(document.querySelector('.cfx-frame'), '::before').borderTopColor,
              getComputedStyle(document.querySelector('.cfx-prepared-point-marker')).fill,
              getComputedStyle(document.querySelector('[data-cfx-browser-axis="x"] text')).fill]
            """));
    }

    [BrowserFact]
    public async Task APointMarkerMatchesALineWhoseColorIsDefinedOnlyOnTheLine() {
        if (!Enabled) return;
        var html = StatusLines(dark: false).ThemeMode(ThemeMode.Auto).ToInteractiveHtmlPage();
        var line = System.Text.RegularExpressions.Regex.Match(html, "<[^>]*data-cfx-role=\"line\"[^>]*>").Value;
        var variable = System.Text.RegularExpressions.Regex.Match(line, "stroke=\"var\\((--[\\w-]+)").Groups[1].Value;
        Assert.NotEmpty(variable);
        html = html.Replace("</head>", "<style>[data-cfx-role='line'] { " + variable + ": #7b61e8; }</style></head>", StringComparison.Ordinal);
        await using var session = await OpenAsync(html, 980, 620);
        await session.Page.Locator(".cfx-prepared-point-marker").First.WaitForAsync(new() { State = WaitForSelectorState.Attached });
        Assert.Equal(new[] { "rgb(123, 97, 232)", "rgb(123, 97, 232)" }, await session.Page.EvaluateAsync<string[]>(
            "() => [getComputedStyle(document.querySelector('[data-cfx-role=\"line\"]')).stroke, getComputedStyle(document.querySelector('.cfx-prepared-point-marker')).fill]"));
    }

    [BrowserTheory]
    [InlineData(false, false, 380, HtmlChartResponsiveLayout.Fit)]
    [InlineData(false, false, 980, HtmlChartResponsiveLayout.Readable)]
    [InlineData(false, true, 380, HtmlChartResponsiveLayout.Readable)]
    [InlineData(false, true, 980, HtmlChartResponsiveLayout.Fit)]
    [InlineData(true, false, 380, HtmlChartResponsiveLayout.Fit)]
    [InlineData(true, false, 980, HtmlChartResponsiveLayout.Readable)]
    [InlineData(true, true, 380, HtmlChartResponsiveLayout.Readable)]
    [InlineData(true, true, 980, HtmlChartResponsiveLayout.Fit)]
    public async Task StandalonePagesPrintTheCompleteNativeChartAndRestoreTheScreenView(
        bool externalAssets, bool dark, int width, HtmlChartResponsiveLayout layout) {
        if (!Enabled) return;
        var chart = StatusLines(dark);
        var html = chart.ToInteractiveHtmlPage(options => {
            options.ResponsiveLayout = layout;
            options.Interaction.Enable(ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan);
            if (externalAssets) options.ExternalAssets = new HtmlAssetReferences("https://assets.example.test/");
        });
        await using var session = await OpenAsync("<!doctype html><html><body></body></html>", width, 620);
        var page = session.Page;
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        if (externalAssets) await page.RouteAsync("https://assets.example.test/**", async route => {
            var asset = HtmlInteractiveAssetFiles.Charts().Single(file => route.Request.Url.EndsWith(file.FileName, StringComparison.Ordinal));
            await route.FulfillAsync(new RouteFulfillOptions { ContentType = asset.ContentType, Body = asset.Content });
        });
        await page.SetContentAsync(html);
        var name = (externalAssets ? "external" : "inline") + "-" + (dark ? "dark" : "light") + "-" + width + "-" + layout;
        var original = await ReadStateAsync(page);
        var originalX = original.GetProperty("viewport").GetProperty("x");
        var originalSpan = originalX.GetProperty("maximum").GetDouble() - originalX.GetProperty("minimum").GetDouble();
        await page.Locator(".cfx-interactive-chart").HoverAsync();
        await page.Locator("[data-cfx-zoom=in]").ClickAsync();
        await page.WaitForFunctionAsync("span => {const r=document.querySelector('.cfx-interactive-chart'),x=window.ChartForgeXCharts.get(r).getViewport().x;return x.maximum-x.minimum<span;}", originalSpan);
        // Keep the focused observation inside the zoomed plot; edge observations may be clipped.
        await page.Locator(Point(0, 3)).FocusAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-interactive-chart').getAnimations({subtree:true}).every(animation=>animation.playState!=='running')");
        var pointerFocus = await ReadStateAsync(page);
        await CaptureAsync(page, name + "-pointer-focus-screen", pointerFocus);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        await WaitForPrintProjectionAsync(page, true);
        var pointerPrinted = await ReadStateAsync(page);
        await CaptureAsync(page, name + "-pointer-focus-print", pointerPrinted);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Screen });
        await WaitForPrintProjectionAsync(page, false);
        await page.Locator(Legend(1)).PressAsync("Space");
        await page.Locator(Point(0, 3)).FocusAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-interactive-chart').getAnimations({subtree:true}).every(animation=>animation.playState!=='running')");
        var screen = await ReadStateAsync(page);
        await CaptureAsync(page, name + "-screen", screen);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Print });
        await WaitForPrintProjectionAsync(page, true);
        var printed = await ReadStateAsync(page);
        await CaptureAsync(page, name + "-print", printed);
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { Media = Media.Screen });
        await WaitForPrintProjectionAsync(page, false);
        await page.WaitForFunctionAsync("() => document.querySelector('.cfx-interactive-chart').getAnimations({subtree:true}).every(animation=>animation.playState!=='running')");
        var restored = await ReadStateAsync(page);
        Assert.Empty(errors);
        AssertNoConsoleErrors(session);

        Assert.Equal("antialiased", screen.GetProperty("smoothing").GetString());
        Assert.Equal("geometricprecision", screen.GetProperty("textRendering").GetString()!.ToLowerInvariant());
        Assert.True(screen.GetProperty("toolbarVisible").GetBoolean());
        Assert.True(screen.GetProperty("tooltipVisible").GetBoolean());
        var screenX = screen.GetProperty("viewport").GetProperty("x");
        Assert.True(screenX.GetProperty("maximum").GetDouble() - screenX.GetProperty("minimum").GetDouble() < originalSpan);
        Assert.NotEqual(original.GetProperty("shapeGeometry").GetRawText(), pointerFocus.GetProperty("shapeGeometry").GetRawText());
        Assert.NotEqual(original.GetProperty("shapeGeometry").GetRawText(), screen.GetProperty("shapeGeometry").GetRawText());
        Assert.Equal(original.GetProperty("scale").GetDouble(), screen.GetProperty("scale").GetDouble(), 3);
        Assert.Equal(original.GetProperty("frameWidth").GetDouble(), pointerFocus.GetProperty("frameWidth").GetDouble(), 3);
        Assert.Equal(original.GetProperty("frameHeight").GetDouble(), pointerFocus.GetProperty("frameHeight").GetDouble(), 3);
        Assert.InRange(screen.GetProperty("documentOverflow").GetDouble(), 0, 1);
        Assert.Equal("rgba(0, 0, 0, 0)", printed.GetProperty("bodyBackground").GetString());
        Assert.Equal("rgba(0, 0, 0, 0)", printed.GetProperty("shellBackground").GetString());
        Assert.False(printed.GetProperty("toolbarVisible").GetBoolean());
        Assert.False(printed.GetProperty("tooltipVisible").GetBoolean());
        Assert.False(printed.GetProperty("resetVisible").GetBoolean());
        Assert.Equal(0, pointerPrinted.GetProperty("browserAxisCount").GetInt32());
        Assert.Equal(0, printed.GetProperty("browserAxisCount").GetInt32());
        Assert.Equal(original.GetProperty("sourceAxisGeometry").GetRawText(), pointerPrinted.GetProperty("sourceAxisGeometry").GetRawText());
        Assert.Equal(original.GetProperty("sourceAxisGeometry").GetRawText(), printed.GetProperty("sourceAxisGeometry").GetRawText());
        foreach (var snapshot in new[] { pointerPrinted, printed }) {
            Assert.True(snapshot.GetProperty("sourceAxisDisplay").GetArrayLength() > 0);
            Assert.All(snapshot.GetProperty("sourceAxisDisplay").EnumerateArray(), axis => Assert.NotEqual("none", axis[1].GetString()));
            Assert.False(snapshot.GetProperty("responsiveHeadingVisible").GetBoolean());
            Assert.True(snapshot.GetProperty("sourceHeadingVisibility").GetArrayLength() > 0);
            Assert.All(snapshot.GetProperty("sourceHeadingVisibility").EnumerateArray(), heading => Assert.Equal("visible", heading.GetString()));
        }
        Assert.True(pointerFocus.GetProperty("nativePointFocused").GetBoolean());
        Assert.True(pointerPrinted.GetProperty("nativePointFocused").GetBoolean());
        Assert.False(pointerFocus.GetProperty("focusVisible").GetBoolean());
        Assert.Equal("none", pointerFocus.GetProperty("focusOutlineStyle").GetString());
        Assert.Equal("none", pointerPrinted.GetProperty("focusOutlineStyle").GetString());
        Assert.False(pointerFocus.GetProperty("nativeFocusVisible").GetBoolean());
        Assert.False(pointerPrinted.GetProperty("nativeFocusVisible").GetBoolean());
        Assert.Equal(pointerFocus.GetProperty("paint").GetRawText(), pointerPrinted.GetProperty("paint").GetRawText());
        Assert.Equal(original.GetProperty("shapeGeometry").GetRawText(), pointerPrinted.GetProperty("shapeGeometry").GetRawText());
        Assert.True(screen.GetProperty("nativePointFocused").GetBoolean());
        Assert.True(printed.GetProperty("nativePointFocused").GetBoolean());
        Assert.True(screen.GetProperty("focusVisible").GetBoolean());
        Assert.True(screen.GetProperty("nativeFocusVisible").GetBoolean());
        Assert.False(printed.GetProperty("nativeFocusVisible").GetBoolean());
        Assert.True(restored.GetProperty("nativeFocusVisible").GetBoolean());
        Assert.Equal("none", printed.GetProperty("focusOutlineStyle").GetString());
        Assert.Equal(screen.GetProperty("focusOutlineStyle").GetString(), restored.GetProperty("focusOutlineStyle").GetString());
        Assert.Equal(screen.GetProperty("focusOutlineWidth").GetString(), restored.GetProperty("focusOutlineWidth").GetString());
        Assert.Equal(screen.GetProperty("paint").GetRawText(), printed.GetProperty("paint").GetRawText());
        Assert.Equal(screen.GetProperty("paint").GetRawText(), restored.GetProperty("paint").GetRawText());
        Assert.Equal(original.GetProperty("shapeGeometry").GetRawText(), printed.GetProperty("shapeGeometry").GetRawText());
        Assert.Equal(screen.GetProperty("shapeGeometry").GetRawText(), restored.GetProperty("shapeGeometry").GetRawText());
        Assert.Equal(screen.GetProperty("viewport").GetRawText(), printed.GetProperty("viewport").GetRawText());
        Assert.Equal(screen.GetProperty("viewport").GetRawText(), restored.GetProperty("viewport").GetRawText());
        Assert.Equal("true", screen.GetProperty("mutedLegend").GetString());
        Assert.Equal("true", printed.GetProperty("mutedLegend").GetString());
        Assert.Equal("true", restored.GetProperty("mutedLegend").GetString());
        Assert.Equal("none", printed.GetProperty("transform").GetString());
        Assert.InRange(printed.GetProperty("stageOverflow").GetDouble(), 0, 1);
        Assert.Equal(printed.GetProperty("stageWidth").GetDouble(), printed.GetProperty("renderedWidth").GetDouble(), 1);
        Assert.InRange(printed.GetProperty("documentOverflow").GetDouble(), 0, 1);
        Assert.Equal(screen.GetProperty("viewBox").GetString(), printed.GetProperty("viewBox").GetString());
        Assert.Equal(printed.GetProperty("nativeAspect").GetDouble(), printed.GetProperty("renderedAspect").GetDouble(), 3);
        Assert.Equal(screen.GetProperty("scale").GetDouble(), restored.GetProperty("scale").GetDouble(), 3);
        Assert.Equal(screen.GetProperty("frameWidth").GetDouble(), restored.GetProperty("frameWidth").GetDouble(), 3);
        Assert.Equal(screen.GetProperty("frameHeight").GetDouble(), restored.GetProperty("frameHeight").GetDouble(), 3);
        Assert.True(restored.GetProperty("toolbarVisible").GetBoolean());
    }

    // A two-column dashboard fits each 800 px chart to its column without scaling chart text below the 10px floor,
    // so at 1024px it uses one column; a light chart on the dark page of a dark first chart keeps its own readable heading and legend.
    [BrowserFact]
    public async Task DashboardChartsFitTheirColumnsAndKeepTheirOwnChrome() {
        if (!Enabled) return;
        var charts = new[] { StatusLines(true), StatusLines(false), SeverityBars(false) };
        foreach (var chart in charts) chart.Size(800, 440);
        await using var session = await OpenAsync(charts.ToInteractiveHtmlDashboardPage(options => options.Columns = 2), 1024, 900);
        var page = session.Page;
        var panels = await page.EvaluateAsync<JsonElement>("""
            ()=>{const rgb=text=>{const c=document.createElement('canvas').getContext('2d');c.fillStyle=text;c.fillRect(0,0,1,1);return [...c.getImageData(0,0,1,1).data].slice(0,3);};
              const lum=c=>c.map(v=>{v/=255;return v<=.03928?v/12.92:((v+.055)/1.055)**2.4}).reduce((s,v,i)=>s+v*[.2126,.7152,.0722][i],0);
              const contrast=(a,b)=>{const [x,y]=[lum(rgb(a)),lum(rgb(b))].sort((p,q)=>q-p);return (x+.05)/(y+.05);};
              return [...document.querySelectorAll('.cfx-interactive-chart')].map(root=>{const frame=root.querySelector('.cfx-frame'),stage=root.querySelector('.cfx-stage');
                const fill=getComputedStyle(frame,'::before').backgroundColor,svg=stage.querySelector('svg').getBoundingClientRect();
                const scale=svg.width/stage.querySelector('svg').viewBox.baseVal.width;
                return {minText:Math.min(...[...stage.querySelectorAll('svg text')].map(node=>parseFloat(getComputedStyle(node).fontSize)*scale)),card:frame.dataset.cfxCardHead==='true',overflow:stage.scrollWidth-stage.clientWidth,drawingOverflow:svg.right-root.getBoundingClientRect().right,
                  contrast:Math.min(...[...frame.querySelectorAll('.cfx-responsive-heading,.cfx-responsive-legend__label')].map(node=>contrast(getComputedStyle(node).color,fill)))};});}
            """);
        Assert.Equal(3, panels.GetArrayLength());
        foreach (var panel in panels.EnumerateArray()) {
            Assert.True(panel.GetProperty("card").GetBoolean());
            Assert.True(panel.GetProperty("minText").GetDouble() >= 10, "Fitted chart text: " + panel.GetProperty("minText").GetDouble());
            Assert.InRange(panel.GetProperty("overflow").GetDouble(), 0, 1);
            Assert.True(panel.GetProperty("drawingOverflow").GetDouble() <= 1, "The drawing fits its column.");
            Assert.True(panel.GetProperty("contrast").GetDouble() >= 4.5, "Heading and legend text contrast: " + panel.GetProperty("contrast").GetDouble());
        }
        Assert.Equal(0, await page.EvaluateAsync<int>("()=>Math.max(0,document.documentElement.scrollWidth-innerWidth)"));
        AssertNoConsoleErrors(session);
    }

    private static async Task WaitForPrintProjectionAsync(IPage page, bool printing) {
        await page.WaitForFunctionAsync("printing=>document.querySelector('.cfx-interactive-chart')._cfxStandaloneViewport?.printing===printing", printing);
        // Print layout can deliver ResizeObserver after the media event itself.
        await page.EvaluateAsync("()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))");
    }

    private static Task<JsonElement> ReadStateAsync(IPage page) => page.EvaluateAsync<JsonElement>("""
        () => {
            const root=document.querySelector('.cfx-interactive-chart'), stage=root.querySelector('.cfx-stage'), svg=stage.querySelector('svg');
            const visible=selector=>{const node=document.querySelector(selector);return !!node && !node.hidden && getComputedStyle(node).display!=='none';};
            const bounds=svg.getBoundingClientRect(), box=svg.viewBox.baseVal;
            const focused=document.activeElement, focusStyle=getComputedStyle(focused);
            const series=[...svg.querySelectorAll('[data-cfx-role="series"]')];
            const marks=series.flatMap(owner=>[...owner.querySelectorAll('path,line,rect,circle,ellipse,polygon,polyline')])
                .filter(node=>!node.closest('defs,[data-cfx-native-text-ink]')&&!node.hasAttribute('data-cfx-browser-hit-area'));
            const shapeGeometry=marks.map(node=>[node.closest('[data-cfx-role="series"]').dataset.cfxSeries,node.localName,
                ...['d','points','x','x1','x2','cx','y','y1','y2','cy','width','height','r','rx','ry'].map(name=>node.getAttribute(name))]);
            // Browser axis layers and projection visibility are geometry, covered separately.
            // Retain authored inline paint, computed stroke and opacity on every source series.
            const paint=series.flatMap(owner=>[owner,...owner.querySelectorAll('[stroke],[opacity]')])
                .filter(node=>node.hasAttribute('stroke')||node.hasAttribute('opacity'))
                .filter(node=>!node.closest('defs,[data-cfx-native-text-ink]'))
                .map(node=>[node.localName,node.getAttribute('data-cfx-role'),node.getAttribute('stroke'),node.getAttribute('opacity'),
                    [...node.style].filter(name=>name!=='visibility').map(name=>[name,node.style.getPropertyValue(name),node.style.getPropertyPriority(name)]),
                    getComputedStyle(node).stroke,getComputedStyle(node).opacity]);
            return {
                smoothing:getComputedStyle(document.body).webkitFontSmoothing,textRendering:getComputedStyle(document.body).textRendering,
                bodyBackground:getComputedStyle(document.body).backgroundColor,shellBackground:getComputedStyle(document.querySelector('.cfx-shell')).backgroundColor,
                toolbarVisible:visible('.cfx-toolbar'),tooltipVisible:visible('.cfx-tooltip'),resetVisible:visible('.cfx-reset'),
                viewport:window.ChartForgeXCharts.get(root).getViewport(),shapeGeometry,paint,
                browserAxisCount:svg.querySelectorAll('[data-cfx-browser-axis]').length,
                sourceAxisDisplay:[...svg.querySelectorAll('[data-cfx-role^="axis-"][data-cfx-role$="-label"]')].map(node=>[node.dataset.cfxRole,getComputedStyle(node).display]),
                sourceAxisGeometry:[...svg.querySelectorAll('[data-cfx-role^="axis-"][data-cfx-role$="-label"]')].map(node=>[node.dataset.cfxRole,node.getAttribute('transform'),node.getAttribute('x'),node.getAttribute('y')]),
                responsiveHeadingVisible:visible('.cfx-responsive-heading'),
                sourceHeadingVisibility:[...svg.querySelectorAll('[data-cfx-role="frame-heading-source"],[data-cfx-role="frame-subtitle-source"]')].map(node=>getComputedStyle(node).visibility),
                transform:getComputedStyle(svg).transform,scale:new DOMMatrix(getComputedStyle(svg).transform).a,viewBox:svg.getAttribute('viewBox'),
                stageOverflow:Math.max(0,stage.scrollWidth-stage.clientWidth),documentOverflow:Math.max(0,document.documentElement.scrollWidth-innerWidth),
                nativeAspect:box.width/box.height,renderedAspect:bounds.width/bounds.height,renderedWidth:bounds.width,stageWidth:stage.getBoundingClientRect().width,
                frameWidth:bounds.width,frameHeight:bounds.height,
                nativePointFocused:focused.matches('g[data-cfx-role="point"][data-cfx-series="0"][data-cfx-point="3"]'),
                focusVisible:focused.matches(':focus-visible'),
                nativeFocusVisible:visible('[data-cfx-keyboard-focus-outline]'),
                focusOutlineStyle:focusStyle.outlineStyle,focusOutlineWidth:focusStyle.outlineWidth,focusOutlineColor:focusStyle.outlineColor,
                mutedLegend:root.querySelector('[data-cfx-role="legend-item"][data-cfx-series="1"]').dataset.cfxMuted
            };
        }
        """);

    private static async Task CaptureAsync(IPage page, string name, JsonElement evidence) {
        var directory = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory)) return;
        if (!Path.IsPathRooted(directory)) throw new InvalidOperationException("Capture output must be an absolute path.");
        Directory.CreateDirectory(directory);
        await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(directory, "page-polish-" + name + ".png"), FullPage = true });
        await File.WriteAllTextAsync(Path.Combine(directory, "page-polish-" + name + ".json"), evidence.GetRawText());
    }
}
