using System.Text.RegularExpressions;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class VisualThemeEffectsEdgeCaseTests {
    [Theory]
    [InlineData("#FFFFFF", "#000000", "#828282,#00B400,#000000")]
    [InlineData("#FFFFFF", "#000000", "#FF0000,#0000FF,#646464")]
    [InlineData("#767676", "#FFFFFF", "#000000,#000000,#000000")]
    [InlineData("#111827", "#FFFFFF", "#FF0000,#0000FF,#111827")]
    public void RenderedGlassKeepsTileTextReadableOverEveryPatch(string text, string tint, string patches) {
        var ink = ChartColor.FromHex(text);
        var colors = patches.Split(',').Select(ChartColor.FromHex).ToArray();
        const int width = 400, height = 200;
        var backdrop = new byte[width * height * 4];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++) {
            var color = colors[Math.Max(0, Math.Min(colors.Length - 1, (x - 220) / 45))];
            var at = (y * width + x) * 4;
            backdrop[at] = color.R; backdrop[at + 1] = color.G; backdrop[at + 2] = color.B; backdrop[at + 3] = 255;
        }
        var canvas = Glass(new VisualGlass(1, 0, ChartColor.FromHex(tint)))
            .AddImage(new RgbaImage(width, height, backdrop), 0, 0, width, height).AddInfoTile(40, 40, 320, 120, "PC", "A", "B", "C");
        canvas.Style.TileValueColor = canvas.Style.TileLabelColor = canvas.Style.TileDetailColor = ink;
        var image = canvas.ToRgbaImage();
        var density = image.Width / width;
        var worst = double.MaxValue;
        // The strip under the text crosses every patch.
        for (var x = 230; x < 345; x++) {
            var at = (image.Width * 148 * density + x * density) * 4;
            worst = Math.Min(worst, ChartColorMath.ContrastRatio(ink, ChartColor.FromRgb(image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2])));
        }
        Assert.True(worst >= 4.45, "Contrast " + worst); // 4.5 before eight-bit blending
    }

    [Fact]
    public void AnSvgWithABackdropItCannotReadGetsASolidTile() {
        var theme = new VisualGlass(12, .3);
        var linked = Glass(theme).AddLayer(new VisualCanvasImageLayer(0, 0, 400, 200) { Href = "https://example.com/wallpaper.png" }).AddInfoTile(40, 40, 200, 100, "PC", "A", "B").ToSvg();
        Assert.DoesNotContain("data-cfx-effect=\"glass\"", linked);
        Assert.Matches("effect-glass-tint\"[^>]* fill-opacity=\"1\"", linked);
        // A picture that the blur doesn't reach changes nothing.
        var apart = Glass(theme).AddLayer(new VisualCanvasImageLayer(340, 150, 40, 40) { Href = "https://example.com/logo.png" }).AddInfoTile(20, 20, 200, 80, "PC", "A", "B").ToSvg();
        Assert.Contains("data-cfx-effect=\"glass\"", apart);
    }

    [Fact]
    public void ACanvasTooLargeToRasterizeStillExportsAsSvg() {
        var canvas = VisualCanvas.Create(20000, 20000).Theme(GlassTheme(new VisualGlass(12, .3))).ThemeMode(ThemeMode.Dark).AddInfoTile(40, 40, 200, 100, "PC", "A", "B");
        Assert.Matches("effect-glass-tint\"[^>]* fill-opacity=\"1\"", canvas.ToSvg());
        Assert.Throws<ArgumentOutOfRangeException>(() => canvas.RasterScale(1).ToRgbaImage());
    }

    [Fact]
    public void AMiddleWidthPeaksHalfwayWhereverThePointsAre() {
        foreach (var points in new[] { new[] { 20d, 280 }, new[] { 20d, 30, 280 }, new[] { 20d, 150, 280 } }) {
            var image = Overlay().AddLayer(new VisualCanvasStrokeLayer(points.Select(x => new ChartPoint(x, 50)), 0, 0, ChartColor.Black, ChartColor.Black) { MiddleWidth = 40 }).ToRgbaImage();
            Assert.InRange(Covered(image, 150), 39, 41);
            Assert.InRange(Covered(image, 85), 19, 22);
        }
    }

    [Fact]
    public void AClosedStrokeTakesItsEndColorInBothFormats() {
        var points = new[] { new ChartPoint(20, 20), new ChartPoint(100, 20), new ChartPoint(100, 80), new ChartPoint(20, 20) };
        var canvas = Overlay().AddTaperedStroke(points, 6, 6, ChartColor.FromHex("#FF0000"), ChartColor.FromHex("#0000FF"));
        var image = canvas.ToRgbaImage();
        var at = (20 * image.Width + 60) * 4;
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, image.Pixels.Skip(at).Take(4));
        Assert.DoesNotContain("#FF0000", canvas.ToSvg(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GlowKeepsToVisibleSolidLines() {
        var glowing = VisualTheme.Graphite().WithEffects(VisualThemeEffects.None, new VisualThemeEffects(glow: new VisualGlow(6, .4, ChartColor.White)));
        string Svg(Action<Chart> add) { var chart = Chart.Create().Size(420, 260).Theme(glowing).ThemeMode(ThemeMode.Dark); add(chart); return chart.ToSvg(); }
        var points = new[] { new ChartPoint(1, 4), new ChartPoint(2, 7), new ChartPoint(3, 5) };
        Assert.Contains("effect-glow", Svg(chart => chart.AddLine("Line", points)));
        Assert.DoesNotContain("effect-glow", Svg(chart => chart.AddArea("Area", points)));
        Assert.DoesNotContain("effect-glow", Svg(chart => chart.AddStepArea("Steps", points)));
        Assert.DoesNotContain("effect-glow", Svg(chart => { chart.AddLine("Hidden", points); chart.Series[0].StrokeStyle = new ChartStrokeStyle(ChartColor.Transparent); }));
        Assert.DoesNotContain("effect-glow", Svg(chart => { chart.AddLine("Dashed", points); chart.Series[0].StrokeStyle = new ChartStrokeStyle(dash: new[] { 4d, 4d }); }));
        // A trend line is dashed until its style makes it solid.
        Assert.DoesNotContain("trend-line-effect-glow", Svg(chart => chart.AddTrendLine("Trend", points)));
        Assert.Contains("trend-line-effect-glow", Svg(chart => { chart.AddTrendLine("Trend", points); chart.Series[0].StrokeStyle = new ChartStrokeStyle(dash: Array.Empty<double>()); }));
    }

    [Fact]
    public void TheReportedReachHoldsTheWholeShadow() {
        var bounds = new ChartRect(100, 100, 220, 160);
        foreach (var sigma in new[] { 2d, 9, 20, 32 }) foreach (var opacity in new[] { .02, .131, .5, 1 }) foreach (var spread in new[] { -4, 0, 6 }) {
            var shadow = new VisualDropShadow(ChartColor.Black, 3, -5, sigma, spread: spread, opacity: opacity);
            var reach = VisualElevation.Reach(shadow) + 1e-9;
            Assert.All(VisualElevation.Build(shadow, bounds, 8), layer => Assert.True(layer.Bounds.X >= bounds.X - reach && layer.Bounds.Y >= bounds.Y - reach
                && layer.Bounds.Right <= bounds.Right + reach && layer.Bounds.Bottom <= bounds.Bottom + reach));
        }
    }

    [Fact]
    public void ThemeJsonKeepsTheShadowDitherChoice() {
        var plain = new VisualDropShadow(ChartColor.Black, 0, 2, 6, orderedDither: false);
        var json = VisualTheme.Graphite().WithEffects(new VisualThemeEffects(plain, plain), VisualThemeEffects.None).ToJson();
        var effects = VisualTheme.FromJson(json).ResolveEffects(ThemeMode.Light);
        Assert.False(effects.CardElevation!.OrderedDither);
        Assert.False(effects.TileElevation!.OrderedDither);
        var older = VisualTheme.FromJson(Regex.Replace(json, ",\\s*\"orderedDither\"\\s*:\\s*false", string.Empty));
        Assert.True(older.ResolveEffects(ThemeMode.Light).CardElevation!.OrderedDither);
    }

    [Fact]
    public void AHardNodeShadowFollowsTheNodeCorner() {
        var hard = new VisualThemeEffects(tileElevation: new VisualDropShadow(ChartColor.Black, 0, 0, 0, opacity: 1));
        foreach (var shape in new TopologyNodeShape?[] { null, TopologyNodeShape.Rounded, TopologyNodeShape.Rectangle, TopologyNodeShape.Stadium }) {
            string Svg(VisualThemeEffects effects) {
                var map = TopologyChart.Create().Id("map").Theme(VisualTheme.Graphite().WithEffects(effects, VisualThemeEffects.None)).ThemeMode(ThemeMode.Light)
                    .Viewport(new TopologyViewport(220, 160, 20)).AddNode("a", "First", 50, 50, width: 120, height: 60);
                map.Nodes[0].Shape = shape;
                return Convert.ToBase64String(map.ToPng());
            }
            // Same outline and no offset, so nothing of the shadow shows beyond the card's own edge pixels.
            byte[] flat = PngReader.Decode(Convert.FromBase64String(Svg(VisualThemeEffects.None))).Pixels, raised = PngReader.Decode(Convert.FromBase64String(Svg(hard))).Pixels;
            var darkened = Enumerable.Range(0, flat.Length / 4).Count(pixel => flat[pixel * 4] - raised[pixel * 4] > 160);
            Assert.True(darkened == 0, shape + ": " + darkened);
        }
    }

    private static VisualTheme GlassTheme(VisualGlass glass) => VisualTheme.Graphite().WithEffects(new VisualThemeEffects(glass: glass), new VisualThemeEffects(glass: glass));

    private static VisualCanvas Glass(VisualGlass glass) => VisualCanvas.Create(400, 200).Theme(GlassTheme(glass)).ThemeMode(ThemeMode.Dark).BackdropStyle(VisualCanvasBackdropStyle.Plain);

    private static VisualCanvas Overlay() => VisualCanvas.Create(300, 100).RasterScale(1).BackdropStyle(VisualCanvasBackdropStyle.Transparent);

    private static int Covered(RgbaImage image, int x) => Enumerable.Range(0, image.Height).Count(y => image.Pixels[(y * image.Width + x) * 4 + 3] > 127);
}
