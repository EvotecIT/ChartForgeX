using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;

namespace ChartForgeX.Tests;

/// <summary>
/// Saved report charts for the dense-series scale matrix: raw and adaptive (decimated) line and scatter series at
/// 1,000, 10,000 and 50,000 source points, drawn 1,200 × 600 with the default report-review features plus zoom and pan.
/// </summary>
internal static class DenseSeriesScaleFixtures {
    internal const int Width = 1200;
    internal const int Height = 600;

    internal static readonly int[] Sizes = { 1_000, 10_000, 50_000 };

    internal enum Family { Line, Scatter }

    internal enum Path { Raw, Decimated }

    /// <summary>A deterministic signal with a slow wave, a sawtooth and one sharp spike and dip that decimation must keep.</summary>
    internal static ChartPoint[] Signal(int count) {
        var points = new ChartPoint[count];
        for (var index = 0; index < count; index++) {
            var value = Math.Sin(index * .013) * 40 + index % 17;
            if (index == count * 3 / 7) value += 160;
            if (index == count * 5 / 7) value -= 160;
            points[index] = new ChartPoint(index, value);
        }
        return points;
    }

    internal static Chart Create(Family family, Path path, int count) {
        var chart = Chart.Create().Size(Width, Height).Legend(false);
        var points = Signal(count);
        return (family, path) switch {
            (Family.Line, Path.Raw) => chart.AddLine("Signal", points),
            (Family.Line, Path.Decimated) => chart.AddAdaptiveLine("Signal", points, Width),
            (Family.Scatter, Path.Raw) => chart.AddScatter("Signal", points),
            _ => chart.AddAdaptiveScatter("Signal", points, Width)
        };
    }

    internal static string Page(Family family, Path path, int count) => Create(family, path, count)
        .ToInteractiveHtmlPage(options => options.Interaction.Features =
            ChartInteractionFeatures.ReportReview | ChartInteractionFeatures.Zoom | ChartInteractionFeatures.Pan);
}
