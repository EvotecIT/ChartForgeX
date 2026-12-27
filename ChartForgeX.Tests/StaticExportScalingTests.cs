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

    private ((double Milliseconds, long Allocated) Small, (double Milliseconds, long Allocated) Large) MeasurePair(string format) {
        Func<Chart, int> export = format switch {
            "svg" => chart => chart.ToSvg().Length,
            "prepared-svg" => chart => chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg().Length,
            _ => chart => chart.ToPng().Length
        };
        var small = Measure(SmallPoints, export);
        var large = Measure(SmallPoints * Scale, export);
        _output.WriteLine($"{format}: {SmallPoints} points {small.Milliseconds:F1} ms / {small.Allocated} bytes; "
            + $"{SmallPoints * Scale} points {large.Milliseconds:F1} ms / {large.Allocated} bytes; "
            + $"ratios {large.Milliseconds / Math.Max(small.Milliseconds, 1):F2}x time, {(double)large.Allocated / small.Allocated:F2}x allocation.");
        return (small, large);
    }

    // The best of three runs removes scheduling noise; allocation on this thread is deterministic for one model.
    private static (double Milliseconds, long Allocated) Measure(int points, Func<Chart, int> export) {
        var chart = Chart.Create().Size(1200, 600).Title("Export scaling").Legend(false)
            .AddLine("Signal", Enumerable.Range(0, points).Select(index => new ChartPoint(index, Math.Sin(index * .013) * 40 + index % 17)));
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
