using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using System.Security.Cryptography;
using Xunit;

namespace ChartForgeX.Tests;

public sealed partial class HtmlOwnedFontDeliveryTests {
    [Fact]
    public void HostedPagesOmitOnlyMatchingWebFonts() {
        var host = new Dictionary<string, string>();
        foreach (var face in new[] { "Archivo", "JetBrainsMono" }) {
            var file = face + ".woff2";
            host[file] = Convert.ToHexString(SHA256.HashData(ProductFont(face, "woff2")));
            Assert.Equal(host[file].ToLowerInvariant(), ChartFontAssets.WebFontHashes[file]);
        }
        var chart = Model("Archivo");
        var renderer = new HtmlInteractiveChartRenderer();
        var sans = Convert.ToBase64String(ProductFont("Archivo", "woff2"));
        var mono = Convert.ToBase64String(ProductFont("JetBrainsMono", "woff2"));
        var standalone = renderer.RenderPage(chart);
        Assert.True(standalone.Contains(sans) && !standalone.Contains(mono));
        var hosted = renderer.RenderPage(chart, options => options.HostFontHashes = host);
        var dashboard = new HtmlInteractiveDashboardRenderer().RenderPage(new[] { chart }, options => options.HostFontHashes = host);
        var inline = new[] {
            new HtmlInteractiveTopologyRenderer { HostFontHashes = host }.RenderPage(PageTopology()),
            PageTopology().PrepareReport(new TopologyReportOptions { MaximumNodesPerPage = 1 }).ToInteractiveHtmlPage(_ => { }, host),
            PageGraph().ToGraphExplorerHtmlPage(options => options.HostFontHashes = host),
            PageSequence().ToInteractiveHtmlPage(configure: options => options.HostFontHashes = host)
        };
        foreach (var html in inline) Assert.False(html.Contains(sans) || html.Contains(mono));
        foreach (var html in new[] { hosted, dashboard }) {
            Assert.False(html.Contains(sans) || html.Contains(mono));
            Assert.DoesNotContain("data-cfx-product-fonts", html, StringComparison.Ordinal);
        }
        host["Archivo.woff2"] = host["JetBrainsMono.woff2"];
        chart = Model("Archivo, 'JetBrains Mono'");
        var partial = renderer.RenderPage(chart, options => options.HostFontHashes = host);
        Assert.True(partial.Contains(sans) && !partial.Contains(mono));
        host.Remove("JetBrainsMono.woff2");
        Assert.Equal(ChartFontAssets.StyleSheet, ChartFontAssets.StyleSheetForHost(host));
        FontRegistry.Register("Archivo", ProductFont("JetBrainsMono", "ttf"));
        Assert.DoesNotContain(sans, ChartFontAssets.StyleSheetForHost(host), StringComparison.Ordinal);
    }
}
