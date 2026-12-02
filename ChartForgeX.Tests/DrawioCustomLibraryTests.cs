using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioCustomLibraryTests
{
    private const string StencilXml = """
        <shape name="Release Marker" w="100" h="50" aspect="fixed" strokewidth="inherit">
          <background>
            <path>
              <move x="0" y="0"/><line x="90" y="0"/><line x="100" y="25"/><line x="90" y="50"/>
              <line x="0" y="50"/><close/>
            </path>
          </background>
          <foreground>
            <fillstroke/>
            <fillcolor color="#2144A8"/>
            <ellipse x="40" y="20" w="20" h="10"/><fill/>
          </foreground>
        </shape>
        """;

    [Fact]
    public void LibraryRetainsOrderedSelectionsAndPreviewsCompressedInlineStencil()
    {
        string plain = Model("Draft + 25% — Łódź", "rounded=1;");
        string stencil = Model("Reusable", "shape=stencil(" + Compress(StencilXml) + ");");
        string compressed = Compress(stencil);
        string xml = Library(
            new { w = 100.5, h = 50, title = "Start", tags = "draft", xml = plain, custom = "preserved" },
            new { w = 100, h = 50, title = "Stencil", aspect = "fixed", xml = compressed });
        using var stream = new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(xml)).ToArray());
        var library = DrawioCustomLibrary.Load(stream);

        Assert.True(stream.CanRead);
        Assert.Equal("Original palette", library.Title);
        Assert.Equal("release tasks", library.Tags);
        Assert.Equal(xml, library.ToXml());
        Assert.Collection(library.Entries,
            entry =>
            {
                Assert.Equal(0, entry.Index);
                Assert.Equal(DrawioCustomLibraryEntryKind.Diagram, entry.Kind);
                Assert.Equal("Start", entry.Title);
                Assert.Equal("draft", entry.Tags);
                Assert.Equal(100.5, entry.Width);
                Assert.Equal(plain, entry.Source);
                Assert.Equal(plain, entry.LoadDiagram().ToXml());
                Assert.Contains("Łódź", Assert.IsType<VisualArtifact>(entry.RenderPreview().Artifact).ToSvg(), StringComparison.Ordinal);
            },
            entry =>
            {
                Assert.Equal(1, entry.Index);
                Assert.Equal("Stencil", entry.Title);
                Assert.Equal("fixed", entry.Aspect);
                Assert.Equal(compressed, entry.Source);
                Assert.Equal(stencil, entry.LoadDiagram().ToXml());
                var preview = entry.RenderPreview(new DrawioRenderOptions { RequireLossless = true });
                Assert.Empty(preview.Diagnostics);
                string svg = Assert.IsType<VisualArtifact>(preview.Artifact).ToSvg();
                var marks = XDocument.Parse(svg).Descendants().Where(element =>
                    element.Name.LocalName == "path" && (string?)element.Attribute("data-cfx-role") == "topology-node-surface");
                Assert.Collection(marks, mark => Assert.NotNull(mark.Attribute("d")), mark => Assert.NotNull(mark.Attribute("d")));
                Assert.Contains("#2144A8", svg, StringComparison.OrdinalIgnoreCase);
            });
    }

    [Theory]
    [InlineData("image/png", null, 255)]
    [InlineData("image/svg+xml", null, 255)]
    [InlineData("image/png", "imageAspect=1;", 0)]
    [InlineData("image/svg+xml", "imageAspect=1;", 0)]
    public void EmbeddedImagePreviewUsesDeclaredSizeAndNativePixels(string media, string? style, byte topLeftAlpha)
    {
        string payload = media == "image/png"
            ? "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAAEUlEQVR4nGO8Zi7xn4GBgQEADc4CJhriC5MAAAAASUVORK5CYII="
            : Convert.ToBase64String(Encoding.UTF8.GetBytes("""<svg xmlns="http://www.w3.org/2000/svg" width="2" height="1"><rect width="2" height="1" fill="#d63718"/></svg>"""));
        string data = "data:" + media + ";base64," + payload;
        var entry = Assert.Single(DrawioCustomLibrary.Parse(Library(new { title = "Badge", w = 8, h = 8, aspect = "fixed", style, data })).Entries);

        Assert.Equal(DrawioCustomLibraryEntryKind.Image, entry.Kind);
        Assert.Equal(data, entry.Source);
        Assert.Throws<InvalidOperationException>(entry.LoadDiagram);
        var preview = entry.RenderPreview(new DrawioRenderOptions { RequireLossless = true });
        Assert.Empty(preview.Diagnostics);
        var artifact = Assert.IsType<VisualArtifact>(preview.Artifact);
        Assert.Equal("Badge", artifact.Title);
        var pixels = RasterImageDecoder.Decode(artifact.ToPng());
        Assert.Equal((8, 8), (pixels.Width, pixels.Height));
        Assert.Equal(new byte[] { 214, 55, 24, 255 }, pixels.Pixels.AsSpan((4 * pixels.Width + 4) * 4, 4).ToArray());
        Assert.Equal(topLeftAlpha, pixels.Pixels[3]);
        Assert.Contains("data:image/png;base64,", artifact.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void SvgPalettePreviewBoundsAggregateCompositionAllocations()
    {
        string layers = string.Concat(Enumerable.Repeat("<g opacity='0.5'><rect width='1' height='1'/></g>", 65));
        string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1024' height='1024'>" + layers + "</svg>";
        string data = "data:image/svg+xml," + Uri.EscapeDataString(svg);
        var entry = Assert.Single(DrawioCustomLibrary.Parse(Library(new { w = 1024, h = 1024, data })).Entries);

        var preview = entry.RenderPreview();
        Assert.Null(preview.Artifact);
        Assert.Equal("LibraryImageLimitExceeded", Assert.Single(preview.Diagnostics).Code);
    }

    [Fact]
    public void SvgPalettePreviewBoundsRepeatedSymbolRendering()
    {
        string marks = string.Concat(Enumerable.Repeat("<rect width='1' height='1'/>", 400));
        string instances = string.Concat(Enumerable.Repeat("<use href='#pattern'/>", 260));
        string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1' height='1'><defs><g id='pattern'>" +
            marks + "</g></defs>" + instances + "</svg>";
        string data = "data:image/svg+xml," + Uri.EscapeDataString(svg);
        var entry = Assert.Single(DrawioCustomLibrary.Parse(Library(new { w = 1, h = 1, data })).Entries);

        var preview = entry.RenderPreview();
        Assert.Null(preview.Artifact);
        Assert.Equal("LibraryImageLimitExceeded", Assert.Single(preview.Diagnostics).Code);
    }

    [Fact]
    public void SvgPalettePreviewKeepsRemoteContentOutOfExportedVisual()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="8" height="8">
              <rect width="8" height="8" fill="#d63718"/>
              <image href="https://example.invalid/unopened.png" width="8" height="8"/>
            </svg>
            """;
        string data = "data:image/svg+xml," + Uri.EscapeDataString(svg);
        var entry = Assert.Single(DrawioCustomLibrary.Parse(Library(new { w = 8, h = 8, data })).Entries);

        var preview = entry.RenderPreview();
        Assert.Equal(data, entry.Source);
        Assert.Contains(preview.Diagnostics, diagnostic => diagnostic.Code == "LibrarySvgSFR003");
        string image = Assert.IsType<VisualArtifact>(preview.Artifact).ToSvg();
        Assert.DoesNotContain("example.invalid", image, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", image, StringComparison.Ordinal);
        Assert.Throws<DrawioFidelityException>(() => entry.RenderPreview(new DrawioRenderOptions { RequireLossless = true }));
    }

    [Fact]
    public void ExternalPaletteImageIsRetainedWithoutABrowsablePreview()
    {
        const string data = "https://example.invalid/never-fetch.png";
        var entry = Assert.Single(DrawioCustomLibrary.Parse(Library(new { w = 8, h = 8, data, style = "rotatable=0;" })).Entries);
        var preview = entry.RenderPreview();

        Assert.Equal(data, entry.Source);
        Assert.Equal("rotatable=0;", entry.Style);
        Assert.Null(preview.Artifact);
        Assert.Equal("UnsupportedLibraryImage", Assert.Single(preview.Diagnostics).Code);
    }

    [Fact]
    public void SelectedCompressedModelUsesTheLimitsCapturedAtLibraryLoad()
    {
        string plain = Model("Usable entry", "rounded=1;");
        string compressed = Compress(Model("Bounded entry", "rounded=1;"));
        var options = new DrawioImportOptions { MaximumExpandedPageBytes = 16, MaximumExpandedBytes = 16 };
        var palette = DrawioCustomLibrary.Parse(Library(new { w = 100, h = 50, xml = plain },
            new { w = 100, h = 50, xml = compressed }), options);
        options.MaximumExpandedPageBytes = options.MaximumExpandedBytes = 4096;

        Assert.Equal(plain, palette.Entries[0].LoadDiagram().ToXml());
        Assert.Equal(compressed, palette.Entries[1].Source);
        var error = Assert.Throws<DrawioImportException>(palette.Entries[1].LoadDiagram);
        Assert.Equal("ExpansionLimitExceeded", error.Diagnostic.Code);
    }

    [Theory]
    [InlineData("<!DOCTYPE mxlibrary><mxlibrary>[]</mxlibrary>", "InvalidXml")]
    [InlineData("<shapes name='example' />", "UnsupportedLibraryRoot")]
    [InlineData("<mxlibrary>{}</mxlibrary>", "InvalidLibrary")]
    [InlineData("<mxlibrary>[{\"w\":1,\"w\":2,\"h\":2,\"data\":\"data:image/png,invalid\"}]</mxlibrary>", "InvalidLibrary")]
    [InlineData("<mxlibrary>[{\"w\":1,\"h\":2,\"xml\":\"model\",\"data\":\"both\"}]</mxlibrary>", "InvalidLibraryEntry")]
    public void LibraryRejectsInvalidOrAmbiguousStructure(string xml, string code)
    {
        var error = Assert.Throws<DrawioImportException>(() => DrawioCustomLibrary.Parse(xml));
        Assert.Equal(code, error.Diagnostic.Code);
    }

    [Fact]
    public void LibraryStreamAndJsonRespectImportLimits()
    {
        const string xml = """<mxlibrary>[{"w":1,"h":2,"data":"unused","nested":{"more":{"data":true}}}]</mxlibrary>""";
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var input = Assert.Throws<DrawioImportException>(() =>
            DrawioCustomLibrary.Load(source, new DrawioImportOptions { MaximumInputCharacters = xml.Length - 1 }));
        Assert.Equal("InputLimitExceeded", input.Diagnostic.Code);
        var nested = Assert.Throws<DrawioImportException>(() =>
            DrawioCustomLibrary.Parse(xml, new DrawioImportOptions { MaximumDepth = 3 }));
        Assert.Equal("InvalidLibrary", nested.Diagnostic.Code);
    }

    private static string Model(string label, string style) =>
        new XElement("mxGraphModel", new XElement("root",
            new XElement("mxCell", new XAttribute("id", "0")),
            new XElement("mxCell", new XAttribute("id", "1"), new XAttribute("parent", "0")),
            new XElement("mxCell", new XAttribute("id", "selection"), new XAttribute("vertex", "1"),
                new XAttribute("value", label), new XAttribute("style", style), new XAttribute("parent", "1"),
                new XElement("mxGeometry", new XAttribute("x", "4"), new XAttribute("y", "6"),
                    new XAttribute("width", "100"), new XAttribute("height", "50"), new XAttribute("as", "geometry")))))
            .ToString(SaveOptions.DisableFormatting);

    private static string Library(params object[] entries) =>
        new XElement("mxlibrary", new XAttribute("title", "Original palette"), new XAttribute("tags", "release tasks"),
            JsonSerializer.Serialize(entries)).ToString(SaveOptions.DisableFormatting);

    private static string Compress(string xml)
    {
        byte[] encoded = Encoding.UTF8.GetBytes(Uri.EscapeDataString(xml));
        using var output = new MemoryStream();
        using (var stream = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
            stream.Write(encoded);
        return Convert.ToBase64String(output.ToArray());
    }
}
