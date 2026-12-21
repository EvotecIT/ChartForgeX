using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal sealed partial class ChartDataBlock {
    /// <summary>The most lanes and periods of a state timeline, and limits of a value axis, the browser renderer draws.</summary>
    internal const int MaximumLanes = 1000, MaximumPeriods = 20_000, MaximumReferences = 16;

    // State lanes on an elapsed time axis. Authored tick labels, tick formats and collapsed groups keep the native drawing, and
    // so do Gantt lanes, whose packed rows and captions the browser doesn't lay out.
    private static bool TimelineDrawable(Chart chart, ChartDataSource source) {
        var axis = chart.Options.XAxis;
        if (chart.Annotations.Count > 0 || chart.Series.Any(series => series.Kind != ChartSeriesKind.StateTimeline || series.StateTimelineSegments.Any(segment => segment.MarkOptions != null))
            || source.Unsupported.Count > 0 || source.Lanes.Count is 0 or > MaximumLanes || source.Lanes.Count != chart.Series.Count
            || source.Lanes.Select(lane => lane.Key).Distinct(StringComparer.Ordinal).Count() != source.Lanes.Count
            || source.Lanes.Sum(lane => lane.Periods.Count) is 0 or > MaximumPeriods || axis.Labels.Count > 0 || axis.LabelFormatter != null
            || axis.TimeSpacing != null || axis.TimeSessions != null || axis.HasFixedTicks || chart.Options.StateTimeline.Groups.Any(group => group.Collapsed)) return false;
        // The browser writes the axis from the zone's offsets, in a numeric date order and 24-hour times.
        var shown = ChartStateTimelineModel.Build(chart);
        if (ChartDataTimeRule.Create(source.TimeAxis, shown.Min, shown.Max) == null) return false;
        var zone = ChartTimeScale.ZoneDesignator(axis).Length;
        var legend = new ChartStateCategoryLegend(chart);
        // The drawing writes every registered state, used or not, and the ones only periods name.
        var states = legend.Categories.Select(state => state.Key).Concat(source.States.Select(state => state.Key)).Distinct(StringComparer.Ordinal).Count();
        if (states > MaximumHeatmapStates || legend.Categories.Any(state => !Fits(state.Key, true) || !Fits(state.Label, true))) return false;
        if (!Fits(chart.Options.StateTimeline.SummaryHeader) || !Fits(ChartTimeScale.DecorateTitle(axis, axis.Title)) || source.Lanes.Any(lane => !Fits(lane.Key, true))) return false;
        var plan = new ChartLaneGroupPlan(chart);
        foreach (var series in chart.Series) {
            if (!Fits(series.Name, true) || !Fits(series.LaneSummary)) return false;
            foreach (var header in plan.Next(series.LaneGroup, out var depth)) if (!Fits(header.Label) || depth > 32) return false;
        }
        return source.Lanes.All(lane => lane.Periods.All(period => period.End.HasValue && period.End.Value >= period.Start && Fits(period.State.Key, true)
            && ChartDataTimeRule.Unix(period.Start) % 10 == 0 && ChartDataTimeRule.Unix(period.End.Value) % 10 == 0
            // The caption adds the lane, state and both times, each with the zone's label, to the detail.
            && (period.Detail?.Length ?? 0) + 2 * zone + lane.Name.Length + period.State.Text.Length <= 1800 && Fits(period.Href) && period.Href?.Any(char.IsControl) != true));
    }

    // The instants a drawing can write: all of a timeline's axis, and the year ahead that live values can reach on the others.
    private ChartDataTimeRule? TimeRule(double minimum, double maximum) {
        if (Drawing?.Type == "timeline") {
            var model = ChartStateTimelineModel.Build(_chart);
            minimum = Math.Min(minimum, model.Min); maximum = Math.Max(maximum, model.Max);
        } else if (Drawing != null) maximum = Math.Min(maximum + 400, DateTime.MaxValue.Date.ToOADate());
        return ChartDataTimeRule.Create(_source.TimeAxis, minimum, maximum);
    }

    private static bool ReferencesDrawable(Chart chart, ChartAxisSide side) => chart.Annotations.Count <= MaximumReferences
        && chart.Annotations.All(item => item.Kind is ChartAnnotationKind.HorizontalLine or ChartAnnotationKind.HorizontalBand && item.ValueAxis == side
            && item.StrokeStyle == null && !item.HasSourceGeometry && Fits(item.Label) && ChartMath.IsFinite(item.Value) && ChartMath.IsFinite(item.EndValue ?? 0));

    private void WriteReferences(Json json, ChartDataDrawing drawing) {
        if (_chart.Annotations.Count == 0) return;
        var auto = _chart.Options.ThemeMode == ThemeMode.Auto;
        var colors = _chart.Options.Theme.Resolve(auto ? ThemeMode.Light : _chart.Options.ThemeMode);
        json.Name("refs").Open('[');
        foreach (var item in _chart.Annotations) {
            var color = item.UsesThemeColor ? colors.MutedForeground : item.Color;
            json.Open('[').Number(item.Value).Number(item.EndValue ?? item.Value).Text(item.Label)
                .Text(Paint(drawing, color, 1, item.UsesThemeColor ? SvgColorRole.Text : SvgColorRole.Any)).Number(item.EndValue.HasValue ? item.Opacity : 1);
            if (!item.ShowLabel) json.Number(1);
            json.Close(']');
        }
        json.Close(']');
    }

    // The lanes' periods are the block's own; the drawing adds the period shown, the rows' headers and summaries, and the state paints.
    private void WriteTimeline(Json json, ChartDataDrawing drawing) {
        var options = _chart.Options;
        var model = ChartStateTimelineModel.Build(_chart);
        json.Name("span").Open('[').Number(ChartDataTimeRule.Unix(model.Min) / 10d).Number(ChartDataTimeRule.Unix(model.Max) / 10d).Close(']');
        if (!options.ShowAxes || !options.XAxis.Visible) json.Name("nocols").Number(1);
        if (!options.ShowAxes || !options.YAxis.Visible) json.Name("norows").Number(1);
        if (model.HasSummary && !string.IsNullOrWhiteSpace(model.SummaryHeader)) json.Name("sh").Text(model.SummaryHeader!);
        var title = ChartTimeScale.DecorateTitle(options.XAxis, options.XAxis.Title);
        if (!string.IsNullOrWhiteSpace(title)) json.Name("at").Text(title!);
        json.Name("lanes").Open('[');
        for (var index = 0; index < model.Lanes.Count; index++) {
            json.Open('[').Number(model.LaneDepth(index));
            if (string.IsNullOrWhiteSpace(model.Lanes[index].Summary)) json.Null(); else json.Text(model.Lanes[index].Summary!);
            var before = index == 0 ? -1 : model.LaneOffset(index - 1);
            json.Open('[');
            foreach (var header in model.Groups.Where(group => group.Offset > before && group.Offset < model.LaneOffset(index)))
                json.Open('[').Number(header.Header.Depth).Text(header.Name).Close(']');
            json.Close(']').Close(']');
        }
        json.Close(']');
        var states = new List<ChartStateCategory>(model.Legend.Categories);
        foreach (var segment in model.Lanes.SelectMany(lane => lane.Segments))
            if (!states.Any(state => state.Key == segment.State.Key)) states.Add(segment.State);
        WriteStates(json, drawing, states);
        json.Name("legend").Number(ChartLegendVisibility.ForEntries(_chart, model.Legend.Categories.Count) ? model.Legend.Categories.Count : 0);
    }
}
