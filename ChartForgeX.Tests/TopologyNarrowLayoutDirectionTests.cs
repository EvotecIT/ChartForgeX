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
        Assert.True(narrowHeight > narrowWidth, $"The narrow drawing should be portrait, was {narrowWidth}x{narrowHeight}.");
        Assert.DoesNotContain("data-cfx-key=\"" + Regex.Match(variants.Groups["wide"].Value, "data-cfx-key=\"([^\"]+)\"").Groups[1].Value + "\"", variants.Groups["narrow"].Value, StringComparison.Ordinal);
        Assert.Equal(TopologyLayoutDirection.LeftToRight, chart.LayoutDirection);
        Assert.Equal(960, chart.Viewport.Width);
        Assert.Contains("@container (max-width:640px){.cfx-topology-adaptive>[data-cfx-layout-variant='wide']{display:none}", TopologyHtmlRenderer.StyleSheet(options), StringComparison.Ordinal);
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
