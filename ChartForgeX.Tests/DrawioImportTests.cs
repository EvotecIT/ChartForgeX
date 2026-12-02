using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ChartForgeX.Diagnostics;
using ChartForgeX.Drawio;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioImportTests
{
    [Theory]
    [InlineData("review-workflow.drawio")]
    [InlineData("review-workflow-compressed.drawio")]
    public void ReadsAndSavesNativePagesInOrderWithoutChangingTheSource(string name)
    {
        using var stream = File.OpenRead(Fixture(name));
        var document = DrawioDocument.Load(stream);

        Assert.Collection(document.Pages,
            page =>
            {
                Assert.Equal("overview", page.Id);
                Assert.Equal("Overview", page.Name);
            },
            page =>
            {
                Assert.Equal("details", page.Id);
                Assert.Equal("Details", page.Name);
            });
        Assert.True(stream.CanRead);
        string source = File.ReadAllText(Fixture(name));
        Assert.Equal(source, document.ToXml());

        using var output = new MemoryStream();
        document.Save(output);
        Assert.True(output.CanWrite);
        Assert.Equal(source, Encoding.UTF8.GetString(output.ToArray()));
    }

    [Fact]
    public void SavesUtf16InputAsReadableUtf8WithoutDroppingEditorMetadata()
    {
        const string model = "<mxfile generation='preserve-me'><!-- authored -->" +
            "<diagram id='p' name='Łódź'><mxGraphModel><root>" +
            "<mxCell id='0'/><mxCell id='1' parent='0'/>" +
            "<object id='n' link='https://example.test/work' custom='α'>" +
            "<mxCell parent='1' vertex='1'/></object></root></mxGraphModel></diagram></mxfile>";
        const string declaration = "<?xml version='1.0' encoding='utf-16' standalone='yes'?>";
        var encoding = new UnicodeEncoding(false, true, true);
        using var source = new MemoryStream(encoding.GetPreamble().Concat(encoding.GetBytes(declaration + model)).ToArray());
        var document = DrawioDocument.Load(source);
        using var output = new MemoryStream();
        document.Save(output);
        output.Position = 0;

        var xml = XDocument.Load(output);
        Assert.Equal("utf-8", xml.Declaration!.Encoding);
        Assert.Equal("yes", xml.Declaration.Standalone);
        Assert.Equal("preserve-me", (string?)xml.Root!.Attribute("generation"));
        Assert.Equal("Łódź", (string?)xml.Root.Element("diagram")!.Attribute("name"));
        Assert.Equal("α", (string?)xml.Descendants("object").Single().Attribute("custom"));
        Assert.EndsWith(model, document.ToXml());
    }

    [Fact]
    public void SavedReplacementKeepsAnExistingReaderOnTheOriginalDiagram()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".drawio");
        try
        {
            using var original = File.OpenRead(Fixture("office-flow.drawio"));
            DrawioDocument.Load(original).Save(path);
            using var reader = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

            using var replacement = File.OpenRead(Fixture("review-workflow-compressed.drawio"));
            DrawioDocument.Load(replacement).Save(path);

            Assert.Single(DrawioDocument.Load(reader).Pages);
            using var updated = File.OpenRead(path);
            Assert.Equal(new[] { "Overview", "Details" }, DrawioDocument.Load(updated).Pages.Select(page => page.Name));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AcceptsMixedPageEncodingsAndStandaloneModels()
    {
        XElement plain = XDocument.Load(Fixture("review-workflow.drawio")).Root!;
        XElement compressed = XDocument.Load(Fixture("review-workflow-compressed.drawio")).Root!;
        var first = plain.Elements("diagram").First();
        var second = compressed.Elements("diagram").Last();

        // The envelope can carry both forms regardless of its advisory compressed flag.
        var mixed = new XElement("mxfile", new XAttribute("compressed", "false"), first, second);
        Assert.Equal(new[] { "Overview", "Details" },
            DrawioDocument.Parse(mixed.ToString()).Pages.Select(page => page.Name));

        var model = first.Element("mxGraphModel")!;
        var fragment = Assert.Single(DrawioDocument.Parse(model.ToString()).Pages);
        Assert.Equal("page-1", fragment.Id);
    }

    [Theory]
    [InlineData("<office/>", "UnsupportedRoot", null, null)]
    [InlineData("<mxfile/>", "MissingPages", null, null)]
    [InlineData("<mxfile><diagram id='p'/><diagram id='p'/></mxfile>", "DuplicatePageId", "p", null)]
    [InlineData("<mxfile><diagram id='p'>::::</diagram></mxfile>", "InvalidCompressedPage", "p", null)]
    [InlineData("<mxfile><diagram id='p'><mxGraphModel>", "InvalidXml", null, null)]
    [InlineData("<!DOCTYPE mxGraphModel [<!ENTITY x 'test'>]><mxGraphModel/>", "InvalidXml", null, null)]
    public void ClassifiesInvalidDocuments(string xml, string code, string? page, string? cell)
    {
        var diagnostic = Assert.Throws<DrawioImportException>(() => DrawioDocument.Parse(xml)).Diagnostic;

        Assert.Equal(code, diagnostic.Code);
        Assert.Equal(page, diagnostic.PageId);
        Assert.Equal(cell, diagnostic.CellId);
        Assert.Equal(VisualDiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Theory]
    [InlineData("<mxCell id='1' parent='0'/>", "DuplicateCellId", "1")]
    [InlineData("<mxCell id='shape' parent='missing' vertex='1'/>", "MissingCellReference", "shape")]
    [InlineData("<mxCell id='edge' parent='1' edge='1' target='missing'/>", "MissingCellReference", "edge")]
    [InlineData("<mxCell id='shape' parent='shape' vertex='1'/>", "ParentCycle", "shape")]
    [InlineData("<mxCell id='shape' parent='1' vertex='1'><mxGeometry width='NaN'/></mxCell>",
        "InvalidGeometry", "shape")]
    public void ClassifiesInvalidCellsWithinTheirPage(string cells, string code, string id)
    {
        string xml = "<mxfile><diagram id='drawing'><mxGraphModel><root>" +
            "<mxCell id='0'/><mxCell id='1' parent='0'/>" + cells +
            "</root></mxGraphModel></diagram></mxfile>";

        var diagnostic = Assert.Throws<DrawioImportException>(() => DrawioDocument.Parse(xml)).Diagnostic;
        Assert.Equal(code, diagnostic.Code);
        Assert.Equal("drawing", diagnostic.PageId);
        Assert.Equal(id, diagnostic.CellId);
    }

    [Fact]
    public void BoundsInputBeforeBuildingThePageModel()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(File.ReadAllText(Fixture("office-flow.drawio"))));

        var exception = Assert.Throws<DrawioImportException>(() =>
            DrawioDocument.Load(input, new DrawioImportOptions { MaximumInputCharacters = 64 }));

        Assert.Equal("InputLimitExceeded", exception.Diagnostic.Code);
        Assert.True(input.CanRead);
    }

    [Fact]
    public void RejectsValidCompressedPageBeforeExpansionExceedsBudget()
    {
        string xml = File.ReadAllText(Fixture("review-workflow-compressed.drawio"));

        var exception = Assert.Throws<DrawioImportException>(() =>
            DrawioDocument.Parse(xml, new DrawioImportOptions { MaximumExpandedPageBytes = 512 }));

        Assert.Equal("ExpansionLimitExceeded", exception.Diagnostic.Code);
        Assert.Equal("overview", exception.Diagnostic.PageId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BomDetectionRejectsInvalidCodeUnitsInOtherwiseValidXml(bool utf8)
    {
        Encoding encoding = utf8 ? new UTF8Encoding(true) : new UnicodeEncoding(false, true);
        byte[] invalid = utf8 ? new byte[] { 0xff } : new byte[] { 0x00, 0xdc };
        byte[] xml = encoding.GetPreamble()
            .Concat(encoding.GetBytes("<mxGraphModel><root><mxCell id='"))
            .Concat(invalid)
            .Concat(encoding.GetBytes("'/></root></mxGraphModel>"))
            .ToArray();
        using var stream = new MemoryStream(xml);

        var diagnostic = Assert.Throws<DrawioImportException>(() => DrawioDocument.Load(stream)).Diagnostic;
        Assert.Equal("InvalidXmlEncoding", diagnostic.Code);
    }

    [Fact]
    public void RejectsCompressedPagesMissingTheEndOfTheDeflateStream()
    {
        XElement file = XDocument.Load(Fixture("review-workflow-compressed.drawio")).Root!;
        XElement page = file.Elements("diagram").First();
        byte[] full = System.Convert.FromBase64String(page.Value);
        page.Value = System.Convert.ToBase64String(full, 0, full.Length - 1);

        var diagnostic = Assert.Throws<DrawioImportException>(() =>
            DrawioDocument.Parse(file.ToString())).Diagnostic;

        Assert.Equal("InvalidCompressedPage", diagnostic.Code);
        Assert.Equal("overview", diagnostic.PageId);
    }

    internal static string Fixture(string name) =>
        Path.Combine(TestRepository.Root, "tests", "drawio-conformance", "fixtures", name);
}
