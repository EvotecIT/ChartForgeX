using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed partial class HtmlOwnedFontDeliveryTests {
    [Fact]
    public void CompletePagesCarryOneCopyOfEachBundledFaceTheyUse() {
        var captured = Convert.ToBase64String(ProductFont("Archivo", "ttf"));
        var web = Convert.ToBase64String(ProductFont("Archivo", "woff2"));
        var mono = Convert.ToBase64String(ProductFont("JetBrainsMono", "woff2"));
        var chart = Model("Archivo");
        foreach (var (name, html) in new[] {
            ("chart", chart.ToInteractiveHtmlPage()),
            ("dashboard", new HtmlInteractiveDashboardRenderer().RenderPage(new[] { chart, Model("Archivo") })),
            ("drill-down", chart.ToInteractiveHtmlPage(options => options.Drilldown.Add("H", Model("Archivo")))),
            ("topology", PageTopology().ToInteractiveHtmlPage()),
            ("report", PageTopology().PrepareReport(new TopologyReportOptions { MaximumNodesPerPage = 1 }).ToInteractiveHtmlPage()),
            ("sequence", PageSequence().ToInteractiveHtmlPage())
        }) {
            Assert.False(html.Contains(captured, StringComparison.Ordinal), name + " repeats the captured face.");
            Assert.True(html.Split(web).Length == 2, name + " should register the web face once.");
            Assert.False(html.Contains(mono, StringComparison.Ordinal), name + " has no monospace text.");
        }
        // Fragments and host-managed sections can't rely on the page around them.
        Assert.Contains(captured, chart.ToInteractiveHtmlFragment(), StringComparison.Ordinal);
        Assert.Contains(captured, new HtmlInteractiveChartRenderer().PrepareSection(chart).Html, StringComparison.Ordinal);

        Assert.Contains(mono, Model("'JetBrains Mono', Archivo").ToInteractiveHtmlPage(), StringComparison.Ordinal);
        var topology = PageTopology();
        topology.Scenarios.Add(new TopologyScenario { Id = "call", Label = "Call", Steps = { new TopologyScenarioStep { Id = "a", Payload = "{ }" } } });
        Assert.Contains(mono, topology.ToInteractiveHtmlPage(), StringComparison.Ordinal);
        // A label may mention a font without using it.
        Assert.DoesNotContain(mono, Model("Archivo").Title("JetBrains Mono").ToInteractiveHtmlPage(), StringComparison.Ordinal);
        Assert.DoesNotContain(mono, PageSequence().AddMessage("a", "b", "JetBrains Mono").ToInteractiveHtmlPage(), StringComparison.Ordinal);
        Assert.DoesNotContain(mono, PageTopology().Title("JetBrains Mono").ToInteractiveHtmlPage(), StringComparison.Ordinal);
        Assert.DoesNotContain(mono, new HtmlGraphExplorerRenderer().RenderPage(GraphScene.Create("map", "Map").AddNode("a", "JetBrains Mono")), StringComparison.Ordinal);
        // The controls around a drawing with fixed glyphs still take the theme's font.
        Assert.Contains(mono, new HtmlInteractiveTopologyRenderer { TextPresentation = HtmlChartTextPresentation.NativeContours }
            .RenderPage(PageTopology().Theme(VisualTheme.Graphite().WithFontFamily("JetBrains Mono"))), StringComparison.Ordinal);
        // So do the tooltips of drill-down children and diagrams.
        foreach (var family in new[] { "'JetBrains Mono', Archivo", "\"JetBrains Mono\", Archivo", "\"Archivo\", \"JetBrains Mono\"" })
            Assert.Contains(mono, chart.ToInteractiveHtmlPage(options => options.Drilldown.Add("H", Model(family), configure: child => child.TextPresentation = HtmlChartTextPresentation.NativeContours)), StringComparison.Ordinal);
        Assert.Contains(mono, FlowArtifact.Create("page-fonts").AddStep("a", "Gateway").ToInteractiveHtmlPage(new VisualRenderContext(
            theme: VisualTheme.Graphite().WithFontFamily("JetBrains Mono"), font: new FontSpec { Family = "Archivo" })), StringComparison.Ordinal);
        // Browser text carries no captured record, also when the drawing around it does.
        void AddChild(HtmlChartInteractionOptions options, string family) => options.Drilldown.Add("H", Model(family),
            configure: child => child.TextPresentation = HtmlChartTextPresentation.Browser);
        Assert.Contains(mono, chart.ToInteractiveHtmlPage(options => AddChild(options, "'JetBrains Mono', Archivo")), StringComparison.Ordinal);
        Assert.DoesNotContain(mono, chart.ToInteractiveHtmlPage(options => AddChild(options, "Archivo")), StringComparison.Ordinal);

        // Another file registered under a bundled name is not the page's face.
        FontRegistry.Register("Archivo", ProductFont("JetBrainsMono", "ttf"));
        var overridden = Model("Archivo").ToInteractiveHtmlPage();
        Assert.DoesNotContain("data-cfx-font-family=\"Archivo\"", overridden, StringComparison.Ordinal);
        Assert.DoesNotContain(web, overridden, StringComparison.Ordinal);
    }

    [Trait("Category", "Browser")]
    [Theory]
    [InlineData(360, HtmlChartTextPresentation.Automatic)]
    [InlineData(1000, HtmlChartTextPresentation.Automatic)]
    [InlineData(360, HtmlChartTextPresentation.Browser)]
    [InlineData(1000, HtmlChartTextPresentation.Browser)]
    public async Task CardAndHeadingArePlacedAgainOnceThePageFontShows(int width, HtmlChartTextPresentation text) {
        if (!InteractiveChartBrowser.Enabled) return;
        const string Frames = "for(let i=0;i<4;i++)await new Promise(requestAnimationFrame);";
        const string Card = "return document.querySelector('.cfx-frame').style.cssText+document.querySelector('.cfx-responsive-heading').style.cssText;";
        var chart = Chart.Create().Title("Checks").Size(640, 360).XLabels("Mon", "Tue").AddLine("Passed", ChartPoints.FromValues(4, 6));
        // The host serves the page font, and it arrives after the chart has been placed.
        var html = chart.ToInteractiveHtmlPage(options => {
            options.TextPresentation = text; options.IncludeResetButton = true; options.HostFontHashes = ChartFontAssets.WebFontHashes;
        }).Replace("</head>", "<style>@font-face{font-family:Archivo;font-weight:100 900;src:url(http://127.0.0.1/archivo.woff2)}</style></head>", StringComparison.Ordinal);
        var early = string.Empty;
        await using var session = await InteractiveChartBrowser.OpenAsync(html, width, 700, waitForOwnedFonts: false, configurePageAsync: page =>
            page.RouteAsync("**/archivo.woff2", async route => {
                await page.WaitForFunctionAsync("()=>document.querySelector('.cfx-frame')?.style.getPropertyValue('--cfx-card-pad-top')");
                early = await page.EvaluateAsync<string>("()=>{" + Card + "}");
                await route.FulfillAsync(new() { BodyBytes = ProductFont("Archivo", "woff2"), ContentType = "font/woff2", Headers = new Dictionary<string, string> { ["Access-Control-Allow-Origin"] = "*" } });
            }));
        var placed = await session.Page.EvaluateAsync<string>("async()=>{await document.fonts.ready;" + Frames + Card + "}");
        Assert.NotEqual(early, placed);
        Assert.Equal(await session.Page.EvaluateAsync<string>("async()=>{dispatchEvent(new Event('resize'));" + Frames + Card + "}"), placed);
    }

    [Theory]
    [InlineData("chart")]
    [InlineData("dashboard")]
    [InlineData("topology")]
    [InlineData("chip")]
    [InlineData("report")]
    [InlineData("sequence")]
    [InlineData("flow")]
    public void PagesRegisterAFaceThatOnlyOneTextRoleUses(string kind) {
        var role = new TextStyleOverride { FontFamily = "JetBrains Mono" };
        var chart = Model("Archivo");
        chart.Series[0].ShowDataLabels = true;
        chart.Series[0].PointDataLabelStyles.Add(role);
        var topology = PageTopology();
        if (kind == "topology") topology.Nodes[0].TextStyle = role;
        else topology.AddEdgeChip("ab", "12 ms");
        var sequence = PageSequence();
        sequence.Typography = new SequenceTypography(message: role);
        var html = kind switch {
            "chart" => chart.ToInteractiveHtmlPage(),
            "dashboard" => new HtmlInteractiveDashboardRenderer().RenderPage(new[] { Model("Archivo"), chart }),
            "report" => topology.PrepareReport(new TopologyReportOptions { MaximumNodesPerPage = 2 }).ToInteractiveHtmlPage(),
            "sequence" => sequence.ToInteractiveHtmlPage(),
            "flow" => FlowArtifact.Create("page-fonts").AddStep("a", "Gateway").ToInteractiveHtmlPage(new VisualRenderContext(font: new FontSpec { Family = "JetBrains Mono" })),
            _ => topology.ToInteractiveHtmlPage()
        };
        // Reports keep their drawings as escaped text.
        Assert.Matches("data-cfx-font-family=[^>]{1,8}JetBrains Mono", html);
        Assert.Contains(Convert.ToBase64String(ProductFont("JetBrainsMono", "woff2")), html, StringComparison.Ordinal);
    }

    private const string TextFaces = "()=>[...document.querySelectorAll('svg [data-cfx-owned-font-text]')].map(node=>({shown:getComputedStyle(node).display!=='none',family:getComputedStyle(node).fontFamily.replaceAll('\"','').split(',')[0]}))";

    [BrowserTheory]
    [InlineData("chart")]
    [InlineData("dashboard")]
    [InlineData("topology")]
    [InlineData("report")]
    [InlineData("sequence")]
    public async Task DrawingsUseTheFaceTheirPageRegisters(string kind) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await InteractiveChartBrowser.OpenAsync(PageHtml(kind), 1000, 760, waitForOwnedFonts: false);
        await session.Page.WaitForFunctionAsync("()=>{const nodes=[...document.querySelectorAll('svg [data-cfx-owned-font-text]')];return nodes.length>0&&nodes.every(node=>getComputedStyle(node).display!=='none')}");
        var faces = await session.Page.EvaluateAsync<JsonElement>(TextFaces);
        Assert.All(faces.EnumerateArray(), face => Assert.Equal("Archivo", face.GetProperty("family").GetString()));
        // The face is the page's own, not a second copy registered for the drawing.
        Assert.False(await session.Page.EvaluateAsync<bool>("()=>[...document.fonts].some(face=>face.family.includes('cfx-owned-'))"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData("chart")]
    [InlineData("topology")]
    [InlineData("sequence")]
    public async Task DrawingsKeepThePageFaceWhenAHostMovesThemIntoShadowRoots(string kind) {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await InteractiveChartBrowser.OpenAsync(PageHtml(kind), 1000, 760, waitForOwnedFonts: false);
        await session.Page.WaitForFunctionAsync("()=>{const nodes=[...document.querySelectorAll('svg [data-cfx-owned-font-text]')];return nodes.length>0&&nodes.every(node=>getComputedStyle(node).display!=='none')}");
        // The second move starts in a shadow root, and the closed one can't be found from the document.
        var families = await session.Page.EvaluateAsync<string[][]>("""
            async()=>{
                const root=document.querySelector('svg [data-cfx-owned-font-text]').closest('body>*'),seen=[];
                for(const mode of ['open','closed']){
                    const host=document.createElement('div');document.body.append(host);host.attachShadow({mode}).append(root);
                    await new Promise(requestAnimationFrame);
                    seen.push([...new Set([...root.querySelectorAll('svg [data-cfx-owned-font-text]')].map(node=>getComputedStyle(node).fontFamily.replaceAll('"','').split(',')[0]))]);
                }
                return seen;
            }
            """);
        Assert.Equal(new[] { new[] { "Archivo" }, new[] { "Archivo" } }, families);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task APageWhoseHostDoesNotServeThePromisedFontKeepsTheDrawnGlyphs() {
        if (!InteractiveChartBrowser.Enabled) return;
        var html = Model("Archivo").ToInteractiveHtmlPage(options => options.HostFontHashes = ChartFontAssets.WebFontHashes);
        await using var session = await InteractiveChartBrowser.OpenAsync(html, 1000, 760, waitForOwnedFonts: false);
        await session.Page.EvaluateAsync("async()=>{await document.fonts.ready;await new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done)))}");
        var faces = await session.Page.EvaluateAsync<JsonElement>(TextFaces);
        Assert.NotEmpty(faces.EnumerateArray());
        Assert.All(faces.EnumerateArray(), face => Assert.False(face.GetProperty("shown").GetBoolean()));
        Assert.True(await session.Page.EvaluateAsync<bool>("()=>[...document.querySelectorAll('[data-cfx-owned-font-native]')].every(ink=>getComputedStyle(ink).display!=='none'&&ink.getBoundingClientRect().width>0)"));
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HostUpdatesKeepReadableTextOnAPageWithSharedFonts(bool transition) {
        if (!InteractiveChartBrowser.Enabled) return;
        var renderer = new HtmlInteractiveChartRenderer();
        void Configure(HtmlChartInteractionOptions options) => options.Interaction.ChartId = "shared-font";
        await using var session = await InteractiveChartBrowser.OpenAsync(renderer.RenderPage(Model("Archivo"), Configure), 1000, 760, waitForOwnedFonts: false);
        const string shown = "()=>{const nodes=[...document.querySelectorAll('.cfx-stage [data-cfx-owned-font-text]')];return nodes.length>0&&nodes.every(node=>getComputedStyle(node).display!=='none')}";
        await session.Page.WaitForFunctionAsync(shown);
        var next = renderer.PrepareSection(Model("Archivo").Title("Updated title"), configure: Configure);
        // A full section brings its own bytes. A prepared transition's section names the font it expects the page to have.
        await session.Page.EvaluateAsync("html=>{ChartForgeXCharts.get(document.querySelector('.cfx-interactive-chart')).update(html)}", transition ? next.TransitionHtml : next.Html);
        await session.Page.WaitForFunctionAsync("()=>document.querySelector('.cfx-stage svg').textContent.includes('Updated title')");
        await session.Page.WaitForFunctionAsync(shown);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
    }

    private static string PageHtml(string kind) => kind switch {
        "chart" => Model("Archivo").ToInteractiveHtmlPage(),
        "dashboard" => new HtmlInteractiveDashboardRenderer().RenderPage(new[] { Model("Archivo"), Model("Archivo") }),
        "topology" => PageTopology().ToInteractiveHtmlPage(),
        "report" => PageTopology().PrepareReport(new TopologyReportOptions { MaximumNodesPerPage = 1 }).ToInteractiveHtmlPage(),
        "sequence" => PageSequence().ToInteractiveHtmlPage(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static TopologyChart PageTopology() => TopologyChart.Create().Id("page-fonts").Title("Page fonts").Viewport(new TopologyViewport(720, 420, 24))
        .AddNode("a", "Gateway", 40, 60, width: 180, height: 72).AddNode("b", "Archive", 400, 60, width: 180, height: 72).AddEdge("ab", "a", "b");

    private static GraphScene PageGraph() => GraphScene.Create("page-fonts", "Page fonts").AddNode("a", "Gateway");

    private static SequenceArtifact PageSequence() => SequenceArtifact.Create("page-fonts").AddParticipant("a", "Gateway")
        .AddParticipant("b", "Archive").AddMessage("a", "b", "Save");
}
