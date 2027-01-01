using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// Renderer-neutral lanes, segments, time ticks, and geometry for state timelines so SVG and PNG stay in parity.
/// </summary>
internal sealed class ChartStateTimelineModel {
    public const double LaneBandMaximum = 26;
    public const double LaneBandMinimum = 4;
    public const double SegmentRadius = 1.5;
    public const double AxisReserve = 30;
    public const double AxisTitleReserve = 20;
    public const double LegendSwatch = 10;
    public const double LegendItemGap = 18;
    public const double ColumnGap = 14;
    /// <summary>The share of the chart width the row-label column may take.</summary>
    public const double LabelColumnShare = .34;
    public const double ContentInset = 12;
    /// <summary>Room kept above the lanes for the summary header or the "Now" label, so the text sits inside the plot frame.</summary>
    public const double TopLabelGap = 9;
    /// <summary>Distance from the top of the lanes up to the baseline of the summary header and the "Now" label.</summary>
    public const double SummaryHeaderOffset = 5;
    /// <summary>Height of a group header row, in lanes.</summary>
    public const double GroupRowUnits = 0.8; // a group header sits close above its first row (design rule 10)
    /// <summary>Height of the gap that closes a group when ungrouped lanes follow, in lanes.</summary>
    public const double SeparatorRowUnits = 0.4;

    private ChartStateTimelineModel(Chart chart, List<ChartStateTimelineLane> lanes, double min, double max, IReadOnlyList<double> ticks, ChartStateCategoryLegend legend) {
        Chart = chart;
        Lanes = lanes;
        Min = min;
        Max = max;
        Ticks = ticks;
        Legend = legend;
        foreach (var lane in lanes) HasSummary |= !string.IsNullOrWhiteSpace(lane.Summary);
        HasSummary |= !string.IsNullOrWhiteSpace(chart.Options.StateTimeline.SummaryHeader) && lanes.Count > 0;

        // A header row precedes the first lane of each group; a smaller gap closes a group when ungrouped lanes follow.
        // Nested groups add one header per level that changes from the previous lane.
        var offsets = new double[lanes.Count];
        var depths = new int[lanes.Count];
        var groups = new List<ChartStateTimelineGroup>();
        var units = 0.0;
        var plan = new ChartLaneGroupPlan(chart);
        for (var i = 0; i < lanes.Count; i++) {
            foreach (var header in plan.Next(lanes[i].Group, out depths[i])) {
                var height = header.IsSeparator ? SeparatorRowUnits : GroupRowUnits;
                groups.Add(new ChartStateTimelineGroup(header, units, height));
                units += height;
            }

            offsets[i] = units;
            units += 1;
        }

        _laneOffsets = offsets;
        _laneDepths = depths;
        GroupPlan = plan;
        Groups = groups;
        Units = Math.Max(1, units);
    }

    private readonly double[] _laneOffsets;
    private readonly int[] _laneDepths;

    /// <summary>Gets the resolved lane groups, for row and mark group attributes.</summary>
    public ChartLaneGroupPlan GroupPlan { get; }

    /// <summary>Returns the nesting depth of a lane's label below its innermost group header.</summary>
    public int LaneDepth(int laneIndex) => _laneDepths[laneIndex];

    /// <summary>Returns the distance of a lane from the top of the plot, in lanes.</summary>
    public double LaneOffset(int laneIndex) => _laneOffsets[laneIndex];

    /// <summary>Gets the group header rows and separators, top to bottom.</summary>
    public IReadOnlyList<ChartStateTimelineGroup> Groups { get; }

    /// <summary>Gets the layout height in lanes: one per lane plus a smaller share per group header or separator.</summary>
    public double Units { get; }

    public Chart Chart { get; }

    public IReadOnlyList<ChartStateTimelineLane> Lanes { get; }

    public double Min { get; }

    public double Max { get; }

    public IReadOnlyList<double> Ticks { get; }

    public ChartStateCategoryLegend Legend { get; }

    public bool HasSummary { get; }

    public string? SummaryHeader => Chart.Options.StateTimeline.SummaryHeader;

