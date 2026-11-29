using System;
using System.Collections.Generic;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    // A browser font may run this much wider than the measured one before its text reaches the clip.
    private const double FittedTextSlack = 1.25;

    private static readonly HashSet<string> FittedTextRoles = new(StringComparer.Ordinal) {
        "schedule-row-label", "lane-summary", "schedule-x-axis-title", "heatmap-row-label"
    };

    /// <summary>Where a row or legend label must end, or null when nothing limits it.</summary>
    private static double? FittedTextRight(VisualScene scene, int index, VisualSvgOptions? options, bool fittedLegend) {
        if (options?.FittedRowText != true || index == 0 || scene.Nodes[index].Role is not { } role) return null;
        if (FittedTextRoles.Contains(role)) return (scene.Nodes[index - 1] as VisualSceneGroup)?.Clip?.Right;
        return fittedLegend && role == "legend-label" ? double.NegativeInfinity : null;
    }

    // When one name could reach the next, every name keeps its prepared width, so the names of a legend look alike.
    private static bool HasTightLegend(VisualScene scene) {
        for (var i = 0; i < scene.Nodes.Count; i++) {
            if (scene.Nodes[i] is not VisualSceneText { Role: "legend-label" } label || label.Text.Lines.Count == 0) continue;
            var line = label.Text.Lines[0];
            if (line.Width > 0 && ReachesPast(label.LineLeft(line), line.Width, LegendLabelRight(scene, i))) return true;
        }
        return false;
    }

    private static bool ReachesPast(double left, double width, double? right) => right.HasValue && left + width * FittedTextSlack > right.Value;

    // A legend name ends before the value beside it or the next entry of its row; the last one ends with the legend.
    private static double? LegendLabelRight(VisualScene scene, int index) {
        double? numberLeft = null;
        for (var i = index + 1; i < scene.Nodes.Count && scene.Nodes[i] is VisualSceneText { Role: "legend-percentage" or "legend-value" } value; i++)
            foreach (var line in value.Text.Lines) {
                var left = value.LineLeft(line);
                numberLeft = Math.Min(numberLeft ?? left, left);
            }
        if (numberLeft.HasValue) return numberLeft;
        var closed = 0; VisualSceneGroup? entry = null;
        for (var i = index - 1; i >= 0; i--) {
            if (scene.Nodes[i] is VisualSceneEndGroup) closed++;
            else if (scene.Nodes[i] is VisualSceneGroup group) {
                if (closed > 0) closed--;
                else if (entry == null) entry = group;
                else if (group.Clip.HasValue) return LegendEntryRight(scene, entry.Id, group.Clip.Value.Right);
            }
        }
        return null;
    }

    private static double? LegendEntryRight(VisualScene scene, string? id, double legendRight) {
        VisualSemanticRegion? own = null;
        foreach (var region in scene.Regions) if (region.Role == "legend" && region.Id == id) own = region;
        if (own == null) return null;
        var right = legendRight;
        foreach (var region in scene.Regions)
            if (region.Role == "legend" && region.Bounds.Y == own.Bounds.Y && region.Bounds.X > own.Bounds.X) right = Math.Min(right, region.Bounds.X - VisualFrameLayout.LegendLabelGap);
        return right;
    }

    private static void WriteFittedTextLength(SvgMarkupWriter writer, double left, double width, double? right) {
        if (width <= 0 || !ReachesPast(left, width, right)) return;
        writer.Attribute("textLength", width).Attribute("lengthAdjust", "spacingAndGlyphs");
    }
}
