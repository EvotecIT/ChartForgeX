using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Ellipses and crowded strokes take shortcuts through the coverage scan; the shortcuts paint what the scan paints.</summary>
public sealed class RasterFastFillTests {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void FastFillsPaintTheSameBytesAsTheGeneralScan(int supersampling) {
        // A work budget needs every visit counted, so a canvas with one takes the general scan.
        static byte[] Paint(int supersampling, bool general) {
            var canvas = new RgbaCanvas(220, 160, supersampling);
            if (general) canvas.ReserveFillSamples = _ => { };
            canvas.FillRect(0, 0, 220, 80, ChartColor.White);
            var random = new Random(7);
            for (var i = 0; i < 400; i++) {
                double x = random.NextDouble() * 260 - 20, y = random.NextDouble() * 200 - 20, radius = .1 + random.NextDouble() * (i % 9 == 0 ? 30 : 6);
                canvas.FillEllipse(i % 5 == 0 ? Math.Round(x) : x, i % 7 == 0 ? Math.Round(y) : y, radius, i % 3 == 0 ? radius : radius * .6,
                    ChartColor.FromRgba((byte)(i % 256), 90, 200, (byte)(i % 2 == 0 ? 255 : 120)));
            }
            var line = Enumerable.Range(0, 30_000).Select(i => new ChartPoint(i * 220d / 30_000, 90 + Math.Sin(i * .017) * 60 + i % 13)).ToArray();
            canvas.DrawPolyline(line, ChartColor.FromRgba(200, 40, 60, 160), 2.25);
            canvas.DrawPolyline(line.Select(point => new ChartPoint(point.X, point.Y * .4)).ToArray(), ChartColor.FromRgb(20, 130, 60), 1);
            return canvas.ToOutputPixels();
        }
        Assert.Equal(Paint(supersampling, general: true), Paint(supersampling, general: false));
    }
}
