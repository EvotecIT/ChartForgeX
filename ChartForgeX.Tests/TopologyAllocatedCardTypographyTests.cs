using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Mermaid;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Microsoft.Playwright;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyAllocatedCardTypographyTests {
    [Trait("Category", "Browser")]
    [Theory]
    [InlineData("Arial")]
    [InlineData("Inter, Segoe UI, system-ui, sans-serif")]
    public async Task CompactPillSubtitleRetainsReadableOrdinaryTypography(string font) {
        var theme = VisualTheme.Graphite(); theme = theme.WithTypography(new VisualTypography(font, dataLabelSize: 12));
        var chart = new TopologyChart().Theme(theme).Viewport(new TopologyViewport(240, 160, 16))
            .Node("region", "AMER", 50, 60, node => node.Kind(TopologyNodeKind.Hub).Subtitle("47 sites").Width(104).Height(34))
            .UpdateNode("region", n => n.DisplayMode(TopologyNodeDisplayMode.Pill).Badge((string?)null));
        var options = new TopologyRenderOptions { IncludeTitle = false, IncludeLegend = false };
        var svg = chart.ToSvg(options); var xml = XDocument.Parse(svg);
        var subtitle = Assert.Single(RoleText(xml, "topology-node-subtitle"));
        Assert.Equal("47 sites", subtitle.Value);
        Assert.True((double)subtitle.Attribute("font-size")! >= 8);
        await Capture(svg, chart.ToPng(options), "ordinary-pill-subtitle-" + (font == "Arial" ? "arial" : "system"));
    }

    [Trait("Category", "Browser")]
    [Theory]
    [InlineData(32)]
    [InlineData(256)]
    public async Task GeographicCalloutsRetainTheirFixedHeightText(int size) {
        var theme = VisualTheme.Graphite(); theme = theme.WithTypography(new VisualTypography("Arial", dataLabelSize: size));
        var chart = new TopologyChart().Theme(theme).Viewport(new TopologyViewport(720, 420, 24))
            .LayoutMode(TopologyLayoutMode.Geographic).MapViewport(ChartMapViewport.World())
            .Group("region", "Europe", 0, 0, 100, 80, node => node.Subtitle("One site"))
            .UpdateGroup("region", g => g.Longitude(10).Latitude(50))
            .Node("site", "Site", 0, 0, node => node.GroupId("region")).UpdateNode("site", n => n.Longitude(10).Latitude(50));
        var options = new TopologyRenderOptions { IncludeTitle = false, IncludeLegend = false, IncludeGroups = false, Geography = { IncludeCallouts = true } };
        var svg = chart.ToSvg(options); var xml = XDocument.Parse(svg);
        Assert.Contains(RoleText(xml, "topology-callout-title"), element => element.Value == "Europe");
        Assert.NotEmpty(RoleText(xml, "topology-callout-subtitle"));
        Assert.Equal(4, RoleText(xml, "topology-callout-count").Count());
        await Capture(svg, chart.ToPng(options), "geographic-callout-" + size);
    }

    [Trait("Category", "Browser")]
    [Theory]
    [InlineData(false, 32)]
    [InlineData(false, 256)]
    [InlineData(true, 32)]
    [InlineData(true, 256)]
    public async Task SourceCardsRetainNativeSubtitlesAndDeclaredRequirementFacts(bool requirement, int size) {
        var source = requirement ? "requirementDiagram\nrequirement API {\n text: HTTP\n}" : "C4Container\nContainer(api, \"API\", \"HTTP\", \"Service\")";
        var result = MermaidRenderer.Render("%%{init: {'fontFamily':'Arial','themeVariables':{'fontSize':" + size + "}}}%%\n" + source);
        Assert.False(result.HasErrors);
        var chart = Assert.IsType<TopologyChart>(result.Artifact!.Model);
        var node = Assert.Single(chart.Nodes);
        if (requirement) {
            var detail = Assert.Single(node.Details);
            Assert.Equal("Text", detail.Label);
            Assert.Equal("HTTP", detail.Value);
            Assert.Equal("«Requirement»", node.Subtitle);
        } else {
            Assert.Empty(node.Details);
            Assert.Contains("HTTP", node.Subtitle);
        }
        var svg = chart.ToSvg();
        var xml = XDocument.Parse(svg);
        Assert.Contains(RoleText(xml, "topology-node-label"), element => element.Value.Contains("API"));
        Assert.Contains(RoleText(xml, "topology-node-subtitle"), element => element.Value.Contains(requirement ? "«Requirement»" : "HTTP"));
        if (requirement) Assert.Contains(RoleText(xml, "topology-node-detail"), element => element.Value.Contains("HTTP"));
        await Capture(svg, chart.ToPng(), "subtitle-card-" + requirement + "-" + size);
    }

    [Trait("Category", "Browser")]
    [Theory]
    [InlineData(TopologyNodeDisplayMode.Card, 11)]
    [InlineData(TopologyNodeDisplayMode.Card, 32)]
    [InlineData(TopologyNodeDisplayMode.Card, 256)]
    [InlineData(TopologyNodeDisplayMode.Icon, 256)]
    [InlineData(TopologyNodeDisplayMode.Dot, 256)]
    public async Task ThemeDrivenExportsFitTheCompleteBadgeAndNodeSymbol(TopologyNodeDisplayMode mode, int size) {
        var theme = VisualTheme.Graphite();
        theme = theme.WithTypography(new VisualTypography("Arial", dataLabelSize: size));
        var chart = new TopologyChart().Theme(theme).Viewport(new TopologyViewport(360, 240, 16))
            .Node("api", "API", 80, 60, node => node.Width(120).Height(64).Symbol("A")).UpdateNode("api", n => n.DisplayMode(mode).Badge((string?)null));
        chart.Nodes[0].Badge = "42";
        var options = new TopologyRenderOptions { IncludeTitle = false, IncludeLegend = false };
        var svg = chart.ToSvg(options);
        var xml = XDocument.Parse(svg);
        var badge = Assert.Single(RoleText(xml, "topology-node-badge"));
        Assert.Equal("42", badge.Value);
        var surface = Assert.Single(xml.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-node-badge-surface")
            .SelectMany(element => element.DescendantsAndSelf()), element => element.Name.LocalName == "rect");
        var builder = new VisualSceneBuilder(new VisualSize(360, 240), ChartForgeX.Typography.FontSpec.FromFamily("Arial"));
        var metrics = builder.MeasureText(badge.Value, (double)badge.Attribute("font-size")!, 600);
        Assert.True(metrics.LineHeight <= (double)surface.Attribute("height")! + .01);
        Assert.True(metrics.Width <= (double)surface.Attribute("width")! + .01);
        Assert.Contains(RoleText(xml, mode == TopologyNodeDisplayMode.Dot ? "topology-node-symbol" : "topology-node-icon"), element => element.Value == "A");
        await Capture(svg, chart.ToPng(options), "badge-symbol-" + mode + "-" + size);
    }

    private static IEnumerable<XElement> RoleText(XDocument xml, string role) => xml.Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == role)
        .SelectMany(element => element.DescendantsAndSelf()).Where(element => element.Name.LocalName == "text");

    private static async Task Capture(string svg, byte[] png, string name) {
        Assert.NotEmpty(png);
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await InteractiveChartBrowser.OpenAsync("<!doctype html><html><body style='margin:0'>" + svg + "</body></html>", 960, 720);
        InteractiveChartBrowser.AssertNoConsoleErrors(session);
        var directory = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name + ".svg"), svg);
        File.WriteAllBytes(Path.Combine(directory, name + ".native.png"), png);
        await session.Page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(directory, name + ".browser.png"), FullPage = true });
    }
}
