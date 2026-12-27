using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Transposing gives the chart that would have been written for the other direction, and can be undone.</summary>
public sealed class ChartTransposeTests {
    private static readonly ChartPoint[] Data = { new(1, 42), new(2, 65), new(3, 30) };

    [Fact]
    public void ATransposedBarChartMatchesTheAuthoredHorizontalOne() {
        var transposed = Base().AddBar("Requests", Data).XAxis(axis => axis.Title("Region")).YAxis(axis => axis.Title("Requests").Reversed())
            .XLabels("North", "South", "West").AddHorizontalLine(50, "Limit").Transpose();
        var authored = Base().AddHorizontalBar("Requests", Data).YAxis(axis => axis.Title("Region")).XAxis(axis => axis.Title("Requests").Reversed());
        authored.Options.YAxis.Labels.AddRange(new[] { new ChartAxisLabel(1, "North"), new ChartAxisLabel(2, "South"), new ChartAxisLabel(3, "West") });
        authored.AddVerticalLine(50, "Limit");
        Assert.Equal(authored.ToSvg(), transposed.ToSvg());
    }

    public static TheoryData<string, Func<Chart>> Families() => new() {
        { "bar", () => Base().AddBar("A", Data).AddBar("B", Data) },
        { "bar and line", () => Base().AddBar("A", Data).AddLine("B", Data) },
        { "category grid", () => Base().AddBar("A", Data).GridLineStyle(grid => grid.ShowHorizontalLines(false).ShowVerticalLines()) },
        { "broken", () => Base().AddBar("A", new[] { new ChartPoint(1, 20), new ChartPoint(2, 900) }).YAxis(axis => axis.Break(40, 860)) },
        { "waterfall", () => Base().AddWaterfall("A", Data) },
        { "lollipop", () => Base().AddLollipop("A", Data) },
        { "region", () => Base().AddBar("A", Data).AddPlotRegion(new ChartPlotRegion(0, yMinimum: 10, yMaximum: 30, label: "Normal")) }
    };

    [Theory]
    [MemberData(nameof(Families))]
    public void TransposingTwiceRestoresTheDrawing(string name, Func<Chart> create) {
        var original = create().ToSvg(); var once = create().Transpose();
        Assert.True(once.ToSvg() != original, name);
        Assert.Equal(original, once.Transpose().ToSvg());
    }

    [Fact]
    public void CategoryNamesWrittenOnTheHorizontalValueAxisMoveToTheCategories() {
        var chart = Base().AddHorizontalBar("A", Data).XLabels("North", "South", "West").Transpose();
        Assert.Equal(new[] { "North", "South", "West" }, chart.Options.XAxis.Labels.Select(label => label.Text));
        Assert.Empty(chart.Options.YAxis.Labels);
    }

    [Fact]
    public void AnUnsupportedFamilyIsNamedAndTheChartStaysUnchanged() {
        var chart = Base().AddBar("A", Data).AddArea("Coverage", Data); var before = chart.ToSvg();
        var error = Assert.Throws<NotSupportedException>(() => chart.Transpose());
        Assert.Contains("Area", error.Message, StringComparison.Ordinal); Assert.Contains("Coverage", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, chart.ToSvg());
        Assert.Throws<InvalidOperationException>(() => Base().Transpose());
        Assert.Throws<InvalidOperationException>(() => Base().AddHorizontalBar("A", Data).AddBar("B", Data).Transpose());
    }

    private static Chart Base() => Chart.Create().Size(640, 360);
}
