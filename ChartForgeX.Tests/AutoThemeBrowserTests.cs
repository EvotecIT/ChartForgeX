using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

public sealed class AutoThemeBrowserTests {
    private static Chart Line(ThemeMode mode) => Chart.Create().Size(480, 300).ThemeMode(mode).Title("Orders")
        .AddLine("Orders", new[] { new ChartPoint(1, 3), new ChartPoint(2, 5), new ChartPoint(3, 4) });

    private static TopologyChart Topology(ThemeMode mode) => TopologyChart.Create().Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(640, 240, 20))
        .AddNode("a", "API", 80, 100).AddNode("b", "Worker", 340, 100).AddEdge("ab", "a", "b", "calls");

    private static string Page(ThemeMode mode, string head = "") =>
        "<!doctype html><html><head><style>body{margin:0}" + head + "</style></head><body>"
        + "<div id='static'>" + new HtmlChartRenderer().RenderFragment(Line(mode)) + "</div>"
        + "<div id='interactive'>" + new HtmlInteractiveChartRenderer().RenderFragment(Line(mode)) + "</div>"
        + "<div id='topology'>" + Topology(mode).ToHtmlFragment() + "</div></body></html>";

    // The colours a viewer sees: the frame card, the series line, the topology canvas and node cards.
    private const string Probe = @"() => {
        const paint = (root, selector, property) => { const node = document.querySelector(root + ' ' + selector); return node ? getComputedStyle(node)[property] : 'missing'; };
        return [
            paint('#static', '[data-cfx-role=""frame-card""]', 'fill'), paint('#static', '[data-cfx-role=""line""]', 'stroke'),
            paint('#interactive', '[data-cfx-role=""frame-card""]', 'fill'), paint('#interactive', '[data-cfx-role=""line""]', 'stroke'),
            paint('#topology', 'svg rect', 'fill'), paint('#topology', '[data-node-id=""a""] rect', 'fill'), paint('#topology', '[data-node-id=""a""] text', 'fill')
        ];
    }";

    private static async Task<string[]> PaintsAsync(string html, ColorScheme scheme) {
        await using var session = await OpenAsync(html, 760, 1200);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = scheme });
        return await session.Page.EvaluateAsync<string[]>(Probe);
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AutoHtmlPaintsTheColoursOfTheViewersScheme(bool dark) {
        if (!Enabled) return;
        var scheme = dark ? ColorScheme.Dark : ColorScheme.Light;
        var expected = await PaintsAsync(Page(dark ? ThemeMode.Dark : ThemeMode.Light), scheme);
        var actual = await PaintsAsync(Page(ThemeMode.Auto), scheme);
        Assert.DoesNotContain("missing", expected);
        Assert.Equal(expected, actual);
        // The explicit opposite mode does not follow the viewer.
        Assert.NotEqual(expected, await PaintsAsync(Page(dark ? ThemeMode.Light : ThemeMode.Dark), scheme));
    }

    [BrowserTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedDesignRolesOfTheHostPageWinOverAutoColours(bool dark) {
        if (!Enabled) return;
        var paints = await PaintsAsync(Page(ThemeMode.Auto, ":root{--hfx-color-surface-card:#123456;--hfx-color-chart-series-1:#AA3300}"),
            dark ? ColorScheme.Dark : ColorScheme.Light);
        Assert.Equal("rgb(18, 52, 86)", paints[0]);
        Assert.Equal("rgb(170, 51, 0)", paints[1]);
        Assert.Equal("rgb(18, 52, 86)", paints[2]);
    }

    // A host page with a theme switch of its own decides the mode, whatever scheme the viewer's system prefers.
    [BrowserTheory]
    [InlineData(false, "rgb(0, 0, 0)")]
    [InlineData(true, "rgb(255, 255, 255)")]
    public async Task MarkTextFollowsTheModeTheHostPageShows(bool dark, string expected) {
        if (!Enabled) return;
        var chart = Chart.Create().Size(480, 300).ThemeMode(ThemeMode.Auto).DataLabels()
            .AddTileMap("Users", ChartTileMapCatalog.Get("us-states"), new[] { new ChartRegionMapItem("CA", 5) });
        chart.Options.Map.ShowLabels = true;
        var host = dark ? "#0B0D10" : "#FFFFFF";
        await using var session = await OpenAsync("<!doctype html><html><head><style>:root{--hfx-color-surface-page:" + host + "}</style></head><body>"
            + new HtmlChartRenderer().RenderFragment(chart) + "</body></html>", 760, 600);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = dark ? ColorScheme.Light : ColorScheme.Dark });
        // Texas has no data, so its tile is a tint of the surface.
        var ink = await session.Page.EvaluateAsync<string>(@"() => {
            const text = [...document.querySelectorAll('svg text')].find(node => node.textContent === 'TX');
            const probe = document.createElement('canvas').getContext('2d'); probe.fillStyle = getComputedStyle(text).fill; probe.fillRect(0, 0, 1, 1);
            return 'rgb(' + [...probe.getImageData(0, 0, 1, 1).data].slice(0, 3).join(', ') + ')';
        }");
        Assert.Equal(expected, ink);
    }

    // A page that is white, or dark, in both modes does not show the mode, so the label follows the colour of its mark in each scheme.
    [BrowserTheory]
    [InlineData("#FFFFFF", "#FFFFFF", ColorScheme.Light, "rgb(255, 255, 255)")]
    [InlineData("#FFFFFF", "#FFFFFF", ColorScheme.Dark, "rgb(0, 0, 0)")]
    [InlineData("#646464", "#000000", ColorScheme.Light, "rgb(255, 255, 255)")]
    public async Task MarkTextIsReadableWhereThePagesDoNotShowTheMode(string lightPage, string darkPage, ColorScheme scheme, string expected) {
        if (!Enabled) return;
        var theme = VisualTheme.Graphite().Configure(builder => {
            builder.Light.Background = ChartColor.FromHex(lightPage); builder.Dark.Background = ChartColor.FromHex(darkPage);
            builder.Light.Palette = new[] { ChartColor.Black }; builder.Dark.Palette = new[] { ChartColor.White };
        });
        var chart = Chart.Create().Size(480, 300).Theme(theme).ThemeMode(ThemeMode.Auto).DataLabels().AddPie("Load", new[] { new ChartPoint(0, 10) });
        await using var session = await OpenAsync("<!doctype html><html><body>" + new HtmlChartRenderer().RenderFragment(chart) + "</body></html>", 760, 600);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = scheme });
        Assert.Equal(expected, await session.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-cfx-role=data-label] text')).fill"));
    }

    // The page mixes the later tints of a translucent palette itself, so the labels are checked against the colours it shows.
    [BrowserTheory]
    [InlineData(ThemeMode.Light, 0, 120, 212)]
    [InlineData(ThemeMode.Dark, 0, 120, 212)]
    [InlineData(ThemeMode.Dark, 255, 255, 255)]
    public async Task MarkTextIsReadableOnTheTintsOfATranslucentPalette(ThemeMode mode, byte red, byte green, byte blue) {
        if (!Enabled) return;
        var colour = ChartColor.FromRgba(red, green, blue, 128);
        var theme = VisualTheme.Graphite().WithPalette(ThemeMode.Light, colour).WithPalette(ThemeMode.Dark, colour);
        var chart = Chart.Create().Size(960, 640).Theme(theme).ThemeMode(ThemeMode.Auto).DataLabels().AddPolarArea("Load", Enumerable.Range(0, 8).Select(index => new ChartPoint(index, 10)));
        await using var session = await OpenAsync("<!doctype html><html><body>" + new HtmlChartRenderer().RenderFragment(chart) + "</body></html>", 1100, 800);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = mode == ThemeMode.Dark ? ColorScheme.Dark : ColorScheme.Light });
        var pairs = await session.Page.EvaluateAsync<int[][]>(@"surface => {
            const pixel = (...fills) => {
                const probe = document.createElement('canvas').getContext('2d');
                for (const fill of fills) { probe.fillStyle = fill; probe.fillRect(0, 0, 1, 1); }
                return [...probe.getImageData(0, 0, 1, 1).data].slice(0, 3);
            };
            const fill = node => getComputedStyle(node).fill, all = selector => [...document.querySelectorAll(selector)];
            const marks = all('[data-cfx-role=polar-area-segment][fill]'), labels = all('[data-cfx-role=polar-data-label] text');
            return labels.map((label, index) => [...pixel(fill(label)), ...pixel(surface, fill(marks[index * marks.length / labels.length]))]);
        }", theme.Resolve(mode).ElevatedSurface.ToCss());
        Assert.Equal(8, pairs.Length);
        Assert.All(pairs, pair => {
            var ink = ChartColor.FromRgb((byte)pair[0], (byte)pair[1], (byte)pair[2]); var fill = ChartColor.FromRgb((byte)pair[3], (byte)pair[4], (byte)pair[5]);
            Assert.True(ChartColorMath.ContrastRatio(ink, fill) >= 4.5, mode + " " + ink.ToCss() + " on " + fill.ToCss());
        });
    }

    // An overlay has no surface colour to tell the mode by, so its labels are those of the viewer's scheme.
    [BrowserTheory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public async Task MarkTextOnATransparentSurfaceFollowsTheViewer(ThemeMode mode) {
        if (!Enabled) return;
        string Overlay(ThemeMode chosen) {
            var chart = Chart.Create().Size(480, 300).Theme(VisualTheme.TransparentOverlay()).ThemeMode(chosen).DataLabels()
                .AddTileMap("Users", ChartTileMapCatalog.Get("us-states"), new[] { new ChartRegionMapItem("CA", 5), new ChartRegionMapItem("NY", 90) });
            chart.Options.Map.ShowLabels = true;
            return new HtmlChartRenderer().RenderFragment(chart);
        }
        await using var session = await OpenAsync("<!doctype html><html><body><div id='auto'>" + Overlay(ThemeMode.Auto) + "</div><div id='fixed'>" + Overlay(mode) + "</div></body></html>", 760, 900);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = mode == ThemeMode.Dark ? ColorScheme.Dark : ColorScheme.Light });
        var inks = await session.Page.EvaluateAsync<string[]>(@"() => ['auto', 'fixed'].map(id => ['CA', 'NY'].map(code => {
            const text = [...document.querySelectorAll('#' + id + ' svg text')].find(node => node.textContent === code);
            const probe = document.createElement('canvas').getContext('2d'); probe.fillStyle = getComputedStyle(text).fill; probe.fillRect(0, 0, 1, 1);
            return [...probe.getImageData(0, 0, 1, 1).data].join(' ');
        }).join(', '))");
        Assert.Equal(inks[1], inks[0]);
    }

    [BrowserFact]
    public async Task ExportedSvgOfAnAutoChartKeepsTheColoursTheViewerSees() {
        if (!Enabled) return;
        var dark = VisualTheme.Graphite().Resolve(ThemeMode.Dark).ElevatedSurface;
        var html = new HtmlInteractiveChartRenderer().RenderPage(Line(ThemeMode.Auto), options =>
            options.Interaction.Features = ChartForgeX.Interactivity.ChartInteractionFeatures.Tooltips | ChartForgeX.Interactivity.ChartInteractionFeatures.Export);
        await using var session = await OpenAsync(html, 760, 600);
        await session.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        var download = await session.Page.RunAndWaitForDownloadAsync(() => session.Page.Locator("[data-cfx-export=svg]").EvaluateAsync("button => button.click()"));
        var svg = File.ReadAllText(await download.PathAsync() ?? throw new InvalidOperationException("No SVG export."));
        Assert.Contains("fill: " + Rgb(dark), svg);
    }

    private static string Rgb(ChartColor color) => "rgb(" + color.R + ", " + color.G + ", " + color.B + ")";
}
