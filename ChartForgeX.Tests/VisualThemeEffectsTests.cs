using System.Text.RegularExpressions;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Stories;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class VisualThemeEffectsTests {
    private static readonly ThemeMode[] Modes = { ThemeMode.Light, ThemeMode.Dark };

    [Fact]
    public void AThemeWithoutEffectsRendersAndSerializesAsBefore() {
        var plain = VisualTheme.Graphite();
        var empty = plain.WithEffects(VisualThemeEffects.None, VisualThemeEffects.None);
        Assert.Equal(plain.ToJson(), empty.ToJson());
        using var json = System.Text.Json.JsonDocument.Parse(plain.ToJson());
        foreach (var mode in new[] { "light", "dark" }) Assert.False(json.RootElement.GetProperty(mode).TryGetProperty("effects", out _));
        foreach (var mode in Modes) {
            Assert.Equal(LineChart(plain, mode).ToSvg(), LineChart(empty, mode).ToSvg());
            Assert.Equal(Map(plain, mode).ToSvg(), Map(empty, mode).ToSvg());
            Assert.Equal(Canvas(plain, mode).ToSvg(), Canvas(empty, mode).ToSvg());
            foreach (var svg in new[] { LineChart(plain, mode).ToSvg(), Map(plain, mode).ToSvg(), Canvas(plain, mode).ToSvg() }) {
                Assert.DoesNotContain("effect-", svg);
                Assert.DoesNotContain("prefers-reduced-transparency", svg);
            }
        }
    }

    [Fact]
    public void EveryPresetSurvivesAJsonRoundTrip() {
        foreach (var preset in new Func<ThemeMode, VisualThemeEffects>[] { VisualThemeEffects.Elevated, VisualThemeEffects.Luminous, VisualThemeEffects.Frosted }) {
            var theme = VisualTheme.Graphite().WithEffects(preset);
            var read = VisualTheme.FromJson(theme.ToJson());
            Assert.Equal(theme.ToJson(), read.ToJson());
            foreach (var mode in Modes) Assert.Equal(Canvas(theme, mode).ToSvg("scope"), Canvas(read, mode).ToSvg("scope"));
        }
    }

    [Fact]
    public void OneThemeRestylesEveryFamily() {
        var theme = VisualTheme.Graphite().WithEffects(VisualThemeEffects.Luminous);
        Assert.Contains("effect-elevation", LineChart(theme, ThemeMode.Dark).ToSvg());
        Assert.Contains("effect-elevation", Map(theme, ThemeMode.Dark).ToSvg());
        Assert.Contains("data-cfx-effect=\"elevation\"", Canvas(theme, ThemeMode.Dark).ToSvg());
        var story = VisualStory.Create("Story").Theme(theme).ThemeMode(ThemeMode.Dark);
        story.Scene("one", "One", 2).Panel("chart", new VisualStoryMediaSurface(LineChart(theme, ThemeMode.Dark).ToPng(), "A line."));
        story.Outcome("done", "Done", "chart");
        Assert.Contains("effect-elevation", story.Prepare().ToSvg());
    }

    [Fact]
    public void GlowFollowsSolidLinesOnDarkSurfacesOnly() {
        var theme = VisualTheme.Graphite().WithEffects(VisualThemeEffects.Luminous);
        Assert.DoesNotContain("line-effect-glow", LineChart(theme, ThemeMode.Light).ToSvg());
        var svg = LineChart(theme, ThemeMode.Dark).ToSvg();
        Assert.Contains("line-effect-glow", svg);
        var dense = Chart.Create().Size(420, 260).Theme(theme).ThemeMode(ThemeMode.Dark)
            .AddLine("Dense", Enumerable.Range(0, 3000).Select(index => new ChartPoint(index, index % 97)));
        Assert.DoesNotContain("line-effect-glow", dense.ToSvg());
        Assert.True(svg.IndexOf("line-effect-glow\"", StringComparison.Ordinal) < svg.IndexOf("data-cfx-role=\"line\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(9, 3)]
    [InlineData(16, 8)]
    public void StackedElevationMatchesAGaussianShadow(double sigma, int offset) {
        const int width = 320, height = 240;
        var shadow = new VisualDropShadow(ChartColor.Black, 0, offset, sigma, opacity: .5);
        var bounds = new ChartRect(80, 60, 160, 110);
        var stacked = new VisualSceneBuilder(new VisualSize(width, height), FontSpec.SystemSans());
        stacked.Rect(new ChartRect(0, 0, width, height), ChartColor.White);
        VisualElevation.Paint(stacked, shadow, bounds, 12);
        var first = Read(new PreparedVisual(stacked.Build()).ToPng());
        var reference = Gaussian(width, height, bounds, 12, shadow);
        long total = 0; var worst = 0;
        for (var pixel = 0; pixel < width * height; pixel++) {
            var difference = Math.Abs(first.Pixels[pixel * 4] - reference[pixel]);
            worst = Math.Max(worst, difference); total += difference;
        }
        // Eight-bit blending of the layers adds rounding to the shape difference.
        Assert.InRange(worst, 0, 16);
        Assert.InRange(total / (double)(width * height), 0, 3);
    }

    [Fact]
    public void ElevationHandlesSolidAndSharpShadows() {
        var bounds = new ChartRect(20, 20, 100, 60);
        Assert.Equal(255, Assert.Single(VisualElevation.Build(new VisualDropShadow(ChartColor.Black, 2, 2, 0, opacity: 1), bounds, 8)).Color.A);
        var solid = VisualElevation.Build(new VisualDropShadow(ChartColor.Black, 0, 2, 6, opacity: 1), bounds, 8);
        Assert.All(solid, layer => Assert.True(layer.Bounds.Width > 0 && layer.Radius >= 0 && layer.Color.A > 0));
        Assert.True(1 - solid.Aggregate(1d, (left, layer) => left * (1 - layer.Color.A / 255d)) > .98);
    }

    [Fact]
    public void GlassRaisesItsTintUntilTileTextIsReadable() {
        var theme = VisualTheme.Graphite().WithEffects(new VisualThemeEffects(glass: new VisualGlass(6, 0)), new VisualThemeEffects(glass: new VisualGlass(6, 0)));
        foreach (var mode in Modes) {
            // The worst backdrop for each mode: the text's own shade.
            var behind = mode == ThemeMode.Dark ? ChartColor.White : ChartColor.Black;
            var canvas = VisualCanvas.Create(400, 200).Theme(theme).ThemeMode(mode).BackdropStyle(VisualCanvasBackdropStyle.Plain)
                .BackgroundTop(behind).BackgroundBottom(behind).AddInfoTile(40, 40, 320, 120, "PC", "Label", "Value", "Detail");
            var glass = Assert.Single(PngVisualCanvasRenderer.CaptureGlass(canvas)).Value;
            var style = canvas.ResolveStyle();
            foreach (var tint in new[] { glass.TintTop, glass.TintBottom }) foreach (var text in new[] { style.TileLabelColor, style.TileValueColor, style.TileDetailColor })
                Assert.True(ChartColorMath.ContrastRatio(text, ChartColorMath.CompositeOverOpaque(tint, behind)) >= 4.5);
            Assert.True(glass.TintTop.A > 0);
        }
    }

    [Fact]
    public void CanvasEffectsAreDeterministicAndDegradeForForcedColours() {
        var theme = VisualTheme.Graphite().WithEffects(VisualThemeEffects.Frosted);
        foreach (var mode in Modes) {
            var svg = Canvas(theme, mode).ToSvg("scope");
            Assert.Equal(svg, Canvas(theme, mode).ToSvg("scope"));
            Assert.Equal(Canvas(theme, mode).ToPng(), Canvas(theme, mode).ToPng());
            Assert.Contains("(forced-colors:active),(prefers-reduced-transparency:reduce)", svg);
            Assert.Contains("data-cfx-effect=\"glass\"", svg);
            Assert.Contains("paint-order=\"stroke\"", svg);
            Assert.DoesNotContain("<filter id=\"scope-glass", svg);
        }
    }

    [Fact]
    public void AnOverlayCanvasStaysTransparentOutsideItsTiles() {
        var theme = VisualTheme.Graphite().WithEffects(VisualThemeEffects.Frosted);
        var image = VisualCanvas.Create(400, 240).Theme(theme).ThemeMode(ThemeMode.Dark).BackdropStyle(VisualCanvasBackdropStyle.Transparent)
            .AddInfoTile(120, 60, 200, 100, "PC", "Label", "Value").ToRgbaImage();
        Assert.Equal(0, image.Pixels[3]);
    }

    [Fact]
    public void TaperedStrokesNarrowAndFadeAlongTheirLength() {
        var canvas = VisualCanvas.Create(300, 100).RasterScale(1).BackdropStyle(VisualCanvasBackdropStyle.Transparent)
            .AddTaperedStroke(new[] { new ChartPoint(20, 50), new ChartPoint(280, 50) }, 40, 4, ChartColor.Black, ChartColor.Black.WithAlpha(0));
        var image = canvas.ToRgbaImage();
        int Covered(int x) => Enumerable.Range(0, 100).Count(y => image.Pixels[(y * 300 + x) * 4 + 3] > 0);
        Assert.InRange(Covered(30), 36, 42);
        Assert.InRange(Covered(150), 20, 25);
        Assert.True(image.Pixels[(50 * 300 + 30) * 4 + 3] > 230);
        Assert.InRange(image.Pixels[(50 * 300 + 150) * 4 + 3], 118, 138);
        Assert.Contains("visual-canvas-stroke", canvas.ToSvg());
        Assert.Throws<ArgumentException>(() => new VisualCanvasStrokeLayer(new[] { new ChartPoint(1, 1), new ChartPoint(1, 1) }, 1, 1, ChartColor.Black, ChartColor.Black));
    }

    [Fact]
    public void SlotsRejectValuesTheyCannotDraw() {
        Assert.Throws<ArgumentException>(() => new VisualThemeEffects(new VisualDropShadow(ChartColor.Black, 0, 2, 3, 4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisualThemeEffects(new VisualDropShadow(ChartColor.Black, 0, 2, 40)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisualGrain(.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisualGlass(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisualGlow(double.NaN, .5));
    }

    private static Chart LineChart(VisualTheme theme, ThemeMode mode) => Chart.Create().Size(420, 260).Title("Line").Theme(theme).ThemeMode(mode)
        .AddLine("Value", new[] { new ChartPoint(1, 4), new ChartPoint(2, 7), new ChartPoint(3, 5) });

    private static TopologyChart Map(VisualTheme theme, ThemeMode mode) => TopologyChart.Create().Id("map").Theme(theme).ThemeMode(mode)
        .Viewport(new TopologyViewport(420, 200, 20)).AddNode("a", "First", 30, 60, width: 120, height: 60).AddNode("b", "Second", 260, 60, width: 120, height: 60)
        .AddEdge("e", "a", "b");

    private static VisualCanvas Canvas(VisualTheme theme, ThemeMode mode) => VisualCanvas.Create(480, 270).Title("Canvas").Theme(theme).ThemeMode(mode).RasterScale(1)
        .BackdropStyle(VisualCanvasBackdropStyle.Plain).AddText(20, 20, 200, "Heading", 24)
        .AddInfoTile(220, 60, 240, 110, "PC", "Label", "Value", "Detail");

    private static RgbaImage Read(byte[] png) => PngReader.Decode(png);

    // An independent reference: rounded-rectangle coverage convolved with a sampled Gaussian.
    private static byte[] Gaussian(int width, int height, ChartRect bounds, double radius, VisualDropShadow shadow) {
        var coverage = new double[width * height];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++) {
            double px = x + .5, py = y + .5 - shadow.OffsetY;
            var dx = Math.Max(0, Math.Max(bounds.X + radius - px, px - bounds.Right + radius));
            var dy = Math.Max(0, Math.Max(bounds.Y + radius - py, py - bounds.Bottom + radius));
            coverage[y * width + x] = Math.Max(0, Math.Min(1, radius - Math.Sqrt(dx * dx + dy * dy) + .5));
        }
        var reach = (int)Math.Ceiling(shadow.SigmaX * 4);
        var kernel = Enumerable.Range(-reach, reach * 2 + 1).Select(at => Math.Exp(-at * at / (2 * shadow.SigmaX * shadow.SigmaX))).ToArray();
        var sum = kernel.Sum();
        var across = new double[coverage.Length]; var result = new byte[coverage.Length];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++) for (var at = -reach; at <= reach; at++)
            if (x + at >= 0 && x + at < width) across[y * width + x] += coverage[y * width + x + at] * kernel[at + reach] / sum;
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++) {
            var value = 0d;
            for (var at = -reach; at <= reach; at++) if (y + at >= 0 && y + at < height) value += across[(y + at) * width + x] * kernel[at + reach] / sum;
            result[y * width + x] = (byte)Math.Round(255 * (1 - shadow.Opacity * value));
        }
        return result;
    }
}
