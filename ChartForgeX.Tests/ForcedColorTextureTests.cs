using System.Linq;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Themes;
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
        // One texture per series, chosen by the paint its bars really carry, and defined in the drawing.
        Assert.Equal(4, textures.Select(match => match.Groups[2].Value).Distinct().Count());
        Assert.All(textures, match => {
            Assert.Contains(" fill=\"" + match.Groups[1].Value + "\"", svg);
            Assert.Contains("id=\"" + match.Groups[2].Value + "\"", svg);
        });
        Assert.DoesNotContain("<script", svg);
    }

    [Fact]
    public void ADrawingWithOneSeriesColourCarriesNoTextures() {
        Assert.DoesNotContain("-texture-", Bars(1).ToSvg());
    }

    [Fact]
    public void AStoryTakesTheDrawingWithoutItsTextures() {
        var chart = Bars(4);
        var story = new ChartForgeX.Stories.VisualStoryMediaSurface(chart.ToPng(), "Orders", chart.ToSvg());
        Assert.DoesNotContain("texture", story.Svg);
        Assert.Equal(Regex.Matches(chart.ToSvg(), "data-cfx-role=\"bar\"").Count, Regex.Matches(story.Svg, "data-cfx-role=\"bar\"").Count);
    }
}
