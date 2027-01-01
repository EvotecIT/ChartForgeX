using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// Renderer-neutral rows, packed sub-rows, time ticks, and geometry for Gantt lanes so SVG and PNG stay in parity.
/// </summary>
internal sealed partial class ChartGanttLaneModel {
    public const double BandMaximum = 22;
    public const double BandMinimum = 4;
    public const double GroupRowUnits = 0.8; // a group header sits close above its first row (design rule 10)
    public const double SeparatorRowUnits = 0.4;
    public const double OpenEndExtension = 0.04;
    public const double BarRadius = 3;
    public const double LabelPadding = 6;
    /// <summary>The width a point item takes in its sub-row, and the most its diamond measures.</summary>
    public const double PointSize = 14;

    private ChartGanttLaneModel(Chart chart, List<ChartGanttLaneRow> rows, double min, double max, double? now, IReadOnlyList<double> ticks, ChartStateCategoryLegend legend, bool mixed = false, bool fixedTicks = false) {
        Mixed = mixed; HasFixedTicks = fixedTicks;
        Chart = chart;
        Rows = rows;
        Min = min;
        Max = max;
        Now = now;
        Ticks = ticks;
        Legend = legend;
        foreach (var row in rows) {
            Units += RowUnits(row);
            HasSummary |= !row.IsGroup && !string.IsNullOrWhiteSpace(row.Summary);
        }

        HasSummary |= !string.IsNullOrWhiteSpace(chart.Options.StateTimeline.SummaryHeader);
    }

    internal bool Mixed { get; }
    internal bool HasFixedTicks { get; }
    public Chart Chart { get; }

    /// <summary>Gets the resolved lane groups, for row and mark group attributes.</summary>
    public ChartLaneGroupPlan GroupPlan { get; private set; } = null!;

    public IReadOnlyList<ChartGanttLaneRow> Rows { get; }

    /// <summary>Gets the deepest lane label indent level, so the label column reserves the indent.</summary>
    public int MaxLaneDepth => Rows.Where(row => !row.IsGroup).Select(row => row.Depth).DefaultIfEmpty(0).Max();

    public double Min { get; }

    public double Max { get; }

    /// <summary>Gets <see cref="ChartGanttOptions.Today"/>; the "Now" line is drawn only for an explicit current time.</summary>
    public double? Now { get; }

    /// <summary>Gets a value indicating whether the "Now" line falls inside the visible range.</summary>
    public bool NowVisible => Now.HasValue && Now.Value >= Min && Now.Value <= Max;

    public IReadOnlyList<double> Ticks { get; }

    public ChartStateCategoryLegend Legend { get; }

    public bool HasSummary { get; }

    public string? SummaryHeader => Chart.Options.StateTimeline.SummaryHeader;

    /// <summary>Gets the layout height in lane units: one per sub-row plus a smaller unit per group header.</summary>
    public double Units { get; }

