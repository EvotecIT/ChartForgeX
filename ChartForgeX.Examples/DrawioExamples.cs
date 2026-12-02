using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;

internal static class DrawioExamples {
    internal static void Write(string output) {
        using var stream = typeof(DrawioExamples).Assembly.GetManifestResourceStream("ChartForgeX.Examples.DrawioFixtures.office-flow.drawio")
            ?? throw new InvalidOperationException("The draw.io review steps fixture is missing.");
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        var page = DrawioDocument.Parse(source).Pages.Single();
        var artifact = page.Render(new DrawioRenderOptions { RequireLossless = true }).Artifact;

        var stem = Path.Combine(output, "drawio-review-steps");
        ExampleArtifactWriter.WriteText(stem + ".drawio", source);
        artifact.SaveSvg(stem + ".svg");
        artifact.SavePng(stem + ".png");
        artifact.SaveHtml(stem + ".html");
    }
}
