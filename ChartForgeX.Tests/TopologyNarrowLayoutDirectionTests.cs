using System.Globalization;
using System.Text.RegularExpressions;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyNarrowLayoutDirectionTests {
    [Fact]
    public void RenderFragment_LeftToRightChartWithNarrowTopToBottom_CarriesATallDrawingForNarrowContainers() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(960, 360)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .AddAutoNode("admins", "Administrators").AddAutoNode("internal", "Internal networks")
            .AddAutoNode("dc", "Domain controllers").AddAutoNode("ca", "Certificate authorities")
            .AddEdge("a-dc", "admins", "dc", "RDP").AddEdge("i-dc", "internal", "dc", "LDAP").AddEdge("i-ca", "internal", "ca", "RPC");
        var options = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        options.Html.Interactions = true;
        options.Html.ViewportControls = true;
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.TopToBottom;

        string html = new HtmlInteractiveTopologyRenderer().RenderFragmentWithoutAssets(chart, options);

        Match variants = Regex.Match(html, "^<div class=\"cfx-topology-adaptive\"><div data-cfx-layout-variant=\"wide\">(?<wide>.*)</div><div data-cfx-layout-variant=\"narrow\">(?<narrow>.*)</div></div>$", RegexOptions.Singleline);
        Assert.True(variants.Success, "The fragment should hold a wide and a narrow drawing.");
        (double wideWidth, double wideHeight) = ViewBox(variants.Groups["wide"].Value);
        (double narrowWidth, double narrowHeight) = ViewBox(variants.Groups["narrow"].Value);
        Assert.True(wideWidth > wideHeight, $"The wide drawing should be landscape, was {wideWidth}x{wideHeight}.");
        Assert.True(narrowWidth <= TopologyHtmlRenderer.NarrowDrawingTargetWidth, $"The narrow drawing should be phone-sized, was {narrowWidth}x{narrowHeight}.");
        Assert.DoesNotContain("data-cfx-key=\"" + Regex.Match(variants.Groups["wide"].Value, "data-cfx-key=\"([^\"]+)\"").Groups[1].Value + "\"", variants.Groups["narrow"].Value, StringComparison.Ordinal);
        Assert.Equal(TopologyLayoutDirection.LeftToRight, chart.LayoutDirection);
        Assert.Equal(960, chart.Viewport.Width);
            }

    [Fact]
    public void RenderFragment_WideCardsWithNarrowTopToBottom_LaysTheNarrowDrawingOutAtPhoneWidthAndGrowsItDownward() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(960, 680, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight);
        foreach (var id in new[] { "admins", "internal", "other" }) chart.AddAutoNode(id, id, width: 200, height: 56);
        foreach (var id in new[] { "dc", "ca", "sync", "mail" }) {
            chart.AddAutoNode(id, id, width: 240, height: 64);
            chart.AddEdge("admins-" + id, "admins", id, "RDP");
        }
        var options = Options();
        options.LayeredRankSpacing = 360;

        string html = new HtmlInteractiveTopologyRenderer().RenderFragmentWithoutAssets(chart, options);

        (double width, double height) = ViewBox(Regex.Match(html, "data-cfx-layout-variant=\"narrow\">(?<narrow>.*)$", RegexOptions.Singleline).Groups["narrow"].Value);
        // Fitted into the swapped 680-pixel viewport, a 390-pixel phone showed every label at about half its size.
        Assert.True(width <= TopologyHtmlRenderer.NarrowDrawingTargetWidth, $"The narrow drawing should be laid out at phone width, was {width}x{height}.");
        Assert.True(height > 960, $"The narrow drawing should grow taller than the swapped viewport instead of shrinking, was {width}x{height}.");
    }

    [Fact]
    public void NarrowDrawingWidth_ViewLeavingOutTheWideCard_SizesForTheCardsItShows() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(960, 680, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .AddAutoNode("admins", "Administrators", width: 200).AddAutoNode("dc", "Domain controllers", width: 200).AddAutoNode("wall", "Wide card", width: 600)
            .AddEdge("a-dc", "admins", "dc", "RDP").AddEdge("a-wall", "admins", "wall", "RDP");
        var options = Options();
        options.View = new TopologyView();
        options.View.NodeIds.AddRange(new[] { "admins", "dc" });

        // Counting the 600-pixel card the view leaves out made the narrow layout 648 pixels wide.
        Assert.Equal(TopologyHtmlRenderer.NarrowDrawingTargetWidth, TopologyHtmlRenderer.NarrowDrawingWidth(chart, options), 3);
    }

    [Fact]
    public void NarrowDrawingWidth_CardWiderThanTheAuthoredHeight_WidensUpToTheAuthoredWidth() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(1200, 700, 24)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
            .AddAutoNode("source", "Source", width: 200).AddAutoNode("wide", "Wide target", width: 680).AddEdge("s-w", "source", "wide");

        // The cap is the authored width (1200), not the authored height (700) the turned viewport carries.
        Assert.Equal(728, TopologyHtmlRenderer.NarrowDrawingWidth(chart, Options()), 3);
    }

    [Fact]
    public void RenderInteractiveFragment_NarrowVariant_NeverChangesTheCallersChartWhileItRenders() {
        var chart = Chart();
        var options = Options();
        var seen = new List<(TopologyLayoutDirection Direction, double Width)>();

        new TopologyHtmlRenderer().RenderInteractiveFragment(chart, options, includeAssets: false,
            renderSvg: prepared => { seen.Add((chart.LayoutDirection, chart.Viewport.Width)); return prepared.ToSvg(); });

        Assert.Equal(2, seen.Count);
        Assert.All(seen, state => Assert.Equal((TopologyLayoutDirection.LeftToRight, 960d), state));
    }

    [Theory]
    // A hierarchy view laid out left to right needs a narrow drawing even when the source chart flows top to bottom,
    // and the narrow drawing must follow the narrow direction rather than the view's.
    [InlineData(TopologyLayoutDirection.TopToBottom)]
    [InlineData(TopologyLayoutDirection.LeftToRight)]
    public void RenderFragment_HierarchyViewLaidOutLeftToRight_DrawsThePortraitVariantTopToBottom(TopologyLayoutDirection source) {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(960, 360)).Legend((TopologyLegend?)null)
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(source).AddHierarchy(new[] {
                new TopologyHierarchyItem("forest", "Forest"), new TopologyHierarchyItem("domain", "Domain", "forest"),
                new TopologyHierarchyItem("site", "Site", "domain"), new TopologyHierarchyItem("dc", "Domain controller", "site"),
                new TopologyHierarchyItem("service", "Service", "dc")
            });
        var options = Options();
        options.HierarchyView = new TopologyHierarchyView(layoutDirection: TopologyLayoutDirection.LeftToRight);

        string html = new HtmlInteractiveTopologyRenderer().RenderFragmentWithoutAssets(chart, options);

        Match variants = Regex.Match(html, "<div data-cfx-layout-variant=\"wide\">(?<wide>.*)</div><div data-cfx-layout-variant=\"narrow\">(?<narrow>.*)</div></div>$", RegexOptions.Singleline);
        Assert.True(variants.Success, "The fragment should hold a wide and a narrow drawing.");
        (double narrowWidth, double narrowHeight) = ViewBox(variants.Groups["narrow"].Value);
        Assert.True(narrowHeight > narrowWidth, $"The narrow drawing should be portrait, was {narrowWidth}x{narrowHeight}.");
    }

    [Fact]
    public void StyleSheet_AdaptiveChart_SwitchesVariantsOnScreenOnlyAndPrintsTheAuthoredDrawing() {
        string css = TopologyHtmlRenderer.StyleSheet(Options());

        Assert.Contains("@media screen{@container (max-width:640px){.cfx-topology-adaptive>[data-cfx-layout-variant='wide']{display:none}", css, StringComparison.Ordinal);
        Assert.Contains("@media print{.cfx-topology-adaptive>[data-cfx-layout-variant='wide']{display:block!important}.cfx-topology-adaptive>[data-cfx-layout-variant='narrow']{display:none!important}}", css, StringComparison.Ordinal);
    }

    [Theory]
    // The narrow drawing names its scenario state with the wide drawing's key, view included, so each view keeps its own links.
    [InlineData(null)]
    [InlineData("admins-view")]
    public void RenderFragment_NarrowVariant_SharesTheWideDrawingsScenarioKey(string? viewId) {
        var options = Options();
        options.Html.ScenarioUrlState = true;
        if (viewId != null) {
            options.View = new TopologyView { Id = viewId };
            options.View.NodeIds.AddRange(new[] { "admins", "dc" });
        }

        string html = new HtmlInteractiveTopologyRenderer().RenderFragmentWithoutAssets(Chart().Id("tiers"), options);

        string wide = Regex.Match(html, "data-cfx-layout-variant=\"wide\"><div[^>]*data-cfx-key=\"([^\"]+)\"").Groups[1].Value;
        string shared = Regex.Match(html, "data-cfx-scenario-url-key=\"([^\"]+)\"").Groups[1].Value;
        if (viewId == null) Assert.Equal("c.tiers", wide); else Assert.NotEqual("c.tiers", wide);
        Assert.Equal(wide, shared);
    }

    private static TopologyChart Chart() => TopologyChart.Create().Viewport(new TopologyViewport(960, 360)).Legend((TopologyLegend?)null)
        .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight)
        .AddAutoNode("admins", "Administrators").AddAutoNode("internal", "Internal networks")
        .AddAutoNode("dc", "Domain controllers").AddAutoNode("ca", "Certificate authorities")
        .AddEdge("a-dc", "admins", "dc", "RDP").AddEdge("i-dc", "internal", "dc", "LDAP").AddEdge("i-ca", "internal", "ca", "RPC");

    private static TopologyRenderOptions Options() {
        var options = new TopologyRenderOptions { FitContentToViewport = true, IncludeLegend = false };
        options.Html.Interactions = true;
        options.Html.ViewportControls = true;
        options.Html.NarrowLayoutDirection = TopologyLayoutDirection.TopToBottom;
        return options;
    }

    // The drawing is the largest SVG in the drawing's markup; the control icons are small.
    private static (double Width, double Height) ViewBox(string html) {
        var boxes = Regex.Matches(html, "<svg\\b[^>]*\\sviewBox=\"[-0-9.]+ [-0-9.]+ (?<w>[0-9.]+) (?<h>[0-9.]+)\"").Cast<Match>()
            .Select(m => (Width: double.Parse(m.Groups["w"].Value, CultureInfo.InvariantCulture), Height: double.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture)))
            .ToArray();
        Assert.NotEmpty(boxes);
        return boxes.OrderByDescending(b => b.Width * b.Height).First();
    }
}
