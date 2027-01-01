using System;
using System.Linq;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Topology;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void TopologyRelationshipOverviewRendersArbitraryIconArtwork() {
        var pack = new TopologyIconPack("access-sample", "Access Sample Icons", vendor: "ChartForgeX sample")
            .Icon(new TopologyIconDefinition("access-sample", "client", "Client Device", TopologyNodeKind.Endpoint, TopologyIconShape.Desktop) {
                Symbol = "DEV",
                Color = ChartColor.FromHex("#334155"),
                DisplayMode = TopologyNodeDisplayMode.Tile,
                Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"8\" y=\"10\" width=\"28\" height=\"18\" rx=\"3\" fill=\"#334155\"/><rect x=\"13\" y=\"15\" width=\"18\" height=\"8\" rx=\"1.5\" fill=\"#FFFFFF\"/><rect x=\"18\" y=\"31\" width=\"8\" height=\"3\" rx=\"1\" fill=\"#334155\"/>", "0 0 44 44")
            })
            .Icon(new TopologyIconDefinition("access-sample", "gateway", "Gateway", TopologyNodeKind.Gateway, TopologyIconShape.LoadBalancer) {
                Symbol = "GW",
                Color = ChartColor.FromHex("#0E7490"),
                DisplayMode = TopologyNodeDisplayMode.Pill,
                Artwork = TopologyIconArtwork.InlineSvg("<rect x=\"6\" y=\"13\" width=\"36\" height=\"18\" rx=\"9\" fill=\"#0E7490\"/><path d=\"M15 22 H31 M26 17 L32 22 L26 27\" fill=\"none\" stroke=\"#FFFFFF\" stroke-width=\"3\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>", "0 0 48 44")
            })
            .Icon(new TopologyIconDefinition("access-sample", "destination", "Destination", TopologyNodeKind.Cloud, TopologyIconShape.Application) {
                Symbol = "APP",
                Color = ChartColor.FromHex("#6366F1"),
                DisplayMode = TopologyNodeDisplayMode.Card,
                Artwork = TopologyIconArtwork.InlineSvg("<path d=\"M24 5 L40 14 V32 L24 41 L8 32 V14 Z\" fill=\"#6366F1\"/><path d=\"M24 15 L32 20 V28 L24 33 L16 28 V20 Z\" fill=\"#FFFFFF\" opacity=\"0.9\"/>", "0 0 48 48")
            });
        var catalog = TopologyIconCatalog.Default().Pack(pack);
        var backdropArtwork = TopologyIconArtwork.InlineSvg("<path d=\"M38 102 H178 C210 102 232 82 232 56 C232 30 209 12 183 18 C171 3 146 -2 126 8 C110 16 98 29 93 45 C76 39 55 47 47 63 C27 66 12 81 12 99 C12 109 22 114 38 102 Z\" fill=\"#EAF4EE\" stroke=\"#0E7490\" stroke-width=\"3\" opacity=\"0.78\"/>", "0 0 244 124")
            .PreserveAspectRatio("none");
        var imageArtwork = TopologyIconArtwork.Image("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADElEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==", "0 0 1 1");

        var chart = new TopologyChart()
            .Id("arbitrary-icon-topology")
            .Viewport(new TopologyViewport(640, 260, 20))
            .Legend(new TopologyLegend("Routes")
                .NodeKind("Client", TopologyNodeKind.Endpoint, ChartColor.FromHex("#334155"), "DEV", iconId: "access-sample:client")
                .NodeKind("Gateway", TopologyNodeKind.Gateway, ChartColor.FromHex("#0E7490"), "GW", iconId: "access-sample:gateway")
                .EdgeKind("Policy tunnel", TopologyEdgeKind.AuthenticationPath, ChartColor.FromHex("#0E7490"), TopologyEdgeLineStyle.Dashed))
            .Node("client", "Client", 44, 94, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).Width(94).Height(70).Symbol("DEV").IconId("access-sample:client"))
            .Node("backdrop", "Cloud Backdrop", 180, 42, nodeOptions => nodeOptions.Artwork(backdropArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).Width(260).Height(140).Symbol("CLD"))
            .Node("gateway", "Tunnel Gateway", 252, 106, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Healthy).Width(168).Height(34).Symbol("GW").IconId("access-sample:gateway"))
            .Node("destination", "SaaS", 500, 78, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(96).Height(92).Symbol("APP").IconId("access-sample:destination"))
            .Node("image-ref", "Image", 604, 184, nodeOptions => nodeOptions.Artwork(imageArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(32).Height(32).Symbol("IMG"))
            .Node("override", "Override", 604, 132, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(72).Height(52).Symbol("OVR").IconId("access-sample:destination"))
            .Node("cleared", "Cleared", 604, 40, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(72).Height(52).Symbol("CLR").IconId("access-sample:destination"))
            .Node("unsafe-direct", "Unsafe Direct", 604, 224, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Warning).Width(72).Height(52).Symbol("BAD").IconId("access-sample:destination"))
            .Node("unsafe-standalone", "Unsafe Standalone", 520, 224, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Warning).Width(72).Height(52).Symbol("BAD"))
            .Edge("client-gateway", "client", "gateway", "policy", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.AuthenticationPath).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .Edge("gateway-destination", "gateway", "destination", "route", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .UpdateNode("client", n => n.DisplayMode(TopologyNodeDisplayMode.Tile).Badge((string?)null))
            .UpdateNode("gateway", n => n.DisplayMode(TopologyNodeDisplayMode.Pill).Badge((string?)null))
            .NodeArtwork("override", imageArtwork, TopologyNodeDisplayMode.Card)
            .NodeArtwork("cleared", imageArtwork)
            .ClearNodeArtwork("cleared")
            .UpdateEdge("client-gateway", e => e.LineStyle(TopologyEdgeLineStyle.Dashed))
            .UpdateEdge("client-gateway", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left))
            .UpdateEdge("gateway-destination", e => e.SourcePort(TopologyEdgePort.Right).TargetPort(TopologyEdgePort.Left));
        foreach (var node in chart.Nodes) {
            if (!string.Equals(node.Id, "unsafe-direct", StringComparison.Ordinal)) continue;
            node.Artwork = TopologyIconArtwork.InlineSvg("<script>alert(1)</script>", "0 0 10 10");
        }
        foreach (var node in chart.Nodes) {
            if (!string.Equals(node.Id, "unsafe-standalone", StringComparison.Ordinal)) continue;
            node.Artwork = TopologyIconArtwork.InlineSvg("<script>alert(1)</script>", "0 0 10 10");
        }

        var options = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview);
        options.IconCatalog = catalog;

        var svg = chart.ToSvg(options);
        Assert(svg.Contains("data-node-icon-artwork=\"svg\"", StringComparison.Ordinal), "Relationship overview topology should expose arbitrary SVG artwork metadata.");
        Assert(svg.Contains("data-node-icon-artwork=\"image\"", StringComparison.Ordinal), "Relationship overview topology should expose arbitrary image artwork metadata.");
        Assert(svg.Contains("data-node-artwork-source=\"node\"", StringComparison.Ordinal), "Relationship overview topology should expose node-supplied artwork source metadata.");
        Assert(svg.Contains("data-node-artwork-source=\"icon\"", StringComparison.Ordinal), "Relationship overview topology should expose catalog-supplied artwork source metadata.");
        Assert(svg.Contains("data-cfx-role=\"topology-node-artwork\"", StringComparison.Ordinal), "Relationship overview topology should embed arbitrary icon artwork in SVG output.");
        Assert(System.Xml.Linq.XDocument.Parse(svg).Descendants().Any(element => element.Name.LocalName == "image" && (string?)element.Attribute("data-cfx-role") == "topology-node-artwork"
            && ((string?)element.Attribute("href"))?.StartsWith("data:image/png;base64,", StringComparison.Ordinal) == true), "Relationship overview topology should embed detached caller artwork shared with PNG output.");
        Assert(svg.Contains("data-node-id=\"backdrop\"", StringComparison.Ordinal) && svg.Contains("data-node-display-mode=\"Artwork\"", StringComparison.Ordinal), "Relationship overview topology should support full-bounds artwork nodes.");
        Assert(SvgHasAttributes(svg, "data-cfx-role=\"topology-node-artwork\" width=\"260\" height=\"140\""), "Artwork display nodes should scale the detached artwork to the full node bounds.");
        Assert(svg.Contains("preserveAspectRatio=\"none\"", StringComparison.Ordinal), "Artwork display nodes should preserve caller-supplied preserveAspectRatio values.");
        Assert(svg.Contains("href=\"data:image/png;base64,", StringComparison.Ordinal) && SvgHasAttributes(svg, "width=\"32\" height=\"32\""), "Artwork display nodes should embed host-managed image href artwork.");
        var overrideNodeTag = TopologyNodeStartTag(svg, "arbitrary-icon-topology", "override");
        Assert(overrideNodeTag.Contains("data-node-icon-id=\"access-sample:destination\"", StringComparison.Ordinal) && overrideNodeTag.Contains("data-node-artwork-source=\"node\"", StringComparison.Ordinal), "Node-supplied artwork should override catalog artwork while preserving icon metadata.");
        var clearedNodeTag = TopologyNodeStartTag(svg, "arbitrary-icon-topology", "cleared");
        Assert(clearedNodeTag.Contains("data-node-icon-id=\"access-sample:destination\"", StringComparison.Ordinal) && clearedNodeTag.Contains("data-node-artwork-source=\"icon\"", StringComparison.Ordinal), "Clearing node-supplied artwork should fall back to catalog artwork metadata.");
        Assert(!clearedNodeTag.Contains("data-node-artwork-source=\"node\"", StringComparison.Ordinal), "Clearing node-supplied artwork should remove the direct artwork override.");
        var unsafeNodeTag = TopologyNodeStartTag(svg, "arbitrary-icon-topology", "unsafe-direct");
        Assert(unsafeNodeTag.Contains("data-node-icon-id=\"access-sample:destination\"", StringComparison.Ordinal) && unsafeNodeTag.Contains("data-node-artwork-source=\"icon\"", StringComparison.Ordinal), "Unsafe direct artwork should not be advertised and should fall back to safe catalog artwork metadata.");
        var unsafeStandaloneNodeTag = TopologyNodeStartTag(svg, "arbitrary-icon-topology", "unsafe-standalone");
        Assert(!unsafeStandaloneNodeTag.Contains("data-node-display-mode=\"Artwork\"", StringComparison.Ordinal) && !unsafeStandaloneNodeTag.Contains("data-node-artwork-source=", StringComparison.Ordinal), "Unsafe direct artwork without a catalog fallback should not force artwork display metadata.");
        Assert(!svg.Contains("<script", StringComparison.OrdinalIgnoreCase), "Unsafe direct topology artwork should not be embedded in SVG output.");
        Assert(!svg.Contains("data-node-icon-id=\"access-sample:cloud-backdrop\"", StringComparison.Ordinal), "Node-specific artwork should not require a catalog icon id.");
        Assert(svg.Contains("data-node-display-mode=\"Pill\"", StringComparison.Ordinal), "Relationship overview topology should preserve icon-defined or caller-defined pill gateway nodes.");
        Assert(svg.Contains("stroke-dasharray", StringComparison.Ordinal), "Relationship overview topology should preserve dashed policy-tunnel styling.");
        var htmlOptions = TopologyRenderOptions.FromPreset(TopologyViewPreset.RelationshipOverview);
        htmlOptions.IconCatalog = catalog;
        htmlOptions.Html.Interactions = true;
        var html = CompactAssetSources.Expand(chart.ToInteractiveHtml(htmlOptions));
        Assert(html.Contains("artworkSource: attr(element, 'data-node-artwork-source')", StringComparison.Ordinal), "Interactive topology payloads should include artwork source metadata.");
        Assert(html.Contains("obstacleCount: attr(element, 'data-route-obstacle-count')", StringComparison.Ordinal), "Interactive topology payloads should include route obstacle count metadata.");
        Assert(TopologyIconArtwork.IsSafeSvgFragment("<defs><symbol id=\"safe\"><path d=\"M0 0h1v1z\"/></symbol></defs><use href=\"#safe\"/>"),
            "Safe fragment-local SVG references should remain supported.");
        Assert(!TopologyIconArtwork.IsSafeSvgFragment("<a href=\"java&#x73;cript:alert(1)\">Open</a>"),
            "SVG safety validation should inspect XML-decoded URL attributes.");
        Assert(!TopologyIconArtwork.IsSafeSvgFragment("<style>.unsafe{fill:url(j\\61vascript:alert(1))}</style><rect class=\"unsafe\"/>"),
            "SVG safety validation should reject CSS escape sequences that can conceal script URLs.");
        AssertThrows<ArgumentException>(() => chart.NodeArtwork("client", TopologyIconArtwork.SvgFile("icons/client.svg")), "Node artwork helper should reject non-embeddable sidecar SVG references.");
        AssertThrows<ArgumentException>(() => chart.NodeArtwork("client", TopologyIconArtwork.Image("javascript:alert(1)")), "Node artwork helper should reject unsafe image hrefs.");
        AssertThrows<ArgumentException>(() => TopologyIconArtwork.InlineSvg("<path/>").PreserveAspectRatio(" "), "Artwork preserveAspectRatio helpers should reject empty values.");
        AssertThrows<ArgumentException>(() => new TopologyChart().Node("bad", "Bad", 0, 0, nodeOptions => nodeOptions.Artwork(TopologyIconArtwork.SvgFile("icons/bad.svg"), TopologyNodeDisplayMode.Artwork)), "Artwork node helper should reject non-embeddable sidecar SVG references.");
        var png = chart.ToPng(options);
        Assert(png.Length > 64 && ReadBigEndianInt32(png, 16) > 0 && ReadBigEndianInt32(png, 20) > 0, "Relationship overview topology should render PNG with inline SVG artwork.");

        var rasterizedArtwork = TopologyIconArtwork.InlineSvg("<rect x=\"2\" y=\"2\" width=\"18\" height=\"20\" fill=\"#FF0000\"/><circle cx=\"34\" cy=\"13\" r=\"10\" fill=\"#0000FF\"/><path d=\"M4 34 H40\" fill=\"none\" stroke=\"#00AA00\" stroke-width=\"4\"/>", "0 0 44 44");
        var rasterizedPng = new TopologyChart()
            .Id("png-svg-raster-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(rasterizedArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var rasterPixels = ReadPngRgba(rasterizedPng, out _, out _);
        Assert(CountPixelsNear(rasterPixels, 255, 0, 0) > 450, "PNG topology artwork should rasterize caller-supplied inline SVG fills instead of falling back to a generic card.");
        Assert(CountPixelsNear(rasterPixels, 0, 0, 255) > 280, "PNG topology artwork should rasterize non-rectangular inline SVG nodes.");
        Assert(CountPixelsNear(rasterPixels, 0, 170, 0) > 120, "PNG topology artwork should rasterize inline SVG strokes.");

        var clippedArtwork = TopologyIconArtwork.InlineSvg("<defs><clipPath id=\"left\"><rect x=\"0\" y=\"0\" width=\"22\" height=\"44\" fill=\"#00FF00\"/></clipPath></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"#FF0000\" clip-path=\"url(#left)\"/><rect x=\"22\" y=\"0\" width=\"22\" height=\"44\" fill=\"#0000FF\"/>", "0 0 44 44");
        var clippedPng = new TopologyChart()
            .Id("png-svg-raster-clipped-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(clippedArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var clippedPixels = ReadPngRgba(clippedPng, out var clippedWidth, out _);
        Assert(CountPixelsNear(clippedPixels, clippedWidth, 36, 18, 44, 88, 255, 0, 0) > 900, "PNG topology artwork should render clipped inline SVG content inside the clip-path region.");
        Assert(CountPixelsNear(clippedPixels, clippedWidth, 80, 18, 44, 88, 255, 0, 0) < 80, "PNG topology artwork should not leak clipped content outside the clip-path region.");
        Assert(CountPixelsNear(clippedPixels, 0, 255, 0) < 80, "PNG topology artwork should not paint clipPath geometry from defs as visible artwork.");
        Assert(CountPixelsNear(clippedPixels, clippedWidth, 80, 18, 44, 88, 0, 0, 255) > 900, "PNG topology artwork should continue rendering unclipped siblings after a clipped element.");

        var clipRuleArtwork = TopologyIconArtwork.InlineSvg("<defs><clipPath id=\"even\"><path d=\"M0 0 H20 V44 H0 Z M6 10 H14 V34 H6 Z\" clip-rule=\"evenodd\"/></clipPath><clipPath id=\"nonzero\"><path d=\"M24 0 H44 V44 H24 Z M30 10 H38 V34 H30 Z\"/></clipPath></defs><rect x=\"0\" y=\"0\" width=\"20\" height=\"44\" fill=\"#FF0000\" clip-path=\"url(#even)\"/><rect x=\"24\" y=\"0\" width=\"20\" height=\"44\" fill=\"#0000FF\" clip-path=\"url(#nonzero)\"/>", "0 0 44 44");
        var clipRulePng = new TopologyChart()
            .Id("png-svg-raster-clip-rule-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(clipRuleArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var clipRulePixels = ReadPngRgba(clipRulePng, out var clipRuleWidth, out _);
        Assert(CountPixelsNear(clipRulePixels, clipRuleWidth, 36, 18, 40, 88, 255, 0, 0) > 900, "PNG topology artwork should render the outer clipped region for clip-rule evenodd paths.");
        Assert(CountPixelsNear(clipRulePixels, clipRuleWidth, 48, 38, 16, 48, 255, 0, 0) < 40, "PNG topology artwork should preserve holes for clip-rule evenodd clip paths.");
        Assert(CountPixelsNear(clipRulePixels, clipRuleWidth, 96, 38, 16, 48, 0, 0, 255) > 260, "PNG topology artwork should use SVG's nonzero clip-rule default when clip-rule is omitted.");

        var maskedArtwork = TopologyIconArtwork.InlineSvg("<defs><mask id=\"left-mask\"><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"#000000\"/><rect x=\"0\" y=\"0\" width=\"22\" height=\"44\" fill=\"#FFFFFF\"/></mask></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"#FF0000\" mask=\"url(#left-mask)\"/><rect x=\"22\" y=\"0\" width=\"22\" height=\"44\" fill=\"#0000FF\"/>", "0 0 44 44");
        var maskedPng = new TopologyChart()
            .Id("png-svg-raster-masked-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(maskedArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var maskedPixels = ReadPngRgba(maskedPng, out var maskedWidth, out _);
        Assert(CountPixelsNear(maskedPixels, maskedWidth, 36, 18, 44, 88, 255, 0, 0) > 900, "PNG topology artwork should reveal masked SVG content through white mask regions.");
        Assert(CountPixelsNear(maskedPixels, maskedWidth, 80, 18, 44, 88, 255, 0, 0) < 80, "PNG topology artwork should hide masked SVG content through black mask regions.");
        Assert(CountPixelsNear(maskedPixels, maskedWidth, 36, 18, 88, 88, 255, 255, 255) < 80, "PNG topology artwork should not paint mask geometry from defs as visible artwork.");
        Assert(CountPixelsNear(maskedPixels, maskedWidth, 80, 18, 44, 88, 0, 0, 255) > 900, "PNG topology artwork should continue rendering siblings after a masked element.");

        var useArtwork = TopologyIconArtwork.InlineSvg("<defs><symbol id=\"left-symbol\" viewBox=\"0 0 10 10\"><rect x=\"0\" y=\"0\" width=\"10\" height=\"10\" fill=\"#FF0000\"/></symbol><symbol id=\"right-symbol\" viewBox=\"0 0 10 10\"><circle cx=\"5\" cy=\"5\" r=\"5\" fill=\"#0000FF\"/></symbol></defs><use href=\"#left-symbol\" x=\"0\" y=\"0\" width=\"22\" height=\"44\"/><use href=\"#right-symbol\" x=\"22\" y=\"0\" width=\"22\" height=\"44\"/>", "0 0 44 44");
        var usePng = new TopologyChart()
            .Id("png-svg-raster-use-symbol-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(useArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var usePixels = ReadPngRgba(usePng, out var useWidth, out _);
        Assert(CountPixelsNear(usePixels, useWidth, 36, 18, 44, 88, 255, 0, 0) > 900, "PNG topology artwork should expand symbol references through SVG use elements.");
        Assert(CountPixelsNear(usePixels, useWidth, 80, 18, 44, 88, 0, 0, 255) > 520, "PNG topology artwork should place multiple use references with their own viewport.");

        var patternArtwork = TopologyIconArtwork.InlineSvg("<defs><pattern id=\"stripe-source\"><rect x=\"0\" y=\"0\" width=\"11\" height=\"11\" fill=\"#FF0000\"/><rect x=\"5.5\" y=\"0\" width=\"5.5\" height=\"11\" fill=\"#0000FF\"/></pattern><pattern id=\"stripe\" href=\"#stripe-source\" patternUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"11\" height=\"11\"/></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"url(#stripe)\"/>", "0 0 44 44");
        var patternPng = new TopologyChart()
            .Id("png-svg-raster-pattern-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(patternArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var patternPixels = ReadPngRgba(patternPng, out _, out _);
        Assert(CountPixelsNear(patternPixels, 255, 0, 0) > 1500, "PNG topology artwork should rasterize SVG pattern fills instead of replacing them with a solid fallback.");
        Assert(CountPixelsNear(patternPixels, 0, 0, 255) > 1500, "PNG topology artwork should repeat SVG pattern tiles across filled contours.");

        var stylesheetArtwork = TopologyIconArtwork.InlineSvg("<style>g.scope .body.primary{fill:rgb(100% 0% 0%)}g.scope path.outline.active{fill:none;stroke:rgba(0,0,255,1);stroke-width:4}.gone{display:none}g.scope circle#accent.hot{fill:rgb(0 170 0)}.palette stop.warm{stop-color:rgb(255,0,0)}.palette stop.cool{stop-color:rgba(0,0,255,100%)}</style><defs><linearGradient id=\"sheet-gradient\" class=\"palette\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"0%\"><stop class=\"warm\" offset=\"0%\"/><stop class=\"cool\" offset=\"100%\"/></linearGradient></defs><g class=\"scope\"><rect class=\"body primary\" x=\"0\" y=\"0\" width=\"18\" height=\"18\"/><path class=\"outline active\" d=\"M24 8 H42\"/><circle id=\"accent\" class=\"hot\" cx=\"9\" cy=\"33\" r=\"7\"/><rect class=\"gone\" x=\"22\" y=\"22\" width=\"20\" height=\"20\" fill=\"#FF00FF\"/><rect x=\"24\" y=\"24\" width=\"18\" height=\"16\" fill=\"url(#sheet-gradient)\"/></g>", "0 0 44 44");
        var stylesheetPng = new TopologyChart()
            .Id("png-svg-raster-stylesheet-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(stylesheetArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var stylesheetPixels = ReadPngRgba(stylesheetPng, out _, out _);
        Assert(CountPixelsNear(stylesheetPixels, 255, 0, 0) > 900, "PNG topology artwork should apply CSS rgb color fills from descendant multi-class SVG stylesheet declarations.");
        Assert(CountPixelsNear(stylesheetPixels, 0, 0, 255) > 120, "PNG topology artwork should apply CSS rgba colors from descendant compound class SVG stylesheet declarations and scoped gradient stops.");
        Assert(CountPixelsNear(stylesheetPixels, 0, 170, 0) > 120, "PNG topology artwork should apply descendant id-and-class SVG stylesheet declarations.");
        Assert(CountPixelsNear(stylesheetPixels, 255, 0, 255) < 40, "PNG topology artwork should apply display:none from SVG stylesheet rules.");

        var variableArtwork = TopologyIconArtwork.InlineSvg("<style>.theme{--primary:#FF0000;--line:rgb(0 0 255)}.theme .body{fill:var(--primary)}.theme .line{fill:none;stroke:var(--line);stroke-width:4}.theme .fallback{fill:var(--missing,#00AA00)}.palette{--warm:#FF0000;--cool:rgba(0,0,255,100%)}</style><defs><linearGradient id=\"variable-gradient\" class=\"palette\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"0%\"><stop offset=\"0%\" stop-color=\"var(--warm)\"/><stop offset=\"100%\" style=\"stop-color:var(--cool)\"/></linearGradient></defs><g class=\"theme\"><rect class=\"body\" x=\"0\" y=\"0\" width=\"18\" height=\"18\"/><path class=\"line\" d=\"M24 8 H42\"/><circle class=\"fallback\" cx=\"9\" cy=\"33\" r=\"7\"/><rect x=\"24\" y=\"24\" width=\"18\" height=\"16\" fill=\"url(#variable-gradient)\"/></g>", "0 0 44 44");
        var variablePng = new TopologyChart()
            .Id("png-svg-raster-css-variable-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(variableArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var variablePixels = ReadPngRgba(variablePng, out _, out _);
        Assert(CountPixelsNear(variablePixels, 255, 0, 0) > 900, "PNG topology artwork should resolve inherited CSS custom properties for SVG fills and gradient stops.");
        Assert(CountPixelsNear(variablePixels, 0, 0, 255) > 120, "PNG topology artwork should resolve CSS variables in SVG strokes and inline stop styles.");
        Assert(CountPixelsNear(variablePixels, 0, 170, 0) > 120, "PNG topology artwork should resolve SVG var() fallback values when custom properties are absent.");

        var textSpanArtwork = TopologyIconArtwork.InlineSvg("<text x=\"8\" y=\"14\" font-size=\"10\" font-weight=\"700\" dominant-baseline=\"middle\"><tspan fill=\"#FF0000\">A</tspan><tspan dx=\"12\" fill=\"#0000FF\">B</tspan><tspan x=\"8\" dy=\"16\" fill=\"#00AA00\">C</tspan></text>", "0 0 44 44");
        var textSpanPng = new TopologyChart()
            .Id("png-svg-raster-text-span-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(textSpanArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var textSpanPixels = ReadPngRgba(textSpanPng, out _, out _);
        Assert(CountPixelsNear(textSpanPixels, 255, 0, 0) > 20, "PNG topology artwork should render SVG text spans with inherited positioning.");
        Assert(CountPixelsNear(textSpanPixels, 0, 0, 255) > 20, "PNG topology artwork should apply tspan dx positioning and fill style.");
        Assert(CountPixelsNear(textSpanPixels, 0, 170, 0) > 20, "PNG topology artwork should apply tspan x/dy positioning for multiline labels.");

        var strokedArtwork = TopologyIconArtwork.InlineSvg("<path d=\"M4 10 H40\" fill=\"none\" stroke=\"#FF0000\" stroke-width=\"4\" stroke-dasharray=\"4 4\" stroke-linecap=\"butt\"/><path d=\"M12 30 H32\" fill=\"none\" stroke=\"#0000FF\" stroke-width=\"4\" stroke-linecap=\"round\"/>", "0 0 44 44");
        var strokedPng = new TopologyChart()
            .Id("png-svg-raster-stroke-style-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(strokedArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var strokedPixels = ReadPngRgba(strokedPng, out var strokedWidth, out _);
        Assert(CountPixelsNear(strokedPixels, strokedWidth, 44, 34, 8, 12, 255, 0, 0) > 35, "PNG topology artwork should render visible SVG dashed stroke segments.");
        Assert(CountPixelsNear(strokedPixels, strokedWidth, 54, 34, 4, 12, 255, 0, 0) < 12, "PNG topology artwork should preserve SVG stroke-dasharray gaps.");
        Assert(CountPixelsNear(strokedPixels, strokedWidth, 55, 72, 5, 12, 0, 0, 255) > 8, "PNG topology artwork should honor round SVG stroke line caps.");

        var fillRuleArtwork = TopologyIconArtwork.InlineSvg("<path d=\"M0 0 H20 V44 H0 Z M6 10 H14 V34 H6 Z\" fill=\"#FF0000\" fill-rule=\"evenodd\"/><path d=\"M24 0 H44 V44 H24 Z M30 10 H38 V34 H30 Z\" fill=\"#0000FF\"/>", "0 0 44 44");
        var fillRulePng = new TopologyChart()
            .Id("png-svg-raster-fill-rule-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(fillRuleArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var fillRulePixels = ReadPngRgba(fillRulePng, out var fillRuleWidth, out _);
        Assert(CountPixelsNear(fillRulePixels, fillRuleWidth, 36, 18, 40, 88, 255, 0, 0) > 900, "PNG topology artwork should render the outer region of even-odd SVG paths.");
        Assert(CountPixelsNear(fillRulePixels, fillRuleWidth, 48, 38, 16, 48, 255, 0, 0) < 40, "PNG topology artwork should preserve holes for fill-rule evenodd paths.");
        Assert(CountPixelsNear(fillRulePixels, fillRuleWidth, 96, 38, 16, 48, 0, 0, 255) > 260, "PNG topology artwork should use SVG's nonzero fill-rule default when fill-rule is omitted.");

        var gradientArtwork = TopologyIconArtwork.InlineSvg("<defs><linearGradient id=\"brand-stops\"><stop offset=\"0%\" stop-color=\"#FF0000\"/><stop offset=\"100%\" stop-color=\"#0000FF\"/></linearGradient><linearGradient id=\"brand\" href=\"#brand-stops\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"0%\"/></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"url(#brand)\"/><svg x=\"11\" y=\"11\" width=\"22\" height=\"22\" viewBox=\"0 0 10 10\"><circle cx=\"5\" cy=\"5\" r=\"5\" fill=\"#00FF00\"/></svg>", "0 0 44 44");
        var gradientPng = new TopologyChart()
            .Id("png-svg-raster-gradient-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(gradientArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var gradientPixels = ReadPngRgba(gradientPng, out _, out _);
        Assert(CountPixelsNear(gradientPixels, 255, 0, 0) > 160, "PNG topology artwork should rasterize SVG linearGradient fills from defs.");
        Assert(CountPixelsNear(gradientPixels, 0, 0, 255) > 160, "PNG topology artwork should inherit stops from referenced linearGradient definitions.");
        Assert(CountPixelsNear(gradientPixels, 0, 255, 0) > 520, "PNG topology artwork should apply nested SVG viewBox scaling instead of treating nested SVG as an unscaled group.");

        var transformedGradientArtwork = TopologyIconArtwork.InlineSvg("<defs><linearGradient id=\"turn\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"0%\" gradientTransform=\"rotate(90 .5 .5)\"><stop offset=\"0%\" stop-color=\"#FF0000\"/><stop offset=\"100%\" stop-color=\"#0000FF\"/></linearGradient></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"url(#turn)\"/>", "0 0 44 44");
        var transformedGradientPng = new TopologyChart()
            .Id("png-svg-raster-transformed-gradient-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(transformedGradientArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var transformedGradientPixels = ReadPngRgba(transformedGradientPng, out var transformedGradientWidth, out _);
        Assert(CountPixelsNear(transformedGradientPixels, transformedGradientWidth, 36, 18, 88, 36, 255, 0, 0) > 280, "PNG topology artwork should apply linearGradient gradientTransform before rasterizing.");
        Assert(CountPixelsNear(transformedGradientPixels, transformedGradientWidth, 36, 70, 88, 36, 0, 0, 255) > 280, "PNG topology artwork should preserve transformed linearGradient direction.");

        var repeatedGradientArtwork = TopologyIconArtwork.InlineSvg("<defs><linearGradient id=\"repeat\" x1=\"0%\" y1=\"0%\" x2=\"25%\" y2=\"0%\" spreadMethod=\"repeat\"><stop offset=\"0%\" stop-color=\"#FF0000\"/><stop offset=\"100%\" stop-color=\"#0000FF\"/></linearGradient></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"url(#repeat)\"/>", "0 0 44 44");
        var repeatedGradientPng = new TopologyChart()
            .Id("png-svg-raster-repeated-gradient-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(repeatedGradientArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var repeatedGradientPixels = ReadPngRgba(repeatedGradientPng, out _, out _);
        Assert(CountPixelsNear(repeatedGradientPixels, 255, 0, 0) > 520, "PNG topology artwork should support repeated SVG gradient spread.");
        Assert(CountPixelsNear(repeatedGradientPixels, 0, 0, 255) > 520, "PNG topology artwork should keep repeated gradient bands instead of padding only the final stop.");

        var radialArtwork = TopologyIconArtwork.InlineSvg("<defs><radialGradient id=\"spot-stops\"><stop offset=\"0%\" stop-color=\"#FFFFFF\"/><stop offset=\"100%\" stop-color=\"#FF00FF\"/></radialGradient><radialGradient id=\"spot\" href=\"#spot-stops\" cx=\"50%\" cy=\"50%\" r=\"50%\"/></defs><rect x=\"0\" y=\"0\" width=\"44\" height=\"44\" fill=\"url(#spot)\"/>", "0 0 44 44");
        var radialPng = new TopologyChart()
            .Id("png-svg-raster-radial-gradient-artwork")
            .Viewport(new TopologyViewport(160, 120, 10))
            .Node("art", "Art", 36, 18, nodeOptions => nodeOptions.Artwork(radialArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(88).Height(88).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var radialPixels = ReadPngRgba(radialPng, out _, out _);
        Assert(CountPixelsNear(radialPixels, 255, 255, 255) > 90, "PNG topology artwork should rasterize the center of radialGradient fills.");
        Assert(CountPixelsNear(radialPixels, 255, 0, 255) > 260, "PNG topology artwork should inherit stops from referenced radialGradient definitions.");

        var radialAxisArtwork = TopologyIconArtwork.InlineSvg("<defs><radialGradient id=\"ellipse\" cx=\"50%\" cy=\"50%\" r=\"50%\"><stop offset=\"0%\" stop-color=\"#FFFFFF\"/><stop offset=\"100%\" stop-color=\"#FF00FF\"/></radialGradient></defs><rect x=\"0\" y=\"0\" width=\"80\" height=\"40\" fill=\"url(#ellipse)\"/>", "0 0 80 40");
        var radialAxisPng = new TopologyChart()
            .Id("png-svg-raster-radial-axis-gradient-artwork")
            .Viewport(new TopologyViewport(180, 120, 10))
            .Node("art", "Art", 30, 30, nodeOptions => nodeOptions.Artwork(radialAxisArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Width(120).Height(60).Symbol("ART"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false, RasterSupersampling = 1 });
        var radialAxisPixels = ReadPngRgba(radialAxisPng, out var radialAxisWidth, out _);
        Assert(CountPixelsNear(radialAxisPixels, radialAxisWidth, 66, 48, 48, 24, 255, 255, 255) > 24, "PNG topology artwork should preserve the center of radial gradients on non-square artwork.");
        Assert(CountPixelsNear(radialAxisPixels, radialAxisWidth, 45, 30, 90, 10, 255, 0, 255) > 120, "PNG topology artwork should rasterize objectBoundingBox radial gradients as ellipses on non-square artwork.");

        var artworkFallbackPng = new TopologyChart()
            .Id("png-artwork-fallback")
            .Viewport(new TopologyViewport(220, 150, 12))
            .Node("cloud", "Cloud", 34, 32, nodeOptions => nodeOptions.Artwork(backdropArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(150).Height(80).Symbol("CLD"))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false });
        var cardFallbackPng = new TopologyChart()
            .Id("png-artwork-fallback")
            .Viewport(new TopologyViewport(220, 150, 12))
            .Node("cloud", "Cloud", 34, 32, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(150).Height(80).Symbol("CLD"))
            .UpdateNode("cloud", n => n.DisplayMode(TopologyNodeDisplayMode.Card).Badge((string?)null))
            .ToPng(new TopologyRenderOptions { IncludeLegend = false });
        Assert(!artworkFallbackPng.SequenceEqual(cardFallbackPng), "PNG artwork nodes should use a deterministic artwork fallback surface distinct from card nodes.");

        var autoChart = new TopologyChart()
            .Id("auto-artwork-topology")
            .LayoutMode(TopologyLayoutMode.Layered)
            .Node("auto-art", "Auto Artwork", nodeOptions => nodeOptions.Artwork(backdropArtwork, TopologyNodeDisplayMode.Artwork).Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Healthy).Width(112).Height(72).Symbol("ART"))
            .Node("auto-target", "Target", nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(96).Height(64).Symbol("APP"))
            .Edge("auto-route", "auto-art", "auto-target", "auto", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward));
        var autoSvg = autoChart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        Assert(autoSvg.Contains("data-layout-mode=\"Layered\"", StringComparison.Ordinal), "Auto artwork nodes should participate in deterministic layout modes.");
        Assert(autoSvg.Contains("data-node-id=\"auto-art\"", StringComparison.Ordinal) && autoSvg.Contains("data-node-artwork-source=\"node\"", StringComparison.Ordinal), "Auto artwork nodes should preserve node-supplied artwork metadata after layout.");
        var autoImage = TopologyEntity(autoSvg, "node", "auto-art").Descendants().Single(element => element.Name.LocalName == "image");
        Assert((double?)autoImage.Attribute("width") == 112 && (double?)autoImage.Attribute("height") == 72 && autoImage.Attributes().Any(attribute => attribute.Name.LocalName == "href" && attribute.Value.StartsWith("data:image/png;base64,", StringComparison.Ordinal)), "Auto artwork nodes should render a detached native image covering their complete resolved bounds.");

        var inferredBackdropChart = new TopologyChart()
            .Id("inferred-artwork-route")
            .Viewport(new TopologyViewport(360, 160, 20))
            .Node("source", "Source", 36, 62, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).Width(54).Height(38).Symbol("S"))
            .Node("backdrop", "Backdrop", 112, 24, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Cloud).Status(TopologyHealthStatus.Unknown).Width(140).Height(112).Symbol("BG"))
            .Node("target", "Target", 280, 62, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(54).Height(38).Symbol("T"))
            .Edge("through-backdrop", "source", "target", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal));
        foreach (var node in inferredBackdropChart.Nodes) {
            if (!string.Equals(node.Id, "backdrop", StringComparison.Ordinal)) continue;
            node.Artwork = backdropArtwork;
        }
        var inferredBackdropSvg = inferredBackdropChart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        var inferredBackdropNodeTag = TopologyNodeStartTag(inferredBackdropSvg, "inferred-artwork-route", "backdrop");
        var inferredBackdropEdgeTag = TopologyEdgeStartTag(inferredBackdropSvg, "inferred-artwork-route", "through-backdrop");
        Assert(inferredBackdropNodeTag.Contains("data-node-display-mode=\"Artwork\"", StringComparison.Ordinal), "Safe direct node artwork should infer artwork display mode without requiring fluent helpers.");
        Assert(inferredBackdropEdgeTag.Contains("data-route-obstacle-count=\"0\"", StringComparison.Ordinal), "Inferred artwork backdrops should not reserve edge-route obstacles.");

        var cardArtworkObstacleChart = new TopologyChart()
            .Id("card-artwork-route")
            .Viewport(new TopologyViewport(360, 160, 20))
            .Node("source", "Source", 36, 62, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Endpoint).Status(TopologyHealthStatus.Healthy).Width(54).Height(38).Symbol("S"))
            .Node("card", "Card", 136, 38, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(88).Height(78).Symbol("C"))
            .Node("target", "Target", 280, 62, nodeOptions => nodeOptions.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Healthy).Width(54).Height(38).Symbol("T"))
            .Edge("around-card", "source", "target", nodeOptions => nodeOptions.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Healthy).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.ObstacleAvoidingOrthogonal))
            .NodeArtwork("card", imageArtwork, TopologyNodeDisplayMode.Card);
        var cardArtworkSvg = cardArtworkObstacleChart.ToSvg(new TopologyRenderOptions { IncludeLegend = false });
        var cardArtworkEdgeTag = TopologyEdgeStartTag(cardArtworkSvg, "card-artwork-route", "around-card");
        Assert(cardArtworkEdgeTag.Contains("data-route-obstacle-count=\"1\"", StringComparison.Ordinal), "Card-mode artwork nodes should still reserve edge-route obstacles.");
    }

    private static string TopologyNodeStartTag(string svg, string chartId, string nodeId) {
        return TopologyEntityStartTag(svg, "node", nodeId);
    }

    private static string TopologyEdgeStartTag(string svg, string chartId, string edgeId) {
        return TopologyEntityStartTag(svg, "edge", edgeId);
    }

    private static string TopologyEntityStartTag(string svg, string kind, string id) {
        var element = System.Xml.Linq.XDocument.Parse(svg).Descendants().SingleOrDefault(candidate =>
            (string?)candidate.Attribute("data-cfx-role") == "topology-" + kind && (string?)candidate.Attribute("data-" + kind + "-id") == id);
        if (element == null) return string.Empty;
        return new System.Xml.Linq.XElement(element.Name, element.Attributes()).ToString(System.Xml.Linq.SaveOptions.DisableFormatting);
    }

    private static int CountPixelsNear(byte[] rgba, int red, int green, int blue) {
        var count = 0;
        for (var i = 0; i + 3 < rgba.Length; i += 4) {
            if (rgba[i + 3] < 180) continue;
            if (Math.Abs(rgba[i] - red) <= 24 && Math.Abs(rgba[i + 1] - green) <= 24 && Math.Abs(rgba[i + 2] - blue) <= 24) count++;
        }

        return count;
    }

    private static int CountPixelsNear(byte[] rgba, int width, int x, int y, int regionWidth, int regionHeight, int red, int green, int blue) {
        var count = 0;
        for (var yy = Math.Max(0, y); yy < y + regionHeight; yy++) {
            for (var xx = Math.Max(0, x); xx < x + regionWidth; xx++) {
                var index = (yy * width + xx) * 4;
                if (index < 0 || index + 3 >= rgba.Length || rgba[index + 3] < 180) continue;
                if (Math.Abs(rgba[index] - red) <= 24 && Math.Abs(rgba[index + 1] - green) <= 24 && Math.Abs(rgba[index + 2] - blue) <= 24) count++;
            }
        }

        return count;
    }
}
