using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Checks where card captions start and how much of them each graph surface shows.</summary>
[Trait("BrowserSuite", "Compatibility")]
public sealed class GraphCardLabelTests {
    private const string PolishName = "Główna usługa – Łódź";
    private const string LongName = "Primary directory service gateway for Warsaw";
    private const double CardLeft = -62 * 1.45;

    [Fact]
    public void TopologyCardsWithoutIconsShowTheirWholeNames() {
        var chart = TopologyChart.Create().Id("estate").Title("Estate").LayoutMode(TopologyLayoutMode.Layered)
            .AddAutoNode("gateway", "Gateway").AddAutoNode("core", "Core").AddAutoNode("storage", "Storage").AddAutoNode("reports", "Reports")
            .AddEdge("a", "gateway", "core").AddEdge("b", "core", "storage").AddEdge("c", "core", "reports");
        var labels = Captions(chart.ToGraphScene().ToGraphSvg());
        Assert.Equal(new[] { "Core", "Gateway", "Reports", "Storage" }, labels.Select(label => label.Value).OrderBy(text => text, StringComparer.Ordinal));
    }

    [Fact]
    public void CaptionsStartAtTheEdgeUnlessTheCardHasAnIconOrImage() {
        var labels = Captions(Scene().ToGraphSvg());
        Assert.Equal(CardLeft + 14, X(labels, "Gateway"), 3);
        Assert.Equal(CardLeft + 52, X(labels, "Storage"), 3);
        Assert.Equal(CardLeft + 52, X(labels, "Portrait"), 3);
        // The same Polish name fits a plain card and is shortened at its end beside an icon.
        Assert.Contains(labels, label => label.Value == PolishName);
        var shortened = labels.Single(label => label.Value != PolishName && Full(label) == PolishName).Value;
        AssertShortenedAtEnd(PolishName, shortened, 12);
    }