    public static ChartGanttLaneModel Build(Chart chart, double? preparedPackingWidth = null, ChartColor? fallback = null, bool mixed = false) {
        var legend = new ChartStateCategoryLegend(chart, fallback);
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        var hasOpen = false;
        foreach (var series in chart.Series) {
            if (series.Kind != ChartSeriesKind.GanttLane) {
                if (mixed) IncludeSourceWindow(series, ref min, ref max);
                continue;
            }
            foreach (var item in series.GanttLaneItems) {
                min = Math.Min(min, item.Start);
                max = Math.Max(max, item.End ?? item.Start);
                hasOpen |= item.IsOpen;
            }
        }

        if (mixed) foreach (var annotation in chart.Annotations.Where(value => value.Kind == ChartAnnotationKind.VerticalLine)) {
            min = Math.Min(min, annotation.Value); max = Math.Max(max, annotation.Value);
        }
        var today = chart.Options.Gantt.Today;
        if (today.HasValue) {
            min = Math.Min(min, today.Value);
            max = Math.Max(max, today.Value);
        }

        // Without an explicit current time, open items run slightly past the latest data so they still read as open.
        if (hasOpen && !today.HasValue && max > double.NegativeInfinity) {
            // Scale before subtracting: even a finite span can overflow when its endpoints have opposite signs.
            var extension = Math.Max(1.0 / 1440.0, max * OpenEndExtension - min * OpenEndExtension);
            max = extension < double.MaxValue - max ? max + extension : double.MaxValue;
        }
        var axis = chart.Options.XAxis;
        if (axis.Min.HasValue) min = axis.Min.Value;
        if (axis.Max.HasValue) max = axis.Max.Value;
        (min, max) = ChartMath.ResolveFiniteLaneWindow(min, max, axis.Min.HasValue, axis.Max.HasValue);
        var fixedTicks = mixed && axis.Scale == ChartScaleKind.Time && axis.Labels.Count == 0 && chart.Options.Gantt.TickInterval != null
            ? ChartTimeScale.GenerateFixed(axis, min, max, chart.Options.Gantt.TickInterval) : null;
        IReadOnlyList<double> ticks = fixedTicks ?? (axis.Labels.Count > 0
            ? axis.Labels.Where(label => label.Value >= min && label.Value <= max).Select(label => label.Value).Distinct().OrderBy(value => value).ToArray()
            : mixed && axis.Scale == ChartScaleKind.Linear ? ChartTicks.ForAxis(axis, min, max) : ChartTicks.GenerateTimeInside(axis, min, max));

        // Renderer text metrics differ slightly. Pack against the shared minimum possible plot width so a bar
        // with the two-pixel visual floor never obscures the next item in either SVG or PNG.
        var contentWidth = preparedPackingWidth ?? ChartStateTimelineModel.ContentBounds(ChartLayout.PlotArea(chart.Options)).Width;
        var hasSummary = !string.IsNullOrWhiteSpace(chart.Options.StateTimeline.SummaryHeader) ||
            chart.Series.Any(series => (mixed || series.Kind == ChartSeriesKind.GanttLane) && !string.IsNullOrWhiteSpace(series.LaneSummary));
        var labelReserve = chart.Options.ShowAxes && chart.Options.YAxis.Visible ? contentWidth * 0.34 : 0;
        var summaryReserve = hasSummary ? Math.Max(8, contentWidth * 0.2 - ChartStateTimelineModel.ColumnGap) + ChartStateTimelineModel.ColumnGap : 0;
        var packingPlot = new ChartRect(0, 0, Math.Max(1, preparedPackingWidth ?? (contentWidth - labelReserve - summaryReserve)), 1);
        var rows = new List<ChartGanttLaneRow>();
        var plan = new ChartLaneGroupPlan(chart);
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++) {
            var series = chart.Series[seriesIndex];
            if (series.Kind != ChartSeriesKind.GanttLane && (!mixed || !ChartSeriesKindTraits.IsSchedule(series.Kind))) continue;
            if (mixed && VisualScheduleCompiler.IsMarker(series)) continue;
            var headers = plan.Next(series.LaneGroup, out var depth);
            foreach (var header in headers) rows.Add(ChartGanttLaneRow.Group(header));
            rows.Add(ChartGanttLaneRow.Lane(seriesIndex, series.Name, series.LaneSummary, series.Kind == ChartSeriesKind.GanttLane ? Pack(series, legend, today, min, max, packingPlot, axis) : new List<ChartGanttLanePlacedItem>(),
                series.LaneGroup, depth));
        }

