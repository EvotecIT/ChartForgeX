using ChartForgeX.Themes;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void CartesianSvgElementsExposePointMetadata() {
        var bars = new Chart().Theme(VisualTheme.Graphite())
            .Bars(b => b.Stacked())
            .Bar("Passed", Points(40, 55))
            .Bar("Warnings", Points(15, 25))
            .ToSvg();
        CartesianMetadata(CartesianPoint(bars, 1, 1), ("x", "2"), ("y", "25"), ("base", "55"));

        var horizontal = new Chart().Theme(VisualTheme.Graphite())
            .Bars(b => b.Stacked())
            .HorizontalBar("Complete", Points(40, 55))
            .HorizontalBar("Partial", Points(15, 20))
            .ToSvg();
        CartesianMetadata(CartesianPoint(horizontal, 1, 1), ("category", "2"), ("value", "20"), ("base", "55"));

        var lines = new Chart().Theme(VisualTheme.Graphite())
            .Line("Trend", Points(4, 8, 12))
            .ToSvg();
        Assert(CountOccurrences(lines, "data-cfx-role=\"point\"") == 3, "Lines retain every point even when markers are hidden.");
        CartesianMetadata(CartesianPoint(lines, 0, 2), ("x", "3"), ("y", "12"));

        var scatter = new Chart().Theme(VisualTheme.Graphite())
            .Scatter("Observed", new[] {
                new ChartPoint(1, 42),
                new ChartPoint(2, 58)
            })
            .ToSvg();
        CartesianMetadata(CartesianPoint(scatter, 0, 1), ("x", "2"), ("y", "58"));

        var lollipop = new Chart().Theme(VisualTheme.Graphite())
            .Lollipop("Coverage", Points(74, 88))
            .ToSvg();
        CartesianMetadata(CartesianPoint(lollipop, 0, 1), ("x", "2"), ("y", "88"));

        var rangeBar = new Chart().Theme(VisualTheme.Graphite())
            .RangeBar("Observed", new[] {
                new ChartInterval(1, 32, 44),
                new ChartInterval(2, 38, 58)
            })
            .ToSvg();
        CartesianMetadata(CartesianPoint(rangeBar, 0, 1), ("x", "2"), ("start", "38"), ("end", "58"));
    }
}
