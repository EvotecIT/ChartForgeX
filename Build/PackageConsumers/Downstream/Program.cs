using System.IO.Compression;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using OfficeIMO;
using OfficeIMO.ChartForgeX;
using OfficeIMO.Excel;
using OfficeIMO.Excel.ChartForgeX;
using OfficeIMO.Pdf;
using OfficeIMO.Pdf.ChartForgeX;
using OfficeIMO.PowerPoint;
using OfficeIMO.PowerPoint.ChartForgeX;
using OfficeIMO.Word;
using OfficeIMO.Word.ChartForgeX;

internal static class Program {
    private static void Main() {
        var selectedOutput = Environment.GetEnvironmentVariable("CFX_CONSUMER_OUTPUT_DIRECTORY");
        if (!string.IsNullOrWhiteSpace(selectedOutput) && !Path.IsPathRooted(selectedOutput))
            throw new InvalidOperationException("CFX_CONSUMER_OUTPUT_DIRECTORY must be absolute.");
        var output = Path.Combine(selectedOutput ?? AppContext.BaseDirectory, "net" + Environment.Version.Major);
        Directory.CreateDirectory(output);
        var names = Enumerable.Range(1, 16).Select(index => "Regional service " + index).ToArray();
        var chart = Chart.Create().Size(390, 280).Title("Allocation by service").DataLabels()
            .XLabels(names).AddPyramid("Allocation", Enumerable.Range(1, 16).Select(index => new ChartPoint(index, 17 - index)));
        var artifact = chart.ToVisualArtifact("allocation");
        artifact.Accessibility.TextAlternative("Service allocation", "Sixteen service allocations with complete source facts.");
        // The released bridge targets an earlier ChartForgeX model. SVG is its portable input.
        var source = new OfficeVisualSource(artifact.ToSvg()) {
            Id = artifact.Id,
            Title = artifact.Title,
            AltText = artifact.Accessibility.Description ?? string.Empty,
            Decorative = artifact.Accessibility.IsDecorative
        };
        var visual = source.ToOfficeVisual(new OfficeVisualConversionOptions {
            Width = OfficeLength.Points(390), SvgPolicy = OfficeVisualSvgPolicy.RasterizeWhenNeeded
        });
        PackageAssertions.Require(visual.Width == OfficeLength.Points(390) && visual.Height == OfficeLength.Points(280) && visual.PlacementBytes.Length > 100,
            "The portable OfficeIMO conversion lost candidate viewport dimensions or placement bytes.");
        PackageAssertions.Require(visual.AltText == "Sixteen service allocations with complete source facts.",
            "The public OfficeIMO adapter lost the authored text alternative.");
        using (var document = WordDocument.Create(Path.Combine(output, "allocation.docx"))) {
            document.AddParagraph().AddVisualArtifact(visual); document.Save();
        }
        using (var workbook = ExcelDocument.Create(Path.Combine(output, "allocation.xlsx"))) {
            workbook.AddSheet("Allocation").AddVisualArtifact(2, 2, visual); workbook.Save();
        }
        using (var presentation = PowerPointDocument.Create(Path.Combine(output, "allocation.pptx"))) {
            presentation.AddSlide().AddVisualArtifact(visual, OfficeLength.Points(36), OfficeLength.Points(54)); presentation.Save();
        }
        PdfDocument.Create(_ => { }).AddVisualArtifact(visual).Save(Path.Combine(output, "allocation.pdf"));
        foreach (var extension in new[] { "docx", "xlsx", "pptx" }) {
            using var archive = ZipFile.OpenRead(Path.Combine(output, "allocation." + extension));
            var embedded = archive.Entries.FirstOrDefault(entry => entry.FullName.EndsWith(".svg", StringComparison.Ordinal));
            PackageAssertions.Require(embedded != null, "The public OfficeIMO adapter did not save SVG in " + extension + ".");
            using var reader = new StreamReader(embedded!.Open());
            var svg = System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());
            var stages = svg.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "pyramid-stage").ToArray();
            PackageAssertions.Require(stages.Length == 16 && stages.Select(stage => (string?)stage.Attribute("data-cfx-label")).SequenceEqual(names),
                "The saved " + extension + " does not contain every candidate stage and complete category fact.");
        }
        using (var document = WordDocument.Load(Path.Combine(output, "allocation.docx")))
            PackageAssertions.Require(document.Images.Count == 1, "The saved Word visual did not reopen.");
        var pdf = File.ReadAllBytes(Path.Combine(output, "allocation.pdf"));
        PackageAssertions.Require(pdf.Length > 100 && System.Text.Encoding.ASCII.GetString(pdf, 0, 5) == "%PDF-",
            "The public OfficeIMO adapter did not save a PDF document.");
        Console.WriteLine("Public OfficeIMO.ChartForgeX consumed SVG from the staged ChartForgeX package; DOCX/XLSX/PPTX/PDF saved.");
    }
}