        return new ChartGanttLaneModel(chart, rows, min, max, today, ticks, legend, mixed, fixedTicks != null) { GroupPlan = plan };
    }

    /// <summary>
    /// Assigns each visible item to the first sub-row whose previous item has ended (interval partitioning). Items outside
    /// the axis range get sub-row -1 and take no space. Open items end at the current time, or at the axis end when the
    /// current time is unset or earlier than their start.
    /// </summary>
    private static List<ChartGanttLanePlacedItem> Pack(ChartSeries series, ChartStateCategoryLegend legend, double? now, double min, double max, ChartRect plot, ChartAxis axis) {
        var placed = new List<ChartGanttLanePlacedItem>(series.GanttLaneItems.Count);
        var subRowEnds = new List<double>();
        foreach (var entry in series.GanttLaneItems.Select((item, index) => (Item: item, Index: index))
            .OrderBy(entry => entry.Item.Start).ThenBy(entry => entry.Item.End ?? double.MaxValue).ThenBy(entry => entry.Index)) {
            var i = entry.Index;
            var item = entry.Item;
            var end = item.End ?? (now.HasValue && now.Value >= item.Start ? now.Value : Math.Max(max, item.Start));
            var instant = item.IsPoint || item.IsOpen && now.HasValue && now.Value == item.Start;
            if (instant ? item.Start < min || item.Start > max : end <= min || item.Start >= max) {
                placed.Add(new ChartGanttLanePlacedItem(i, item, end, -1, legend.Resolve(item.Category)));
                continue;
            }

            var start = item.IsPoint ? PointLeft(item.Start, min, max, plot, axis) : DisplayLeft(item.Start, min, max, plot, axis);
            var displayedEnd = item.IsPoint ? start + PointSize : DisplayRight(item.Start, end, min, max, plot, axis);
            var subRow = subRowEnds.FindIndex(rowEnd => rowEnd <= start);
            if (subRow < 0) {
                subRow = subRowEnds.Count;
                subRowEnds.Add(displayedEnd);
            } else {
                subRowEnds[subRow] = displayedEnd;
            }

            placed.Add(new ChartGanttLanePlacedItem(i, item, end, subRow, legend.Resolve(item.Category)));
        }

        return placed;
    }

    public double UnitHeight(ChartRect plot) => plot.Height / Math.Max(1, Units);

    /// <summary>Reuses the snapshotted window and current time while packing against the measured prepared viewport.</summary>
    internal ChartGanttLaneModel Repack(double width) {
        var plot = new ChartRect(0, 0, Math.Max(1, width), 1);
        var rows = Rows.Select(row => row.IsGroup || Chart.Series[row.SeriesIndex].Kind != ChartSeriesKind.GanttLane ? row : ChartGanttLaneRow.Lane(row.SeriesIndex, row.Name, row.Summary,
            Pack(Chart.Series[row.SeriesIndex], Legend, Now, Min, Max, plot, Chart.Options.XAxis), row.GroupKey, row.Depth)).ToList();
        return new ChartGanttLaneModel(Chart, rows, Min, Max, Now, Ticks, Legend, Mixed, HasFixedTicks) { GroupPlan = GroupPlan };
    }

    /// <summary>Leaves separation within each allocated packed row, including measured caption-height requests.</summary>
    internal double MaximumBand(ChartRect plot) => UnitHeight(plot) * 0.9;

    public double Band(ChartRect plot, double minimumCaptionBand = 0) => Math.Min(MaximumBand(plot),
        Math.Max(minimumCaptionBand, Math.Max(BandMinimum, Math.Min(BandMaximum, UnitHeight(plot) * 0.72))));

    /// <summary>Returns the top of each row, in row order, followed by the plot bottom.</summary>
    public double[] RowTops(ChartRect plot) {
        var tops = new double[Rows.Count + 1];
        var y = plot.Top;
        var unit = UnitHeight(plot);
        for (var i = 0; i < Rows.Count; i++) {
            tops[i] = y;
            y += RowUnits(Rows[i]) * unit;
        }

        tops[Rows.Count] = plot.Bottom;
        return tops;
    }

    private static double RowUnits(ChartGanttLaneRow row) => row.IsGroup ? (row.Name.Length == 0 ? SeparatorRowUnits : GroupRowUnits) : row.SubRows;

    public double BarTop(ChartRect plot, double rowTop, int subRow, double minimumCaptionBand = 0) =>
        VisualScheduleCompiler.ScheduleRowTop(Chart, plot, rowTop + subRow * UnitHeight(plot)
            + (UnitHeight(plot) - Band(plot, minimumCaptionBand)) / 2, Band(plot, minimumCaptionBand));

    public double X(double value, ChartRect plot) => VisualScheduleCompiler.ScheduleX(Chart.Options.XAxis, value, Min, Max, plot);

    private static double DisplayLeft(double start, double min, double max, ChartRect plot, ChartAxis axis) =>
        Math.Min(plot.Left + VisualScheduleCompiler.ScheduleFraction(axis, start, min, max, physical: false) * plot.Width, plot.Right - 2);

    // A point is centred on its instant, whatever the scale.
    private static double PointLeft(double at, double min, double max, ChartRect plot, ChartAxis axis) =>
        plot.Left + VisualScheduleCompiler.ScheduleFraction(axis, at, min, max, physical: false) * plot.Width - PointSize / 2;

    private static double DisplayRight(double start, double end, double min, double max, ChartRect plot, ChartAxis axis) {
        var left = DisplayLeft(start, min, max, plot, axis);
        var endX = plot.Left + VisualScheduleCompiler.ScheduleFraction(axis, end, min, max, physical: false) * plot.Width;
        return Math.Max(left + 2, endX);
    }

    /// <summary>Returns the pixel span of an item clipped to the axis, or false when it lies outside the visible range.</summary>
    public bool TrySpan(ChartGanttLanePlacedItem item, ChartRect plot, out double left, out double width) {
        left = 0;
        width = 0;
        var instant = item.End == item.Item.Start;
        if (item.SubRow < 0 || (instant ? item.Item.Start < Min || item.Item.Start > Max : item.End <= Min || item.Item.Start >= Max)) return false;
        left = item.Item.IsPoint ? PointLeft(item.Item.Start, Min, Max, plot, Chart.Options.XAxis) : DisplayLeft(item.Item.Start, Min, Max, plot, Chart.Options.XAxis);
        width = item.Item.IsPoint ? PointSize : DisplayRight(item.Item.Start, item.End, Min, Max, plot, Chart.Options.XAxis) - left;
        if (Chart.Options.XAxis.Reversed) left = plot.Left + plot.Right - left - width;
        return true;
    }

    public string FormatTick(double value) => ChartAxisValueFormatter.Format(Chart.Options.XAxis, value,
        tick => Mixed && Chart.Options.XAxis.Scale == ChartScaleKind.Linear ? ChartAxisValueFormatter.Create(Chart.Options.XAxis, Ticks, Chart.Options.ValueFormatter)(tick)
            : Mixed && Chart.Options.XAxis.TimeTickLabelFormatter != null ? Chart.Options.XAxis.TimeTickLabelFormatter(tick, HasFixedTicks ? Chart.Options.Gantt.TickInterval?.Unit : null)
            : ChartTicks.IsNumericTimeFallback(Ticks) ? tick.ToString("G17", CultureInfo.InvariantCulture)
            : ChartTimeScale.FormatAmongTicks(Chart.Options.XAxis, tick, Ticks, Mixed && HasFixedTicks && Chart.Options.Gantt.TickInterval?.Unit == ChartTimeTickUnit.Millisecond), Ticks);

    public string ItemSummary(ChartGanttLaneRow lane, ChartGanttLanePlacedItem placed) {
        var axis = Chart.Options.XAxis;
        var item = placed.Item;
        var text = lane.Name + " · " + placed.Category.Label + (string.IsNullOrWhiteSpace(item.Label) ? string.Empty : " · " + item.Label) + " · " +
            ChartTimeScale.FormatInstant(axis, item.Start) + (item.IsPoint ? string.Empty : " – " + (item.IsOpen ? Chart.Options.Labels.Ongoing : ChartTimeScale.FormatInstant(axis, placed.End)) +
            " (" + ChartStateTimelineModel.FormatDuration(placed.End - item.Start) + (item.IsOpen ? " " + Chart.Options.Labels.SoFar : string.Empty) + ")");
        return string.IsNullOrWhiteSpace(item.Detail) ? text : text + " · " + item.Detail;
    }
}

