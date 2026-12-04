using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>
/// The state categories a chart's state marks use. Registered categories win; a chart with none registered colours the
/// well-known keys its data uses (operational states, severities and outcomes) from the theme's status colours, so
/// <c>up</c>, <c>down</c> or <c>critical</c> are coloured and listed without the author repeating the vocabulary.
/// </summary>
internal static class ChartStateCategories {
    // alsoKey: a key the data may not use yet, such as the category an editor gives new items.
    public static IReadOnlyList<ChartStateCategory> Effective(Chart chart, VisualThemeColors colors, string? alsoKey = null) {
        var registered = chart.Options.StateTimeline.Categories;
        if (registered.Count > 0) return registered;
        var used = new HashSet<string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(alsoKey)) used.Add(alsoKey!);
        foreach (var series in chart.Series) {
            switch (series.Kind) {
                case ChartSeriesKind.StateTimeline:
                    foreach (var segment in series.StateTimelineSegments) used.Add(segment.State);
                    break;
                case ChartSeriesKind.GanttLane:
                    foreach (var item in series.GanttLaneItems) used.Add(item.Category);
                    break;
                default:
                    if (series.IsCategoricalHeatmapRow) foreach (var cell in series.HeatmapCells) if (cell.HasValue) used.Add(cell.Value.State);
                    break;
            }
        }
        if (used.Count == 0) return registered;
        var status = colors.Status;
        return status.OperationalStateCategories().Concat(status.SeverityCategories()).Concat(status.OutcomeCategories())
            .Where(category => used.Contains(category.Key)).ToArray();
    }
}
