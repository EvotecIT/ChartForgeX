using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Long series share their points and buffers on the way to a drawing, which must not show in what they draw.</summary>
public sealed class CompactPathStorageTests {
    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("0 1 2 3")]
    [InlineData("0 1 |2 3 4")]
    [InlineData("|0 1 |2 3")]
    [InlineData("0 1 |2 |3 4")]
    [InlineData("0 |1 2")]
    [InlineData("0 1 |2")]
    public void APathReadFromItsPointsHasTheCommandsOfACopiedPath(string layout) {
        var points = layout.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => new ChartPoint(int.Parse(text.TrimStart('|')), int.Parse(text.TrimStart('|')) * 3 % 5, text[0] == '|')).ToArray();
        var expected = ChartPathBuilder.FromPoints(points);
        var shared = ChartPathBuilder.FromFixedPoints(points);

        static object[] Read(IEnumerable<ChartPathCommand> commands) => commands.Select(command => (object)(command.Kind, command.X, command.Y)).ToArray();
        Assert.Equal(Read(expected.Commands), Read(shared.Commands));
        Assert.Equal(expected.Commands.Count, shared.Commands.Count);
        Assert.Equal(Read(expected.Commands), Enumerable.Range(0, shared.Commands.Count).SelectMany(index => Read(new[] { shared.Commands[index] })));
        Assert.Equal(expected.Flatten(12), shared.Flatten(12));
    }

    [Fact]
    public void APointKeepsEverythingItSaysThroughCopies() {
        var options = new ChartMarkOptions();
        var point = new ChartPoint(1, 2, true).WithColorValue(3).WithMarkOptions(options);

        Assert.Equal((1d, 2d, true, 3d), (point.X, point.Y, point.BreakBefore, point.ColorValue!.Value));
        Assert.Same(options, point.MarkOptions);
        Assert.Equal(new ChartPoint(1, 2, true), point.WithColorValue(null).WithMarkOptions(null));
        Assert.NotEqual(new ChartPoint(1, 2), new ChartPoint(1, 2, true));
        Assert.NotEqual(new ChartPoint(1, 2), new ChartPoint(1, 2).WithColorValue(0));
        Assert.Equal(new ChartPoint(1, 2).WithColorValue(4).GetHashCode(), new ChartPoint(1, 2).WithColorValue(4).GetHashCode());
        Assert.Equal(default, new ChartPoint(0, 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AFillLeavesNothingBehindForTheNextOne(int threads) {
        var crowded = Enumerable.Range(0, 60_000).Select(i => new ChartPoint(i / 120d, 70 + Math.Sin(i * .7) * 25)).ToArray();
        var small = new[] { new ChartPoint(20, 170), new ChartPoint(240, 190), new ChartPoint(460, 165) };
        byte[] Draw(params ChartPoint[][] lines) {
            var canvas = new RgbaCanvas(500, 200, 2) { FillThreads = threads };
            foreach (var line in lines) canvas.StrokePolylines(new[] { line }, ChartColor.FromRgba(20, 90, 200, 150), 4, RasterLineCap.Round, RasterLineJoin.Round);
            return canvas.ToOutputPixels();
        }

        // The lines share no row, so together they are the crowded line's rows above the small line's.
        const int above = 500 * 4 * 130;
        var both = Draw(crowded, small, small);
        Assert.Equal(Draw(crowded).Take(above), both.Take(above));
        Assert.Equal(Draw(small, small).Skip(above), both.Skip(above));
        Assert.Equal(both, Draw(small, crowded, small));
    }
}
