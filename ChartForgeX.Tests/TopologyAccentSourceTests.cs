using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyAccentSourceTests {
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StatusAccentSurvivesIconAssignmentLateThemeAndVariableBinding(bool graphite, bool dark) {
        var chart = Chart();
        var theme = graphite ? VisualTheme.Graphite() : VisualTheme.Graphite().Configure(b => { b.Light.Status.Critical = new VisualTokenColor(ChartColor.Parse("#AF1328"), ChartColor.Black); b.Dark.Status.Critical = new VisualTokenColor(ChartColor.Parse("#FA5376"), ChartColor.White); });
        var mode = dark ? ThemeMode.Dark : ThemeMode.Light;
        chart.Theme(theme).ThemeMode(mode);
        chart.Nodes[0].Color = ChartColor.FromHex("#713CA6");
        chart.Nodes[0].PaletteIndex = 1;
        var options = Options(TopologyAccentSource.Status);
        var expected = theme.Resolve(mode).Status.Critical.Fill;
        options.SvgColorVariables = new SvgColorVariables().Add("--host-status", expected, SvgColorRole.Status);
        var prepared = chart.Prepare(options);
        Assert.Contains("var(--host-status,", Surface(prepared.ToSvg()));
        var native = prepared.ToPng();
        options.SvgColorVariables = null;
        Assert.Equal(native, chart.ToPng(options));
        var reference = Chart().Theme(theme).ThemeMode(mode);
        reference.Nodes[0].IconId = null;
        reference.Nodes[0].Color = null;
        Assert.Equal(Surface(reference.ToSvg(options)), Surface(chart.ToSvg(options)));
        Assert.Equal(TopologyAccentSource.Status, options.Clone().AccentSource);
    }

    [Theory]
    [InlineData(TopologyAccentSource.Auto, "#713CA6")]
    [InlineData(TopologyAccentSource.Explicit, "#713CA6")]
    [InlineData(TopologyAccentSource.Icon, "#2468AC")]
    public void AccentPoliciesChooseTheirDeclaredSource(TopologyAccentSource source, string expected) {
        var chart = Chart(); chart.Nodes[0].Color = ChartColor.FromHex("#713CA6");
        Assert.Equal(ChartColor.Parse(expected).ToCss(), Surface(chart.ToSvg(Options(source))));
    }

    [Fact]
    public void StatusSourceControlsTheWholeIconPaintAndIgnoresAuthoredVariablesAndPalette() {
        var chart = Chart(); chart.Nodes[0].Color = ChartColorText.Parse("var(--icon-accent, #713CA6)"); chart.Nodes[0].PaletteIndex = 1;
        var reference = Chart();
        var options = Options(TopologyAccentSource.Status);
        options.SvgColorVariables = new SvgColorVariables().Add("--status", chart.Theme.Resolve(chart.ThemeMode).Status.Critical.Fill, SvgColorRole.Status);
        var prepared = chart.Prepare(options);
        Assert.Equal(reference.ToPng(options), prepared.ToPng());
        var glyph = XDocument.Parse(prepared.ToSvg()).Descendants().First(n => (string?)n.Attribute("data-cfx-role") == "topology-icon-surface");
        Assert.Contains("var(--status,", (string?)glyph.Attribute("stroke"));
        Assert.DoesNotContain("--icon-accent", string.Join(";", glyph.Attributes().Where(a => a.Name.LocalName is "fill" or "stroke").Select(a => a.Value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IconConstructorsKeepCatalogueColorSeparateFromExplicitPalettePaint(bool automatic) {
        var options = Options(TopologyAccentSource.Explicit);
        var chart = new TopologyChart().Viewport(new TopologyViewport(420, 200, 20)).Legend((TopologyLegend?)null);
        if (automatic) chart.Node("node", "Service", n => n.Icon("accent-proof:certificate", options.IconCatalog).Width(180).Height(80));
        else chart.Node("node", "Service", 60, 70, n => n.Icon("accent-proof:certificate", options.IconCatalog).Width(180).Height(80));
        Assert.Null(chart.Nodes[0].Color);
        chart.Nodes[0].PaletteIndex = 1;
        var reference = Chart(); reference.Nodes[0].PaletteIndex = 1;
        Assert.Equal(Surface(reference.ToSvg(options)), Surface(chart.ToSvg(options)));
        var graph = chart.ToGraphScene(o => { o.AccentSource = TopologyAccentSource.Explicit; o.IconCatalog = options.IconCatalog; });
        Assert.Equal(Surface(chart.ToSvg(options)), graph.Nodes[0].Style.BorderColor);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("   ", false)]
    [InlineData("   ", true)]
    public void AutoAccentSkipsBlankNodeColorForIconInSvgNativeAndGraph(string color, bool dark) {
        var chart = Chart().ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light);
        chart.Nodes[0].Color = ChartColorText.Parse(color);
        chart.Nodes[0].PaletteIndex = 1;
        var options = Options(TopologyAccentSource.Auto);
        var iconColor = ChartColor.Parse("#2468AC");
        Assert.Equal(iconColor.ToCss(), Surface(chart.ToSvg(options)));
        var reference = Chart().ThemeMode(chart.ThemeMode);
        reference.Nodes[0].Color = ChartColor.FromHex("#2468AC");
        Assert.Equal(reference.ToPng(options), chart.ToPng(options));
        var graph = chart.ToGraphScene(o => { o.IconCatalog = options.IconCatalog; o.AccentSource = TopologyAccentSource.Auto; });
        Assert.Equal(iconColor.ToCss(), graph.Nodes[0].Style.BorderColor);
        options.SvgColorVariables = new SvgColorVariables().Add("--icon-source", iconColor, SvgColorRole.Any)
            .Add("--status-source", chart.Theme.Resolve(chart.ThemeMode).Status.Critical.Fill, SvgColorRole.Status);
        Assert.Contains("var(--icon-source,", Surface(chart.ToSvg(options)));
        Assert.DoesNotContain("--status-source", Surface(chart.ToSvg(options)));
    }

    internal static TopologyChart Chart() {
        var chart = new TopologyChart().Id("status-accent").Viewport(new TopologyViewport(420, 200, 20)).Legend((TopologyLegend?)null)
            .Node("node", "Service", 60, 70, n => n.Status(TopologyHealthStatus.Critical).Width(180).Height(80));
        chart.NodeIcon("node", "accent-proof:certificate", Options(TopologyAccentSource.Auto).IconCatalog);
        return chart;
    }

    internal static TopologyRenderOptions Options(TopologyAccentSource source) {
        var icon = new TopologyIconDefinition("accent-proof", "certificate", "Certificate", TopologyNodeKind.Service, TopologyIconShape.Application) { Color = ChartColor.FromHex("#2468AC") };
        return new TopologyRenderOptions { AccentSource = source, IncludeLegend = false,
            NodeSurfaceStyle = TopologyNodeSurfaceStyle.Card,
            IconCatalog = TopologyIconCatalog.Default().Pack(new TopologyIconPack("accent-proof", "Common").Icon(icon)) };
    }

    internal static string Surface(string svg) => (string)XDocument.Parse(svg).Descendants()
        .First(element => (string?)element.Attribute("data-cfx-role") == "topology-node-surface").Attribute("stroke")!;
}
