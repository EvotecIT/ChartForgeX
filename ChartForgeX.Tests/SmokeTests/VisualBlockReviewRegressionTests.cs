using System;
using System.Globalization;
using ChartForgeX.Themes;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void VisualBlockReviewRegressionsStayCovered() {
        var zeroFunnel = new SegmentedMetricBlock(SegmentedMetricStyle.FunnelColumns)
            .Title("Zero Funnel")
            .Theme(VisualTheme.Graphite())
            .Size(360, 180)
            .Item("Reached", 0, segments: 4)
            .Item("Converted", 0, segments: 3);
        var zeroFunnelSvg = zeroFunnel.ToSvg("visual-block-segmented-zero-funnel");
        Assert(zeroFunnelSvg.Contains("data-cfx-role=\"segmented-metric-funnel-stage\"", StringComparison.Ordinal), "SegmentedMetricBlock funnel columns should render zero-total stage layouts from explicit segment counts.");
        Assert(CountOccurrences(zeroFunnelSvg, "data-cfx-role=\"segmented-metric-funnel-bar\"") == 7, "SegmentedMetricBlock zero-total funnel columns should preserve caller supplied segment counts.");
        Assert(zeroFunnel.ToPng().Length > 64, "SegmentedMetricBlock zero-total funnel columns should render PNG output.");

        var zeroSliceCapsule = new SegmentedMetricBlock(SegmentedMetricStyle.CapsuleLoop).Theme(VisualTheme.Graphite()).Size(420, 220).Item("Used", 10).Item("Empty", 0);
        var zeroSliceCapsuleSvg = zeroSliceCapsule.ToSvg("visual-block-segmented-zero-slice-capsule");
        Assert(!zeroSliceCapsuleSvg.Contains("data-cfx-label=\"Empty\"", StringComparison.Ordinal), "SegmentedMetricBlock capsule loops should not render visible segments for zero-share items.");
        Assert(zeroSliceCapsule.ToPng().Length > 64, "SegmentedMetricBlock capsule loops with zero-share items should still render PNG output.");

        var compactCompositionLegend = new SegmentedMetricBlock(SegmentedMetricStyle.CompositionStrip)
            .Theme(VisualTheme.Graphite())
            .Size(360, 190)
            .Metric("Tiny", 12)
            .Item("One", 1)
            .Item("Two", 1)
            .Item("Three", 1)
            .Item("Four", 1)
            .Item("Five", 1)
            .Item("Six", 1)
            .Item("Seven", 1)
            .Item("Eight", 1)
            .Item("Nine", 1)
            .Item("Ten", 1)
            .Item("Eleven", 1)
            .Item("Twelve", 1);
        var compactCompositionSvg = compactCompositionLegend.ToSvg("visual-block-composition-compact-legend");
        var compactLegendRows = CountOccurrences(compactCompositionSvg, "data-cfx-role=\"segmented-metric-legend-swatch\"");
        var compactLegendY = GetAttribute(compactCompositionSvg, "data-cfx-role=\"segmented-metric-composition\"", "data-cfx-legend-y");
        var compactLegendRowHeight = GetAttribute(compactCompositionSvg, "data-cfx-role=\"segmented-metric-composition\"", "data-cfx-row-height");
        var compactLegendBottom = GetAttribute(compactCompositionSvg, "data-cfx-role=\"segmented-metric-composition\"", "data-cfx-legend-bottom");
        Assert(compactLegendRows < 12, "SegmentedMetricBlock compact composition legends should clip overflowing rows inside the card.");
        Assert(compactLegendY + compactLegendRows * compactLegendRowHeight <= compactLegendBottom + 1.1, "SegmentedMetricBlock compact composition legends should reserve the full row height before drawing.");
        Assert(compactCompositionLegend.ToPng().Length > 64, "SegmentedMetricBlock compact composition legends should render PNG output.");

        var compactProgressRows = new SegmentedMetricBlock(SegmentedMetricStyle.ProgressRows)
            .Title("Compact Progress")
            .Subtitle("Compact card")
            .Theme(VisualTheme.Graphite())
            .Size(420, 250)
            .Item("One", 8, item => item.Segments = 12)
            .Item("Two", 7, item => item.Segments = 12)
            .Item("Three", 6, item => item.Segments = 12)
            .Item("Four", 5, item => item.Segments = 12)
            .Item("Five", 4, item => item.Segments = 12)
            .Item("Six", 3, item => item.Segments = 12);
        var compactProgressSvg = compactProgressRows.ToSvg("visual-block-compact-progress-rows");
        var renderedProgressRows = CountOccurrences(compactProgressSvg, "data-cfx-role=\"segmented-metric-progress-strip\"");
        var progressBottom = GetAttribute(compactProgressSvg, "data-cfx-role=\"segmented-metric-progress-rows\"", "data-cfx-bottom");
        var progressStripYs = ExtractAttributeValues(compactProgressSvg, "data-cfx-strip-y=\"");
        var progressStripHeights = ExtractAttributeValues(compactProgressSvg, "data-cfx-strip-height=\"");
        var lastStripY = double.Parse(progressStripYs[progressStripYs.Length - 1], CultureInfo.InvariantCulture);
        var lastStripHeight = double.Parse(progressStripHeights[progressStripHeights.Length - 1], CultureInfo.InvariantCulture);
        Assert(renderedProgressRows > 0 && renderedProgressRows < 6, "SegmentedMetricBlock compact progress rows should clip overflowing rows inside the card.");
        Assert(lastStripY + lastStripHeight <= progressBottom + 1.1, "SegmentedMetricBlock compact progress rows should reserve the full strip height before drawing.");
        Assert(compactProgressRows.ToPng().Length > 64, "SegmentedMetricBlock compact progress rows should render PNG output.");

        var compactCapsuleLoop = new SegmentedMetricBlock(SegmentedMetricStyle.CapsuleLoop)
            .Title("Compact Capsule")
            .Subtitle("Compact card")
            .Theme(VisualTheme.Graphite())
            .Size(360, 170)
            .Item("First", 10)
            .Item("Second", 8)
            .Item("Third", 6);
        var compactCapsuleSvg = compactCapsuleLoop.ToSvg("visual-block-compact-capsule-loop");
        var capsuleBottom = GetAttribute(compactCapsuleSvg, "data-cfx-role=\"segmented-metric-capsule-loop\"", "data-cfx-bottom");
        var capsuleY = GetAttribute(compactCapsuleSvg, "data-cfx-role=\"segmented-metric-capsule-loop\"", "data-cfx-loop-y");
        var capsuleHeight = GetAttribute(compactCapsuleSvg, "data-cfx-role=\"segmented-metric-capsule-loop\"", "data-cfx-loop-height");
        Assert(capsuleY + capsuleHeight <= capsuleBottom + 1.1, "SegmentedMetricBlock compact capsule loops should clamp loop geometry inside the card.");
        Assert(compactCapsuleLoop.ToPng().Length > 64, "SegmentedMetricBlock compact capsule loops should render PNG output.");
    }
}
