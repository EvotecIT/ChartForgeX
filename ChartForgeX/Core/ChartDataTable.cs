using System;
using System.Collections.Generic;

namespace ChartForgeX.Core;

/// <summary>Says which rows a <see cref="ChartDataTable"/> holds.</summary>
public enum ChartDataTableKind {
    /// <summary>One row per category or instant with one cell per series: line, step, area, bar and column charts.</summary>
    Series,

    /// <summary>One row per period: state timeline and Gantt lanes.</summary>
    Periods,

    /// <summary>No series of the chart has tabular data yet; see <see cref="ChartDataTable.Unsupported"/>.</summary>
    Unsupported
}

/// <summary>Says what one series has at one row.</summary>
public enum ChartDataCellKind {
    /// <summary>The series has no sample at this instant or category.</summary>
    None,

    /// <summary>The series has a gap here: the observation is known to be missing.</summary>
    Gap,

    /// <summary>The series has a value here.</summary>
    Value
}

/// <summary>One series' value at one row.</summary>
public readonly struct ChartDataCell {
    internal ChartDataCell(ChartDataCellKind kind, double? value = null, string? text = null) { Kind = kind; Value = value; Text = text; }

    /// <summary>Gets whether the series has a value, a gap or no sample here.</summary>
    public ChartDataCellKind Kind { get; }

    /// <summary>Gets the raw value, or null for a gap and for no sample.</summary>
    public double? Value { get; }

    /// <summary>Gets the value as the chart's axis formats it, with its unit, or null for a gap and for no sample. The automatic
    /// value format writes every whole digit with grouping (15,618) where the chart's own captions shorten it (15.6k), with up
    /// to three decimals; from 10^15 it writes 15 significant digits (1E+18).</summary>
    public string? Text { get; }
}

/// <summary>One series column of a <see cref="ChartDataTable"/>.</summary>
public sealed class ChartDataColumn {
    internal ChartDataColumn(string key, string name, ChartSeriesKind kind, string axisTitle, int pointCount, int sourcePointCount) {
        Key = key; Name = name; Kind = kind; AxisTitle = axisTitle; PointCount = pointCount; SourcePointCount = sourcePointCount;
    }

    /// <summary>Gets the series identifier (<see cref="ChartSeriesId"/>).</summary>
    public string Key { get; }

    /// <summary>Gets the series display name.</summary>
    public string Name { get; }

    /// <summary>Gets the series kind.</summary>
    public ChartSeriesKind Kind { get; }

    /// <summary>Gets the title of the value axis the series is drawn on; empty when the axis has none.</summary>
    public string AxisTitle { get; }

    /// <summary>Gets the number of values the series has, before any row limit.</summary>
    public int PointCount { get; }

    /// <summary>Gets the number of authored values; larger than <see cref="PointCount"/> when the series was decimated.</summary>
    public int SourcePointCount { get; }
}

/// <summary>One category or instant of a <see cref="ChartDataTable"/>, with a cell for each column.</summary>
public sealed class ChartDataRow {
    internal ChartDataRow(double x, DateTime? instant, string text, IReadOnlyList<ChartDataCell> cells) { X = x; Instant = instant; Text = text; Cells = cells; }

    /// <summary>Gets the raw category coordinate; an OLE Automation date on time axes.</summary>
    public double X { get; }

    /// <summary>Gets the UTC instant on time axes, or null on other axes.</summary>
    public DateTime? Instant { get; }

    /// <summary>Gets the category as the axis names it, or the full instant in the axis time zone with the zone's label.</summary>
    public string Text { get; }

    /// <summary>Gets one cell per <see cref="ChartDataTable.Columns"/> entry, in the same order.</summary>
    public IReadOnlyList<ChartDataCell> Cells { get; }
}

/// <summary>The state of a period: a state timeline state or a Gantt lane category.</summary>
public sealed class ChartDataState {
    internal ChartDataState(ChartStateCategory category) { Key = category.Key; Text = category.Label; IsQuiet = category.Emphasis == ChartStateEmphasis.Quiet; }

    /// <summary>Gets the state key, for example <c>up</c>.</summary>
    public string Key { get; }

    /// <summary>Gets the display label. An unregistered state shows its key.</summary>
    public string Text { get; }

    /// <summary>Gets whether the state is registered with <see cref="ChartStateEmphasis.Quiet"/>, so it usually needs no attention.</summary>
    public bool IsQuiet { get; }
}

/// <summary>One period of a state timeline or Gantt lane.</summary>
public sealed class ChartDataPeriod {
    internal ChartDataPeriod(string laneKey, string lane, string? groupKey, string? group, ChartDataState state) {
        LaneKey = laneKey; Lane = lane; GroupKey = groupKey; Group = group; State = state;
    }

