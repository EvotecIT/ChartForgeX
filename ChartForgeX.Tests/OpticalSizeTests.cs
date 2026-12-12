using System.Buffers.Binary;
using System.Text;
using ChartForgeX.Raster;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Text takes the optical size and tracking a browser gives the same face at the same size.</summary>
public sealed class OpticalSizeTests {
    private const string Text = "AB Á HxXé";

    [Theory]
    [InlineData(100, 192.8)]
    [InlineData(650, 243.2)]
    [InlineData(900, 252)]
    public void TextIsMeasuredAtTheOpticalSizeItIsDrawnAt(double size, double widthAtForty) {
        // The fixture's weight axis renamed to opsz; its widths come from the same independent calculation as the weight tests.
        var face = TrueTypeFont.TryLoad(OpticalFont())!;
        Assert.Equal(widthAtForty / 40 * size, face.Measure(Text, size), 6);
    }

    [Fact]
    public void AnAuthoredOpticalSizeIsKept() {
        var face = TrueTypeFont.TryLoad(OpticalFont())!.WithVariations(FontVariationSettings.Default.WithAxis("opsz", 650));
        Assert.Equal(243.2 / 40 * 100, face.Measure(Text, 100), 6);
    }

    // Every axis the caller may select stays available: the optical size is the face's own.
    [Fact]
    public void AStyleMaySelectTheMostAxesAllowed() {
        var axes = new FontVariationSettings(Enumerable.Range(0, 32).Select(index => new KeyValuePair<string, double>("AX" + index.ToString("00"), 1)));
        Assert.Equal(192.8 / 40 * 100, TrueTypeFont.TryLoad(OpticalFont())!.WithVariations(axes).Measure(Text, 100), 6);
        Assert.True(TrueTypeFont.TryLoad(WithTracking(Fixture()))!.WithVariations(axes).Measure("HH", 10) > 0);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(900)]
    public void ANoBreakSpaceTheFaceLacksIsAsWideAsItsSpace(double size) {
        var face = TrueTypeFont.TryLoad(OpticalFont())!;
        Assert.False(face.HasGlyph(0xA0));
        Assert.Equal(face.Measure("A B", size), face.Measure("A\u00A0B", size), 6);
    }

    [Theory]
    [InlineData(5, 40)]
    [InlineData(10, 40)]
    [InlineData(15, 10)]
    [InlineData(20, -20)]
    [InlineData(40, -20)]
    public void TrackingForTheSizeWidensEveryGlyph(double size, double unitsPerGlyph) {
        var plain = TrueTypeFont.TryLoad(Fixture())!;
        var tracked = TrueTypeFont.TryLoad(WithTracking(Fixture()))!;
        Assert.Equal(plain.Measure("HHHH", size) + 4 * unitsPerGlyph * size / plain.UnitsPerEm, tracked.Measure("HHHH", size), 6);
    }

    private static byte[] Fixture() {
        using var input = typeof(OpticalSizeTests).Assembly.GetManifestResourceStream("ChartForgeX.Tests.Fixtures.OpenType.variable-true-type.ttf")!;
        using var output = new MemoryStream(); input.CopyTo(output); return output.ToArray();
    }

    private static byte[] OpticalFont() {
        var font = Fixture();
        var axes = Table(font, "fvar") + BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(Table(font, "fvar") + 4));
        for (var axis = axes; ; axis += 20) {
            if (Encoding.ASCII.GetString(font, axis, 4) != "wght") continue;
            Encoding.ASCII.GetBytes("opsz", font.AsSpan(axis, 4));
            return font;
        }
    }

    private static int Table(byte[] font, string tag) {
        for (var record = 12; ; record += 16)
            if (Encoding.ASCII.GetString(font, record, 4) == tag) return (int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 8));
    }

    // Adds a 'trak' table with a tight track and the normal one: 40 units at 10 pixels, -20 at 20.
    private static byte[] WithTracking(byte[] font) {
        int[] words = { 1, 0, 0, 12, 0, 0, 2, 2, 0, 36, 0xFFFF, 0, 256, 44, 0, 0, 256, 48, 10, 0, 20, 0, 0xFF9C, 0xFF9C, 40, 0xFFEC };
        var table = new byte[words.Length * 2];
        for (var i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(i * 2), (ushort)words[i]);
        var count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4)); var directory = 12 + count * 16;
        var result = new byte[font.Length + 16 + table.Length];
        font.AsSpan(0, directory).CopyTo(result);
        font.AsSpan(directory).CopyTo(result.AsSpan(directory + 16));
        table.CopyTo(result, font.Length + 16);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(4), (ushort)(count + 1));
        for (var record = 12; record < directory; record += 16)
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(record + 8), BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(record + 8)) + 16);
        Encoding.ASCII.GetBytes("trak", result.AsSpan(directory, 4));
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(directory + 8), (uint)(font.Length + 16));
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(directory + 12), (uint)table.Length);
        return result;
    }
}
