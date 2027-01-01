using System;
using System.IO;
using System.Linq;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Provides the optional browser renderer for category and time-series data.
/// Hosts load this script on demand and call <c>ChartForgeXRenderer.create</c>.
/// </summary>
public static class HtmlDataChartAssets {
    // The renderer is one script kept in ordered parts that share its closure.
    private static readonly string[] ScriptResourceNames = {
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.00-core.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-forced.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-heatmap.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-live.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-points.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-range.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-scatter.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.01-timeline.js",
        "ChartForgeX.Interactivity.Html.Assets.cfx-renderer.02-create.js"
    };
    private static readonly Lazy<string> ScriptResource = new(() => {
        var source = string.Concat(ScriptResourceNames.Select(name => {
            using var stream = typeof(HtmlDataChartAssets).Assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException("The browser data renderer resource is missing: " + name + ".");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }));
        // Browser projections consume the same surface policy as native chart layout.
        // Ship ScriptFile, which contains this resolved policy, rather than the resource template.
        var theme = VisualTheme.Graphite();
        var options = new ChartForgeX.Core.ChartOptions(); var gauge = new ChartForgeX.Core.ChartGaugeOptions();
        var palette = string.Join(",", theme.Resolve(ThemeMode.Light).Palette.Select(color =>
            "\"#" + color.R.ToString("x2") + color.G.ToString("x2") + color.B.ToString("x2") + "\""));
        var policy = FormattableString.Invariant($$"""
            {"bandFill":{{ChartMarkSurface.BandFill}},"gap":{{ChartMarkSurface.SurfaceGap}},"separator":{{ChartMarkSurface.StackSeparator}},"minimumSegment":{{ChartMarkSurface.MinimumSegmentExtent}},"columnMaximum":{{theme.MaximumBarWidth}},"barMaximum":{{ChartMarkSurface.MaximumThickness(theme.MaximumBarWidth, true)}},"palette":[{{palette}}],"lineWidth":{{theme.SeriesStrokeWidth}},"markerRadius":{{theme.MarkerRadius}},"markerRing":{{ChartMarkSurface.MarkerRing}},"crowdedMinimum":{{ChartMarkSurface.CrowdedMarkerMinimum}},"crowdedPerCell":{{ChartMarkSurface.CrowdedMarkersPerCell}},"areaOpacity":{{theme.AreaOpacity}},"donutInner":{{options.Pie.InnerRadiusRatio}},"gaugeStart":{{gauge.StartAngleDegrees}},"gaugeSweep":{{gauge.SweepAngleDegrees}}}
            """);
        // Comments that fill a line explain the parts to their maintainers; pages don't download them.
        source = string.Join("\n", source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return source.Replace("__CFX_NATIVE_SURFACE__", policy);
    });
    private static readonly Lazy<HtmlAssetFile> ScriptAsset = new(() => new HtmlAssetFile("cfx-renderer", "js", Script));

    /// <summary>
    /// Gets the standalone script for line, area, scatter, bar, column, stacked, win/loss, bullet, donut, gauge, state-timeline and
    /// categorical heatmap charts. The renderer accepts data descriptors and supports updates, selection and explicit disposal.
    /// It also draws the charts <c>HtmlChartRenderer.TryRenderData</c> writes as their data, through the data reader
    /// (<see cref="HtmlChartDataAssets.ReaderScript"/>, loaded before it), when the page loads and whenever one is added.
    /// </summary>
    public static string Script => ScriptResource.Value;

    /// <summary>Gets the renderer as a content-addressed shared JavaScript asset.</summary>
    public static HtmlAssetFile ScriptFile => ScriptAsset.Value;
}