    public static ChartStateTimelineModel Build(Chart chart, ChartColor? fallback = null, (double Min, double Max)? sharedWindow = null) {
        var legend = new ChartStateCategoryLegend(chart, fallback);
        var lanes = new List<ChartStateTimelineLane>();
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++) {
            var series = chart.Series[seriesIndex];
            if (series.Kind != ChartSeriesKind.StateTimeline) continue;
            var segments = Runs(series, legend);
            foreach (var source in series.StateTimelineSegments) {
                min = Math.Min(min, source.Start);
                max = Math.Max(max, source.End);
            }

            lanes.Add(new ChartStateTimelineLane(seriesIndex, series.Name, series.LaneSummary, segments, series.LaneGroup));
        }

        if (sharedWindow.HasValue) { min = sharedWindow.Value.Min; max = sharedWindow.Value.Max; }
        var axis = chart.Options.XAxis;
        if (axis.Min.HasValue) min = axis.Min.Value;
        if (axis.Max.HasValue) max = axis.Max.Value;
        (min, max) = ChartMath.ResolveFiniteLaneWindow(min, max, axis.Min.HasValue, axis.Max.HasValue);
        // Timeline segments are UTC instants even when callers leave the default linear axis.
        IReadOnlyList<double> ticks = axis.Labels.Count > 0
            ? axis.Labels.Where(label => label.Value >= min && label.Value <= max).Select(label => label.Value).Distinct().OrderBy(value => value).ToArray()
            : ChartTicks.GenerateTimeInside(axis, min, max);
        return new ChartStateTimelineModel(chart, lanes, min, max, ticks, legend);
    }

    /// <summary>Returns a lane's periods in time order, as drawn and as data tables list them.</summary>
    internal static List<ChartStateTimelineResolvedSegment> Runs(ChartSeries series, ChartStateCategoryLegend legend) {
        var segments = new List<ChartStateTimelineResolvedSegment>(series.StateTimelineSegments.Count);
        List<int>? runSources = null;
        foreach (var entry in series.StateTimelineSegments.Select((segment, index) => (Segment: segment, Index: index))
            .OrderBy(entry => entry.Segment.Start).ThenBy(entry => entry.Segment.End).ThenBy(entry => entry.Index)) {
            var i = entry.Index;
            var source = entry.Segment;
            var state = legend.Resolve(source.State);
            var detail = source.Detail;
            var last = segments.Count - 1;
            // Contiguous rollup buckets in the same state draw as one run so bucket seams do not read as state changes.
            if (last >= 0 && source.MarkOptions == null && series.StateTimelineSegments[segments[last].PointIndex].MarkOptions == null
                && ReferenceEquals(segments[last].State, state) && segments[last].End == source.Start && string.Equals(segments[last].Detail, detail, StringComparison.Ordinal)) {
                runSources!.Add(i);
                segments[last] = new ChartStateTimelineResolvedSegment(segments[last].PointIndex, segments[last].Start, source.End, state, detail, runSources);
            } else {
                runSources = new List<int> { i };
                segments.Add(new ChartStateTimelineResolvedSegment(i, source.Start, source.End, state, detail, runSources));
            }
        }

        return segments;
    }

    /// <summary>Returns the lane plot area after reserving the label column, summary column, axis, and legend.</summary>
    public ChartRect PlotArea(ChartRect bounds, double laneLabelWidth, double summaryWidth, double summaryHeaderHeight, double legendHeight, double axisLabelReserve = AxisReserve, double axisTitleReserve = AxisTitleReserve) =>
        LanePlotArea(Chart, bounds, HasSummary, SummaryHeader, laneLabelWidth, summaryWidth, summaryHeaderHeight, legendHeight, 0, axisLabelReserve, axisTitleReserve);

    /// <summary>Shared lane-chart layout: label column, summary column, time axis, legend, and an optional top reserve.</summary>
    public static ChartRect LanePlotArea(Chart chart, ChartRect bounds, bool hasSummary, string? summaryHeader, double laneLabelWidth, double summaryWidth, double summaryHeaderHeight, double legendHeight, double topLabelHeight, double axisLabelReserve = AxisReserve, double axisTitleReserve = AxisTitleReserve, double labelShare = LabelColumnShare) {
        var options = chart.Options;
        var labelReserve = options.ShowAxes && options.YAxis.Visible ? Math.Min(laneLabelWidth + ColumnGap, bounds.Width * labelShare) : 0;
        var summaryReserve = hasSummary ? SummaryColumnWidth(bounds, summaryWidth) + ColumnGap : 0;
        var axisReserve = options.ShowAxes && options.XAxis.Visible ? axisLabelReserve + (string.IsNullOrWhiteSpace(ChartTimeScale.DecorateTitle(options.XAxis, chart.Options.XAxis.Title)) ? 0 : axisTitleReserve) : 0;
        var topReserve = Math.Max(hasSummary && !string.IsNullOrWhiteSpace(summaryHeader) ? summaryHeaderHeight + TopLabelGap : 0, topLabelHeight);
        var width = Math.Max(1, bounds.Width - labelReserve - summaryReserve);
        var height = Math.Max(1, bounds.Height - axisReserve - legendHeight - topReserve);
        return new ChartRect(bounds.Left + labelReserve, bounds.Top + topReserve, width, height);
    }

    /// <summary>Returns the summary column width, capped so the lanes keep most of the chart width.</summary>
    public static double SummaryColumnWidth(ChartRect bounds, double measuredWidth) => Math.Max(8, Math.Min(measuredWidth, bounds.Width * 0.2 - ColumnGap));

    /// <summary>Insets the plot surface so lane labels and the summary column do not touch its border.</summary>
    public static ChartRect ContentBounds(ChartRect surface) => new(surface.Left + ContentInset, surface.Top, Math.Max(1, surface.Width - ContentInset * 2), surface.Height);

    public double LaneSlot(ChartRect plot) => plot.Height / Units;

    public double LaneBand(ChartRect plot) => Math.Min(LaneSlot(plot) * 0.9, Math.Max(LaneBandMinimum, Math.Min(LaneBandMaximum, LaneSlot(plot) * 0.72)));

    /// <summary>Returns the logical top of a lane's slot, before any y-axis reversal.</summary>
    public double LaneSlotTop(ChartRect plot, int laneIndex) => plot.Top + _laneOffsets[laneIndex] * LaneSlot(plot);

    public double LaneTop(ChartRect plot, int laneIndex) => VisualScheduleCompiler.ScheduleRowTop(Chart, plot,
        plot.Top + _laneOffsets[laneIndex] * LaneSlot(plot) + (LaneSlot(plot) - LaneBand(plot)) / 2, LaneBand(plot));

    /// <summary>Returns the top of a group header row or separator.</summary>
    public double GroupTop(ChartRect plot, ChartStateTimelineGroup group) => VisualScheduleCompiler.ScheduleRowTop(Chart, plot,
        plot.Top + group.Offset * LaneSlot(plot), GroupHeight(plot, group));

    /// <summary>Returns the height of a group header row or separator.</summary>
    public double GroupHeight(ChartRect plot, ChartStateTimelineGroup group) => group.Units * LaneSlot(plot);

    public double X(double value, ChartRect plot) => VisualScheduleCompiler.ScheduleX(Chart.Options.XAxis, value, Min, Max, plot);

    /// <summary>Returns the pixel span of a segment clipped to the axis, or false when it lies outside the visible range.</summary>
    public bool TrySegmentSpan(ChartStateTimelineResolvedSegment segment, ChartRect plot, out double left, out double width) {
        left = 0;
        width = 0;
        if (segment.End <= Min || segment.Start >= Max) return false;
        left = X(segment.Start, plot);
        if (Chart.Options.XAxis.Reversed) { var end = X(segment.End, plot); width = Math.Max(1, left - end); left = Math.Max(plot.Left, left - width); }
        else width = Math.Max(1, X(segment.End, plot) - left);
        return true;
    }

    public string FormatTick(double value) => ChartAxisValueFormatter.Format(Chart.Options.XAxis, value,
        tick => ChartTicks.IsNumericTimeFallback(Ticks) ? tick.ToString("G17", CultureInfo.InvariantCulture) : ChartTimeScale.FormatAmongTicks(Chart.Options.XAxis, tick, Ticks), Ticks);

    public string SegmentSummary(ChartStateTimelineLane lane, ChartStateTimelineResolvedSegment segment) {
        var text = lane.Name + " · " + segment.State.Label + " · " + FormatInstant(segment.Start) + " – " + FormatInstant(segment.End) + " (" + FormatDuration(segment.End - segment.Start) + ")";
        return string.IsNullOrWhiteSpace(segment.Detail) ? text : text + " · " + segment.Detail;
    }

    public string FormatInstant(double value) => ChartTimeScale.FormatInstant(Chart.Options.XAxis, value);

    public static string FormatDuration(double days) {
        if (!ChartMath.IsFinite(days)) return "duration exceeds numeric range";
        var totalSeconds = Math.Max(0, days) * 86400;
        if (!ChartMath.IsFinite(totalSeconds) || totalSeconds > long.MaxValue)
            return days.ToString("G4", CultureInfo.InvariantCulture) + "d";
        if (totalSeconds > 0 && totalSeconds < 0.001) {
            double hundredMicroseconds = Math.Round(totalSeconds * 10_000, MidpointRounding.AwayFromZero);
            if (hundredMicroseconds < 1) return "<100µs";
            if (hundredMicroseconds >= 10) return "1ms";
            return (hundredMicroseconds * 100).ToString("0", CultureInfo.InvariantCulture) + "µs";
        }
        if (totalSeconds > 0 && totalSeconds < 1) return Math.Round(totalSeconds * 1000).ToString(CultureInfo.InvariantCulture) + "ms";
        var seconds = (long)Math.Round(totalSeconds);
        if (seconds < 60) return seconds.ToString(CultureInfo.InvariantCulture) + "s";
        var minutes = seconds / 60;
        if (minutes < 60) return minutes.ToString(CultureInfo.InvariantCulture) + "m";
        var hours = minutes / 60;
        if (hours < 48) return hours.ToString(CultureInfo.InvariantCulture) + "h" + (minutes % 60 == 0 ? string.Empty : " " + (minutes % 60).ToString(CultureInfo.InvariantCulture) + "m");
        return (hours / 24).ToString(CultureInfo.InvariantCulture) + "d" + (hours % 24 == 0 ? string.Empty : " " + (hours % 24).ToString(CultureInfo.InvariantCulture) + "h");
    }

    /// <summary>Delegates state legend layout to the categorical owner shared with heatmaps.</summary>
    public IReadOnlyList<ChartStateCategoryLegendItem> LayoutLegend(Func<string, double> measure, double left, double width, double availableHeight) => Legend.Layout(measure, left, width, availableHeight);

    /// <summary>Adapts the shared row policy's fixed padding to the timeline's compact eight-pixel legend padding.</summary>
    public static double LegendBudgetHeight(double plotHeight) => Math.Max(0, plotHeight - LaneBandMaximum + 18 + ChartVisualPrimitives.LegendPlotGap - 8);

    public static double LegendHeight(Chart chart, IReadOnlyList<ChartStateCategoryLegendItem> items) => ChartStateCategoryLegend.Height(chart, items);
}

