using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Themes;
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
        { "theme grid", () => Base().Theme(VisualTheme.Graphite().Configure(theme => theme.GridStrokeWidth = 3)).AddBar("A", Data).GridLineStyle(grid => grid.ShowVerticalLines()) },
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

    public static TheoryData<string, Func<Chart>> OneDirection() => new() {
        { "time buckets", Buckets },
        { "time spacing", () => Base().AddHorizontalBar("A", new[] { new ChartPoint(45000, 4), new ChartPoint(45004, 6) }).YAxis(axis => axis.TimeScale().TimeSpacing(ChartTimeSpacing.Ordinal)) },
        { "logarithmic", () => Base().AddLine("A", new[] { new ChartPoint(1, 4), new ChartPoint(100, 6) }).XAxis(axis => axis.Scale(ChartScaleKind.Logarithmic)) }
    };

    [Theory]
    [MemberData(nameof(OneDirection))]
    public void ASettingWithOneDirectionIsRefusedBeforeAnythingChanges(string setting, Func<Chart> create) {
        var chart = create(); var before = chart.ToSvg();
        var error = Assert.Throws<NotSupportedException>(() => chart.Transpose());
        Assert.Contains(setting, error.Message, StringComparison.Ordinal);
        Assert.Equal(before, chart.ToSvg());
    }

    [Fact]
    public void NamesOfTheValueAxisStayOnTheValues() {
        static Chart Levels() {
            var chart = Base().AddBar("Risk", new[] { new ChartPoint(1, 3), new ChartPoint(2, 1), new ChartPoint(3, 2) }).YAxis(axis => axis.Bounds(0, 3).TickStep(1));
            chart.Options.YAxis.Labels.AddRange(new[] { new ChartAxisLabel(1, "Low"), new ChartAxisLabel(2, "Medium"), new ChartAxisLabel(3, "High") });
            return chart;
        }
        var chart = Levels().Transpose();
        var labels = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions;
        Assert.Equal(new[] { "Low (1)", "Medium (2)", "High (3)" }, labels.Where(region => region.Role == "axis-x-label" && !region.Label!.StartsWith("0", StringComparison.Ordinal)).Select(region => region.Label));
        Assert.DoesNotContain(labels, region => region.Role == "axis-y-label" && region.Label!.Contains("Low", StringComparison.Ordinal));
        chart.Transpose();
        Assert.Equal(new[] { "Low", "Medium", "High" }, chart.Options.YAxis.Labels.Select(label => label.Text)); Assert.Empty(chart.Options.XAxis.Labels);
        Assert.Equal(Levels().ToSvg(), chart.ToSvg());
    }

    [Theory]
    [InlineData(50, false)]
    [InlineData(50, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void ACaptionOnTheValuesNeverNamesACategory(double value, bool named) {
        Chart Load() {
            var chart = Base().AddBar("A", new[] { new ChartPoint(1, 42), new ChartPoint(2, 88), new ChartPoint(3, 61) }).YAxis(axis => axis.Labels.Add(new ChartAxisLabel(value, "Target")));
            return named ? chart.XLabels("North", "South", "West") : chart;
        }
        static string[] Captions(Chart chart, string role) => chart.Prepare(VisualExportRequest.ForChart(chart).Context).Regions.Where(region => region.Role == role).Select(region => region.Label!).ToArray();
        var original = Load(); var names = Captions(original, "axis-x-label"); var turned = Load().Transpose();
        Assert.Contains(Captions(turned, "axis-x-label"), label => label.StartsWith("Target", StringComparison.Ordinal));
        Assert.Equal(names.OrderBy(name => name), Captions(turned, "axis-y-label").OrderBy(name => name));
        // A caption at 2 has no room beside the 0 of this scale, in either direction.
        Assert.Equal(original.ToSvg().Contains(">Target<", StringComparison.Ordinal), turned.ToSvg().Contains(">Target<", StringComparison.Ordinal));
        if (value == 50) Assert.Contains(">Target<", turned.ToSvg(), StringComparison.Ordinal);
        Assert.Equal(original.ToSvg(), turned.Transpose().ToSvg());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void LinesAskedForByOneAxisKeepTheirStrength(bool horizontal, bool defaultGrid) {
        var chart = (horizontal ? Base().AddHorizontalBar("A", Data) : Base().AddBar("A", Data)).GridLineStyle(grid => grid.ShowHorizontalLines(defaultGrid).ShowVerticalLines(false))
            .XAxis(axis => axis.Grid = new ChartAxisGridStyle { ShowLines = true }).YAxis(axis => axis.Grid = new ChartAxisGridStyle { ShowLines = true });
        // Value and category lines, wherever their axis stands.
        static (byte, byte) Strengths(Chart chart, bool across) {
            byte Alpha(string role) => chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.Nodes.OfType<VisualSceneLine>().First(line => line.Role == role).Stroke!.Value.A;
            var x = Alpha("grid-x"); var y = Alpha("grid-y"); return across ? (x, y) : (y, x);
        }
        var before = Strengths(chart, horizontal); var svg = chart.ToSvg();
        Assert.Equal(before, Strengths(chart.Transpose(), !horizontal));
        Assert.Equal(svg, chart.Transpose().ToSvg());
    }

    private static Chart Buckets() {
        var chart = Base().AddBar("A", new[] { new ChartPoint(45000, 4), new ChartPoint(45001, 6) }).XAxis(axis => axis.TimeScale());
        chart.Series[0].TimeBuckets(new ChartTimeTickInterval(ChartTimeTickUnit.Day));
        return chart;
    }

    private static Chart Base() => Chart.Create().Size(640, 360);
}
