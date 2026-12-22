using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed partial class StandaloneViewportBrowserTests {
    // A saved reader with no zoom toolbar and no controller: only the navigator windows the drawing.
    private static string NavigatorPage(Chart chart, bool dark = false, HtmlChartResponsiveLayout layout = HtmlChartResponsiveLayout.Fit) {
        chart.ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light);
        return chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.ChartId = "saved-navigator";
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation | ChartInteractionFeatures.Export;
            options.ResponsiveLayout = layout;
            options.XNavigation.Enabled = true;
            options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.FromDuration("1W", TimeSpan.FromDays(7)));
            options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.FromDuration("1M", TimeSpan.FromDays(30)));
        });
    }

    private static async Task<JsonElement> NextWindowAsync(IPage page, Func<Task> action) {
        await page.EvaluateAsync("()=>{window.savedWindow=null;document.querySelector('.cfx-interactive-chart').addEventListener('cfxviewport',event=>{window.savedWindow=event.detail.viewport.x;},{once:true});}");
        await action();
        await page.WaitForFunctionAsync("()=>window.savedWindow!==null");
        return await page.EvaluateAsync<JsonElement>("()=>window.savedWindow");
    }

    private static Task<string?> ValueTextAsync(IPage page, string range) => page.Locator("[data-cfx-x-range=" + range + "]").GetAttributeAsync("aria-valuetext");

    [BrowserFact]
    public async Task CalendarRangesSelectWholeMonthsInASavedPage() {
        if (!Enabled) return;
        var first = new DateTime(2025, 10, 1, 0, 0, 0, DateTimeKind.Utc); var last = new DateTime(2026, 3, 31, 0, 0, 0, DateTimeKind.Utc);
        var html = Chart.Create().Size(800, 440).XAxis(x => x.TimeScale())
            .AddLine("Readings", Enumerable.Range(0, (last - first).Days + 1).Select(day => new ChartPoint(first.AddDays(day), 40 + day % 7)))
            .ToInteractiveHtmlPage(options => {
                options.Runtime = HtmlChartRuntime.Standalone; options.XNavigation.Enabled = true;
                options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.Last("1M", HtmlChartCalendarUnit.Month));
                options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.ToDate("YTD", HtmlChartCalendarUnit.Year));
            });
        await using var session = await OpenAsync(html, 980, 900);
        foreach (var (label, start) in new[] { ("1M", new DateTime(2026, 2, 28)), ("YTD", new DateTime(2026, 1, 1)) }) {
            var button = session.Page.Locator("[data-cfx-x-preset]", new() { HasTextString = label });
            var window = await NextWindowAsync(session.Page, () => button.ClickAsync());
            Assert.Equal(start.ToOADate(), window.GetProperty("minimum").GetDouble(), 6);
            Assert.Equal(last.ToOADate(), window.GetProperty("maximum").GetDouble(), 6);
            Assert.Equal("true", await button.GetAttributeAsync("aria-pressed"));
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedNavigatorUsesTheSharedReaderWithReadoutOnlyFeatures(bool useFeatureList) {
        if (!Enabled) return;
        const string assetOrigin = "https://assets.example.test/";
        IReadOnlyList<HtmlAssetFile> assets = Array.Empty<HtmlAssetFile>();
        var html = TimeChart(ChartSeriesKind.Line, null, null).ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation;
            options.XNavigation.Enabled = true;
            options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.FromDuration("1D", TimeSpan.FromDays(1)));
            options.ExternalAssets = new HtmlAssetReferences(assetOrigin);
            assets = useFeatureList
                ? HtmlInteractiveAssetFiles.Charts(options.Runtime, options.Interaction.Features)
                : HtmlInteractiveAssetFiles.Charts(options);
        });
        var split = HtmlExternalAssets.Split(html, new HtmlAssetReferences(assetOrigin));
        assets = assets.Concat(split.Files).ToArray();
        html = split.Html.Replace("<head>", $"""
            <head>
            <meta http-equiv="Content-Security-Policy" content="script-src {assetOrigin}; style-src {assetOrigin}; img-src data:">
            """, StringComparison.Ordinal);
        await using var session = await OpenAsync(html, 980, 900, configurePageAsync: page =>
            page.RouteAsync(assetOrigin + "**", route => {
                var file = assets.SingleOrDefault(asset => route.Request.Url == assetOrigin + asset.FileName);
                return file == null ? route.FulfillAsync(new() { Status = 404 }) : route.FulfillAsync(new() {
                    ContentType = file.ContentType,
                    Body = file.Content
                });
            }));
        var page = session.Page;
        var day = await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "1D" }).ClickAsync());
        Assert.Equal(1, day.GetProperty("maximum").GetDouble() - day.GetProperty("minimum").GetDouble(), 7);
        Assert.Equal(0, await page.Locator("[data-cfx-zoom]").CountAsync());

        // Even when the grips are closer together than the default hit radius, the end grip moves the end.
        var window = await BoxAsync(page, "[data-cfx-x-window]");
        Assert.InRange(window.Width, 5, 15);
        var x = window.X + window.Width - 1;
        var y = window.Y + window.Height / 2;
        await page.Mouse.MoveAsync(window.X + window.Width / 2, y);
        Assert.Equal("move", await page.Locator(".cfx-x-navigation__overview").GetAttributeAsync("data-cfx-x-grip"));
        var shorter = await NextWindowAsync(page, async () => {
            await page.Mouse.MoveAsync(x, y);
            Assert.Equal("end", await page.Locator(".cfx-x-navigation__overview").GetAttributeAsync("data-cfx-x-grip"));
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x - 4, y);
            await page.Mouse.UpAsync();
        });
        Assert.Equal(day.GetProperty("minimum").GetDouble(), shorter.GetProperty("minimum").GetDouble(), 7);
        Assert.True(shorter.GetProperty("maximum").GetDouble() < day.GetProperty("maximum").GetDouble());
        Assert.Equal(0, await page.Locator("script:not([src]), style, [data-cfx-x-navigation] [style], [data-cfx-replaced-axis][style]").CountAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorKeepsItsWindowAcrossAdaptiveDrawings() {
        if (!Enabled) return;
        await using var session = await OpenAsync(NavigatorPage(TimeChart(ChartSeriesKind.Line, null, null),
            layout: HtmlChartResponsiveLayout.Adaptive), 980, 900);
        var page = session.Page;
        var week = await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "1W" }).ClickAsync());
        foreach (var (width, drawing) in new[] { (420, "narrow"), (980, "wide") }) {
            await page.SetViewportSizeAsync(width, 900);
            await page.WaitForFunctionAsync("drawing=>document.querySelector('.cfx-interactive-chart').dataset.cfxAdaptiveDrawing===drawing", drawing);
            Assert.Equal("true", await page.GetByRole(AriaRole.Button, new() { Name = "1W" }).GetAttributeAsync("aria-pressed"));
            var minimum = await page.Locator(Root).EvaluateAsync<double>("root=>JSON.parse(root.dataset.cfxPreparedChart).xProjection.minimum");
            Assert.Equal(week.GetProperty("minimum").GetDouble(), minimum, 7);
        }
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorWindowsThePrimaryXOnHorizontalChartsWithTwoValueAxes() {
        if (!Enabled) return;
        var chart = NativeWindow("horizontal-secondary").Build(null);
        Assert.Empty(HtmlChartXNavigationSupport.DiagnoseStandalone(chart));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
            options.XNavigation.Enabled = true;
            options.XNavigation.RangePresets.Add(new HtmlChartXRangePreset("Latest ten", 10));
        });
        await using var session = await OpenAsync(html, 980, 900);
        var range = await NextWindowAsync(session.Page, () => session.Page.GetByRole(AriaRole.Button, new() { Name = "Latest ten" }).ClickAsync());
        Assert.Equal(10, range.GetProperty("maximum").GetDouble() - range.GetProperty("minimum").GetDouble(), 7);
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorUsesClockCaptionsAndDistinguishesSubsecondBounds() {
        if (!Enabled) return;
        var first = new DateTime(2026, 2, 1, 10, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(800, 440)
            .XAxis(axis => axis.TimeScale().Bounds(ChartDateTime.ToOADate(first), ChartDateTime.ToOADate(first.AddHours(8.5).AddMilliseconds(300))))
            .AddLine("Readings", Enumerable.Range(0, 18).Select(index => new ChartPoint(first.AddMinutes(index * 30), index + 1)));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
            options.XNavigation.Enabled = true;
            options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.FromDuration("2H", TimeSpan.FromHours(2)));
            options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.FromDuration("200 ms", TimeSpan.FromMilliseconds(200)));
        });
        await using var session = await OpenAsync(html, 980, 900);
        var page = session.Page;
        await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "2H" }).ClickAsync());
        Assert.Equal("16:30", await ValueTextAsync(page, "start"));
        Assert.Equal("18:30", await ValueTextAsync(page, "end"));
        await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "200 ms" }).ClickAsync());
        Assert.Equal("2026-02-01T18:30:00.100Z", await ValueTextAsync(page, "start"));
        Assert.Equal("2026-02-01T18:30:00.300Z", await ValueTextAsync(page, "end"));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedNavigatorPresetsHandlesScrollbarAndResetRepaintNativeTicksWithoutAHost(bool dark) {
        if (!Enabled) return;
        await using var session = await OpenAsync(NavigatorPage(TimeChart(ChartSeriesKind.Line, null, null), dark), 980, 900);
        var page = session.Page;
        var panel = page.Locator("[data-cfx-x-navigation]");
        Assert.True(await panel.IsVisibleAsync());
        Assert.Equal("true", await panel.GetAttributeAsync("data-cfx-x-standalone"));
        Assert.Equal(0, await page.Locator("[data-cfx-zoom]").CountAsync());
        Assert.False(await page.EvaluateAsync<bool>("()=>typeof ChartForgeXCharts!=='undefined'"));
        var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        double Day(int day) => ChartDateTime.ToOADate(first.AddDays(day));
        Assert.Equal("true", await page.Locator("[data-cfx-x-full]").GetAttributeAsync("aria-pressed"));

        // A one-week preset ends at the full-domain maximum and ticks as a native preparation of that week.
        var week = await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "1W" }).ClickAsync());
        var maximum = week.GetProperty("maximum").GetDouble();
        Assert.Equal(maximum - 7, week.GetProperty("minimum").GetDouble(), 7);
        Assert.InRange(maximum, Day(89), Day(90));
        await AssertNativeTimeTicksAsync(page, ChartSeriesKind.Line, null, null, week);
        Assert.Equal("true", await page.GetByRole(AriaRole.Button, new() { Name = "1W" }).GetAttributeAsync("aria-pressed"));
        Assert.Equal("false", await page.Locator("[data-cfx-x-full]").GetAttributeAsync("aria-pressed"));
        Assert.Equal(await page.Locator("[data-cfx-x-value=start]").TextContentAsync(), await ValueTextAsync(page, "start"));
        var nativeBounds = TimeChart(ChartSeriesKind.Line, null, null, week.GetProperty("minimum").GetDouble(), maximum)
            .Prepare(new ChartForgeX.Rendering.VisualRenderContext()).Scene.DataProjection!.X.DisplayBounds;
        Assert.Equal(nativeBounds[0].Text, await ValueTextAsync(page, "start"));
        Assert.Equal(nativeBounds[1].Text, await ValueTextAsync(page, "end"));
        Assert.False(await page.Locator("[data-cfx-x-range=position]").IsDisabledAsync());
        await CaptureAsync(page, "navigator-week" + (dark ? "-dark" : ""));

        // The start handle is a slider: arrows move it by 1% of the full domain, keep focus and announce the new bound.
        var before = await ValueTextAsync(page, "start");
        await page.Locator("[data-cfx-x-range=start]").FocusAsync();
        var shorter = await NextWindowAsync(page, () => page.Keyboard.PressAsync("ArrowRight"));
        Assert.True(shorter.GetProperty("minimum").GetDouble() > week.GetProperty("minimum").GetDouble());
        Assert.Equal(maximum, shorter.GetProperty("maximum").GetDouble(), 7);
        Assert.NotEqual(before, await ValueTextAsync(page, "start"));
        Assert.Equal("start", await page.EvaluateAsync<string>("()=>document.activeElement.dataset.cfxXRange"));
        await AssertNativeTimeTicksAsync(page, ChartSeriesKind.Line, null, null, shorter);

        // The scrollbar keeps the span and Home moves the window to the start of the data.
        var span = shorter.GetProperty("maximum").GetDouble() - shorter.GetProperty("minimum").GetDouble();
        await page.Locator("[data-cfx-x-range=position]").FocusAsync();
        var start = await NextWindowAsync(page, () => page.Keyboard.PressAsync("Home"));
        Assert.Equal(span, start.GetProperty("maximum").GetDouble() - start.GetProperty("minimum").GetDouble(), 6);
        Assert.InRange(start.GetProperty("minimum").GetDouble(), Day(-1), Day(0) + 1e-9);
        await AssertNativeTimeTicksAsync(page, ChartSeriesKind.Line, null, null, start);

        // Overview grips: dragging the window's interior moves it; dragging its right edge resizes it.
        var overview = await page.Locator(".cfx-x-navigation__overview").BoundingBoxAsync() ?? throw new InvalidOperationException("No overview.");
        var window = await page.Locator("[data-cfx-x-window]").BoundingBoxAsync() ?? throw new InvalidOperationException("No overview window.");
        var middle = window.Y + window.Height / 2;
        var moved = await NextWindowAsync(page, async () => {
            await page.Mouse.MoveAsync(window.X + window.Width / 2, middle);
            Assert.Equal("move", await page.Locator(".cfx-x-navigation__overview").GetAttributeAsync("data-cfx-x-grip"));
            await page.Mouse.DownAsync(); await page.Mouse.MoveAsync((float)(window.X + window.Width / 2 + overview.Width * .25), middle, new() { Steps = 4 }); await page.Mouse.UpAsync();
        });
        Assert.Equal(span, moved.GetProperty("maximum").GetDouble() - moved.GetProperty("minimum").GetDouble(), 6);
        Assert.True(moved.GetProperty("minimum").GetDouble() > Day(15));
        window = await page.Locator("[data-cfx-x-window]").BoundingBoxAsync() ?? throw new InvalidOperationException("No overview window.");
        var wider = await NextWindowAsync(page, async () => {
            await page.Mouse.MoveAsync(window.X + window.Width - 1, middle);
            Assert.Equal("end", await page.Locator(".cfx-x-navigation__overview").GetAttributeAsync("data-cfx-x-grip"));
            await page.Mouse.DownAsync(); await page.Mouse.MoveAsync((float)(window.X + window.Width + overview.Width * .2), middle, new() { Steps = 4 }); await page.Mouse.UpAsync();
        });
        Assert.Equal(moved.GetProperty("minimum").GetDouble(), wider.GetProperty("minimum").GetDouble(), 7);
        Assert.True(wider.GetProperty("maximum").GetDouble() > moved.GetProperty("maximum").GetDouble() + 10);
        await AssertNativeTimeTicksAsync(page, ChartSeriesKind.Line, null, null, wider);

        // Tooltips and keyboard targets follow the window: the first reachable observation lies inside it.
        const string FocusedX = "()=>Number(document.activeElement.closest('[data-cfx-x]')?.dataset.cfxX)";
        await page.Locator(".cfx-stage svg [tabindex='0'][data-cfx-keyboard-component='data']").FocusAsync();
        Assert.InRange(await page.EvaluateAsync<double>(FocusedX), wider.GetProperty("minimum").GetDouble(), wider.GetProperty("maximum").GetDouble());
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.InRange(await page.EvaluateAsync<double>(FocusedX), wider.GetProperty("minimum").GetDouble(), wider.GetProperty("maximum").GetDouble());
        var readout = page.Locator(".cfx-tooltip[role='status']");
        Assert.True(await readout.IsVisibleAsync());
        Assert.Contains("Samples", await readout.InnerTextAsync());

        // SVG export carries the current window's ticks.
        var painted = await page.Locator("[data-cfx-browser-axis=x] text[data-cfx-axis-value]").AllTextContentsAsync();
        await page.Locator(Root).HoverAsync();
        var download = await page.RunAndWaitForDownloadAsync(() => page.Locator("[data-cfx-export=svg]").ClickAsync());
        var exported = XDocument.Load(await download.PathAsync() ?? throw new InvalidOperationException("No SVG export."));
        var exportedTicks = exported.Descendants().Where(node => (string?)node.Attribute("data-cfx-browser-axis") == "x")
            .SelectMany(axis => axis.Descendants().Where(node => node.Name.LocalName == "text" && node.Attribute("data-cfx-axis-value") != null))
            .Select(node => node.Value).ToArray();
        Assert.Equal(painted, exportedTicks);

        // The full-range button resets to the saved drawing and disables the scrollbar.
        var full = await NextWindowAsync(page, () => page.Locator("[data-cfx-x-full]").ClickAsync());
        Assert.InRange(full.GetProperty("minimum").GetDouble(), Day(-1), Day(0) + 1e-9);
        Assert.Equal(maximum, full.GetProperty("maximum").GetDouble(), 7);
        Assert.Equal(0, await page.Locator("[data-cfx-browser-axis]").CountAsync());
        Assert.True(await page.Locator("[data-cfx-x-range=position]").IsDisabledAsync());
        Assert.Equal("true", await page.Locator("[data-cfx-x-full]").GetAttributeAsync("aria-pressed"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorStaysHiddenForAChartItCannotWindowAndNamesTheReason() {
        if (!Enabled) return;
        var chart = TimeChart(ChartSeriesKind.Line, null, null);
        chart.Options.XAxis.LabelFormatter = value => "Day " + Math.Round(value);
        Assert.Contains(HtmlChartXNavigationSupport.DiagnoseStandalone(chart), issue => issue.Issue == HtmlChartXNavigationIssue.UnsupportedTimeAxis);
        await using var session = await OpenAsync(NavigatorPage(chart), 980, 800);
        var panel = session.Page.Locator("[data-cfx-x-navigation]");
        Assert.Equal("UnsupportedTimeAxis", await panel.GetAttributeAsync("data-cfx-x-standalone-issues"));
        Assert.False(await panel.IsVisibleAsync());
        Assert.Null(await session.Page.Locator(Root).GetAttributeAsync("data-cfx-standalone-projection"));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorDeclinesChartsWithSourceOverlays() {
        if (!Enabled) return;
        var chart = TimeChart(ChartSeriesKind.Line, null, null)
            .AddNote(new ChartPoint(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), 40), "Deployment");
        Assert.Contains(HtmlChartXNavigationSupport.DiagnoseStandalone(chart), issue => issue.Issue == HtmlChartXNavigationIssue.UnsupportedSourceOverlays);
        await using var session = await OpenAsync(NavigatorPage(chart), 980, 800);
        var panel = session.Page.Locator("[data-cfx-x-navigation]");
        Assert.Equal("UnsupportedSourceOverlays", await panel.GetAttributeAsync("data-cfx-x-standalone-issues"));
        Assert.False(await panel.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedNavigatorReprojectsAndRestoresReferenceGuides() {
        if (!Enabled) return;
        var chart = TimeChart(ChartSeriesKind.Line, null, null)
            .AddVerticalLine(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), "Deployment");
        Assert.Empty(HtmlChartXNavigationSupport.DiagnoseStandalone(chart));
        await using var session = await OpenAsync(NavigatorPage(chart), 980, 800);
        var page = session.Page;
        var line = page.Locator("[data-cfx-kind=VerticalLine][data-cfx-role=annotation]");
        Assert.True(await line.IsVisibleAsync());
        await NextWindowAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = "1W" }).ClickAsync());
        Assert.False(await line.IsVisibleAsync());
        await NextWindowAsync(page, () => page.Locator("[data-cfx-x-full]").ClickAsync());
        Assert.True(await line.IsVisibleAsync());
        AssertNoConsoleErrors(session);
    }
}
