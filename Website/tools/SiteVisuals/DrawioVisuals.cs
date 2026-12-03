// The draw.io page output: a site-owned diagram (Drawio/<name>.drawio) rendered by ChartForgeX.Drawio.
// Rendering is strict, so the page only shows a diagram the importer draws without omissions or approximations.
using ChartForgeX.Drawio;

namespace SiteVisuals;

internal static class DrawioVisuals {
    private const string Name = "release-review";

    public static Dictionary<string, object> Write(VisualOutput output) {
        var source = Source(output);
        // Draw.io stores authored colours, so the light and dark files show the same drawing on its own page colour.
        var render = output.Pair("pages/drawio-" + Name, (_, _) => Svg(output));
        output.Text("pages/drawio-" + Name + ".drawio", source);
        render["source"] = source;
        render["file"] = Name + ".drawio";
        render["download"] = "/site/pages/drawio-" + Name + ".drawio";
        return render;
    }

    /// <summary>Writes the same diagram cropped to a card of the given name, for navigation and docs thumbnails.</summary>
    public static Dictionary<string, object> Card(VisualOutput output, string name) =>
        output.Pair(name, (_, _) => VisualOutput.Fit(Svg(output), 1.6));

    private static string Source(VisualOutput output) =>
        File.ReadAllText(Path.Combine(output.Website, "tools", "SiteVisuals", "Drawio", Name + ".drawio"));

    private static string Svg(VisualOutput output) =>
        DrawioDocument.Parse(Source(output)).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true }).Artifact.ToSvg();
}
