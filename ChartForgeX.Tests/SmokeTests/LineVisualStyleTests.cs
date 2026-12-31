using ChartForgeX.Themes;
using System;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void LineVisualStyleDefaultsStayCrispAndGlowIsOptIn() {
        var glowWidth = "stroke-width=\"" + (VisualTheme.Graphite().SeriesStrokeWidth + ChartLineVisualStyle.Luminous().AmbientHaloStrokeExtra).ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"";
        var premiumSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(420, 260)
            .Line("Values", Points(10, 30, 20), ChartColor.FromRgb(37, 99, 235))
            .ToSvg();
        Assert(!premiumSvg.Contains(glowWidth, StringComparison.Ordinal), "Default premium line styling should stay crisp instead of adding glow-heavy halo widths.");

        var plainSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(420, 260)
            .Lines(l => l.PlainStyle())
            .Line("Values", Points(10, 30, 20), ChartColor.FromRgb(37, 99, 235))
            .ToSvg();
        Assert(!plainSvg.Contains("line-ambient-halo", StringComparison.Ordinal) && !plainSvg.Contains("line-halo", StringComparison.Ordinal) && !plainSvg.Contains("line-highlight", StringComparison.Ordinal), "Plain line style should render crisp single-stroke series lines.");

        var luminousSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(420, 260)
            .Lines(l => l.LuminousStyle())
            .Line("Values", Points(10, 30, 20), ChartColor.FromRgb(37, 99, 235))
            .ToSvg();
        Assert(luminousSvg.Contains(glowWidth, StringComparison.Ordinal), "Luminous line style should keep glow-heavy line polish as an explicit opt-in.");
    }
}
