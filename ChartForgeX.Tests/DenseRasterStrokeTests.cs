using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A dense stroke may drop only the points that share a device-pixel column with the ones that decide its ink.</summary>
public sealed class DenseRasterStrokeTests {
    [Fact]
    public void DenseLineKeepsItsEndsAndEveryColumnExtreme() {
        var points = Enumerable.Range(0, 20_000).Select(i => new ChartPoint(i / 100d, 50 + Math.Sin(i * .7) * 20 + (i == 12_345 ? 90 : 0))).ToList();
        var reduced = RasterStroker.CondenseDenseRuns(points);

        Assert.InRange(reduced.Count, 2, 200 * 4);
        Assert.Equal(points[0], reduced[0]);
        Assert.Equal(points[points.Count - 1], reduced[reduced.Count - 1]);
        Assert.Contains(points[12_345], reduced);
        Assert.Equal(reduced.OrderBy(point => point.X), reduced);
        var kept = reduced.ToLookup(point => Math.Floor(point.X));
        foreach (var column in points.GroupBy(point => Math.Floor(point.X))) {
            Assert.Equal(column.Min(point => point.Y), kept[column.Key].Min(point => point.Y));
            Assert.Equal(column.Max(point => point.Y), kept[column.Key].Max(point => point.Y));
        }
    }

    [Fact]
    public void ShortSparseAndClosedLinesKeepEveryPoint() {
        var shortLine = Enumerable.Range(0, DensePolyline.MinimumPoints - 1).Select(i => new ChartPoint(i / 100d, i % 9)).ToList();
        var sparse = Enumerable.Range(0, 8_000).Select(i => new ChartPoint(i / 4d, i % 9)).ToList();
        var ring = Enumerable.Range(0, 8_000).Select(i => new ChartPoint(Math.Cos(i * Math.PI * 2 / 7_999), Math.Sin(i * Math.PI * 2 / 7_999))).ToList();
        ring[ring.Count - 1] = ring[0];

        Assert.Equal(shortLine, RasterStroker.CondenseDenseRuns(shortLine));
        Assert.Equal(sparse, RasterStroker.CondenseDenseRuns(sparse));
        Assert.Equal(ring, RasterStroker.CondenseDenseRuns(ring));
    }

    [Fact]
    public void FlatEndsKeepTheJoinsBesideThem() {
        // The join at the second point reaches above the flat end at the first.
        var points = Enumerable.Range(0, 5_000).Select(i => new ChartPoint(20.2, 20 + i * .004)).ToArray();
        points[1] = new ChartPoint(20.4, 20); // In the first point's pixel column, where dense runs lose points.
        static byte[] Draw(IReadOnlyList<ChartPoint> line) {
            var canvas = new RgbaCanvas(40, 60);
            canvas.StrokePolylines(new[] { line }, ChartColor.Black, 10, RasterLineCap.Butt, RasterLineJoin.Round);
            return canvas.ToOutputPixels();
        }
        Assert.Equal(Draw(points.Take(4_000).ToArray()).Take(40 * 4 * 25), Draw(points).Take(40 * 4 * 25));
    }

    [Theory]
    [InlineData(255, 1)]
    [InlineData(255, 6)]
    [InlineData(120, 2)]
    public void ACrowdedStrokeDrawsTheSamePixelsOnAnyNumberOfThreads(int alpha, double width) {
        var line = Enumerable.Range(0, 60_000).Select(i => new ChartPoint(i / 120d, 70 + Math.Sin(i * .7) * 25 + Math.Sin(i * .0004) * 30)).ToArray();
        byte[] Draw(int threads) {
            var canvas = new RgbaCanvas(500, 140, 2) { FillThreads = threads };
            canvas.FillRect(0, 0, 500, 140, ChartColor.White);
            using (canvas.PushClipBounds(new ChartRect(9, 12, 470, 100))) {
                // The second stroke reuses the working memory of the first.
                canvas.StrokePolylines(new[] { line }, ChartColor.FromRgba(20, 90, 200, (byte)alpha), width, RasterLineCap.Round, RasterLineJoin.Round);
                canvas.StrokePolylines(new[] { line.Take(30_000).ToArray() }, ChartColor.FromRgba(200, 60, 20, (byte)alpha), width, RasterLineCap.Round, RasterLineJoin.Round);
            }
            return canvas.ToOutputPixels();
        }
        var single = Draw(1);
        Assert.Contains(single, value => value != 255);
        Assert.Equal(single, Draw(2));
        Assert.Equal(single, Draw(7));
    }

