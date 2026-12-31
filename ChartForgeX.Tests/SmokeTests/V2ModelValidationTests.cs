using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects canonical mutable-model validation at native preparation and public export boundaries.</summary>
public sealed class V2ModelValidationTests {
    [Fact]
    public void EveryExportRejectsSpecializedCardinalityAndMixedKinds() {
        Reject(new Chart().Gauge("First", 70).Gauge("Second", 80));
        Reject(new Chart().Gauge("Score", 70).Line("Trend", new[] { new ChartPoint(1, 2) }));
        Reject(new Chart().Pie("First", new[] { new ChartPoint(1, 2) }).Donut("Second", new[] { new ChartPoint(1, 2) }));
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(4e-16)]
    public void RadarRejectsEquivalentCategoriesWithinOneSeriesBeforeAnyExport(double offset) {
        Reject(new Chart().Radar("Ambiguous", new[] {
            new ChartPoint(1, 10), new ChartPoint(1 + offset, 90), new ChartPoint(2, 40), new ChartPoint(3, 60)
        }));
    }

    [Fact]
    public void RadarMinimumCountsSharedCoordinateGroupsRatherThanDistinctDoubleSpellings() {
        Reject(new Chart().Radar("First", new[] { new ChartPoint(1, 20), new ChartPoint(2, 40) })
            .Radar("Second", new[] { new ChartPoint(1 + 4e-16, 30), new ChartPoint(2 + 8e-16, 50) }));
    }

    [Fact]
    public void OwnedAnnotationsAndMutableLayersAreValidatedForSpecializedFamilies() {
        var gauge = new Chart().Gauge("Score", 70);
        Assert.Throws<ArgumentNullException>(() => gauge.Annotation(null!));
        Assert.Empty(gauge.Annotations);
        var radial = new Chart().LayeredRadial("Layer", new[] { new ChartRadialLayer("Value", 40) });
        radial.Series[0].RadialLayers[0].Maximum = 0;
        Reject(radial);
    }

    [Theory]
    [InlineData(ChartSeriesKind.Pie)]
    [InlineData(ChartSeriesKind.Donut)]
    [InlineData(ChartSeriesKind.Funnel)]
    [InlineData(ChartSeriesKind.Polar)]
    [InlineData(ChartSeriesKind.PolarArea)]
    [InlineData(ChartSeriesKind.ProgressRing)]
    public void NonNegativeFamiliesRejectNegativeSourceData(ChartSeriesKind kind) {
        Reject(Raw(kind, new ChartPoint(1, 4), new ChartPoint(2, -1)));
    }

    [Theory]
    [InlineData(ChartSeriesKind.Gantt)]
    [InlineData(ChartSeriesKind.Gauge)]
    public void TypedScalarAndScheduleFamiliesRejectNumericEncodings(ChartSeriesKind kind) {
        Assert.Throws<ArgumentException>(() => Raw(kind, new ChartPoint(0, 1)));
    }

    [Theory]
    [InlineData(ChartSeriesKind.Tree)]
    [InlineData(ChartSeriesKind.Sunburst)]
    [InlineData(ChartSeriesKind.Sankey)]
    [InlineData(ChartSeriesKind.Treemap)]
    public void TypedRelationshipFamiliesRejectRawPointsAtConstruction(ChartSeriesKind kind) {
        Assert.Throws<ArgumentException>(() => new ChartSeries(new ChartSeriesId("fixture-series"), "Raw relationship", kind, new[] { new ChartPoint(0, 1) }));
    }

    [Theory]
    [InlineData(ChartSeriesKind.Pie, "radial.no-data")]
    [InlineData(ChartSeriesKind.Donut, "radial.no-data")]
    [InlineData(ChartSeriesKind.Waterfall, "cartesian.no-data")]
    [InlineData(ChartSeriesKind.Bubble, "cartesian.no-data")]
    [InlineData(ChartSeriesKind.Radar, "polar.no-data")]
    [InlineData(ChartSeriesKind.ProgressRing, "radial.no-data")]
    [InlineData(ChartSeriesKind.LayeredRadial, "radial.no-data")]
    [InlineData(ChartSeriesKind.Tree, "hierarchy.no-data")]
    [InlineData(ChartSeriesKind.Treemap, "hierarchy.no-data")]
    [InlineData(ChartSeriesKind.Sunburst, "hierarchy.no-data")]
    [InlineData(ChartSeriesKind.Sankey, "sankey.no-data")]
    [InlineData(ChartSeriesKind.WordCloud, "specialty.no-data")]
    public void EmptyNativeFamiliesRetainTheirNoDataContract(ChartSeriesKind kind, string diagnostic) {
        var chart = Raw(kind);
        var prepared = chart.Prepare(new VisualRenderContext());
        Assert.Contains(prepared.Diagnostics, item => item.Code == diagnostic);
        Assert.Empty(chart.Series[0].Points);
        Assert.NotEmpty(prepared.ToSvg());
    }

    [Fact]
    public void ZeroWeightsRenderWithoutInventingPositiveObservations() {
        foreach (var kind in new[] { ChartSeriesKind.Pie, ChartSeriesKind.Donut, ChartSeriesKind.Pictorial, ChartSeriesKind.WordCloud, ChartSeriesKind.PolarArea }) {
            var chart = Raw(kind, new ChartPoint(1, 0), new ChartPoint(2, 0));
            var prepared = chart.Prepare(new VisualRenderContext());
            Assert.All(chart.Series[0].Points, point => Assert.Equal(0, point.Y));
            Assert.NotEmpty(prepared.ToSvg());
            Assert.NotEmpty(chart.ToPng());
        }
    }

    [Fact]
    public void GridSharedAxisPreparationAcceptsZeroWeightSpecializedSiblings() {
        var grid = new ChartGrid().Add(Raw(ChartSeriesKind.Pie, new ChartPoint(1, 0)))
            .Add(new Chart().Line("Trend", new[] { new ChartPoint(1, 2), new ChartPoint(2, 4) }));
        grid.ShareXAxis().ShareYAxis();
        Assert.NotEmpty(grid.ToSvg());
    }

    [Fact]
    public void ExplicitHostFrameControlsLegendIndependentlyOfConvenienceAutoPolicy() {
        var chart = new Chart().Bar("Only source", new[] { new ChartPoint(1, 2) });
        Assert.DoesNotContain(chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.Nodes, node => node.Role == "legend-entry");
        Assert.Contains(chart.Prepare(new VisualRenderContext(frame: new VisualFrame(showLegend: true))).Scene.Nodes, node => node.Role == "legend-entry");
        Assert.DoesNotContain(chart.Prepare(new VisualRenderContext(frame: new VisualFrame(showLegend: false))).Scene.Nodes, node => node.Role == "legend-entry");
    }

    private static Chart Raw(ChartSeriesKind kind, params ChartPoint[] points) {
        var chart = new Chart();
        chart.Series(new ChartSeries(new ChartSeriesId("fixture-series"), "Source", kind, points));
        return chart;
    }

    private static void Reject(Chart chart) {
        Assert.Throws<InvalidOperationException>(() => chart.Prepare(new VisualRenderContext()));
        Assert.Throws<InvalidOperationException>(() => chart.ToSvg());
        Assert.Throws<InvalidOperationException>(() => chart.ToPng());
    }
}
