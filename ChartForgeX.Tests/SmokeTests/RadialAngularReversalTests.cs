using System;
using ChartForgeX.Core;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void RadialAngularReversalExportsSupportedFamilies() {
        var points = new[] { new ChartPoint(1, 60), new ChartPoint(2, 80), new ChartPoint(3, 40) };
        var charts = new[] {
            (new Chart().Radar("Observed", points).RadarLine("Target", points), "radar-outline"),
            (new Chart().Polar("Observed", new[] { new ChartPoint(0, 60), new ChartPoint(.7, 80), new ChartPoint(2.8, 40) }), "polar-line"),
            (new Chart().PolarArea("Observed", points), "polar-area-segment"),
            (new Chart().RadialColumn("Observed", points).RadarLine("Target", points), "radial-column")
        };
        foreach (var (chart, role) in charts) {
            chart.XAxis(axis => axis.Reversed());
            Assert(chart.ToSvg().Contains("data-cfx-role=\"" + role + "\"", StringComparison.Ordinal), "Angular reversal should render its native family geometry.");
            Assert(chart.ToPng().Length > 64, "Angular reversal should export native PNG through the same prepared projection.");
        }
    }
}
