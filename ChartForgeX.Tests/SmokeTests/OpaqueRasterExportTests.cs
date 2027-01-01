using System;
using System.IO;
using System.Linq;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void OpaqueRasterExportsEmitValidFlattenedImages() {
        var bmp = SampleChart().Render(OutputFormat.Bmp).ToBytes();
        AssertBmpHeader(bmp, 640, 360);
        AssertPpmHeader(SampleChart().Render(OutputFormat.Ppm).ToBytes(), 640, 360);
        AssertTiffHeader(SampleChart().Render(OutputFormat.Tiff).ToBytes(), 640, 360);
        AssertBmpHeader(SampleChart().Render(OutputFormat.Bmp).ToBytes(), 640, 360);
        AssertPpmHeader(SampleChart().Render(OutputFormat.Ppm).ToBytes(), 640, 360);
        AssertTiffHeader(SampleChart().Render(OutputFormat.Tiff).ToBytes(), 640, 360);
        AssertGifHeader(SampleChart().ToRgbaImage().Render(OutputFormat.Gif).ToBytes());
        var supportedFormats = new[] { OutputFormat.Png, OutputFormat.Jpeg, OutputFormat.Bmp, OutputFormat.Ppm, OutputFormat.Tiff };
        var styledChart = new Chart()
            .Size(320, 200)
            .Title("styled raster family")
            .TitleStyle(style => style.Color(ChartColor.FromHex("#7c3aed")).FontWeight(700).Italic().UnderlineStyle(TextDecorationStyle.Wavy).StrikethroughStyle(TextDecorationStyle.Double).Baseline(TextBaseline.Superscript).TextCase(TextCaseTransform.Uppercase))
            .Bar("Values", Points(1, 3, 2));
        foreach (var format in supportedFormats) {
            var decoded = RasterImageDecoder.Decode(styledChart.Render(format).ToBytes());
            Assert(decoded.Width == 320 && decoded.Height == 200, "Every advertised raster encoder should receive the same fully styled chart surface: " + format + ".");
        }
        Assert(OutputFormat.Bmp.GetFileExtension() == ".bmp", "BMP file extension metadata should be available.");
        Assert(OutputFormat.Ppm.GetFileExtension() == ".ppm", "PPM file extension metadata should be available.");
        Assert(OutputFormat.Tiff.GetFileExtension() == ".tiff", "TIFF file extension metadata should be available.");
        Assert(OutputFormat.Bmp.GetMediaType() == "image/bmp", "BMP MIME metadata should be available.");
        Assert(OutputFormat.Ppm.GetMediaType() == "image/x-portable-pixmap", "PPM MIME metadata should be available.");
        Assert(OutputFormat.Tiff.GetMediaType() == "image/tiff", "TIFF MIME metadata should be available.");
        Assert(OutputFormatExtensions.FromFileExtension("bmp") == OutputFormat.Bmp, "Bare BMP extension tokens should resolve to BMP format.");
        Assert(OutputFormatExtensions.FromFileExtension(".bmp") == OutputFormat.Bmp, "BMP extensions should resolve to BMP format.");
        Assert(OutputFormatExtensions.FromFileExtension("PPM") == OutputFormat.Ppm, "Bare PPM extension tokens should resolve case-insensitively.");
        Assert(OutputFormatExtensions.FromFileExtension("report.PPM") == OutputFormat.Ppm, "PPM paths should resolve case-insensitively.");
        Assert(OutputFormatExtensions.FromFileExtension("tif") == OutputFormat.Tiff, "Bare TIF extension tokens should resolve to TIFF format.");
        Assert(OutputFormatExtensions.FromFileExtension("report.tif") == OutputFormat.Tiff, "TIF paths should resolve to TIFF format.");
        Assert(OutputFormatExtensions.FromFileExtension("report.tiff") == OutputFormat.Tiff, "TIFF paths should resolve to TIFF format.");
        Assert(OutputFormatExtensions.FromFileExtension(".report.bmp") == OutputFormat.Bmp, "Dot-prefixed BMP filenames should resolve from the final extension.");
        Assert(OutputFormatExtensions.FromFileExtension(".report.tif") == OutputFormat.Tiff, "Dot-prefixed TIF filenames should resolve from the final extension.");
        Assert(OutputFormatExtensions.TryFromFileExtension("report.bmp", out var inferredBmp) && inferredBmp == OutputFormat.Bmp, "BMP extensions should resolve through the non-throwing helper.");
        Assert(OutputFormatExtensions.TryFromFileExtension("tiff", out var inferredBareTiff) && inferredBareTiff == OutputFormat.Tiff, "Bare TIFF extension tokens should resolve through the non-throwing helper.");
        Assert(OutputFormatExtensions.TryFromFileExtension("report.TIFF", out var inferredTiff) && inferredTiff == OutputFormat.Tiff, "TIFF extensions should resolve through the non-throwing helper.");
        Assert(OutputFormatExtensions.TryFromFileExtension(".report.PPM", out var inferredDotPrefixedPpm) && inferredDotPrefixedPpm == OutputFormat.Ppm, "Dot-prefixed filenames should resolve through the non-throwing helper.");
        Assert(!OutputFormatExtensions.TryFromFileExtension("report.webp", out _), "Unsupported raster extensions should not resolve through the non-throwing helper.");
        Assert(!OutputFormatExtensions.TryFromFileExtension(null, out _), "Null raster extensions should not resolve through the non-throwing helper.");
        Assert(!OutputFormatExtensions.TryFromFileExtension(" ", out _), "Empty raster extensions should not resolve through the non-throwing helper.");
        AssertThrows<ArgumentOutOfRangeException>(() => new RasterImageOptions { PngCompressionLevel = -1 }, "PNG compression options should reject negative levels.");
        AssertThrows<ArgumentOutOfRangeException>(() => new RasterImageOptions { PngCompressionLevel = 10 }, "PNG compression options should reject levels above 9.");
        var pngFast = SampleChart().Render(OutputFormat.Png, new RasterImageOptions { PngCompressionLevel = 0 }).ToBytes();
        var pngCompact = SampleChart().Render(OutputFormat.Png, new RasterImageOptions { PngCompressionLevel = 9 }).ToBytes();
        AssertPngHeader(pngFast);
        AssertPngHeader(pngCompact);
        Assert(pngFast.Length >= pngCompact.Length, "PNG compression options should allow callers to trade speed for smaller output.");
        using var chartStream = new MemoryStream();
        SampleChart().Save(chartStream, OutputFormat.Bmp);
        Assert(chartStream.ToArray().SequenceEqual(SampleChart().Render(OutputFormat.Bmp).ToBytes()), "Chart stream raster export should match byte-array export.");
        using var chartBmpStream = new MemoryStream();
        SampleChart().Save(chartBmpStream, OutputFormat.Bmp);
        Assert(chartBmpStream.ToArray().SequenceEqual(SampleChart().Render(OutputFormat.Bmp).ToBytes()), "Chart BMP stream export should match byte-array export.");
        using var chartPpmStream = new MemoryStream();
        SampleChart().Save(chartPpmStream, OutputFormat.Ppm);
        Assert(chartPpmStream.ToArray().SequenceEqual(SampleChart().Render(OutputFormat.Ppm).ToBytes()), "Chart PPM stream export should match byte-array export.");
        using var chartTiffStream = new MemoryStream();
        SampleChart().Save(chartTiffStream, OutputFormat.Tiff);
        Assert(chartTiffStream.ToArray().SequenceEqual(SampleChart().Render(OutputFormat.Tiff).ToBytes()), "Chart TIFF stream export should match byte-array export.");
        AssertThrows<ArgumentOutOfRangeException>(() => SampleChart().Render((OutputFormat)999).ToBytes(), "Generic raster export should reject unknown formats.");
        using var invalidFormatStream = new MemoryStream();
        AssertThrows<ArgumentOutOfRangeException>(() => SampleChart().Save(invalidFormatStream, (OutputFormat)999), "Generic raster stream export should reject unknown formats before writing.");
        Assert(invalidFormatStream.Length == 0, "Generic raster stream export should not write bytes for unknown formats.");
        AssertThrows<ArgumentOutOfRangeException>(() => ((OutputFormat)999).GetFileExtension(), "Raster format file extension metadata should reject unknown formats.");
        AssertThrows<ArgumentOutOfRangeException>(() => ((OutputFormat)999).GetMediaType(), "Raster format MIME metadata should reject unknown formats.");
        AssertThrows<ArgumentException>(() => OutputFormatExtensions.FromFileExtension("chart.webp"), "Raster format extension inference should reject unsupported extensions.");
        AssertThrows<ArgumentException>(() => OutputFormatExtensions.FromFileExtension(" "), "Raster format extension inference should reject empty extensions.");
        AssertThrows<ArgumentNullException>(() => SampleChart().Save((Stream)null!, OutputFormat.Bmp), "Generic raster stream export should reject null streams.");
        AssertThrows<ArgumentNullException>(() => SampleChart().Save((Stream)null!, OutputFormat.Bmp), "Format-specific raster stream export should reject null streams.");
        var invalidFormatPath = Path.Combine(Path.GetTempPath(), "chartforgex-invalid-raster-" + Guid.NewGuid().ToString("N") + ".bmp");
        try {
            AssertThrows<ArgumentOutOfRangeException>(() => SampleChart().Save(invalidFormatPath, (OutputFormat)999), "Generic raster file export should reject unknown formats before opening the destination.");
            Assert(!File.Exists(invalidFormatPath), "Generic raster file export should not create a destination file for unknown formats.");
        } finally {
            if (File.Exists(invalidFormatPath)) File.Delete(invalidFormatPath);
        }

        Chart nullChart = null!;
        AssertFailedSavePreservesExistingFile(path => nullChart.Save(path, OutputFormat.Bmp), "Chart raster file export should render before opening the destination.");
        ChartGrid nullGrid = null!;
        AssertFailedSavePreservesExistingFile(path => nullGrid.Save(path, OutputFormat.Bmp), "Chart grid raster file export should render before opening the destination.");
        IVisualBlock nullBlock = null!;
        AssertFailedSavePreservesExistingFile(path => nullBlock.Save(path, OutputFormat.Bmp), "Visual block raster file export should render before opening the destination.");
        VisualGrid nullVisualGrid = null!;
        AssertFailedSavePreservesExistingFile(path => nullVisualGrid.Save(path, OutputFormat.Bmp), "Visual grid raster file export should render before opening the destination.");

        var inferredPath = Path.Combine(Path.GetTempPath(), "chartforgex-raster-" + Guid.NewGuid().ToString("N") + ".tif");
        try {
            SampleChart().Save(inferredPath);
            AssertTiffHeader(File.ReadAllBytes(inferredPath), 640, 360);
        } finally {
            if (File.Exists(inferredPath)) File.Delete(inferredPath);
        }

        AssertExtensionInferredSave("chart", ".svg", path => SampleChart().Save(path), bytes => Assert(System.Text.Encoding.UTF8.GetString(bytes).Contains("<svg", StringComparison.Ordinal), "Save should infer SVG from the output extension."));
        AssertExtensionInferredSave("chart", ".html", path => SampleChart().Save(path), bytes => Assert(System.Text.Encoding.UTF8.GetString(bytes).Contains("<!DOCTYPE html>", StringComparison.OrdinalIgnoreCase), "Save should infer HTML from the output extension."));
        AssertExtensionInferredSave("chart", ".png", path => SampleChart().Save(path), bytes => AssertPngHeader(bytes));
        AssertExtensionInferredSave("chart", ".bmp", path => SampleChart().Save(path), bytes => AssertBmpHeader(bytes, 640, 360));
        AssertExtensionInferredSave("chart", ".tif", path => SampleChart().Save(path), bytes => AssertTiffHeader(bytes, 640, 360));
        AssertDotPrefixedExtensionInferredSave(path => SampleChart().Save(path), bytes => AssertBmpHeader(bytes, 640, 360));
        AssertExtensionInferredSave("grid", ".ppm", path => GridForInferredSave().Save(path), bytes => AssertPpmHeader(bytes, null, null));
        AssertExtensionInferredSave("block", ".png", path => new MetricCard().Size(180, 100).Metric("CPU", "42%").Save(path), bytes => AssertPngHeader(bytes));
        AssertExtensionInferredSave("visual-grid", ".html", path => Visual.MetricStrip("Endpoint", new[] { new MetricCard().Metric("CPU", "42%") }).Save(path), bytes => Assert(System.Text.Encoding.UTF8.GetString(bytes).Contains("<!DOCTYPE html>", StringComparison.OrdinalIgnoreCase), "Visual grid Save should infer HTML from the output extension."));
        AssertThrows<ArgumentException>(() => SampleChart().Save("chart.webp"), "Save should reject unsupported image extensions.");

        var transparent = new Chart()
            .Size(32, 24)
            .Theme(VisualTheme.TransparentOverlay()).ThemeMode(ThemeMode.Dark)
            .TransparentBackground()
            .ShowHeader(false)
            .ShowCard(false)
            .ShowPlotBackground(false)
            .Line("Signal", Points(1, 2, 3), ChartColor.FromRgb(96, 165, 250));
        transparent.Options.ShowAxes = false;
        transparent.Options.Legend.Visible = false;
        var flattened = transparent.Render(OutputFormat.Bmp, new RasterImageOptions { Background = ChartColors.Magenta }).ToBytes();
        AssertBmpHeader(flattened, 32, 24);
        var topLeft = ReadBmpPixel(flattened, 0, 0);
        Assert(topLeft.R == ChartColors.Magenta.R && topLeft.G == ChartColors.Magenta.G && topLeft.B == ChartColors.Magenta.B, "BMP export should flatten transparent pixels against the requested background.");
        var flattenedPpm = transparent.Render(OutputFormat.Ppm, new RasterImageOptions { Background = ChartColors.Magenta }).ToBytes();
        AssertPpmHeader(flattenedPpm, 32, 24);
        var ppmTopLeft = ReadPpmPixel(flattenedPpm, 0, 0);
        Assert(ppmTopLeft.R == ChartColors.Magenta.R && ppmTopLeft.G == ChartColors.Magenta.G && ppmTopLeft.B == ChartColors.Magenta.B, "PPM export should flatten transparent pixels against the requested background.");
        var flattenedTiff = transparent.Render(OutputFormat.Tiff, new RasterImageOptions { Background = ChartColors.Magenta }).ToBytes();
        AssertTiffHeader(flattenedTiff, 32, 24);
        var tiffTopLeft = ReadTiffPixel(flattenedTiff, 0, 0);
        Assert(tiffTopLeft.R == ChartColors.Magenta.R && tiffTopLeft.G == ChartColors.Magenta.G && tiffTopLeft.B == ChartColors.Magenta.B, "TIFF export should flatten transparent pixels against the requested background.");

        var grid = new ChartGrid().PanelSize(180, 120).Add(new Chart().Size(180, 120).Line("Values", Points(1, 2, 3)));
        AssertBmpHeader(grid.Render(OutputFormat.Bmp).ToBytes(), null, null);
        AssertPpmHeader(grid.Render(OutputFormat.Ppm).ToBytes(), null, null);
        AssertTiffHeader(grid.Render(OutputFormat.Tiff).ToBytes(), null, null);
        AssertTiffHeader(grid.Render(OutputFormat.Tiff).ToBytes(), null, null);
        using var gridStream = new MemoryStream();
        grid.Save(gridStream, OutputFormat.Tiff);
        Assert(gridStream.ToArray().SequenceEqual(grid.Render(OutputFormat.Tiff).ToBytes()), "Grid stream raster export should match byte-array export.");
        using var gridTiffStream = new MemoryStream();
        grid.Save(gridTiffStream, OutputFormat.Tiff);
        Assert(gridTiffStream.ToArray().SequenceEqual(grid.Render(OutputFormat.Tiff).ToBytes()), "Grid TIFF stream export should match byte-array export.");
        AssertBmpHeader(new MetricCard().Size(180, 100).Metric("CPU", "42%").Render(OutputFormat.Bmp).ToBytes(), 180, 100);
        AssertPpmHeader(new MetricCard().Size(180, 100).Metric("CPU", "42%").Render(OutputFormat.Ppm).ToBytes(), 180, 100);
        AssertTiffHeader(new MetricCard().Size(180, 100).Metric("CPU", "42%").Render(OutputFormat.Tiff).ToBytes(), 180, 100);
        var card = new MetricCard().Size(180, 100).Metric("CPU", "42%");
        AssertPpmHeader(card.Render(OutputFormat.Ppm).ToBytes(), 180, 100);
        using var cardStream = new MemoryStream();
        card.Save(cardStream, OutputFormat.Ppm);
        Assert(cardStream.ToArray().SequenceEqual(card.Render(OutputFormat.Ppm).ToBytes()), "Visual block stream raster export should match byte-array export.");
        using var cardPpmStream = new MemoryStream();
        card.Save(cardPpmStream, OutputFormat.Ppm);
        Assert(cardPpmStream.ToArray().SequenceEqual(card.Render(OutputFormat.Ppm).ToBytes()), "Visual block PPM stream export should match byte-array export.");
        var visualGrid = Visual.MetricStrip("Endpoint", new[] { new MetricCard().Metric("CPU", "42%") });
        AssertBmpHeader(visualGrid.Render(OutputFormat.Bmp).ToBytes(), null, null);
        AssertPpmHeader(visualGrid.Render(OutputFormat.Ppm).ToBytes(), null, null);
        AssertTiffHeader(visualGrid.Render(OutputFormat.Tiff).ToBytes(), null, null);
        AssertBmpHeader(visualGrid.Render(OutputFormat.Bmp).ToBytes(), null, null);
        using var visualGridStream = new MemoryStream();
        visualGrid.Save(visualGridStream, OutputFormat.Bmp);
        Assert(visualGridStream.ToArray().SequenceEqual(visualGrid.Render(OutputFormat.Bmp).ToBytes()), "Visual grid stream raster export should match byte-array export.");
        using var visualGridBmpStream = new MemoryStream();
        visualGrid.Save(visualGridBmpStream, OutputFormat.Bmp);
        Assert(visualGridBmpStream.ToArray().SequenceEqual(visualGrid.Render(OutputFormat.Bmp).ToBytes()), "Visual grid BMP stream export should match byte-array export.");
        var topology = CreateSampleTopologyChart();
        var topologyOptions = new TopologyRenderOptions { IncludeLegend = false };
        AssertBmpHeader(topology.Render(OutputFormat.Bmp, topologyOptions).ToBytes(), null, null);
        AssertPpmHeader(topology.Render(OutputFormat.Ppm, topologyOptions).ToBytes(), null, null);
        AssertTiffHeader(topology.Render(OutputFormat.Tiff, topologyOptions).ToBytes(), null, null);
        AssertBmpHeader(topology.Render(OutputFormat.Bmp, topologyOptions).ToBytes(), null, null);
        using var topologyStream = new MemoryStream();
        topology.Save(topologyStream, OutputFormat.Bmp, topologyOptions);
        Assert(topologyStream.ToArray().SequenceEqual(topology.Render(OutputFormat.Bmp, topologyOptions).ToBytes()), "Topology stream raster export should match byte-array export.");
        using var topologyBmpStream = new MemoryStream();
        topology.Save(topologyBmpStream, OutputFormat.Bmp, topologyOptions);
        Assert(topologyBmpStream.ToArray().SequenceEqual(topology.Render(OutputFormat.Bmp, topologyOptions).ToBytes()), "Topology BMP stream export should match byte-array export.");
        var invalidTopologyPath = Path.Combine(Path.GetTempPath(), "chartforgex-invalid-topology-raster-" + Guid.NewGuid().ToString("N") + ".bmp");
        try {
            AssertThrows<ArgumentOutOfRangeException>(() => topology.Save(invalidTopologyPath, (OutputFormat)999, topologyOptions), "Topology raster file export should reject unknown formats before opening the destination.");
            Assert(!File.Exists(invalidTopologyPath), "Topology raster file export should not create a destination file for unknown formats.");
        } finally {
            if (File.Exists(invalidTopologyPath)) File.Delete(invalidTopologyPath);
        }

        TopologyChart nullTopology = null!;
        AssertFailedSavePreservesExistingFile(path => nullTopology.Save(path, OutputFormat.Bmp), "Topology raster file export should render before opening the destination.");

        var topologyPath = Path.Combine(Path.GetTempPath(), "chartforgex-topology-raster-" + Guid.NewGuid().ToString("N") + ".ppm");
        try {
            topology.Save(topologyPath, topologyOptions);
            AssertPpmHeader(File.ReadAllBytes(topologyPath), null, null);
        } finally {
            if (File.Exists(topologyPath)) File.Delete(topologyPath);
        }

        AssertExtensionInferredSave("topology", ".svg", path => topology.Save(path, topologyOptions), bytes => Assert(System.Text.Encoding.UTF8.GetString(bytes).Contains("<svg", StringComparison.Ordinal), "Topology Save should infer SVG from the output extension."));
        AssertExtensionInferredSave("topology", ".png", path => topology.Save(path, topologyOptions), bytes => AssertPngHeader(bytes));
        var topologyMotion = TopologyMotionOptions.RoutePulseForEdges("amer-emea");
        var topologyMotionOptions = new TopologyRenderOptions { IncludeLegend = false };
        AssertExtensionInferredSave("topology", ".gif", path => topology.Motion(topologyMotion, topologyMotionOptions).Save(path, OutputFormat.Gif), bytes => Assert(bytes.Length > 128 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F', "Topology motion presentations should export animated GIF bytes."));
        AssertExtensionInferredSave("topology", ".apng", path => topology.Motion(topologyMotion, topologyMotionOptions).Save(path, OutputFormat.Apng), bytes => Assert(bytes.Length > 128 && bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 && System.Text.Encoding.ASCII.GetString(bytes).Contains("acTL", StringComparison.Ordinal), "Topology motion presentations should export animated PNG bytes."));
        AssertExtensionInferredSave("topology", ".tiff", path => topology.Save(path, topologyOptions), bytes => AssertTiffHeader(bytes, null, null));
    }

    private static ChartGrid GridForInferredSave() => new ChartGrid().PanelSize(180, 120).Add(new Chart().Size(180, 120).Line("Values", Points(1, 2, 3)));

    private static void AssertExtensionInferredSave(string prefix, string extension, Action<string> saveAction, Action<byte[]> assertOutput) {
        var path = Path.Combine(Path.GetTempPath(), "chartforgex-save-image-" + prefix + "-" + Guid.NewGuid().ToString("N") + extension);
        try {
            saveAction(path);
            assertOutput(File.ReadAllBytes(path));
        } finally {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void AssertDotPrefixedExtensionInferredSave(Action<string> saveAction, Action<byte[]> assertOutput) {
        var path = Path.Combine(Path.GetTempPath(), ".chartforgex-save-image-" + Guid.NewGuid().ToString("N") + ".bmp");
        try {
            saveAction(path);
            assertOutput(File.ReadAllBytes(path));
        } finally {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void AssertFailedSavePreservesExistingFile(Action<string> saveAction, string message) {
        var path = Path.Combine(Path.GetTempPath(), "chartforgex-preserve-raster-" + Guid.NewGuid().ToString("N") + ".bmp");
        var original = new byte[] { 1, 2, 3, 4 };
        File.WriteAllBytes(path, original);
        try {
            AssertThrows<Exception>(() => saveAction(path), message);
            Assert(File.ReadAllBytes(path).SequenceEqual(original), message + " Existing file contents should remain unchanged.");
        } finally {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void AssertPngHeader(byte[] png) {
        Assert(png.Length > 64, "PNG output should contain an encoded image.");
        Assert(png[0] == 137 && png[1] == 80 && png[2] == 78 && png[3] == 71, "PNG signature should be valid.");
    }

    private static void AssertGifHeader(byte[] gif) {
        Assert(gif.Length > 128, "GIF output should contain an encoded image.");
        Assert(gif[0] == (byte)'G' && gif[1] == (byte)'I' && gif[2] == (byte)'F', "GIF signature should be valid.");
        Assert(gif[gif.Length - 1] == 0x3B, "GIF output should end with a trailer byte.");
    }

    private static void AssertBmpHeader(byte[] bmp, int? expectedWidth, int? expectedHeight) {
        Assert(bmp.Length > 54, "BMP output should include file and DIB headers.");
        Assert(bmp[0] == (byte)'B' && bmp[1] == (byte)'M', "BMP signature should be valid.");
        Assert(ReadLittleEndianInt32(bmp, 2) == bmp.Length, "BMP file size header should match the emitted byte count.");
        Assert(ReadLittleEndianInt32(bmp, 10) == 54, "BMP pixel data should start after the file and BITMAPINFOHEADER headers.");
        Assert(ReadLittleEndianInt32(bmp, 14) == 40, "BMP should use the baseline BITMAPINFOHEADER.");
        var width = ReadLittleEndianInt32(bmp, 18);
        var height = ReadLittleEndianInt32(bmp, 22);
        Assert(width > 0 && height > 0, "BMP dimensions should be positive.");
        if (expectedWidth.HasValue) Assert(width == expectedWidth.Value, "BMP width should match the rendered image width.");
        if (expectedHeight.HasValue) Assert(height == expectedHeight.Value, "BMP height should match the rendered image height.");
        Assert(ReadLittleEndianInt16(bmp, 26) == 1, "BMP should declare a single color plane.");
        Assert(ReadLittleEndianInt16(bmp, 28) == 24, "BMP should emit 24-bit flattened pixels.");
        Assert(ReadLittleEndianInt32(bmp, 30) == 0, "BMP should use uncompressed BI_RGB storage.");
    }

    private static (byte R, byte G, byte B) ReadBmpPixel(byte[] bmp, int x, int y) {
        var width = ReadLittleEndianInt32(bmp, 18);
        var height = ReadLittleEndianInt32(bmp, 22);
        if (x < 0 || x >= width || y < 0 || y >= height) throw new ArgumentOutOfRangeException(nameof(x));
        var pixelOffset = ReadLittleEndianInt32(bmp, 10);
        var rowStride = ((width * 3) + 3) / 4 * 4;
        var row = height - 1 - y;
        var index = pixelOffset + row * rowStride + x * 3;
        return (bmp[index + 2], bmp[index + 1], bmp[index]);
    }

    private static void AssertPpmHeader(byte[] ppm, int? expectedWidth, int? expectedHeight) {
        var header = ReadPpmHeader(ppm);
        Assert(header.Width > 0 && header.Height > 0, "PPM dimensions should be positive.");
        if (expectedWidth.HasValue) Assert(header.Width == expectedWidth.Value, "PPM width should match the rendered image width.");
        if (expectedHeight.HasValue) Assert(header.Height == expectedHeight.Value, "PPM height should match the rendered image height.");
        Assert(header.MaxValue == 255, "PPM should emit 8-bit color channels.");
        Assert(ppm.Length == header.PixelOffset + header.Width * header.Height * 3, "PPM byte count should match the binary RGB payload size.");
    }

    private static (byte R, byte G, byte B) ReadPpmPixel(byte[] ppm, int x, int y) {
        var header = ReadPpmHeader(ppm);
        if (x < 0 || x >= header.Width || y < 0 || y >= header.Height) throw new ArgumentOutOfRangeException(nameof(x));
        var index = header.PixelOffset + (y * header.Width + x) * 3;
        return (ppm[index], ppm[index + 1], ppm[index + 2]);
    }

    private static (int Width, int Height, int MaxValue, int PixelOffset) ReadPpmHeader(byte[] ppm) {
        var offset = 0;
        var magic = ReadPpmToken(ppm, ref offset);
        Assert(magic == "P6", "PPM signature should be binary P6.");
        var width = int.Parse(ReadPpmToken(ppm, ref offset), System.Globalization.CultureInfo.InvariantCulture);
        var height = int.Parse(ReadPpmToken(ppm, ref offset), System.Globalization.CultureInfo.InvariantCulture);
        var max = int.Parse(ReadPpmToken(ppm, ref offset), System.Globalization.CultureInfo.InvariantCulture);
        return (width, height, max, offset);
    }

    private static string ReadPpmToken(byte[] ppm, ref int offset) {
        while (offset < ppm.Length && ppm[offset] <= 32) offset++;
        var start = offset;
        while (offset < ppm.Length && ppm[offset] > 32) offset++;
        var token = System.Text.Encoding.ASCII.GetString(ppm, start, offset - start);
        if (offset < ppm.Length && ppm[offset] <= 32) offset++;
        return token;
    }

    private static void AssertTiffHeader(byte[] tiff, int? expectedWidth, int? expectedHeight) {
        Assert(tiff.Length > 192, "TIFF output should include a header, IFD, and pixel data.");
        Assert(tiff[0] == (byte)'I' && tiff[1] == (byte)'I', "TIFF should use little-endian byte order.");
        Assert(ReadLittleEndianInt16(tiff, 2) == 42, "TIFF magic number should be valid.");
        var ifdOffset = ReadLittleEndianInt32(tiff, 4);
        var width = TiffTagValue(tiff, ifdOffset, 256);
        var height = TiffTagValue(tiff, ifdOffset, 257);
        Assert(width > 0 && height > 0, "TIFF dimensions should be positive.");
        if (expectedWidth.HasValue) Assert(width == expectedWidth.Value, "TIFF width should match the rendered image width.");
        if (expectedHeight.HasValue) Assert(height == expectedHeight.Value, "TIFF height should match the rendered image height.");
        Assert(TiffTagValue(tiff, ifdOffset, 259) == 1, "TIFF should use uncompressed storage.");
        Assert(TiffTagValue(tiff, ifdOffset, 262) == 2, "TIFF should use RGB photometric interpretation.");
        Assert(TiffTagValue(tiff, ifdOffset, 277) == 3, "TIFF should emit RGB samples.");
        Assert(TiffTagValue(tiff, ifdOffset, 279) == width * height * 3, "TIFF strip byte count should match the RGB payload size.");
        var pixelOffset = TiffTagValue(tiff, ifdOffset, 273);
        Assert(tiff.Length == pixelOffset + width * height * 3, "TIFF byte count should match the RGB payload size.");
    }

    private static (byte R, byte G, byte B) ReadTiffPixel(byte[] tiff, int x, int y) {
        var ifdOffset = ReadLittleEndianInt32(tiff, 4);
        var width = TiffTagValue(tiff, ifdOffset, 256);
        var height = TiffTagValue(tiff, ifdOffset, 257);
        if (x < 0 || x >= width || y < 0 || y >= height) throw new ArgumentOutOfRangeException(nameof(x));
        var pixelOffset = TiffTagValue(tiff, ifdOffset, 273);
        var index = pixelOffset + (y * width + x) * 3;
        return (tiff[index], tiff[index + 1], tiff[index + 2]);
    }

    private static int TiffTagValue(byte[] tiff, int ifdOffset, int tag) {
        var entries = ReadLittleEndianInt16(tiff, ifdOffset);
        var offset = ifdOffset + 2;
        for (var i = 0; i < entries; i++) {
            var entry = offset + i * 12;
            if (ReadLittleEndianInt16(tiff, entry) == tag) return ReadLittleEndianInt32(tiff, entry + 8);
        }

        throw new InvalidOperationException("Missing TIFF tag " + tag.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
    }

    private static int ReadLittleEndianInt32(byte[] bytes, int offset) {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24);
    }

    private static int ReadLittleEndianInt16(byte[] bytes, int offset) {
        return bytes[offset] | (bytes[offset + 1] << 8);
    }
}
