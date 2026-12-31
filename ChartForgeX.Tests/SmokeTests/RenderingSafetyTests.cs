using System;
using System.Linq;
using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void DefaultStaticRenderersStayDeterministic() {
        var chart = new Chart()
            .Title("Deterministic chart")
            .Size(360, 220)
            .Line("Values", Points(10, 20, 15));
        var block = new MetricCard()
            .Metric("Coverage", "98.2%")
            .Size(280, 150);
        var grid = new VisualGrid()
            .Title("Deterministic grid")
            .Add(chart)
            .Add(block);

        Assert(chart.ToHtmlFragment() == chart.ToHtmlFragment(), "HTML chart fragments should not depend on process-global counters.");
        Assert(block.ToSvg() == block.ToSvg(), "Visual block SVG should not depend on process-global counters.");
        Assert(block.ToHtmlFragment() == block.ToHtmlFragment(), "Visual block HTML should not depend on process-global counters.");
        Assert(grid.ToSvg() == grid.ToSvg(), "Visual grid SVG should not depend on process-global counters.");
        Assert(grid.ToHtmlFragment() == grid.ToHtmlFragment(), "Visual grid HTML should not depend on process-global counters.");

        AssertNoDuplicateIds(block.ToHtmlFragment("block-a") + block.ToHtmlFragment("block-b"), "Explicitly scoped visual block fragments");
        AssertNoDuplicateIds(grid.ToHtmlFragment("grid-a") + grid.ToHtmlFragment("grid-b"), "Explicitly scoped visual grid fragments");

        var lightBlock = new MetricCard()
            .Metric("Visual identity", "98.2%")
            .Size(280, 150)
            .Theme(VisualTheme.Graphite());
        var darkBlock = new MetricCard()
            .Metric("Visual identity", "98.2%")
            .Size(280, 150)
            .Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Dark);
        var contentVariant = new MetricCard()
            .Metric("Visual identity", "76.4%")
            .Size(280, 150)
            .Theme(VisualTheme.Graphite());
        AssertNoDuplicateIds(lightBlock.ToHtmlFragment() + darkBlock.ToHtmlFragment() + contentVariant.ToHtmlFragment(), "Unscoped visual blocks with distinct visual identities");
        var deterministicBlockSvg = lightBlock.ToSvg();
        Assert(deterministicBlockSvg == lightBlock.ToSvg(), "Content-derived visual block IDs should remain deterministic.");
        Assert(!deterministicBlockSvg.Contains("cfx-visual-seed-", StringComparison.Ordinal), "Provisional visual block IDs should not leak into rendered SVG.");

        var chartGridA = new ChartGrid().Title("Same grid").Add(new Chart().Line("Values", Points(1, 2, 3)));
        var chartGridB = new ChartGrid().Title("Same grid").Add(new Chart().Line("Values", Points(3, 2, 1)));
        var visualGridA = new VisualGrid().Title("Same visual grid").Add(new MetricCard().Metric("Coverage", "98%")).Add(new Chart().Line("Values", Points(1, 2, 3)));
        var visualGridB = new VisualGrid().Title("Same visual grid").Add(new MetricCard().Metric("Coverage", "76%"));
        var canvasA = new VisualCanvas(320, 180).Title("Same canvas").BackgroundTop(ChartColor.FromHex("#071A35")).BackgroundBottom(ChartColor.FromHex("#071A35"));
        var canvasB = new VisualCanvas(320, 180).Title("Same canvas").BackgroundTop(ChartColor.FromHex("#34120A")).BackgroundBottom(ChartColor.FromHex("#34120A"));
        AssertNoDuplicateIds(chartGridA.ToSvg() + chartGridB.ToSvg(), "Unscoped chart grids with distinct content");
        AssertNoDuplicateIds(visualGridA.ToSvg() + visualGridB.ToSvg(), "Unscoped visual grids with distinct content");
        AssertNoDuplicateIds(canvasA.ToSvg() + canvasB.ToSvg(), "Unscoped visual canvases with distinct themes");
        Assert(chartGridA.ToSvg() == chartGridA.ToSvg() && visualGridA.ToSvg() == visualGridA.ToSvg() && canvasA.ToSvg() == canvasA.ToSvg(), "Content-derived composite SVG IDs should remain deterministic.");
        Assert(!chartGridA.ToSvg().Contains("-seed-", StringComparison.Ordinal) && !visualGridA.ToSvg().Contains("-seed-", StringComparison.Ordinal) && !canvasA.ToSvg().Contains("-seed-", StringComparison.Ordinal), "Provisional composite SVG IDs should not leak into rendered output.");
    }

    private static void RasterRenderingRejectsUnsafeAllocationsEarly() {
        var oversized = new Chart()
            .Size(int.MaxValue, 1)
            .Line("Values", Points(1, 2));

        AssertThrows<ArgumentOutOfRangeException>(
            () => oversized.ToPng(),
            "Raster rendering should reject dimensions that exceed the deterministic canvas allocation budget before array arithmetic overflows.");
    }

    private static void ExtremeFiniteAxisBoundsRenderWithoutInvalidNumbers() {
        var extreme = new Chart()
            .Size(420, 260)
            .YAxis(y => y.Bounds(-double.MaxValue, double.MaxValue))
            .Line("Values", new[] {
                new ChartPoint(1, -double.MaxValue),
                new ChartPoint(2, 0),
                new ChartPoint(3, double.MaxValue)
            })
            .ToSvg();
        var extremeMarkup = NumericMarkup(extreme);
        Assert(!extremeMarkup.Contains("NaN", StringComparison.Ordinal) && !extremeMarkup.Contains("Infinity", StringComparison.Ordinal), "Extreme finite bounds should not produce invalid SVG numeric values.");

        var subnormal = new Chart()
            .Size(420, 260)
            .YAxis(y => y.Bounds(0, double.Epsilon))
            .Line("Values", new[] { new ChartPoint(1, 0), new ChartPoint(2, double.Epsilon) })
            .ToSvg();
        var subnormalMarkup = NumericMarkup(subnormal);
        Assert(!subnormalMarkup.Contains("NaN", StringComparison.Ordinal) && !subnormalMarkup.Contains("Infinity", StringComparison.Ordinal), "Subnormal finite bounds should fall back to stable endpoint ticks.");
    }

    private static void CappedTickGenerationPreservesTheRequestedRange() {
        var ticks = ChartTicks.Generate(0, 20_000, 20_000);
        Assert(ticks.Count <= 10_000, "Generated ticks should stay within the deterministic safety cap.");
        Assert(ticks[0] <= 0 && ticks[ticks.Count - 1] >= 20_000, "Capped tick generation should preserve both ends of the requested axis range.");
        Assert(ticks.Zip(ticks.Skip(1), (left, right) => right > left).All(increasing => increasing), "Capped ticks should remain strictly increasing after preserving the upper endpoint.");

        var inside = ChartTicks.GenerateInside(0, 20_000, int.MaxValue);
        Assert(inside.Count <= 10_000, "Inside ticks should stay within the deterministic safety cap for extreme requested counts.");
        Assert(inside[0] == 0 && inside[inside.Count - 1] == 20_000, "Inside ticks should retain the requested upper endpoint when their safety cap is reached.");

        var extremeMinimum = double.MaxValue - 1e294;
        var extremeTicks = ChartTicks.Generate(extremeMinimum, double.MaxValue, 6);
        Assert(extremeTicks.All(value => !double.IsNaN(value) && !double.IsInfinity(value)), "Extreme finite tick ranges should remain finite after magnitude normalization.");
        Assert(extremeTicks[0] <= extremeMinimum && extremeTicks[extremeTicks.Count - 1] == double.MaxValue, "Extreme finite tick ranges should preserve the exact upper data endpoint.");
        Assert(extremeTicks.Zip(extremeTicks.Skip(1), (left, right) => right > left).All(increasing => increasing), "Extreme finite ticks should remain strictly increasing after normalization.");

        var largeIntegerTicks = ChartTicks.GenerateInside(1e16, 1e16 + 4, 6);
        Assert(largeIntegerTicks.Count <= 3, "Large-magnitude integer ticks should not fill the safety cap when adding one no longer advances a double.");
        Assert(largeIntegerTicks[0] == 1e16 && largeIntegerTicks[largeIntegerTicks.Count - 1] == 1e16 + 4, "Large-magnitude integer ticks should preserve the exact representable endpoints.");
        Assert(largeIntegerTicks.Zip(largeIntegerTicks.Skip(1), (left, right) => right > left).All(increasing => increasing), "Large-magnitude integer ticks should remain distinct and strictly increasing.");
    }
}
