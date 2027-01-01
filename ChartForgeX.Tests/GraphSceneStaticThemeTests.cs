using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Raster;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class GraphSceneStaticThemeTests {
    private static GraphScene Scene() => new GraphScene("estate", "Estate")
        .Node("global", "Global")
        .Node("europe", "Europe", node => { node.ParentId = "global"; node.Status = "warning"; })
        .Node("apac", "Asia Pacific", node => node.ParentId = "global")
        .Edge("global-europe", "global", "europe")
        .Edge("global-apac", "global", "apac");

    [Fact]
    public void StaticSvgDefaultsToTheLightThemeWithoutAFixedBackground() {
        var svg = Scene().ToSvg();
        Assert.Contains("data-cfx-graph-theme=\"light\"", svg, StringComparison.Ordinal);
        Assert.Contains("fill:var(--cfx-color-paper,#ffffff)", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("style=\"fill:#ffffff\"", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ThemeMode.Dark, "dark")]
    [InlineData(ThemeMode.Auto, "system")]
    public void StaticSvgCarriesTheRequestedTheme(ThemeMode theme, string expected) {
        var svg = Scene().ToSvg(configure: options => options.ThemeMode = theme);
        Assert.Contains("data-cfx-graph-theme=\"" + expected + "\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void StaticPngPaintsTheDarkThemeBackground() {
        var light = PngReader.Decode(Scene().ToPng(configure: options => { options.Width = 320; options.Height = 180; }));
        var dark = PngReader.Decode(Scene().ToPng(configure: options => {
            options.Width = 320;
            options.Height = 180;
            options.ThemeMode = ThemeMode.Dark;
        }));

        Assert.True(Luminance(light, 2, 2) > 240, "The light static graph should keep its white paper.");
        Assert.True(Luminance(dark, 2, 2) < 40, "The dark static graph should paint the dark paper in PNG as well as SVG.");
        Assert.True(Luminance(light, 160, 90) > 240, "The light static graph should use the light theme inside its canvas.");
        Assert.True(Luminance(dark, 160, 90) < 80, "The dark static graph should use the dark theme inside its canvas.");
        Assert.NotEqual(light.Pixels, dark.Pixels);
    }

    [Fact]
    public void SystemThemePngRendersLight() {
        var system = Scene().ToPng(configure: options => { options.Width = 320; options.Height = 180; options.ThemeMode = ThemeMode.Auto; });
        var light = Scene().ToPng(configure: options => { options.Width = 320; options.Height = 180; });
        Assert.Equal(light, system);
    }

    [Fact]
    public void UndefinedThemeIsRejected() {
        Assert.Throws<InvalidOperationException>(() => Scene().ToSvg(configure: options => options.ThemeMode = (ThemeMode)42));
    }

    private static double Luminance(RgbaImage image, int x, int y) {
        var index = (y * image.Width + x) * 4;
        return 0.2126 * image.Pixels[index] + 0.7152 * image.Pixels[index + 1] + 0.0722 * image.Pixels[index + 2];
    }
}
