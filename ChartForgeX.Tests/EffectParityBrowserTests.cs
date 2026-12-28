using System.Globalization;
using System.Text;
using System.Text.Json;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>Holds each browser's own blur, shadow and blend arithmetic to the tolerances documented for the PNG renderer.</summary>
[Trait("BrowserSuite", "Compatibility")]
public sealed class EffectParityBrowserTests {
    private const int Width = 200, Height = 140;
    private static readonly ChartColor Backdrop = ChartColor.FromHex("#0f172a");
    private static readonly ChartColor First = ChartColor.FromHex("#f59e0b");
    private static readonly ChartColor Second = ChartColor.FromHex("#38bdf8");

    [BrowserFact]
    public async Task BlurShadowAndBlendsStayWithinTheDocumentedPixelTolerance() {
        if (!Enabled) return;
        var cases = new List<(string Name, string Svg, byte[] Png)>();
        foreach (var sigma in new[] { 2d, 6d, 18d }) {
            var layer = Rectangle(Second).CaptureLayer(new VisualLayerBlur(sigma), Options());
            var png = ImageComposition.Create(Width, Height, Backdrop).DrawLayer(layer, 0, 0).ToPng();
            var text = sigma.ToString(CultureInfo.InvariantCulture);
            cases.Add(("blur-" + text, Svg("<filter id='f' filterUnits='userSpaceOnUse' x='0' y='0' width='200' height='140' color-interpolation-filters='sRGB'>"
                + "<feGaussianBlur stdDeviation='" + text + "'/></filter>", "<rect x='60' y='45' width='80' height='50' fill='#38bdf8' filter='url(#f)'/>"), png));
        }
        foreach (var sigma in new[] { 3d, 12d }) {
            var builder = new VisualSceneBuilder(new VisualSize(Width, Height), FontSpec.SystemSans());
            builder.Rect(new ChartRect(0, 0, Width, Height), Backdrop);
            var bounds = new ChartRect(60, 45, 80, 50);
            using (builder.PushSurfaceShadow(new VisualDropShadow(Second, 0, 6, sigma, opacity: .6), bounds, bounds)) builder.Rect(bounds, First);
            var visual = new PreparedVisual(builder.Build());
            cases.Add(("shadow-" + sigma.ToString(CultureInfo.InvariantCulture), visual.ToSvg(new VisualSvgOptions(effectProfile: VisualSvgEffectProfile.NativeFilters)), visual.ToPng()));
        }
        foreach (var (mode, css) in new[] { (VisualBlendMode.Screen, "screen"), (VisualBlendMode.Multiply, "multiply"), (VisualBlendMode.Overlay, "overlay"), (VisualBlendMode.SoftLight, "soft-light") }) {
            var layer = Rectangle(Second.WithAlpha(153)).CaptureLayer(new VisualLayerBlur(0), Options());
            var png = ImageComposition.Create(Width, Height, Backdrop).FillRectangle(20, 20, 90, 70, First).DrawLayer(layer, 0, 0, mode, orderedDither: false).ToPng();
            cases.Add(("blend-" + css, Svg("", "<rect x='20' y='20' width='90' height='70' fill='#f59e0b'/><rect x='60' y='45' width='80' height='50' fill='#38bdf8' fill-opacity='.6' style='mix-blend-mode:"
                + css + "'/>"), png));
        }
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var colors = VisualTheme.Graphite().Resolve(mode);
            var preset = VisualThemeEffects.Frosted(mode);
            // The tile outline is left out: SVG and PNG centre that stroke differently with or without effects.
            var effects = new VisualThemeEffects(tileElevation: preset.TileElevation, glass: new VisualGlass(preset.Glass!.Sigma, preset.Glass.TintOpacity, edgeOpacity: 0),
                grain: preset.Grain, vignette: preset.Vignette);
            var canvas = VisualCanvas.Create(Width, Height).RasterScale(1).Theme(VisualTheme.Graphite().WithEffects(effects, effects)).ThemeMode(mode)
                .BackdropStyle(VisualCanvasBackdropStyle.Plain).AddLightStreak(0, 120, 200, 20, 12, colors.Accent)
                .AddTaperedStroke(new[] { new ChartPoint(5, 20), new ChartPoint(60, 60), new ChartPoint(150, 130) }, 10, 0, colors.Accent, colors.Accent.WithAlpha(0), smooth: true)
                .AddInfoTile(70, 30, 110, 80, " ", " ", " ", accent: colors.ElevatedSurface);
            cases.Add(("canvas-" + mode.ToString().ToLowerInvariant(), canvas.ToSvg("parity"), canvas.ToPng()));
        }
        var html = new StringBuilder("<!doctype html><html><body>");
        foreach (var item in cases) html.Append("<div data-case='").Append(item.Name).Append("'><img src='data:image/svg+xml;base64,").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(item.Svg)))
            .Append("'><img src='data:image/png;base64,").Append(Convert.ToBase64String(item.Png)).Append("'></div>");
        await using var session = await OpenAsync(html.Append("</body></html>").ToString(), 900, 900);
        var observed = await session.Page.EvaluateAsync<JsonElement>("""
            async () => {
              const pixels = async image => { await image.decode(); const canvas = document.createElement('canvas'); canvas.width = 200; canvas.height = 140;
                const context = canvas.getContext('2d'); context.drawImage(image, 0, 0, 200, 140); return context.getImageData(0, 0, 200, 140).data; };
              const results = {};
              for (const node of document.querySelectorAll('[data-case]')) {
                const [svg, png] = await Promise.all([...node.querySelectorAll('img')].map(pixels));
                let maximum = 0, total = 0, count = 0;
                for (let i = 0; i < svg.length; i++) if (i % 4 !== 3) { const delta = Math.abs(svg[i] - png[i]); maximum = Math.max(maximum, delta); total += delta; count++; }
                results[node.dataset.case] = { maximum, mean: total / count };
              }
              return results;
            }
            """);
        var directory = Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(directory)) {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "effect-parity-" + Engine + ".json"), observed.ToString());
            foreach (var item in cases) {
                File.WriteAllText(Path.Combine(directory, item.Name + ".svg"), item.Svg);
                File.WriteAllBytes(Path.Combine(directory, item.Name + ".png"), item.Png);
            }
        }
        foreach (var item in cases) {
            var result = observed.GetProperty(item.Name);
            Assert.True(result.GetProperty("maximum").GetInt32() <= Maximum(item.Name) && result.GetProperty("mean").GetDouble() <= 1,
                item.Name + " differs from the PNG renderer: " + result);
        }
    }

    [BrowserFact]
    public async Task ForcedColoursHideDecorationAndMakeGlassSolid() {
        if (!Enabled) return;
        var theme = VisualTheme.Graphite().WithEffects(new VisualThemeEffects(cardElevation: VisualThemeEffects.Elevated(ThemeMode.Light).CardElevation,
            glow: new VisualGlow(6, .3), glass: new VisualGlass(8), grain: new VisualGrain(.05), vignette: new VisualVignette(.3)), VisualThemeEffects.None);
        var canvas = VisualCanvas.Create(Width, Height).Theme(theme).ThemeMode(ThemeMode.Light).AddInfoTile(20, 20, 160, 90, "PC", "Label", "Value");
        var chart = Chart.Create().Size(300, 200).Theme(theme).AddLine("Value", new[] { new ChartPoint(1, 2), new ChartPoint(2, 3) });
        await using var session = await OpenAsync("<!doctype html><html><body>" + canvas.ToSvg() + chart.ToSvg() + "</body></html>", 700, 500);
        const string shown = "() => [...document.querySelectorAll('[data-cfx-effect],[data-cfx-role=\"effect-elevation\"],[data-cfx-role$=\"-effect-glow\"]')].filter(node => getComputedStyle(node).display !== 'none').length";
        const string tint = "() => getComputedStyle(document.querySelector('[data-cfx-role=\"effect-glass-tint\"]')).fillOpacity";
        Assert.True(await session.Page.EvaluateAsync<int>(shown) > 10);
        Assert.NotEqual("1", await session.Page.EvaluateAsync<string>(tint));
        await session.Page.EmulateMediaAsync(new() { ForcedColors = Microsoft.Playwright.ForcedColors.Active });
        Assert.Equal(0, await session.Page.EvaluateAsync<int>(shown));
        Assert.Equal("1", await session.Page.EvaluateAsync<string>(tint));
    }

    // Tight blurs put the whole difference between three boxes and an engine's own Gaussian on a few edge pixels, and
    // WebKit uses an older soft-light curve. Everything wider or separable stays within a few levels.
    private static int Maximum(string name) => name switch {
        "blur-2" or "shadow-3" => 30,
        "blend-soft-light" => 16,
        "canvas-light" or "canvas-dark" => 48,
        _ => name.StartsWith("blend-", StringComparison.Ordinal) ? 2 : 8
    };

    private static VisualRenderOptions Options() => new(supersampling: 1);

    private static PreparedVisual Rectangle(ChartColor color) {
        var builder = new VisualSceneBuilder(new VisualSize(Width, Height), FontSpec.SystemSans());
        builder.Rect(new ChartRect(60, 45, 80, 50), color);
        return new PreparedVisual(builder.Build());
    }

    private static string Svg(string definitions, string body) => "<svg xmlns='http://www.w3.org/2000/svg' width='200' height='140' viewBox='0 0 200 140'><defs>"
        + definitions + "</defs><rect width='200' height='140' fill='#0f172a'/>" + body + "</svg>";
}