/// <summary>One lane of a state timeline with its resolved segments.</summary>
internal sealed class ChartStateTimelineLane {
    public ChartStateTimelineLane(int seriesIndex, string name, string? summary, IReadOnlyList<ChartStateTimelineResolvedSegment> segments, string? group = null) {
        SeriesIndex = seriesIndex;
        Name = name;
        Summary = summary;
        Segments = segments;
        Group = group;
    }

    /// <summary>Gets the group the lane is listed under, or null for an ungrouped lane.</summary>
    public string? Group { get; }

    public int SeriesIndex { get; }

    public string Name { get; }

    public string? Summary { get; }

    public IReadOnlyList<ChartStateTimelineResolvedSegment> Segments { get; }
}

/// <summary>A group header row above the lanes of a group, or a separator (empty name) that closes a group.</summary>
internal readonly struct ChartStateTimelineGroup {
    public ChartStateTimelineGroup(ChartLaneGroupHeader header, double offset, double units) {
        Header = header;
        Offset = offset;
        Units = units;
    }

    /// <summary>Gets the resolved header, including its nesting level and registered identity.</summary>
    public ChartLaneGroupHeader Header { get; }

    /// <summary>Gets the header text, or an empty string for a separator.</summary>
    public string Name => Header.Label;

    /// <summary>Gets the distance from the top of the plot, in lanes.</summary>
    public double Offset { get; }

    /// <summary>Gets the row height, in lanes.</summary>
    public double Units { get; }
}

/// <summary>A lane segment with its state definition resolved from the chart's state map.</summary>
internal readonly struct ChartStateTimelineResolvedSegment {
    public ChartStateTimelineResolvedSegment(int pointIndex, double start, double end, ChartStateCategory state, string? detail, IReadOnlyList<int> sourceIndices) {
        PointIndex = pointIndex;
        Start = start;
        End = end;
        State = state;
        Detail = detail;
        SourceIndices = sourceIndices;
    }

    public int PointIndex { get; }

    public double Start { get; }

    public double End { get; }

    public ChartStateCategory State { get; }

    public string? Detail { get; }

    public IReadOnlyList<int> SourceIndices { get; }
}
