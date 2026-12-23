using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Whole runs and repeated rows must give the bytes that pixel-by-pixel work gives.</summary>
public sealed class RasterPixelRunTests {
    [Theory]
    [InlineData(255)]
    [InlineData(97)]
    [InlineData(0)]
    public void ARunMatchesBlendingEachPixel(int alpha) {
        var color = ChartColor.FromRgba(200, 40, 90, (byte)alpha);
        var runs = Backdrop(); var pixels = Backdrop();
        Paint(runs, color);
        // A polygon clip around the whole canvas changes nothing but turns runs off.
        var all = new List<ChartPoint> { new(-10, -10), new(90, -10), new(90, 60), new(-10, 60) };
        using (pixels.PushPolygonClip(all)) Paint(pixels, color);
        Assert.Equal(pixels.Pixels, runs.Pixels);
    }

    [Fact]
    public void ARunStopsAtTheClipBounds() {
        var clipped = new RgbaCanvas(80, 50, 1);
        using (clipped.PushClipBounds(new ChartRect(20, 10, 30, 20))) clipped.FillRect(0, 0, 80, 50, ChartColor.FromRgba(10, 20, 30, 255));
        for (var y = 0; y < 50; y++) for (var x = 0; x < 80; x++)
            Assert.Equal(x is >= 20 and < 50 && y is >= 10 and < 30 ? 255 : 0, clipped.Pixels[(y * 80 + x) * 4 + 3]);
    }

    [Fact]
    public void RepeatedSampleRowsAverageLikeAnyOther() {
        var canvas = Backdrop();
        Paint(canvas, ChartColor.FromRgba(200, 40, 90, 97));
        var output = canvas.ToOutputPixels();
        var scale = (int)Math.Sqrt(canvas.Pixels.Length / output.Length);
        Assert.True(scale > 1);
        var stride = 80 * scale;
        for (var y = 0; y < 50; y++) for (var x = 0; x < 80; x++) {
            int alpha = 0, red = 0;
            for (var sample = 0; sample < scale * scale; sample++) {
                var at = ((y * scale + sample / scale) * stride + x * scale + sample % scale) * 4;
                alpha += canvas.Pixels[at + 3]; red += canvas.Pixels[at] * canvas.Pixels[at + 3];
            }
            Assert.Equal((byte)(alpha == 0 ? 0 : red / alpha), output[(y * 80 + x) * 4]);
            Assert.Equal((byte)(alpha / (scale * scale)), output[(y * 80 + x) * 4 + 3]);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5_552)]
    [InlineData(5_553)]
    [InlineData(70_001)]
    public void TheChecksumMatchesItsDefinition(int length) {
        var data = Enumerable.Repeat((byte)255, length + 3).ToArray();
        uint a = 1, b = 0;
        for (var index = 0; index < length; index++) { a = (a + data[index + 3]) % 65521; b = (b + a) % 65521; }
        Assert.Equal((b << 16) | a, PngBinary.Adler32(data, 3, length));
    }

    private static RgbaCanvas Backdrop() {
        var canvas = new RgbaCanvas(80, 50, 3);
        canvas.FillRect(0, 0, 80, 20, ChartColor.FromRgba(240, 250, 200, 255));
        canvas.FillRect(30, 5, 17, 40, ChartColor.FromRgba(20, 90, 200, 130));
        return canvas;
    }

    private static void Paint(RgbaCanvas canvas, ChartColor color) {
        canvas.FillContours(new[] { new List<ChartPoint> { new(4.3, 3.2), new(75.6, 3.2), new(75.6, 41.7), new(4.3, 41.7) } }, color);
        canvas.FillContours(new[] { new List<ChartPoint> { new(-5, 30), new(40, 8), new(95, 49) } }, color, RasterFillRule.NonZero);
    }
}
