using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    // A browser font may run this much wider than the measured one before its text reaches the clip.
    private const double FittedTextSlack = 1.25;

    private static readonly HashSet<string> FittedTextRoles = new(System.StringComparer.Ordinal) {
        "schedule-row-label", "lane-summary", "schedule-x-axis-title", "heatmap-row-label"
    };

    private static ChartRect? FittedTextClip(VisualScene scene, int index, VisualSvgOptions? options) =>
        options?.FittedRowText == true && index > 0 && scene.Nodes[index].Role is { } role && FittedTextRoles.Contains(role)
            ? (scene.Nodes[index - 1] as VisualSceneGroup)?.Clip : null;

    private static void WriteFittedTextLength(SvgMarkupWriter writer, double left, double width, ChartRect? clip) {
        if (!clip.HasValue || width <= 0 || left + width * FittedTextSlack <= clip.Value.Right) return;
        writer.Attribute("textLength", width).Attribute("lengthAdjust", "spacingAndGlyphs");
    }
}
