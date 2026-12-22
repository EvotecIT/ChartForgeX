using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Typography;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// The accepted Gantt lane state that the browser editor exports through <c>getScheduleState()</c> and the
/// <c>cfxschedulechange</c> event. Apply it to the source chart to render the accepted edits as SVG, PNG or HTML.
/// </summary>
public sealed class HtmlScheduleEditState {
    private HtmlScheduleEditState(IReadOnlyList<HtmlScheduleEditLane> lanes) => Lanes = lanes;

    /// <summary>Gets the edited lanes, in the order the browser listed them.</summary>
    public IReadOnlyList<HtmlScheduleEditLane> Lanes { get; }

    /// <summary>Reads the JSON the browser editor exports.</summary>
    /// <param name="json">The state JSON: <c>{"lanes":[{"id":"…","items":[{"start":…,"end":…,"category":"…"}]}]}</c>,
    /// with start and end as OLE Automation dates, equal for a point item, and optional <c>sourceLane</c>, <c>source</c>, <c>label</c> and <c>detail</c>.</param>
    /// <returns>The parsed state.</returns>
    public static HtmlScheduleEditState Parse(string json) {
        if (json == null) throw new ArgumentNullException(nameof(json));
        try { return Read(GeoJsonValue.Parse(json, StringComparer.Ordinal, new GeoJsonReadLimits(2_000_000, 500_000, 64))); }
        catch (ArgumentException error) { throw new FormatException("Schedule state: invalid JSON. " + error.Message, error); }
    }

    private static HtmlScheduleEditState Read(GeoJsonValue root) {
        var lanes = new List<HtmlScheduleEditLane>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var laneValue in root.AsObject("state").RequiredArray("lanes")) {
            var lane = laneValue.AsObject("lane");
            var id = lane.TryGetValue("id", out var idValue) ? idValue.AsString("lane id") : throw new FormatException("Schedule state: lane id required.");
            if (!ids.Add(id)) throw new FormatException("Schedule state: duplicate lane id " + id + ".");
            var items = new List<HtmlScheduleEditItem>();
            foreach (var itemValue in lane.RequiredArray("items")) {
                var item = itemValue.AsObject("item");
                var start = Number(item, "start") ?? throw new FormatException("Schedule state: item start required.");
                var end = Number(item, "end");
                var category = item.OptionalString("category");
                if (string.IsNullOrWhiteSpace(category)) throw new FormatException("Schedule state: item category required.");
                var source = Number(item, "source");
                if (source.HasValue && (source.Value < 0 || source.Value != Math.Floor(source.Value) || source.Value > int.MaxValue))
                    throw new FormatException("Schedule state: source must be a non-negative integer.");
                items.Add(new HtmlScheduleEditItem(start, end, category!, item.OptionalString("label"), item.OptionalString("detail"),
                    item.OptionalString("sourceLane"), source.HasValue ? (int)source.Value : null));
            }
            lanes.Add(new HtmlScheduleEditLane(id, items));
        }
        return new HtmlScheduleEditState(lanes);
    }

    // An item that ends at its start marks one instant.
    private static ChartGanttLaneItem Item(double start, double? end, string category, string? label, string? detail) =>
        end == start ? ChartGanttLaneItem.At(start, category, label, detail) : new ChartGanttLaneItem(start, end, category, label, detail);

    private static double? Number(Dictionary<string, GeoJsonValue> values, string name) =>
        values.TryGetValue(name, out var value) && !value.IsNull ? value.AsNumber(name) : null;

    /// <summary>
    /// Replaces the items of each listed Gantt lane with the accepted items. Items that keep their <c>sourceLane</c> and
    /// <c>source</c> keep their original label, detail, label presentation, fill pattern and mark options unless the state names new values.
    /// Explicit observation IDs stay with items that remain in their original series.
    /// Lanes the state does not list are unchanged.
    /// </summary>
    /// <param name="chart">The chart the edited page was rendered from.</param>
    /// <returns>The same chart, for chaining.</returns>
    public Chart ApplyTo(Chart chart) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var lanes = chart.Series.Where(series => series.Kind == ChartSeriesKind.GanttLane)
            .GroupBy(series => series.InteractionIdentityKey, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var replacements = new List<Action>();
        var referenced = new HashSet<(string Lane, int Source)>();
        foreach (var lane in Lanes) {
            if (!lanes.TryGetValue(lane.Id, out var series)) throw new ArgumentException("Schedule state names an unknown Gantt lane: " + lane.Id, nameof(chart));
            var items = new List<(ChartGanttLaneItem Value, ChartObservationId? Id, string? Caption, TextStyleOverride? Style, ChartFillPattern? Pattern)>(lane.Items.Count);
            foreach (var item in lane.Items) {
                if (!item.Source.HasValue) {
                    if (item.SourceLane != null) throw new ArgumentException("Schedule state names a source lane without an item index.", nameof(chart));
                    items.Add((Item(item.Start, item.End, item.Category, item.Label, item.Detail), null, null, null, null));
                    continue;
                }
                var sourceLane = item.SourceLane ?? lane.Id;
                var index = item.Source.Value;
                if (!lanes.TryGetValue(sourceLane, out var sourceSeries) || index >= sourceSeries.GanttLaneItems.Count || !referenced.Add((sourceLane, index)))
                    throw new ArgumentException("Schedule state names a missing or repeated source item: " + sourceLane + "/" + index + ".", nameof(chart));
                var original = sourceSeries.GanttLaneItems[index];
                var accepted = Item(item.Start, item.End, item.Category, item.Label ?? original.Label, item.Detail ?? original.Detail)
                    .WithMarkOptions(original.MarkOptions);
                if (accepted.IsPoint != original.IsPoint)
                    throw new ArgumentException("Schedule state changes a point into an interval or an interval into a point: " + sourceLane + "/" + index + ".", nameof(chart));
                items.Add((accepted,
                    sourceSeries == series && sourceSeries.ObservationIds.TryGetValue(index, out var id) ? id : (ChartObservationId?)null,
                    index < sourceSeries.PointLabels.Count ? sourceSeries.PointLabels[index] : null,
                    index < sourceSeries.PointDataLabelStyles.Count ? sourceSeries.PointDataLabelStyles[index]?.Clone() : null,
                    index < sourceSeries.PointFillPatterns.Count ? sourceSeries.PointFillPatterns[index] : null));
            }
            var ordered = items.OrderBy(item => item.Value.Start).ThenBy(item => item.Value.End ?? double.MaxValue).ToArray();
            replacements.Add(() => {
                series.ReplaceGanttLaneItems(ordered.Select(item => item.Value));
                var ids = new List<KeyValuePair<int, ChartObservationId>>();
                for (var index = 0; index < ordered.Length; index++) {
                    var (_, id, caption, style, pattern) = ordered[index];
                    if (id.HasValue) ids.Add(new KeyValuePair<int, ChartObservationId>(index, id.Value));
                    if (caption != null) series.PointLabel(index, caption);
                    if (pattern.HasValue) {
                        while (series.PointFillPatterns.Count <= index) series.PointFillPatterns.Add(null);
                        series.PointFillPatterns[index] = pattern;
                    }
                    if (style == null) continue;
                    while (series.PointDataLabelStyles.Count <= index) series.PointDataLabelStyles.Add(null);
                    series.PointDataLabelStyles[index] = style;
                }
                series.RestoreObservationIds(ids);
            });
        }
        // Validate every lane before changing any, so a rejected state leaves the chart as it was.
        foreach (var replace in replacements) replace();
        return chart;
    }

    /// <summary>Writes the state as the same JSON the browser exports.</summary>
    /// <returns>The JSON text.</returns>
    public string ToJson() {
        var json = new StringBuilder("{\"lanes\":[");
        for (var l = 0; l < Lanes.Count; l++) {
            if (l > 0) json.Append(',');
            json.Append("{\"id\":").Append(Quote(Lanes[l].Id)).Append(",\"items\":[");
            for (var i = 0; i < Lanes[l].Items.Count; i++) {
                var item = Lanes[l].Items[i];
                if (i > 0) json.Append(',');
                json.Append("{\"start\":").Append(item.Start.ToString("R", CultureInfo.InvariantCulture))
                    .Append(",\"end\":").Append(item.End.HasValue ? item.End.Value.ToString("R", CultureInfo.InvariantCulture) : "null")
                    .Append(",\"category\":").Append(Quote(item.Category));
                if (item.Label != null) json.Append(",\"label\":").Append(Quote(item.Label));
                if (item.Detail != null) json.Append(",\"detail\":").Append(Quote(item.Detail));
                if (item.SourceLane != null) json.Append(",\"sourceLane\":").Append(Quote(item.SourceLane));
                if (item.Source.HasValue) json.Append(",\"source\":").Append(item.Source.Value.ToString(CultureInfo.InvariantCulture));
                json.Append('}');
            }
            json.Append("]}");
        }
        return json.Append("]}").ToString();
    }

    internal static string Quote(string value) {
        var json = new StringBuilder("\"");
        foreach (var c in value) {
            if (c == '"' || c == '\\') json.Append('\\').Append(c);
            else if (c < ' ' || c == '<' || c == '>' || c == '&' || c == (char)0x2028 || c == (char)0x2029) json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else json.Append(c);
        }
        return json.Append('"').ToString();
    }
}