/// <summary>A Gantt lane row: either a group header or a lane with packed items.</summary>
internal sealed class ChartGanttLaneRow {
    private ChartGanttLaneRow(bool isGroup, int seriesIndex, string name, string? summary, IReadOnlyList<ChartGanttLanePlacedItem> items,
        ChartLaneGroupHeader header = default, string? groupKey = null, int depth = 0) {
        IsGroup = isGroup;
        Header = header;
        GroupKey = groupKey;
        Depth = depth;
        SeriesIndex = seriesIndex;
        Name = name;
        Summary = summary;
        Items = items;
        var subRows = 1;
        foreach (var item in items) subRows = Math.Max(subRows, item.SubRow + 1);
        SubRows = subRows;
    }

    public bool IsGroup { get; }

    /// <summary>Gets the resolved header of a group row.</summary>
    public ChartLaneGroupHeader Header { get; }

    /// <summary>Gets the group text a lane row was authored with, or null when ungrouped.</summary>
    public string? GroupKey { get; }

    /// <summary>Gets the indent level of a lane row's label, or the header level of a group row.</summary>
    public int Depth { get; }

    public int SeriesIndex { get; }

    public string Name { get; }

    public string? Summary { get; }

    public IReadOnlyList<ChartGanttLanePlacedItem> Items { get; }

    public int SubRows { get; }

    public static ChartGanttLaneRow Group(ChartLaneGroupHeader header) => new(true, -1, header.Label, null, Array.Empty<ChartGanttLanePlacedItem>(), header, header.IsSeparator ? null : header.Key, header.Depth);

    public static ChartGanttLaneRow Lane(int seriesIndex, string name, string? summary, IReadOnlyList<ChartGanttLanePlacedItem> items, string? groupKey = null, int depth = 0) =>
        new(false, seriesIndex, name, summary, items, default, groupKey, depth);
}

/// <summary>A lane item with its resolved end, sub-row, and category.</summary>
internal readonly struct ChartGanttLanePlacedItem {
    public ChartGanttLanePlacedItem(int pointIndex, ChartGanttLaneItem item, double end, int subRow, ChartStateCategory category) {
        PointIndex = pointIndex;
        Item = item;
        End = end;
        SubRow = subRow;
        Category = category;
    }

    public int PointIndex { get; }

    public ChartGanttLaneItem Item { get; }

    public double End { get; }

    public int SubRow { get; }

    public ChartStateCategory Category { get; }
}
