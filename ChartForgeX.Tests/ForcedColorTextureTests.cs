using System.Linq;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ForcedColorTextureTests {
    private static Chart Bars(int series) => Chart.Bar("Orders", c => {
        c.Size(480, 280);
        for (var index = 0; index < series; index++) c.Series("Site " + index, ChartPoints.FromValues(3 + index, 5, 4));
    });

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void EverySeriesColourGetsItsOwnTexture(ThemeMode mode) {
        var svg = Bars(4).ThemeMode(mode).ToSvg();
        var rules = svg.Substring(svg.IndexOf("@media (forced-colors:active)", System.StringComparison.Ordinal));
        var textures = Regex.Matches(rules, @"\[fill=""([^""]+)""\]\{fill:url\(#([^)]+)\)").Cast<Match>().ToArray();
        // The first series is plain ink and every other one has a texture, chosen by the paint its bars really carry.
        Assert.Single(Regex.Matches(rules, @"\[fill=""[^""]+""\]\{fill:CanvasText;stroke:CanvasText").Cast<Match>());
        Assert.Equal(3, textures.Select(match => match.Groups[2].Value).Distinct().Count());
        Assert.All(textures, match => {
            Assert.Contains(" fill=\"" + match.Groups[1].Value + "\"", svg);
            Assert.Contains("id=\"" + match.Groups[2].Value + "\"", svg);
        });
        Assert.DoesNotContain("<script", svg);
    }

    [Fact]
    public void ADrawingWithOneColourFollowsForcedColours() {
        var bars = Bars(1).ToSvg();
        Assert.DoesNotContain("-texture-", bars);
        Assert.Contains("{fill:CanvasText;stroke:CanvasText", Rules(bars));
        Assert.Contains("{stroke:CanvasText}", Rules(Chart.Line("Orders", c => c.Series("Site", ChartPoints.FromValues(3, 5, 4))).ToSvg()));
    }

    [Fact]
    public void AGaugeKeepsItsRemainingRangeInForcedColours() {
        var svg = Chart.Create("Capacity", c => c.Gauge("Used", 72)).ToSvg();
        Assert.Contains("data-cfx-role=\"gauge-track\"", svg);
        Assert.Contains("[data-cfx-role$=\"-track\"]{stroke:GrayText}", Rules(svg));
        Assert.Contains("fill:CanvasText", Rules(svg));
    }

    [Fact]
    public void ATopologyAndABlockFollowForcedColours() {
        var topology = Rules(Diagram.Topology("Sites", t => t.Node("a", "Gateway").Node("b", "Store").Edge("ab", "a", "b", "nightly")).ToSvg());
        Assert.Contains("fill:Canvas}", topology);
        Assert.Contains("CanvasText", topology);
        Assert.Contains("[data-cfx-role$=\"label-surface\"]{fill:Canvas;stroke:GrayText", topology);
        var tree = new ChartForgeX.VisualBlocks.TreeViewBlock().Item("a", "Gateway");
        Assert.Contains("fill:Canvas", Rules(tree.ToSvg()));
    }

    [Fact]
    public void ADiagramsFaintStatusSurfaceStaysASurface() {
        var svg = Diagram.Topology("Sites", t => t.Group("core", "Core", g => g.Status(TopologyHealthStatus.Warning)).Node("a", "Gateway", n => n.GroupId("core"))).ToSvg();
        var surface = Regex.Match(svg, @"<[a-z]+ [^>]*data-cfx-role=""topology-group-surface""[^>]*>").Value;
        var paint = Regex.Match(surface, " fill=\"([^\"]+)\"").Groups[1].Value;
        Assert.Matches(Regex.Escape("[fill=\"" + paint + "\"]") + @"[^{}]*\{fill:Canvas\}", Rules(svg));
    }

    // A page shows one width at a time, so every width shares one block of rules and one set of patterns.
    [Fact]
    public void AWidthSetWritesItsTexturesOnceForEveryWidth() {
        string Set(params int[] widths) => new ChartForgeX.Html.HtmlChartRenderer().RenderWidths(Bars(4), "orders", widths);
        foreach (var html in new[] { Set(800, 390), Set(1000, 800, 600, 500, 390, 280) }) {
            Assert.Single(Regex.Matches(html, @"@media \(forced-colors:active\)").Cast<Match>());
            Assert.Equal(3, Regex.Matches(html, "<pattern ").Count);
            var textures = Regex.Matches(Rules(html), @"([^{},]+)\{fill:url\(#([^)]+)\)").Cast<Match>().ToArray();
            Assert.Equal(3, textures.Select(match => match.Groups[2].Value).Distinct().Count());
            Assert.All(textures, match => {
                Assert.Contains("id=\"" + match.Groups[2].Value + "\"", html);
                Assert.Contains(match.Groups[1].Value.StartsWith(".", System.StringComparison.Ordinal) ? "class=\"" + match.Groups[1].Value.Substring(1) + "\"" : match.Groups[1].Value.Trim('[', ']'), html);
            });
        }
    }

    private static string Rules(string svg) => svg.Substring(svg.IndexOf("@media (forced-colors:active)", System.StringComparison.Ordinal));

    [Fact]
    public void AStoryTakesTheDrawingWithoutItsTextures() {
        var chart = Bars(4);
        var story = new ChartForgeX.Stories.VisualStoryMediaSurface(chart.ToPng(), "Orders", chart.ToSvg());
        Assert.DoesNotContain("texture", story.Svg);
        Assert.Equal(Regex.Matches(chart.ToSvg(), "data-cfx-role=\"bar\"").Count, Regex.Matches(story.Svg, "data-cfx-role=\"bar\"").Count);
    }
}