    /// <summary>Gets the lane's series identifier.</summary>
    public string LaneKey { get; }

    /// <summary>Gets the lane's display name.</summary>
    public string Lane { get; }

    /// <summary>Gets the lane's group as authored (a registered <see cref="ChartLaneGroup"/> ID or plain text), or null.</summary>
    public string? GroupKey { get; }

    /// <summary>Gets the group's display text; nested groups read from the root down. Null for an ungrouped lane.</summary>
    public string? Group { get; }

    /// <summary>Gets the period's state.</summary>
    public ChartDataState State { get; }

    /// <summary>Gets the UTC start.</summary>
    public DateTime Start { get; internal set; }

    /// <summary>Gets the start in the axis time zone with the zone's label.</summary>
    public string StartText { get; internal set; } = string.Empty;

    /// <summary>Gets the UTC end, or null while the period is open.</summary>
    public DateTime? End { get; internal set; }

    /// <summary>Gets the end in the axis time zone, or <see cref="ChartLabels.Ongoing"/> while the period is open.</summary>
    public string EndText { get; internal set; } = string.Empty;

    /// <summary>Gets whether the period is still open. Only Gantt lane items have an open end.</summary>
    public bool IsOpen { get; internal set; }

    /// <summary>Gets the duration. An open period lasts until <see cref="ChartGanttOptions.Today"/>, or has no duration without it.</summary>
    public TimeSpan? Duration { get; internal set; }

    /// <summary>Gets the duration as the chart writes it; empty when it is unknown.</summary>
    public string DurationText { get; internal set; } = string.Empty;

    /// <summary>Gets the item label, or null.</summary>
    public string? Label { get; internal set; }

    /// <summary>Gets the detail text, or null.</summary>
    public string? Detail { get; internal set; }

    /// <summary>Gets the mark's link target, or null.</summary>
    public string? Href { get; internal set; }
}

/// <summary>A series that has no tabular data yet.</summary>
public sealed class ChartDataUnsupported {
    internal ChartDataUnsupported(string key, string name, ChartSeriesKind kind) { Key = key; Name = name; Kind = kind; }

    /// <summary>Gets the series identifier.</summary>
    public string Key { get; }

    /// <summary>Gets the series display name.</summary>
    public string Name { get; }

    /// <summary>Gets the series kind.</summary>
    public ChartSeriesKind Kind { get; }
}

/// <summary>A chart's data as rows, read with <see cref="Chart.ToDataTable(int?, Func{ChartDataState, bool})"/>. It holds raw values and
/// the texts the chart's own formatters write; labels, headings and layout are the host's.</summary>
public sealed class ChartDataTable {
    internal ChartDataTable(ChartDataTableKind kind, string name) { Kind = kind; Name = name; }

    /// <summary>Gets which rows the table holds.</summary>
    public ChartDataTableKind Kind { get; }

    /// <summary>Gets the chart's accessible name: the authored accessibility name, the title, or <see cref="ChartLabels.UntitledChart"/>.</summary>
    public string Name { get; }

    /// <summary>Gets the category axis title; empty when the axis has none.</summary>
    public string CategoryTitle { get; internal set; } = string.Empty;

    /// <summary>Gets whether the rows are instants.</summary>
    public bool IsTime => TimeZoneLabel != null;

    /// <summary>Gets the label of the time zone the texts are written in, or null when the rows are not instants.</summary>
    public string? TimeZoneLabel { get; internal set; }

    /// <summary>Gets the series columns of a <see cref="ChartDataTableKind.Series"/> table.</summary>
    public IReadOnlyList<ChartDataColumn> Columns { get; internal set; } = Array.Empty<ChartDataColumn>();

    /// <summary>Gets the rows of a <see cref="ChartDataTableKind.Series"/> table: newest first on time axes, otherwise in axis order.</summary>
    public IReadOnlyList<ChartDataRow> Rows { get; internal set; } = Array.Empty<ChartDataRow>();

    /// <summary>Gets the periods of a <see cref="ChartDataTableKind.Periods"/> table, newest start first, then in lane order.</summary>
    public IReadOnlyList<ChartDataPeriod> Periods { get; internal set; } = Array.Empty<ChartDataPeriod>();

    /// <summary>Gets the number of rows or periods before the row limit.</summary>
    public int TotalCount { get; internal set; }

    /// <summary>Gets the number of rows or periods the limit left out.</summary>
    public int OmittedCount => TotalCount - Rows.Count - Periods.Count;

    /// <summary>Gets the series that are not in the table because their kind has no tabular data yet.</summary>
    public IReadOnlyList<ChartDataUnsupported> Unsupported { get; internal set; } = Array.Empty<ChartDataUnsupported>();
}