    [Fact]
    public void ShortenedNamesKeepTheirBeginningAndTheirFullText() {
        var svg = XDocument.Parse(Scene().ToGraphSvg());
        var label = Captions(svg.ToString()).Single(item => Full(item) == LongName);
        AssertShortenedAtEnd(LongName, label.Value, 18);
        var titles = svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "graph-node")
            .ToDictionary(node => (string)node.Attribute("data-node-id")!, node => node.Elements().FirstOrDefault(child => child.Name.LocalName == "title")?.Value);
        Assert.Equal(LongName, titles["long"]);
        Assert.Null(titles["plain"]);
    }

    [BrowserFact]
    public async Task PaintedCaptionsStayInsideTheirCards() {
        var html = Scene().ToGraphExplorerHtmlPage(options => { options.RenderBackend = HtmlGraphRenderBackend.Svg; options.PersistThemePreference = false; });
        await using var session = await OpenAsync(html, 1100, 760);
        await session.Page.WaitForFunctionAsync("()=>+document.querySelector('.cfx-graph-explorer').dataset.cfxGraphFitScale>0");
        var ends = await session.Page.EvaluateAsync<double[]>("()=>[...document.querySelectorAll('.cfx-graph-node-card-label')].map(t=>{const box=t.getBBox();return box.x+box.width;})");
        Assert.All(ends, end => Assert.True(end < -CardLeft, FormattableString.Invariant($"A caption ends at {end}")));
        AssertNoConsoleErrors(session);
    }

    [BrowserTheory]
    [InlineData(HtmlGraphRenderBackend.Svg)]
    [InlineData(HtmlGraphRenderBackend.Canvas)]
    [InlineData(HtmlGraphRenderBackend.WebGl)]
    public async Task EveryBackendMatchesTheServerCaptions(HtmlGraphRenderBackend backend) {
        var scene = Scene();
        // Canvas and WebGL paint captions with fillText, so record what reaches the context in card coordinates.
        const string recorder = "<script>window.__painted=[];const fill=CanvasRenderingContext2D.prototype.fillText;CanvasRenderingContext2D.prototype.fillText=function(t,x,y){window.__painted.push([t,x,y]);return fill.apply(this,arguments);};</script>";
        var html = scene.ToGraphExplorerHtmlPage(options => { options.RenderBackend = backend; options.PersistThemePreference = false; });
        await using var session = await OpenAsync(html.Insert(html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase) + 6, recorder), 1100, 760);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>+document.querySelector('.cfx-graph-explorer').dataset.cfxGraphFitScale>0");

        var expected = Captions(scene.ToGraphSvg()).Select(label => label.Value + "|" + (string)label.Attribute("x")!).OrderBy(text => text, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, await PaintedAsync(page, backend));
        Assert.Equal(expected, await ExportedAsync(page));

        // Removing an icon moves the caption to the edge; adding one moves it back beside the icon.
        await UpdateAsync(page, """{id:'icon',label:'Storage',shape:'box',card:true,x:620,y:80}""");
        Assert.Contains(StorageAt(14), await PaintedAsync(page, backend));
        Assert.Contains(StorageAt(14), await ExportedAsync(page));
        await UpdateAsync(page, """{id:'icon',label:'Storage',icon:'S',shape:'box',card:true,x:620,y:80}""");
        Assert.Contains(StorageAt(52), await PaintedAsync(page, backend));
        Assert.Contains(StorageAt(52), await ExportedAsync(page));

        Assert.Equal(LongName, await page.EvaluateAsync<string>("()=>document.querySelector('[data-cfx-role=graph-node][data-node-id=long]').getAttribute('aria-label')"));
        AssertNoConsoleErrors(session);
    }

    /// <summary>The browser and the server estimate text width separately, so each kind of character has to shorten alike.</summary>
    [BrowserFact]
    public async Task EveryKindOfCharacterShortensLikeTheServer() {
        // Full-width and ASCII letters and digits, Latin, Cyrillic and Georgian capitals, combining marks, CJK, spaces and surrogate pairs.
        var samples = new[] {
            "\uFF21", "\uFF41", "\uFF11", "\uA640", "\u01C5", "\u0141", "\u0142", "\u0416", "\u10A0", "\u0130", "e\u0301", "e\uFE20", "e\u20D7",
            "\u4E2D", "\u2E7F", "\u2E80", "\u3000x", "\u00A0x", "\U0001F600", "\U0001D400", "\U00010400",
            "A", "M", "m", "w", "i", "1", "7", "a", ".", "-", "x "
        };
        var scene = GraphScene.Create("card-characters", "Card characters");
        for (var index = 0; index < samples.Length; index++) {
            var (sample, column, row) = (samples[index], index % 6, index / 6);
            scene.AddNode("n" + index, string.Concat(Enumerable.Repeat(sample, 60)), node => {
                node.Shape = GraphNodeShape.Card; node.X = column * 220; node.Y = row * 120; node.SecondaryLabel = node.Label;
            });
        }
        scene.Options.Features = GraphSceneFeatures.Viewport | GraphSceneFeatures.Export | GraphSceneFeatures.IncrementalUpdates;

        var html = scene.ToGraphExplorerHtmlPage(options => { options.RenderBackend = HtmlGraphRenderBackend.Svg; options.PersistThemePreference = false; });
        await using var session = await OpenAsync(html, 1100, 760);
        await session.Page.WaitForFunctionAsync("()=>+document.querySelector('.cfx-graph-explorer').dataset.cfxGraphFitScale>0");
        var server = CardTexts(scene.ToGraphSvg());
        Assert.Equal(samples.Length * 2, server.Length);
        Assert.All(server, text => Assert.EndsWith("…", text, StringComparison.Ordinal));
        // The page opens with the server's captions, so clear them and send every node again to have the browser fit them.
        var measured = await session.Page.EvaluateAsync<int>("""
            ()=>{const root=document.querySelector('.cfx-graph-explorer'),nodes=[...root.querySelectorAll('[data-cfx-role=graph-node]')];
                const texts=()=>[...root.querySelectorAll('.cfx-graph-node-card-label,.cfx-graph-node-card-secondary')];
                texts().forEach(text=>text.textContent='');
                ChartForgeXGraphExplorer.update(root,{upsertNodes:nodes.map(n=>({id:n.dataset.nodeId,label:n.dataset.nodeLabel,secondaryLabel:n.dataset.nodeLabel,shape:'box',card:true,x:+n.dataset.nodeX,y:+n.dataset.nodeY}))});
                return texts().filter(text=>text.textContent).length;}
            """);
        Assert.Equal(server.Length, measured);
        Assert.Equal(server, CardTexts(await ExportAsync(session.Page)));
        AssertNoConsoleErrors(session);
    }

    [BrowserFact]
    public async Task HoveringAShortenedCardShowsItsFullName() {
        var html = Scene().ToGraphExplorerHtmlPage(options => { options.RenderBackend = HtmlGraphRenderBackend.Svg; options.PersistThemePreference = false; });
        await using var session = await OpenAsync(html, 1100, 760);
        var page = session.Page;
        await page.WaitForFunctionAsync("()=>+document.querySelector('.cfx-graph-explorer').dataset.cfxGraphFitScale>0");
        await HoverAsync(page, "long");
        await page.WaitForFunctionAsync("()=>document.querySelector('.cfx-graph-hover-tip')?.hidden===false");
        Assert.Equal(LongName, await page.Locator(".cfx-graph-hover-tip").TextContentAsync());
        await HoverAsync(page, "plain");
        await page.WaitForFunctionAsync("()=>document.querySelector('.cfx-graph-hover-tip').hidden");
        AssertNoConsoleErrors(session);
    }

    private static string StorageAt(double inset) => "Storage|" + Math.Round(CardLeft + inset, 3).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static async Task HoverAsync(Microsoft.Playwright.IPage page, string id) {
        var box = (await page.Locator("[data-cfx-role=graph-node][data-node-id=" + id + "]").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
    }

    private static Task UpdateAsync(Microsoft.Playwright.IPage page, string node) =>
        page.EvaluateAsync("()=>{window.__painted=[];ChartForgeXGraphExplorer.update(document.querySelector('.cfx-graph-explorer'),{upsertNodes:[" + node + "]});}");

    /// <summary>Reads each painted title with its offset from the card centre.</summary>
    private static async Task<string[]> PaintedAsync(Microsoft.Playwright.IPage page, HtmlGraphRenderBackend backend) {
        const string svg = "()=>[...document.querySelectorAll('.cfx-graph-node-card-label')].map(t=>t.textContent+'|'+Math.round(t.getAttribute('x')*1000)/1000)";
        const string canvas = """
            async()=>{await new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done)));
                const nodes=[...document.querySelectorAll('[data-cfx-role=graph-node]')].map(n=>({x:+n.dataset.nodeX,y:+n.dataset.nodeY}));
                const captions=new Map();
                window.__painted.forEach(([text,x,y])=>{const node=nodes.find(n=>Math.abs(n.y-5-y)<.01&&Math.abs(n.x-x)<90);
                    if(node)captions.set(node.x+','+node.y,text+'|'+Math.round((x-node.x)*1000)/1000);});
                return [...captions.values()];}
            """;
        return (await page.EvaluateAsync<string[]>(backend == HtmlGraphRenderBackend.Svg ? svg : canvas)).OrderBy(text => text, StringComparer.Ordinal).ToArray();
    }

    private static async Task<string[]> ExportedAsync(Microsoft.Playwright.IPage page) => Captions(await ExportAsync(page))
        .Select(label => label.Value + "|" + Math.Round((double)label.Attribute("x")!, 3).ToString(System.Globalization.CultureInfo.InvariantCulture))
        .OrderBy(text => text, StringComparer.Ordinal).ToArray();

    private static Task<string> ExportAsync(Microsoft.Playwright.IPage page) => page.EvaluateAsync<string>("""
        async()=>{const root=document.querySelector('.cfx-graph-explorer');let svg;
            root.addEventListener('cfxgraphexport',e=>{svg=e.detail.content;e.preventDefault();},{once:true});
            await ChartForgeXGraphExplorer.export(root,'svg');
            return svg;}
        """);

    /// <summary>Reads each card's title and subtitle, keyed by its full text so the drawing order does not matter.</summary>
    private static string[] CardTexts(string svg) => XDocument.Parse(svg).Descendants()
        .Where(element => ((string?)element.Attribute("class"))?.Contains("cfx-graph-node-card-", StringComparison.Ordinal) == true && element.Attribute("data-cfx-full-label") != null)
        .OrderBy(Full, StringComparer.Ordinal).ThenBy(element => (string)element.Attribute("class")!, StringComparer.Ordinal)
        .Select(element => element.Value).ToArray();

    private static void AssertShortenedAtEnd(string full, string shown, int minimumCharacters) {
        Assert.EndsWith("…", shown, StringComparison.Ordinal);
        Assert.StartsWith(shown[..^1], full, StringComparison.Ordinal);
        Assert.True(shown.Length > minimumCharacters, shown);
    }

    private static XElement[] Captions(string svg) => XDocument.Parse(svg).Descendants()
        .Where(element => ((string?)element.Attribute("class"))?.Contains("cfx-graph-node-card-label", StringComparison.Ordinal) == true).ToArray();

    private static string Full(XElement label) => (string)label.Attribute("data-cfx-full-label")!;

    private static double X(IEnumerable<XElement> labels, string text) => (double)labels.Single(label => label.Value == text).Attribute("x")!;

    private static GraphScene Scene() {
        var scene = GraphScene.Create("card-labels", "Card labels");
        void Card(string id, string label, double x, double y, Action<GraphSceneNode>? configure = null) => scene.AddNode(id, label, node => {
            node.Shape = GraphNodeShape.Card; node.X = x; node.Y = y; configure?.Invoke(node);
        });
        Card("plain", "Gateway", 200, 80);
        Card("icon", "Storage", 620, 80, node => node.IconText = "S");
        Card("image", "Portrait", 200, 220, node => node.ImageUrl = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='8' height='8'/%3E");
        Card("long", LongName, 620, 220);
        Card("wide", new string('m', 30), 200, 500);
        Card("polish", PolishName, 200, 360);
        Card("polish-icon", PolishName, 620, 360, node => node.IconText = "Ł");
        scene.Options.Features = GraphSceneFeatures.Viewport | GraphSceneFeatures.Selection | GraphSceneFeatures.Export | GraphSceneFeatures.IncrementalUpdates;
        return scene;
    }
}
