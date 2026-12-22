using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ChartForgeX.Core;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlScheduleEditState {
    /// <summary>Gets the version of the schedule the edited page was rendered from, or null when the JSON has none.</summary>
    public string? Version { get; }

    /// <summary>
    /// Checks whether the edited rows still hold the items the page was rendered from. <see cref="ApplyTo"/> refuses a chart that
    /// doesn't match, because the state names items by their original position and lists every editable row.
    /// </summary>
    /// <param name="chart">The chart to check.</param>
    /// <returns>True when the items are unchanged, or when the state has no <see cref="Version"/> to compare.</returns>
    public bool Matches(Chart chart) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (Version == null) return true;
        var ids = new HashSet<string>(Lanes.Select(lane => lane.Id), StringComparer.Ordinal);
        return Version == ScheduleVersion(EditableSeries(chart).Where(series => ids.Contains(series.InteractionIdentityKey)));
    }

    private static IEnumerable<ChartSeries> EditableSeries(Chart chart) =>
        chart.Series.Where(series => series.Kind is ChartSeriesKind.GanttLane or ChartSeriesKind.StateTimeline or ChartSeriesKind.Gantt);

    // Covers what a state matches or replaces: each row's items and their explicit IDs, in order. Names, colours, progress and row order come from the
    // chart the state is applied to, so changing those keeps the version.
    internal static string ScheduleVersion(IEnumerable<ChartSeries> rows) {
        using var facts = new MemoryStream();
        using var writer = new BinaryWriter(facts, Encoding.UTF8);
        void Text(string? value) { writer.Write(value != null); if (value != null) writer.Write(value); }
        void Item(double start, double? end, string category, string? label, string? detail) {
            writer.Write(start); writer.Write(end ?? double.NaN);
            writer.Write(category); Text(label); Text(detail);
        }
        foreach (var row in rows.OrderBy(row => row.InteractionIdentityKey, StringComparer.Ordinal)) {
            writer.Write(row.InteractionIdentityKey); writer.Write((int)row.Kind); writer.Write(row.ObservationCount);
            foreach (var entry in row.ObservationIds.OrderBy(entry => entry.Key)) { writer.Write(entry.Key); writer.Write(entry.Value.Value); }
            foreach (var item in row.GanttItems) Item(item.Start, item.IsOpenEnded ? null : item.End, TaskCategory(item), null, null);
            foreach (var item in row.GanttLaneItems) Item(item.Start, item.End, item.Category, item.Label, item.Detail);
            foreach (var segment in row.StateTimelineSegments) Item(segment.Start, segment.End, segment.State, null, segment.Detail);
        }
        writer.Flush();
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(facts.ToArray()), 0, 8).Replace("-", string.Empty).ToLowerInvariant();
    }
}