/// <summary>One edited Gantt lane in an <see cref="HtmlScheduleEditState"/>.</summary>
public sealed class HtmlScheduleEditLane {
    internal HtmlScheduleEditLane(string id, IReadOnlyList<HtmlScheduleEditItem> items) { Id = id; Items = items; }

    /// <summary>Gets the lane's series identifier (<c>data-cfx-lane-id</c>).</summary>
    public string Id { get; }

    /// <summary>Gets the accepted items in this lane.</summary>
    public IReadOnlyList<HtmlScheduleEditItem> Items { get; }
}

/// <summary>One accepted item in an edited Gantt lane.</summary>
public sealed class HtmlScheduleEditItem {
    internal HtmlScheduleEditItem(double start, double? end, string category, string? label, string? detail, string? sourceLane, int? source) {
        Start = start; End = end; Category = category; Label = label; Detail = detail; SourceLane = sourceLane; Source = source;
    }

    /// <summary>Gets the start as an OLE Automation date.</summary>
    public double Start { get; }

    /// <summary>Gets the end as an OLE Automation date, or null for an open item.</summary>
    public double? End { get; }

    /// <summary>Gets the category key.</summary>
    public string Category { get; }

    /// <summary>Gets an explicit label, or null to keep the original item's label.</summary>
    public string? Label { get; }

    /// <summary>Gets an explicit detail, or null to keep the original item's detail.</summary>
    public string? Detail { get; }

    /// <summary>Gets the lane the item was first rendered in, or null for an added item.</summary>
    public string? SourceLane { get; }

    /// <summary>Gets the item's original point index in <see cref="SourceLane"/>, or null for an added item.</summary>
    public int? Source { get; }
}
