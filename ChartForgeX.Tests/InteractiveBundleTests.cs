using System.IO.Compression;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using HtmlTinkerX;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

[Trait("BrowserSuite", "Compatibility")]
public sealed class InteractiveBundleTests {
    [Theory]
    // The report runtimes grew by about 7.5 KiB raw (2.5 KiB gzip) when saved stacks learned to restack on legend toggles,
    // and by about 2.6 KiB raw (1 KiB gzip) when saved windows learned zoned and culture calendars, symmetric-log and
    // horizontal secondary axes. Dense-chart hover and zoom (a per-chart pointer model, incremental hover and the eased
    // zoom transform) added about 2.5 KiB raw (1.1 KiB gzip) to the core reader and 6.3 KiB raw (2.5 KiB gzip) to the others.
    // Re-ticking saved windows with authored tick steps, explicit values, minor grids and spacing bounds added about 1.3 KiB raw (0.4 KiB gzip) to the report runtimes; with the saved-page hover model that left them about 0.2 KiB raw over, so both raw budgets moved up 1 KiB, and the full gzip budget moved up 1 KiB for the same 0.1 KiB overlap.
    // Dense-chart binding and zoom speed (shared interactive targets, keyboard availability reused across window repaints,
    // paused change watches while a window repaint moves every mark) added about 0.4 KiB raw to the core reader and 1.8 KiB raw
    // (0.6 KiB gzip) to the others; the three raw budgets and the standalone gzip budget moved up 1 KiB.
    // Crossing a dense line and zooming it now touch only the observations they read (10,000-point hover p95 about 300 ms to
    // 55 ms, 50,000-point zoom about 45% faster); the series hand-off, summary-only hover repaint and translated observations
    // added about 0.9 KiB raw to the report runtimes, so both report raw budgets moved up 1 KiB.
    // Hiding the tick captions under the crosshair value pills added about 0.6 KiB raw (0.2 KiB gzip) to every runtime; the
    // report runtimes had under 0.1 KiB left of each, so both report raw and gzip budgets moved up 1 KiB.
    // Restoring strict-CSP styles through the CSS object model (adapter-shared.js) added about 0.6 KiB raw to every runtime;
    // each raw budget and the tooltip reader's gzip budget moved up 1 KiB. Restoring them in adaptive templates and element
    // updates added about 0.2 KiB more, so the report raw budgets moved up another 1 KiB. Keeping host inline values,
    // reading imported sheets and dropping the guide with a delayed tooltip moved the tooltip reader's raw budget up 1 KiB.
    // Dense drawings share delegated binding and lazy marker cleanup across the tooltip and report runtimes.
    // The crosshair watching its own mark, so it goes with a mark hidden under a still pointer without a shown tooltip,
    // added about 0.6 KiB raw (0.2 KiB gzip) to every runtime; each had under 0.1 KiB raw left, so the three raw budgets and the full gzip budget moved up 1 KiB.
    // Rebuilding long mark runs from columns (04-packed-marks.js) added 1.8 KiB raw (0.8 KiB gzip) to every runtime and removes about 230 bytes of
    // markup per point, so the three raw budgets moved up 2 KiB and the gzip budgets 1 KiB.
    [InlineData(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips, 111 * 1024, 36 * 1024)]
    // The report runtimes also include the saved navigator and viewport guides, drill-down hooks,
    // and detached export styles. PDF capture, dialog support and schedule editing share these readers.
    // Leave room for gzip encoder differences across .NET runtimes and runner platforms.
    [InlineData(HtmlChartRuntime.Standalone, ChartInteractionFeatures.ReportReview, 318 * 1024 + 512, 99 * 1024 + 448)]
    // Lane-group setup, focus and expanded downloads also add about 0.6 KiB to the full runtime, and host PDF faces add 0.5 KiB raw.
    // Copied colours that follow a theme switch, except where a host stylesheet overrides them, add about 0.1 KiB to both.
    [InlineData(HtmlChartRuntime.Full, ChartInteractionFeatures.ReportReview, 388 * 1024 + 512, 119 * 1024 + 512)]
    public void EmittedRuntimeFitsRawAndGzipBudgets(HtmlChartRuntime runtime, ChartInteractionFeatures features, int rawBudget, int gzipBudget) {
        var asset = HtmlInteractiveAssetFiles.ChartScriptFor(runtime, features);
        var bytes = Encoding.UTF8.GetBytes(asset.Content);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(bytes.Length <= rawBudget, $"{runtime}/{features}: {bytes.Length} raw bytes exceeds {rawBudget}.");
        Assert.True(output.Length <= gzipBudget, $"{runtime}/{features}: {output.Length} gzip bytes exceeds {gzipBudget}.");

        var page = Chart.Create().AddLine("Requests", ChartPoints.FromValues(2, 7, 4)).ToInteractiveHtmlPage(options => {
            options.Runtime = runtime;
            options.Interaction.Features = features;
        });
        Assert.Contains(asset.Content, page);
        Assert.DoesNotContain("<script src=", page);
        if (runtime == HtmlChartRuntime.Full) Assert.Equal(HtmlInteractiveChartRenderer.Script, asset.Content);
        if (runtime == HtmlChartRuntime.Standalone && features == ChartInteractionFeatures.Tooltips) {
            Assert.DoesNotContain("ChartForgeX.nativeTextExport", asset.Content);
            Assert.DoesNotContain("connectNative", asset.Content);
            Assert.True(bytes.Length < Encoding.UTF8.GetByteCount(HtmlInteractiveAssetFiles.ChartScript.Content) / 3);
        }
    }

