using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioEmbeddedCarrierTests {
    [Theory]
    [InlineData("svg")]
    [InlineData("png")]
    public void DesktopCarrierRetainsBothEditablePages(string extension) {
        using var source = File.OpenRead(Fixture("review-workflow-editable.drawio." + extension));
        var document = DrawioDocument.Load(source);

        Assert.Collection(document.Pages,
            page => { Assert.Equal("overview", page.Id); Assert.Equal("Overview", page.Name); },
            page => { Assert.Equal("details", page.Id); Assert.Equal("Details", page.Name); });
        Assert.Contains("Łódź", document.Pages[0].Render().Artifact.ToSvg(), StringComparison.Ordinal);
        Assert.Contains("Ω", document.Pages[1].Render().Artifact.ToSvg(), StringComparison.Ordinal);
        Assert.Equal("mxfile", XDocument.Parse(document.ToXml()).Root!.Name.LocalName);
        Assert.True(source.CanRead);
    }

    [Fact]
    public void UriEncodedSvgExtractsSourceAndRendersWithoutTheCarrierPicture() {
        string xml = File.ReadAllText(Fixture("review-workflow.drawio"));
        var svg = new XElement(XName.Get("svg", "http://www.w3.org/2000/svg"),
            new XAttribute("content", Uri.EscapeDataString(xml)),
            new XElement(XName.Get("text", "http://www.w3.org/2000/svg"), "Carrier-only caption"));

        var document = LoadSvg(svg.ToString());
        Assert.Equal(xml, document.ToXml());
        Assert.DoesNotContain("Carrier-only caption", document.Pages[0].Render().Artifact.ToSvg(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StreamLoadRejectsADoctypeInNativeXml(bool wrapper) {
        string xml = "<!DOCTYPE mxfile>" + File.ReadAllText(Fixture("review-workflow.drawio"));
        string input = wrapper
            ? new XElement(XName.Get("svg", "http://www.w3.org/2000/svg"), new XAttribute("content", xml)).ToString()
            : xml;

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(Encoding.UTF8.GetBytes(input)));
        Assert.Equal("InvalidXml", error.Diagnostic.Code);
    }

    [Fact]
    public void EditableSvgRetainsTheSelectedPictureAndEscapesTheFullSourceAttribute() {
        string xml = File.ReadAllText(Fixture("review-workflow.drawio"));
        var page = DrawioDocument.Parse(xml).Pages[1].Render();
        var preview = XElement.Parse(page.Artifact.ToSvg(new VisualArtifactRenderOptions { EmbedProductFonts = true }));
        page.Artifact.NaturalSize = null;
        string carrier = page.ToEditableSvg();

        var root = XElement.Parse(carrier);
        Assert.Equal(xml, (string?)root.Attribute("content"));
        Assert.Equal(xml, LoadSvg(carrier).ToXml());
        root.Attribute("content")!.Remove();
        Assert.True(XNode.DeepEquals(preview, root));
    }

    [Fact]
    public void EditablePngUsesStandardTextMetadataAndKeepsTheOriginalImageChunks() {
        string xml = File.ReadAllText(Fixture("review-workflow.drawio"));
        var page = DrawioDocument.Parse(xml).Pages[1].Render();
        byte[] preview = page.Artifact.ToPng();
        page.Artifact.NaturalSize = null;
        byte[] carrier = page.ToEditablePng();

        var chunks = ReadChunks(carrier);
        var text = Assert.Single(chunks, chunk => chunk.Type == "tEXt");
        var firstImageData = chunks.First(chunk => chunk.Type == "IDAT");
        Assert.True(text.Offset < firstImageData.Offset);
        string payload = Encoding.ASCII.GetString(carrier, text.Offset + 8, text.Length - 12);
        Assert.StartsWith("mxfile\0%3C", payload, StringComparison.Ordinal);
        Assert.Contains("%2B", payload, StringComparison.Ordinal);
        Assert.Contains("%25", payload, StringComparison.Ordinal);
        Assert.Equal(xml, Uri.UnescapeDataString(payload.Substring("mxfile\0".Length)));

        byte[] preserved = carrier.Take(text.Offset).Concat(carrier.Skip(text.Offset + text.Length)).ToArray();
        Assert.Equal(preview, preserved);
        Assert.Equal(xml, LoadCarrier(carrier).ToXml());
    }

    [Theory]
    [InlineData("tEXt")]
    [InlineData("zTXt")]
    public void PngLoadsDiagramMetadataAfterTheFinalImageDataChunk(string chunkType) {
        string xml = File.ReadAllText(Fixture("review-workflow.drawio"));
        var page = DrawioDocument.Parse(xml).Pages[1].Render();
        byte[] carrier = chunkType == "tEXt"
            ? page.ToEditablePng()
            : WriteCompressedMetadata(page.Artifact.ToPng(), Encoding.UTF8.GetBytes(Uri.EscapeDataString(xml)), rawDeflate: false);

        Assert.Equal(xml, LoadCarrier(MoveMetadataBeforeImageEnd(carrier, chunkType)).ToXml());
    }

    [Theory]
    [InlineData("svg")]
    [InlineData("png")]
    public void OrdinaryImagesReportMissingEmbeddedDiagram(string extension) {
        using var native = File.OpenRead(Fixture("office-flow.drawio"));
        var artifact = DrawioDocument.Load(native).Pages[0].Render().Artifact;

        var error = Assert.Throws<DrawioImportException>(() => extension == "svg"
            ? LoadSvg(artifact.ToSvg())
            : LoadCarrier(artifact.ToPng()));
        Assert.Equal("MissingEmbeddedDiagram", error.Diagnostic.Code);
    }

    [Fact]
    public void CorruptPngChunkChecksumIsRejectedBeforeMetadataIsRead() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));
        var metadata = Assert.Single(ReadChunks(carrier), chunk => chunk.Type == "zTXt");
        carrier[metadata.Offset + metadata.Length - 1] ^= 1;

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(carrier));
        Assert.Equal("InvalidPngCarrier", error.Diagnostic.Code);
        Assert.Contains("chunk checksum", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CorruptZlibChecksumIsRejectedEvenWithAValidPngChunkChecksum() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));
        var metadata = Assert.Single(ReadChunks(carrier), chunk => chunk.Type == "zTXt");
        carrier[metadata.Offset + metadata.Length - 5] ^= 1;
        RewriteCrc(carrier, metadata.Offset, metadata.Length);

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(carrier));
        Assert.Equal("InvalidPngCarrier", error.Diagnostic.Code);
        Assert.Contains("zlib checksum", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PngWithTwoDiagramChunksRejectsAmbiguousSource() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));
        var chunks = ReadChunks(carrier);
        var metadata = Assert.Single(chunks, chunk => chunk.Type == "zTXt");
        int imageEnd = Assert.Single(chunks, chunk => chunk.Type == "IEND").Offset;
        byte[] ambiguous = carrier.Take(imageEnd)
            .Concat(carrier.Skip(metadata.Offset).Take(metadata.Length))
            .Concat(carrier.Skip(imageEnd)).ToArray();

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(ambiguous));
        Assert.Equal("InvalidPngCarrier", error.Diagnostic.Code);
        Assert.Contains("multiple draw.io source chunks", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PngRejectsMetadataBetweenImageDataChunks() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));
        byte[] relocated = MoveMetadataBeforeImageEnd(carrier, "zTXt");
        int imageEnd = Assert.Single(ReadChunks(relocated), chunk => chunk.Type == "IEND").Offset;
        // A zero-length IDAT changes no pixels but still must be in the consecutive run.
        var emptyImageData = new byte[12];
        Encoding.ASCII.GetBytes("IDAT").CopyTo(emptyImageData, 4);
        RewriteCrc(emptyImageData, 0, emptyImageData.Length);
        byte[] interrupted = relocated.Take(imageEnd).Concat(emptyImageData).Concat(relocated.Skip(imageEnd)).ToArray();

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(interrupted));
        Assert.Equal("InvalidPngCarrier", error.Diagnostic.Code);
        Assert.Contains("image data chunks must be consecutive", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PngRejectsAChunkClaimThatExtendsBeyondTheCarrier() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));
        var metadata = Assert.Single(ReadChunks(carrier), chunk => chunk.Type == "zTXt");
        BinaryPrimitives.WriteUInt32BigEndian(carrier.AsSpan(metadata.Offset, 4), uint.MaxValue);

        var error = Assert.Throws<DrawioImportException>(() => LoadCarrier(carrier));
        Assert.Equal("InvalidPngCarrier", error.Diagnostic.Code);
        Assert.Contains("extends beyond", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "single")]
    [InlineData(true, "double")]
    [InlineData(false, "double")]
    [InlineData(false, "literal")]
    public void CompressedPngSupportsLegacyEncodingAndPreservesLiteralPlus(bool rawDeflate, string encoding) {
        string xml = File.ReadAllText(Fixture("review-workflow.drawio"));
        string form = Uri.EscapeDataString(xml).Replace("%20", "+", StringComparison.Ordinal);
        string text = encoding switch {
            "single" => form,
            "double" => Uri.EscapeDataString(form),
            "literal" => xml,
            _ => throw new ArgumentOutOfRangeException(nameof(encoding))
        };
        byte[] pixels = DrawioDocument.Parse(xml).Pages[1].Render().Artifact.ToPng();

        byte[] carrier = WriteCompressedMetadata(pixels, Encoding.UTF8.GetBytes(text), rawDeflate);
        Assert.Equal(xml, LoadCarrier(carrier).ToXml());
    }

    [Fact]
    public void PngMetadataExpansionLimitStopsBeforeNativeXmlIsRead() {
        byte[] carrier = File.ReadAllBytes(Fixture("review-workflow-editable.drawio.png"));

        var error = Assert.Throws<DrawioImportException>(() =>
            LoadCarrier(carrier, new DrawioImportOptions { MaximumExpandedBytes = 16 }));
        Assert.Equal("ExpansionLimitExceeded", error.Diagnostic.Code);
        Assert.Contains("PNG draw.io metadata", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("svg")]
    [InlineData("png")]
    public void ReadingAndWritingEditableImagesRespectsCarrierByteLimits(string extension) {
        string xml = File.ReadAllText(Fixture("office-flow.drawio"));
        var page = DrawioDocument.Parse(xml).Pages[0].Render();
        byte[] bytes = extension == "png" ? page.ToEditablePng() : Encoding.UTF8.GetBytes(page.ToEditableSvg());

        using var exact = new MemoryStream(bytes, writable: false);
        Assert.Equal(xml, DrawioDocument.Load(exact, new DrawioImportOptions { MaximumCarrierBytes = bytes.Length }).ToXml());
        var limits = new DrawioImportOptions { MaximumCarrierBytes = bytes.Length - 1 };
        var read = Assert.Throws<DrawioImportException>(() => LoadCarrier(bytes, limits));
        Assert.Equal("InputLimitExceeded", read.Diagnostic.Code);
        var write = Assert.Throws<DrawioImportException>(() => {
            if (extension == "png") page.ToEditablePng(limits);
            else page.ToEditableSvg(limits);
        });
        Assert.Equal("InputLimitExceeded", write.Diagnostic.Code);
    }

    private static DrawioDocument LoadSvg(string svg) => LoadCarrier(Encoding.UTF8.GetBytes(svg));

    private static DrawioDocument LoadCarrier(byte[] bytes, DrawioImportOptions? options = null) {
        using var stream = new MemoryStream(bytes, writable: false);
        return DrawioDocument.Load(stream, options);
    }

    private static List<(string Type, int Offset, int Length)> ReadChunks(byte[] png) {
        var chunks = new List<(string, int, int)>();
        for (int offset = 8; offset < png.Length;) {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4)) + 12;
            chunks.Add((Encoding.ASCII.GetString(png, offset + 4, 4), offset, length));
            offset += length;
        }
        return chunks;
    }

    private static byte[] MoveMetadataBeforeImageEnd(byte[] carrier, string chunkType) {
        var chunks = ReadChunks(carrier);
        var metadata = Assert.Single(chunks, chunk => chunk.Type == chunkType);
        int endOfMetadata = metadata.Offset + metadata.Length;
        int imageEnd = Assert.Single(chunks, chunk => chunk.Type == "IEND").Offset;
        Assert.True(metadata.Offset < chunks.First(chunk => chunk.Type == "IDAT").Offset);
        return carrier.Take(metadata.Offset)
            .Concat(carrier.Skip(endOfMetadata).Take(imageEnd - endOfMetadata))
            .Concat(carrier.Skip(metadata.Offset).Take(metadata.Length))
            .Concat(carrier.Skip(imageEnd)).ToArray();
    }

    private static byte[] WriteCompressedMetadata(byte[] png, byte[] text, bool rawDeflate) {
        using var compressed = new MemoryStream();
        using (Stream encoder = rawDeflate
            ? new DeflateStream(compressed, CompressionLevel.Optimal, leaveOpen: true)
            : new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) {
            encoder.Write(text);
        }

        byte[] keywordAndMethod = Encoding.ASCII.GetBytes("mxfile\0\0");
        var chunk = new byte[12 + keywordAndMethod.Length + (int)compressed.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, chunk.Length - 12);
        Encoding.ASCII.GetBytes("zTXt").CopyTo(chunk, 4);
        keywordAndMethod.CopyTo(chunk, 8);
        compressed.ToArray().CopyTo(chunk, 8 + keywordAndMethod.Length);
        RewriteCrc(chunk, 0, chunk.Length);

        int firstImageData = ReadChunks(png).First(entry => entry.Type == "IDAT").Offset;
        return png.Take(firstImageData).Concat(chunk).Concat(png.Skip(firstImageData)).ToArray();
    }

    private static void RewriteCrc(byte[] png, int offset, int length) {
        uint crc = uint.MaxValue;
        foreach (byte value in png.AsSpan(offset + 4, length - 8)) {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1;
            }
        }
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(offset + length - 4, 4), ~crc);
    }

    private static string Fixture(string fileName) =>
        Path.Combine(TestRepository.Root, "tests", "drawio-conformance", "fixtures", fileName);
}
