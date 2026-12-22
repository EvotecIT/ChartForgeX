using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

/// <summary>
/// Represents one item in a Gantt lane: an interval such as an incident, with a start and an optional end, or a point such as a
/// change (<see cref="At(DateTime, string, string, string)"/>). It has a category key resolved through
/// <see cref="ChartStateTimelineOptions.Categories"/> (for example a severity), a short label, and optional tooltip detail.
/// Times are OLE Automation dates holding UTC instants.
/// </summary>
public readonly struct ChartGanttLaneItem {
    /// <summary>Initializes an item from OLE Automation date values. Representable intervals must span
    /// distinct instants at the 100-microsecond time-axis display resolution.</summary>
    /// <param name="start">The start instant.</param>
    /// <param name="end">The end instant, later than <paramref name="start"/>, or null while the item is still open;
    /// open items run to the UTC instant set by <see cref="Chart.GanttLaneNow"/>
    /// or, when that is not set, slightly past the latest time in the chart.</param>
    /// <param name="category">The category key, for example <c>critical</c>.</param>
    /// <param name="label">Optional short text drawn inside the bar when it fits.</param>
    /// <param name="detail">Optional detail text shown in tooltips.</param>
    public ChartGanttLaneItem(double start, double? end, string category, string? label = null, string? detail = null) {
        ChartGuards.Finite(start, nameof(start));
        if (end.HasValue) {
            ChartGuards.Finite(end.Value, nameof(end));
            if (end.Value <= start) throw new ArgumentOutOfRangeException(nameof(end), end, "Item end must be later than its start.");
            if (ChartDateTime.CollapsesAtDisplayResolution(start, end.Value))
                throw new ArgumentOutOfRangeException(nameof(end), end, "The interval is shorter than the time axis's 100-microsecond display resolution.");
        }

        if (string.IsNullOrWhiteSpace(category)) throw new ArgumentException("Item category must not be empty.", nameof(category));
        Start = start;
        End = end;
        Category = category;
        Label = string.IsNullOrWhiteSpace(label) ? null : label;
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail;
    }

    /// <summary>Initializes an item from date/time values. <see cref="DateTimeKind.Local"/> values are converted to UTC;
    /// <see cref="DateTimeKind.Unspecified"/> values are treated as UTC. Both instants must be on or after
    /// 1899-12-30 UTC so OLE values stay chronologically ordered. DateTime inputs are rounded to
    /// 100-microsecond time-axis resolution; shorter intervals are rejected.</summary>
    /// <param name="start">The start.</param>
    /// <param name="end">The end, or null while the item is still open.</param>
    /// <param name="category">The category key, for example <c>critical</c>.</param>
    /// <param name="label">Optional short text drawn inside the bar when it fits.</param>
    /// <param name="detail">Optional detail text shown in tooltips.</param>
    public ChartGanttLaneItem(DateTime start, DateTime? end, string category, string? label = null, string? detail = null)
        : this(ChartDateTime.ToOrderedOaDate(start, nameof(start)),
            end.HasValue ? ChartDateTime.ToOrderedOaEnd(start, end.Value, nameof(end)) : null, category, label, detail) {
    }

    /// <summary>Creates an item at one instant, such as a change, a deployment or an alert. It is drawn as a diamond beside the lane's intervals.</summary>
    /// <param name="at">The instant as an OLE Automation date.</param>
    /// <param name="category">The category key, for example <c>change</c>.</param>
    /// <param name="label">Optional short text drawn beside the diamond when it fits.</param>
    /// <param name="detail">Optional detail text shown in tooltips.</param>
    /// <returns>The point item.</returns>
    public static ChartGanttLaneItem At(double at, string category, string? label = null, string? detail = null) =>
        new(new ChartGanttLaneItem(at, null, category, label, detail), at);

    /// <summary>Creates an item at one instant from a date/time value, converted as <see cref="ChartGanttLaneItem(DateTime, DateTime?, string, string, string)"/> converts its start.</summary>
    /// <param name="at">The instant.</param>
    /// <param name="category">The category key, for example <c>change</c>.</param>
    /// <param name="label">Optional short text drawn beside the diamond when it fits.</param>
    /// <param name="detail">Optional detail text shown in tooltips.</param>
    /// <returns>The point item.</returns>
    public static ChartGanttLaneItem At(DateTime at, string category, string? label = null, string? detail = null) =>
        At(ChartDateTime.ToOrderedOaDate(at, nameof(at)), category, label, detail);

    /// <summary>Gets the start instant as an OLE Automation date.</summary>
    public double Start { get; }

    /// <summary>Gets the end instant as an OLE Automation date, or null while the item is open. A point item ends at its start.</summary>
    public double? End { get; }

    /// <summary>Gets a value indicating whether the item is still open.</summary>
    public bool IsOpen => !End.HasValue;

    /// <summary>Gets a value indicating whether the item marks one instant instead of an interval (<see cref="At(DateTime, string, string, string)"/>).</summary>
    public bool IsPoint => End.HasValue && End.Value == Start;

    /// <summary>Gets the category key.</summary>
    public string Category { get; }

    /// <summary>Gets optional short text drawn inside the bar.</summary>
    public string? Label { get; }

    /// <summary>Gets optional tooltip detail.</summary>
    public string? Detail { get; }


    /// <summary>Gets optional immutable navigation, accessibility and host metadata.</summary>
    public ChartMarkOptions? MarkOptions { get; }

    /// <summary>Returns a copy with replacement mark metadata, retaining all authored values.</summary>
    /// <param name="options">Immutable metadata, or null to clear it.</param>
    /// <returns>A new observation. The current observation is unchanged.</returns>
    public ChartGanttLaneItem WithMarkOptions(ChartMarkOptions? options) => new(this, options);

    private ChartGanttLaneItem(ChartGanttLaneItem source, double end) {
        this = source;
        End = end;
    }

    private ChartGanttLaneItem(ChartGanttLaneItem source, ChartMarkOptions? options) {
        this = source;
        MarkOptions = options;
    }
}
