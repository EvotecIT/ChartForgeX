using System.Diagnostics;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;
using Xunit.Abstractions;

namespace ChartForgeX.Tests;

/// <summary>
/// Catches superlinear static export. Four times the points may cost at most about twice the linear expectation,
/// so machine speed and ordinary noise cancel out while a quadratic step (about 16x) fails. Allocation is checked in every run;
/// time only under Category=Performance.
/// </summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class StaticExportScalingTests {
    // Both sizes are dense, so a static SVG condenses both; the prepared SVG still describes every point.
    private const int SmallPoints = 5_000;
    private const int Scale = 4;
    private const double TimeRatioLimit = 8;
    private const double AllocationRatioLimit = 6;
    private readonly ITestOutputHelper _output;

    public StaticExportScalingTests(ITestOutputHelper output) => _output = output;

    // Allocation growth is deterministic, so it runs with the ordinary suite.
    [Theory]
    [InlineData("svg")]
    [InlineData("prepared-svg")]
    [InlineData("png")]
    public void RawLineExportAllocationGrowsLinearlyWithPointCount(string format) {
        var (small, large) = MeasurePair(format);
        var allocationRatio = (double)large.Allocated / small.Allocated;
        Assert.True(allocationRatio <= AllocationRatioLimit, $"{format}: {Scale}x points allocated {allocationRatio:F2}x (limit {AllocationRatioLimit}x).");
    }

    // Wall-clock ratios depend on host load, so the time check is Category=Performance and stays out of CI.
    [Theory]
    [Trait("Category", "Performance")]
    [InlineData("svg")]
    [InlineData("prepared-svg")]
    [InlineData("png")]
    public void RawLineExportCostGrowsLinearlyWithPointCount(string format) {
        var (small, large) = MeasurePair(format);
        var timeRatio = large.Milliseconds / Math.Max(small.Milliseconds, 1);
        Assert.True(timeRatio <= TimeRatioLimit, $"{format}: {Scale}x points took {timeRatio:F2}x as long (limit {TimeRatioLimit}x).");
    }

    // Ranking each slice against every label of every other slice made this take minutes.
    [Fact]
    [Trait("Category", "Performance")]
    public void LabelledPieCostDoesNotMultiplySlicesByLabels() {
        var large = Measure(LabelledPie(2_000), chart => chart.ToSvg().Length);
        Assert.True(large.Milliseconds <= 1_000, $"2,000 labelled slices took {large.Milliseconds:F0} ms.");
    }

    // Looking every category up among all the labels took over a minute for 100,000 named hosts.
    [Fact]
    [Trait("Category", "Performance")]
    public void NamedHorizontalBarCostGrowsLinearlyWithCategoryCount() {
        var small = Measure(Bars(SmallPoints, horizontal: true, named: true), chart => chart.ToSvg().Length);
        var large = Measure(Bars(SmallPoints * Scale, horizontal: true, named: true), chart => chart.ToSvg().Length);
        var timeRatio = large.Milliseconds / Math.Max(small.Milliseconds, 1);
        Assert.True(timeRatio <= TimeRatioLimit, $"{Scale}x categories took {timeRatio:F2}x as long (limit {TimeRatioLimit}x).");
    }

    [Fact]
    public void MeasuringEveryCategoryKeepsHorizontalBarAllocationNearVerticalBars() {
        var vertical = Measure(Bars(SmallPoints, horizontal: false), chart => chart.ToSvg().Length);
        var horizontal = Measure(Bars(SmallPoints, horizontal: true), chart => chart.ToSvg().Length);
        var ratio = (double)horizontal.Allocated / vertical.Allocated;
        Assert.True(ratio <= 4, $"Horizontal bars allocated {ratio:F2}x as much as vertical bars (limit 4x).");
    }

    private static Chart Bars(int count, bool horizontal, bool named = false) {
        var points = Enumerable.Range(0, count).Select(index => new ChartPoint(index, 50 + Math.Sin(index * .013) * 40)).ToArray();
        var chart = new Chart().Size(800, 440);
        if (named) chart.XAxis(axis => axis.Labels.AddRange(points.Select(point => new ChartAxisLabel(point.X, "Host " + point.X))));
        return horizontal ? chart.HorizontalBar("Load", points) : chart.Bar("Load", points);
    }

    private static Chart LabelledPie(int slices) => new Chart().Size(600, 400).XAxis(axis => axis.Labels.AddRange(Enumerable.Range(1, slices).Select(index => new ChartAxisLabel(index, "Item " + index))))
        .Pie("Share", Enumerable.Range(1, slices).Select(index => new ChartPoint(index, 1 + index * 7919 % 1009)));

    private ((double Milliseconds, long Allocated) Small, (double Milliseconds, long Allocated) Large) MeasurePair(string format) {
        Func<Chart, int> export = format switch {
            "svg" => chart => chart.ToSvg().Length,
            "prepared-svg" => chart => chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg().Length,
            _ => chart => chart.ToPng().Length
        };
        var small = Measure(Line(SmallPoints), export);
        var large = Measure(Line(SmallPoints * Scale), export);
        _output.WriteLine($"{format}: {SmallPoints} points {small.Milliseconds:F1} ms / {small.Allocated} bytes; "
            + $"{SmallPoints * Scale} points {large.Milliseconds:F1} ms / {large.Allocated} bytes; "
            + $"ratios {large.Milliseconds / Math.Max(small.Milliseconds, 1):F2}x time, {(double)large.Allocated / small.Allocated:F2}x allocation.");
        return (small, large);
    }

    private static Chart Line(int points) => new Chart().Size(1200, 600).Title("Export scaling").Legend(false)
        .Line("Signal", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Sin(index * .013) * 40 + index % 17)));

    // The best of three runs removes scheduling noise; allocation on this thread is deterministic for one model.
    private static (double Milliseconds, long Allocated) Measure(Chart chart, Func<Chart, int> export) {
        Assert.True(export(chart) > 0);
        var best = double.MaxValue;
        long allocated = 0;
        for (var run = 0; run < 3; run++) {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            export(chart);
            watch.Stop();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
        }
        return (best, allocated);
    }
}