    [Fact]
    public void ACrowdedFillChargesItsWorkBudgetRowByRow() {
        // A tall shape on the left and a low one on the right, both crowded enough for bands.
        var boxes = Enumerable.Range(0, 3_000).Select(i => i < 2_000 ? new[] { i % 180 / 2d, 1d, 38d } : new[] { 400 + i % 180 / 2d, 1d, 3d })
            .Select(box => new List<ChartPoint> { new(box[0], box[1]), new(box[0] + 1, box[1]), new(box[0] + 1, box[2]), new(box[0], box[2]) }).ToList();
        long Fill(long budget, out byte[] pixels) {
            long charged = 0;
            var canvas = new RgbaCanvas(500, 40, 1) { ReserveFillSamples = samples => { if ((charged += samples) > budget) throw new InvalidOperationException("spent"); } };
            try { canvas.FillContours(boxes, ChartColor.Black, RasterFillRule.NonZero); }
            catch (InvalidOperationException) { }
            pixels = canvas.Pixels;
            return charged;
        }
        // Half the budget covers the upper rows on both sides, not the left shape alone.
        Fill(Fill(long.MaxValue, out _) / 2, out var half);
        Assert.NotEqual(0, half[(500 + 420) * 4 + 3]);
        Assert.Equal(0, half[(500 * 36 + 20) * 4 + 3]);
    }

    [Fact]
    public void CrowdedRowMergesItsSpansLikeSeparateFills() {
        // Touching, overlapping, nested and separate shapes, given out of order and more than one per eight pixels.
        var shapes = new[] { (40d, 44d), (2, 3), (3, 5), (10, 30), (12, 14), (29, 31), (33, 34), (60, 64), (50, 51), (5.5, 6.25), (0, 1), (45, 46) };
        var together = new RgbaCanvas(64, 6, 1);
        together.FillContours(shapes.Select(shape => Box(shape.Item1, shape.Item2)).ToList(), ChartColor.Black, RasterFillRule.NonZero);
        var apart = new RgbaCanvas(64, 6, 1);
        foreach (var shape in shapes) apart.FillContours(new[] { Box(shape.Item1, shape.Item2) }, ChartColor.Black, RasterFillRule.NonZero);
        Assert.Equal(apart.Pixels, together.Pixels);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(5_551)]
    [InlineData(5_553)]
    [InlineData(70_001)]
    public void ChecksumMatchesItsDefinition(int length) {
        var data = Enumerable.Range(0, length + 3).Select(i => (byte)(i % 11 == 0 ? 255 : i * 31)).ToArray();
        uint a = 1, b = 0;
        for (var i = 3; i < data.Length; i++) {
            a = (a + data[i]) % 65521;
            b = (b + a) % 65521;
        }
        Assert.Equal(b << 16 | a, PngBinary.Adler32(data, 3, length));
        // The largest sums a block can reach.
        var full = Enumerable.Repeat((byte)255, 11_104).ToArray();
        a = 1; b = 0;
        foreach (var value in full) {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }
        Assert.Equal(b << 16 | a, PngBinary.Adler32(full, 0, full.Length));
    }

    private static List<ChartPoint> Box(double left, double right) => new() { new(left, 1), new(right, 1), new(right, 5), new(left, 5) };
}