    // Optional behaviour ships beside the runtimes; each bundle has its own budget so the runtimes do not absorb it.
    [Theory]
    [InlineData("motion", 4 * 1024, 2 * 1024)]
    [InlineData("data", 12 * 1024 + 512, 5376)] // CSV/JSON, edited lane metadata, dialog menus, OfficeIMO export dispatch and per-family measures (1.8 KiB raw)
    [InlineData("pdf", 5888, 2752)] // PDF fonts, cancellable face loading, text preflight and font-neutral labels
    [InlineData("isolate", 2 * 1024, 1024)]
    [InlineData("hierarchy", 8 * 1024, 3 * 1024)]
    [InlineData("drilldown", 6 * 1024, 3 * 1024)]
    [InlineData("schedule", 10 * 1024, 4 * 1024)] // Nested lane groups and classic Gantt sections
    [InlineData("schedule-edit", 27 * 1024, 10 * 1024 + 512)] // Lane items, classic tasks with connector routing, and state segments
    [InlineData("shared-legend", 1792, 896)]
    public void FeatureBundlesFitTheirOwnBudgetsAndShipOnlyWhenDeclared(string name, int rawBudget, int gzipBudget) {
        var asset = HtmlInteractiveAssetFiles.ChartFeatureScripts.Single(file => file.FileName.StartsWith("cfx-feature-" + name + ".", StringComparison.Ordinal));
        var bytes = Encoding.UTF8.GetBytes(asset.Content);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(bytes.Length <= rawBudget, $"{name}: {bytes.Length} raw bytes exceeds {rawBudget}.");
        Assert.True(output.Length <= gzipBudget, $"{name}: {output.Length} gzip bytes exceeds {gzipBudget}.");
        Assert.DoesNotContain(asset.Content, HtmlInteractiveAssetFiles.ChartScript.Content);

        var line = Chart.Create().AddLine("Requests", ChartPoints.FromValues(2, 7, 4));
        var core = line.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
        });
        Assert.DoesNotContain("data-cfx-feature=", core);
        var declared = name == "shared-legend" ? new[] { line }.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true)
            : (name == "hierarchy" ? Chart.Create().AddTreemap("Spend", new[] { new ChartHierarchyItem("ops", "Ops", value: 3), new ChartHierarchyItem("dev", "Dev", value: 5) })
                : name == "drilldown" ? Chart.Create().XLabels("Mon", "Tue", "Wed").AddLine("Requests", ChartPoints.FromValues(2, 7, 4))
                : name == "schedule" ? LaneGroupTests.SiteServiceHosts() : name == "schedule-edit" ? ScheduleEditStateTests.Plan() : line)
            .ToInteractiveHtmlPage(options => {
                options.Interaction.Enable(ChartInteractionFeatures.Export);
                options.IncludeContextMenu = name == "data";
                options.Motion.Enabled = name == "motion";
                options.ScheduleEditing.Enabled = name == "schedule-edit";
                if (name == "drilldown") options.Drilldown.AddOnDemand("Tue");
            });
        Assert.Contains("data-cfx-feature=\"" + name + "\"", declared);
        Assert.Contains(asset.Content, declared);
    }

    // Flow and sequence pages inline the shared adapter lifetime and owned-font helpers with their small exploration runtime.
    // Scrolling narrow drawings to the reached item, with a shade on each side that continues, raised the runtime to 41.5 KiB raw / 12.1 KiB gzip.
    [Fact]
    public void DiagramRuntimeFitsRawAndGzipBudgetsAndShipsOnlyWithDiagramPages() {
        var bytes = Encoding.UTF8.GetBytes(HtmlDiagramAssets.Script);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(bytes.Length <= 43 * 1024, $"diagram: {bytes.Length} raw bytes exceeds the budget.");
        Assert.True(output.Length <= 13 * 1024, $"diagram: {output.Length} gzip bytes exceeds the budget.");
        Assert.Contains(HtmlDiagramAssets.Script, FlowRecipe.Create().ToInteractiveHtmlPage());
        Assert.DoesNotContain("ChartForgeX.diagramInteraction", Chart.Create().AddLine("Requests", ChartPoints.FromValues(2, 7, 4)).ToInteractiveHtmlPage());
    }

    // Topology and graph Explorer pages inline their own runtimes, so each gets a budget that makes growth a deliberate change.
    // Measured on 9 November 2026: topology 156.8 KiB raw / 32.7 KiB gzip, Explorer 427.9 KiB raw / 95.8 KiB gzip.
    // Node and edge hover text plus edge arrow shapes, middle arrows and hover/selection widths raised the Explorer from 422.5 / 93.9 KiB.
    // Collapsible sibling cards, edge chips and evidence in the selection panel raised topology to 165.3 KiB raw on 16 November 2026.
    // Card node images and the initial layout progress bar raised the Explorer to 433.2 KiB raw / 97.1 KiB gzip (Windows CRLF checkout) on 19 November 2026.
    [Theory]
    // Strict-CSP style restoration, including adaptive templates: about 1.1 KiB raw and 0.3 KiB gzip in the unoptimized
    // topology runtime, 1.4 KiB raw in the explorer once imported sheets and host inline values are handled. Placement and
    // legacy scenario keys add about 0.6 KiB raw to the topology runtime, and following node links by keyboard and pointer hit areas about 2.6 KiB; keeping groups and edges out of the tab order
    // and cycling a node's related items about 2.6 KiB. Carrying selection across cluster collapse and the host cluster
    // command add about 2.6 KiB raw to the explorer.
    // Preserving split page styles adds about 0.9 KiB raw to topology exports and 1.3 KiB to graph exports.
    // Letting the physics worker run ahead, painting its batches once per frame, pacing slow paints and moving only the changed
    // SVG nodes and their edges add about 5.5 KiB raw and 1.1 KiB gzip to the explorer. Running main-thread solver ticks
    // in a per-frame budget with one paced paint per frame adds about 6 KiB raw.
    // Narrow layouts that share scenario links with the authored drawing and export it with the narrow drawing's state
    // raise topology to about 184.1 KiB raw and 40.3 KiB gzip.
    // Saving, checking and restoring physics settings, and resetting them or the layout, add about 11.5 KiB raw and
    // 3 KiB gzip to the explorer.
    [InlineData("topology", 186 * 1024, 41 * 1024)]
    [InlineData("explorer", 467 * 1024, 106 * 1024)]
    public void TopologyAndExplorerRuntimesFitRawAndGzipBudgetsAsShipped(string runtime, int rawBudget, int gzipBudget) {
        var topology = TopologyChart.Create().Id("budget").AddAutoNode("a", "Edge").AddAutoNode("b", "Core").AddEdge("a-b", "a", "b");
        var (script, page) = runtime == "topology"
            ? (HtmlInteractiveTopologyRenderer.Script(), topology.ToInteractiveHtmlPage())
            : (HtmlGraphExplorerRenderer.Script, topology.ToGraphExplorerHtmlPage());
        var bytes = Encoding.UTF8.GetBytes(script);
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(bytes.Length <= rawBudget, $"{runtime}: {bytes.Length} raw bytes exceeds {rawBudget}.");
        Assert.True(output.Length <= gzipBudget, $"{runtime}: {output.Length} gzip bytes exceeds {gzipBudget}.");
        Assert.Contains(script, page);
    }

    [Fact]
    public void ExternalPagesNameFeatureBundlesForLazyLoadingInsteadOfEmbeddingThem() {
        var page = Chart.Create().AddLine("Requests", ChartPoints.FromValues(2, 7, 4)).ToInteractiveHtmlPage(options => {
            options.IncludeContextMenu = true;
            options.ExternalAssets = new HtmlAssetReferences("assets");
        });
        var data = HtmlInteractiveAssetFiles.ChartFeatureScripts.Single(file => file.FileName.StartsWith("cfx-feature-data.", StringComparison.Ordinal));
        Assert.DoesNotContain(data.Content, page);
        Assert.Contains("assets/" + data.FileName, page);
        Assert.Contains(data, HtmlInteractiveAssetFiles.Charts());
        var reader = new HtmlChartInteractionOptions { Runtime = HtmlChartRuntime.Standalone };
        reader.Interaction.Features = ChartInteractionFeatures.Tooltips;
        Assert.DoesNotContain(data, HtmlInteractiveAssetFiles.Charts(reader));
    }

    [Fact]
    public void ExternalReferencesAndFragmentsUseTheSameDeclaredRuntime() {
        var chart = Chart.Create().AddLine("Requests", ChartPoints.FromValues(2, 7, 4));
        var core = HtmlInteractiveAssetFiles.ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips);
        var page = chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
            options.ExternalAssets = new HtmlAssetReferences("assets");
        });
        Assert.Contains(core.FileName, page);
        Assert.Equal(core.Content, HtmlInteractiveAssetFiles.Charts(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips)[1].Content);
        Assert.DoesNotContain(HtmlInteractiveAssetFiles.ChartScript.FileName, page);
        Assert.Contains(core.Content, chart.ToInteractiveHtmlFragment(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = ChartInteractionFeatures.Tooltips;
        }));
        Assert.Equal(HtmlInteractiveAssetFiles.ChartScript.Content,
            HtmlInteractiveAssetFiles.ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips, adaptive: true).Content);
    }

    [Theory]
    [InlineData(ChartInteractionFeatures.Tooltips)]
    [InlineData(ChartInteractionFeatures.ReportReview)]
    public void SharedAssetsIncludeTheEffectiveRuntimeForAStandaloneScheduleEditor(ChartInteractionFeatures features) {
        var chart = ScheduleEditStateTests.Plan();
        void Configure(HtmlChartInteractionOptions options) {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = features;
            options.ExternalAssets = new HtmlAssetReferences("assets");
            options.ScheduleEditing.Enabled = true;
        }
        var shared = new HtmlChartInteractionOptions();
        Configure(shared);
        var assets = HtmlInteractiveAssetFiles.Charts(chart, shared);
        var page = chart.ToInteractiveHtmlPage(Configure);
        var feature = assets.Single(file => file.FileName.StartsWith("cfx-feature-schedule-edit.", StringComparison.Ordinal));
        Assert.Contains("assets/" + HtmlInteractiveAssetFiles.ChartScript.FileName, page);
        Assert.Contains("assets/" + feature.FileName, page);
        Assert.Contains(HtmlInteractiveAssetFiles.ChartScript, assets);
        var sharedWithoutChart = HtmlInteractiveAssetFiles.Charts(shared);
        Assert.Contains(HtmlInteractiveAssetFiles.ChartScript, sharedWithoutChart);
        Assert.Contains(feature, sharedWithoutChart);
        shared.ScheduleEditing.Enabled = false;
        Assert.DoesNotContain(HtmlInteractiveAssetFiles.ChartScript, HtmlInteractiveAssetFiles.Charts(chart, shared));
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavedStandalonePageRunsDeclaredInteractionsWithNetworkBlocked(bool review) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(600, 360).XLabels("Mon", "Tue", "Wed")
            .AddLine("Requests", ChartPoints.FromValues(2, 7, 4))
            .AddLine("Previous", ChartPoints.FromValues(1, 3, 2));
        var html = chart.ToInteractiveHtmlPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone;
            options.Interaction.Features = review ? ChartInteractionFeatures.ReportReview : ChartInteractionFeatures.Tooltips;
            options.TextPresentation = HtmlChartTextPresentation.Browser;
        });
        var requests = new List<string>();
        await using var session = await OpenAsync(html, configurePageAsync: async page => {
            page.Request += (_, request) => requests.Add(request.Url);
            await page.RouteAsync("**/*", route => route.AbortAsync());
        });
        var browser = session.Page;
        await MoveToAsync(browser, Point(0, 1));
        Assert.True(await browser.Locator(".cfx-tooltip").IsVisibleAsync());
        Assert.Contains("Tue", await TooltipTextAsync(browser));
        if (review) {
            await browser.Locator(Point(0, 1)).ClickAsync();
            Assert.True(await browser.Locator(Point(0, 1)).EvaluateAsync<bool>("node => node.classList.contains('cfx-selected')"));
            await browser.Locator(Legend(0)).ClickAsync();
            Assert.True(await browser.Locator(Legend(0)).EvaluateAsync<bool>("node => node.getAttribute('aria-pressed') === 'false' || node.dataset.cfxMuted === 'true' || node.classList.contains('cfx-series-muted')"));
        }
        Assert.Empty(requests);
        Assert.False(await browser.EvaluateAsync<bool>("() => !!window.ChartForgeXCharts"));
        AssertNoConsoleErrors(session);
    }

    private static Task<HtmlBrowserSession> OpenCoreReaderAsync() {
        var html = Chart.Create().Size(600, 360).XLabels("Mon", "Tue", "Wed")
            .AddLine("Requests", ChartPoints.FromValues(2, 7, 4))
            .AddLine("Previous", ChartPoints.FromValues(1, 3, 2))
            .ToInteractiveHtmlPage(options => {
                options.Runtime = HtmlChartRuntime.Standalone;
                options.Interaction.Features = ChartInteractionFeatures.Tooltips | ChartInteractionFeatures.KeyboardNavigation | ChartInteractionFeatures.Crosshair;
                options.TextPresentation = HtmlChartTextPresentation.Browser;
            });
        Assert.Contains(HtmlInteractiveAssetFiles.ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips).Content, html);
        return OpenAsync(html);
    }

    private static Task<bool> FocusedAsync(IPage page, string selector) =>
        page.EvaluateAsync<bool>("selector => document.activeElement === document.querySelector(selector)", selector);

    [BrowserFact]
    public async Task SavedCoreReaderTraversesLegendThenPlotWithArrowKeysAndAnnouncesTheReadout() {
        if (!Enabled) return;
        await using var session = await OpenCoreReaderAsync();
        var page = session.Page;
        Assert.Equal("core", await page.EvaluateAsync<string>("() => document.querySelector('.cfx-interactive-chart')[Symbol.for('ChartForgeX.chartRuntime')].kind"));
        Assert.Equal(1, await page.Locator(".cfx-stage svg [tabindex='0'][data-cfx-keyboard-component='data']").CountAsync());

        await page.Keyboard.PressAsync("Tab");
        Assert.True(await FocusedAsync(page, Legend(0)));
        await page.Keyboard.PressAsync("ArrowRight");
        Assert.True(await FocusedAsync(page, Legend(1)));
        await page.Keyboard.PressAsync("Tab");
        Assert.True(await FocusedAsync(page, Point(0, 0)));
        var status = page.Locator(".cfx-tooltip[role='status'][aria-live='polite']");
        Assert.True(await status.IsVisibleAsync());
        Assert.Contains("Mon", await status.InnerTextAsync());

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.True(await FocusedAsync(page, Point(0, 1)));
        Assert.Matches("Tue[\\s\\S]*Requests[\\s\\S]*7", await status.InnerTextAsync());
        await page.Keyboard.PressAsync("ArrowDown");
        Assert.True(await FocusedAsync(page, Point(1, 1)));
        Assert.Matches("Previous[\\s\\S]*3", await status.InnerTextAsync());
        await page.Keyboard.PressAsync("End");
        Assert.True(await FocusedAsync(page, Point(1, 2)));
        await page.Keyboard.PressAsync("Home");
        Assert.True(await FocusedAsync(page, Point(1, 0)));
        Assert.Equal(1, await page.Locator(".cfx-stage svg [tabindex='0'][data-cfx-keyboard-component='data']").CountAsync());

        await page.Keyboard.PressAsync("Escape");
        await status.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Hidden });
        await page.Keyboard.PressAsync("Shift+Tab");
        Assert.True(await FocusedAsync(page, Legend(1)));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task SavedCoreReaderPutsTheFocusedValuesAtTheAxisEdges() {
        if (!Enabled) return;
        await using var session = await OpenCoreReaderAsync();
        var page = session.Page;
        await FocusWithKeyboardAsync(page, page.Locator(Point(0, 1)));
        var crosshair = page.Locator(".cfx-crosshair");
        Assert.True(await crosshair.IsVisibleAsync());
        Assert.Equal("Tue", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=x]").InnerTextAsync());
        Assert.Equal("7", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=y]").InnerTextAsync());
        Assert.Matches("Tue[\\s\\S]*7", await TooltipTextAsync(page));
        var edges = await page.EvaluateAsync<bool>("""
            () => {
              const plot = document.querySelector('.cfx-crosshair').getBoundingClientRect();
              const x = document.querySelector('[data-cfx-axis-value=x]').getBoundingClientRect();
              const y = document.querySelector('[data-cfx-axis-value=y]').getBoundingClientRect();
              return x.top >= plot.bottom && y.right <= plot.left;
            }
            """);
        Assert.True(edges, "The X value sits below the plot and the Y value left of it.");

        await page.Keyboard.PressAsync("ArrowRight");
        Assert.Equal("Wed", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=x]").InnerTextAsync());
        Assert.Equal("4", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=y]").InnerTextAsync());
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await crosshair.IsVisibleAsync());

        await MoveToAsync(page, Point(1, 0));
        Assert.Equal("Mon", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=x]").InnerTextAsync());
        Assert.Equal("1", await page.Locator(".cfx-crosshair__axis-value[data-cfx-axis-value=y]").InnerTextAsync());
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task MixedFragmentRuntimesUpgradeReadersAndKeepOneOwnerPerRoot() {
        if (!Enabled) return;
        var html = Chart.Create().Size(600, 360).AddLine("Requests", ChartPoints.FromValues(2, 7, 4))
            .ToInteractiveHtmlFragment(options => {
                options.Runtime = HtmlChartRuntime.Standalone;
                options.Interaction.Features = ChartInteractionFeatures.Tooltips;
                options.TextPresentation = HtmlChartTextPresentation.Browser;
            });
        await using var session = await OpenAsync(html);
        var page = session.Page;
        await page.EvaluateAsync("""
            () => {
              const root = document.querySelector('.cfx-interactive-chart');
              window.hoverCount = 0;
              root.addEventListener('cfxhover', () => window.hoverCount++);
            }
            """);
        async Task AssertOneHoverAsync(string? readerKind) {
            var result = await page.EvaluateAsync<int>("""
                selector => {
                  window.hoverCount = 0;
                  document.querySelector(selector).dispatchEvent(new PointerEvent('pointerenter', { pointerId: 1 }));
                  return window.hoverCount;
                }
                """, Point(0, 1));
            Assert.True(result == 1, $"{readerKind ?? "full"} runtime emitted {result} hover events; expected one owner per root.");
            Assert.Equal(readerKind, await page.EvaluateAsync<string?>("() => document.querySelector('.cfx-interactive-chart')[Symbol.for('ChartForgeX.chartRuntime')]?.kind ?? null"));
        }
        await AssertOneHoverAsync("core");
        var reader = HtmlInteractiveAssetFiles.ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.ReportReview);
        await page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = reader.Content });
        await AssertOneHoverAsync("standalone");
        await page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = HtmlInteractiveAssetFiles.ChartScript.Content });
        await AssertOneHoverAsync(null);
        Assert.True(await page.EvaluateAsync<bool>("() => !!ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart'))"));
        foreach (var asset in new[] { reader, HtmlInteractiveAssetFiles.ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips) }) {
            await page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = asset.Content });
            await AssertOneHoverAsync(null);
        }
        await page.EvaluateAsync("() => { const root = document.querySelector('.cfx-interactive-chart'); ChartForgeXCharts.get(root).dispose(); ChartForgeXCharts.mount(root); }");
        await AssertOneHoverAsync(null);
        AssertNoConsoleErrors(session);
    }
}
