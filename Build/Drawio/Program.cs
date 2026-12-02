using System.Text.Json;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;

if (args.Length != 1)
    throw new ArgumentException("Expected a Desktop conformance run plan.");

using var plan = JsonDocument.Parse(File.ReadAllBytes(args[0]));
foreach (JsonElement testCase in plan.RootElement.GetProperty("cases").EnumerateArray()) {
    string directory = testCase.GetProperty("directory").GetString()!;
    var errors = new List<string>();
    var pages = new List<object>();
    int previewPage = 0;
    try {
        DrawioDocument document = Load(testCase.GetProperty("source").GetString()!);
        document.Save(Path.Combine(directory, "native.drawio"));
        previewPage = testCase.TryGetProperty("previewPage", out JsonElement preview)
            ? preview.GetInt32()
            : document.Pages.Count;
        var options = new DrawioRenderOptions();
        foreach (JsonElement library in testCase.GetProperty("stencilLibraries").EnumerateArray()) {
            string xml = File.ReadAllText(library.GetProperty("source").GetString()!);
            options.StencilLibraries.Add(DrawioStencilLibrary.Parse(xml, library.GetProperty("prefix").GetString()));
        }
        var pageNumbers = testCase.GetProperty("pages").EnumerateArray()
            .Select(page => page.GetProperty("number").GetInt32())
            .Append(previewPage).Distinct().Order();
        foreach (int number in pageNumbers) {
            DrawioPage page = document.Pages[number - 1];
            DrawioPageRenderResult rendered = page.Render(options);
            pages.Add(new {
                Number = number,
                page.Id,
                page.Name,
                Diagnostics = rendered.Diagnostics
                    .Select(item => new { item.Code, item.CellId, Severity = item.Severity.ToString(), item.Message })
            });
            if (number == previewPage) {
                File.WriteAllText(Path.Combine(directory, "editable.drawio.svg"), rendered.ToEditableSvg());
                File.WriteAllBytes(Path.Combine(directory, "editable.drawio.png"), rendered.ToEditablePng());
            } else {
                File.WriteAllText(Path.Combine(directory, $"chartforgex-{number}.svg"), rendered.Artifact.ToSvg());
                File.WriteAllBytes(Path.Combine(directory, $"chartforgex-{number}.png"), rendered.Artifact.ToPng());
            }
        }
    } catch (Exception error) {
        errors.Add(error.ToString());
    }

    foreach (JsonElement input in testCase.GetProperty("inputs").EnumerateArray()) {
        string source = input.GetProperty("source").GetString()!;
        int number = input.GetProperty("number").GetInt32();
        try {
            Load(source).Save(Path.Combine(directory, $"input-{number}-saved.drawio"));
        } catch (Exception error) {
            errors.Add($"{Path.GetFileName(source)}: {error}");
        }
    }

    File.WriteAllText(Path.Combine(directory, "chartforgex.json"),
        JsonSerializer.Serialize(new { PreviewPage = previewPage, Pages = pages, Errors = errors },
            new JsonSerializerOptions { WriteIndented = true }));
}

static DrawioDocument Load(string path) {
    using FileStream stream = File.OpenRead(path);
    return DrawioDocument.Load(stream);
}
