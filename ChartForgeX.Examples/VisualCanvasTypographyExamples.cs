using System.IO;
using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

internal static class VisualCanvasTypographyExamples {
    private static readonly double[] ProofScales = { 1, 1.25, 1.5 };

    public static void Write(string output) {
        Directory.CreateDirectory(output);
        Save(output, ThemeMode.Light);
        Save(output, ThemeMode.Dark);
        SaveFallback(output, ThemeMode.Light);
        SaveFallback(output, ThemeMode.Dark);
    }

    public static void WriteProofMatrix(string output) {
        Directory.CreateDirectory(output);
        foreach (var size in new[] { (Width: 1920, Height: 1080), (Width: 2560, Height: 1440) }) {
            foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
                foreach (var scale in ProofScales) SaveProof(output, size.Width, size.Height, mode, scale);
            }
        }

        var tooSmall = CreateCanvas(1920, 1080, ThemeMode.Dark)
            .InfoTile(48, 64, 320, 72, "PC", "HOSTNAME", "A very long workstation name", "Windows 11 Enterprise workstation", textOptions: new VisualCanvasInfoTileTextOptions(textScale: 1.5));
        tooSmall.Save(Path.Combine(output, "tile-text-too-small-1.5-dark.png"));
        tooSmall.Save(Path.Combine(output, "tile-text-too-small-1.5-dark.svg"));
    }

    private static void Save(string output, ThemeMode mode) {
        var canvas = CreateCanvas(1200, 630, mode)
            .InfoTile(48, 100, 520, 164, "PC", "WORKSTATION", "DEV-WKS-01", "Windows 11 Enterprise",
                ChartColor.FromHex("#2F80FF"), surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised)
            .InfoTile(632, 100, 520, 164, "CPU", "PROCESSOR", "Intel Core i7", "Average load 23%", ChartColor.FromHex("#22A7FF"), surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised, miniChartKind: VisualCanvasInfoTileMiniChartKind.Sparkline, miniChartValues: new[] { 18d, 26d, 22d, 37d, 29d, 23d }, textOptions: new VisualCanvasInfoTileTextOptions(textScale: 1.25));
        var suffix = mode == ThemeMode.Dark ? "dark" : "light";
        canvas.Save(Path.Combine(output, "visual-canvas-tile-text-" + suffix + ".svg"));
        canvas.Save(Path.Combine(output, "visual-canvas-tile-text-" + suffix + ".png"));
        canvas.Save(Path.Combine(output, "visual-canvas-tile-text-" + suffix + ".html"));
    }

    private static void SaveProof(string output, int width, int height, ThemeMode mode,
        double scale) {
        var canvas = CreateCanvas(width, height, mode)
            .InfoTile(48, 64, 680, 168, "CPU", "PROCESSOR", "Intel Core i7 14700K", "20 cores, average load 23%", ChartColor.FromHex("#2F80FF"), 0.23, surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Raised, miniChartKind: VisualCanvasInfoTileMiniChartKind.Sparkline, miniChartValues: new[] { 18d, 26d, 22d, 37d, 29d, 23d }, textOptions: new VisualCanvasInfoTileTextOptions(textScale: scale));
        var suffix = mode == ThemeMode.Dark ? "dark" : "light";
        var name = "tile-text-" + scale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            + "-" + width + "x" + height + "-" + suffix;
        canvas.Save(Path.Combine(output, name + ".png"));
        canvas.Save(Path.Combine(output, name + ".svg"));
    }

    private static void SaveFallback(string output, ThemeMode mode) {
        var canvas = CreateCanvas(420, 100, mode)
            .InfoTile(48, 26, 320, 48, string.Empty, "HOSTNAME", "WORKSTATION-01", "Windows desktop", ChartColor.FromHex("#38BDF8"), surfaceStyle: VisualCanvasInfoTileSurfaceStyle.Outline, icon: VisualCanvasIcons.Computer, textOptions: new VisualCanvasInfoTileTextOptions(textScale: 4));
        var suffix = mode == ThemeMode.Dark ? "dark" : "light";
        var name = "visual-canvas-tile-text-fallback-" + suffix;
        canvas.Save(Path.Combine(output, name + ".svg"));
        canvas.Save(Path.Combine(output, name + ".png"));
        canvas.Save(Path.Combine(output, name + ".html"));
    }

    private static VisualCanvas CreateCanvas(int width, int height, ThemeMode mode) =>
        new VisualCanvas(width, height)
            .Theme(VisualTheme.Graphite()).ThemeMode(mode)
            .BackdropStyle(VisualCanvasBackdropStyle.Plain)
            .BackgroundTop(mode == ThemeMode.Dark ? ChartColor.FromHex("#071426") : ChartColor.FromHex("#EAF1FA")).BackgroundBottom(mode == ThemeMode.Dark ? ChartColor.FromHex("#020713") : ChartColor.FromHex("#F8FAFC"));
}
