using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Rendering;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlChartScheduleEditingOptions {
    // SVG describes the drawing. Preserve exact source values and lanes even when their marks or captions aren't painted.
    internal static string SourceJson(Chart chart, PreparedVisual drawing, HtmlChartScheduleEditingOptions options) {
        var lanes = chart.Series.Where(options.Edits).ToArray();
        // The categories the drawing uses, and the one new items take, so an item added in the editor looks like the drawn ones.
        var categories = ChartStateCategories.Effective(chart, chart.Options.ResolvedTheme.Colors, options.NewItemCategory);
        var category = chart.Options.StateTimeline.Categories.FirstOrDefault()?.Key
            ?? lanes.SelectMany(lane => lane.GanttLaneItems.Select(item => item.Category).Concat(lane.StateTimelineSegments.Select(segment => segment.State))).FirstOrDefault() ?? "planned";
        var json = new StringBuilder("{\"category\":").Append(HtmlJsonString.Encode(category))
            .Append(",\"version\":").Append(HtmlJsonString.Encode(HtmlScheduleEditState.ScheduleVersion(lanes)))
            .Append(",\"zone\":").Append(HtmlJsonString.Encode(chart.Options.XAxis.TimeZone?.Id ?? "UTC"))
            .Append(",\"ongoing\":").Append(HtmlJsonString.Encode(chart.Options.Labels.Ongoing))
            .Append(",\"soFar\":").Append(HtmlJsonString.Encode(chart.Options.Labels.SoFar))
            .Append(",\"now\":").Append(FormatNumber(chart.Options.Gantt.Today))
            .Append(",\"fallback\":").Append(HtmlJsonString.Encode(chart.Options.ResolvedTheme.MutedText.ToCss()))
            .Append(",\"barRadius\":").Append(FormatNumber(ChartGanttLaneModel.BarRadius))
            .Append(",\"segmentRadius\":").Append(FormatNumber(ChartStateTimelineModel.SegmentRadius))
            .Append(",\"outlineWidth\":").Append(FormatNumber(ChartStateMark.OutlineWidth))
            .Append(",\"outlineDash\":").Append(HtmlJsonString.Encode(FormatNumber(ChartStateMark.OutlineDash) + " " + FormatNumber(ChartStateMark.OutlineGap)))
            .Append(",\"hatchSpacing\":").Append(FormatNumber(ChartStateCategoryLegend.HatchSpacing))
            .Append(",\"hatchWidth\":").Append(FormatNumber(ChartStateMark.PatternLineWidth))
            .Append(",\"categories\":[");
        var backdrop = ChartStateMark.Backdrop(chart);
        for (var index = 0; index < categories.Count; index++) {
            if (index > 0) json.Append(',');
            var state = categories[index];
            var mark = ChartStateMark.For(state, backdrop);
            json.Append("{\"key\":").Append(HtmlJsonString.Encode(state.Key)).Append(",\"label\":").Append(HtmlJsonString.Encode(state.Label))
                .Append(",\"fill\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.Color, mark.FillOpacity).ToCss()));
            if (mark.Outlined)
                json.Append(",\"outline\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.Color, mark.OutlineOpacity).ToCss()));
            if (mark.Lines != ChartFillPattern.None) {
                json.Append(",\"hatch\":").Append(HtmlJsonString.Encode(ChartColorMath.WithOpacity(mark.LineColor, ChartStateCategoryLegend.HatchOpacity).ToCss()));
                if (mark.Lines == ChartFillPattern.Crosshatch) json.Append(",\"crossHatch\":true");
            }
            json.Append('}');
        }
        json.Append("],\"lanes\":[");
        for (var i = 0; i < lanes.Length; i++) {
            if (i > 0) json.Append(',');
            var lane = lanes[i];
            json.Append("{\"id\":").Append(HtmlJsonString.Encode(lane.Id.Value))
                .Append(",\"label\":").Append(HtmlJsonString.Encode(lane.Name));
            if (lane.Kind == ChartSeriesKind.StateTimeline) AppendSegments(json, chart, lane);
            else if (lane.Kind == ChartSeriesKind.Gantt) AppendTask(json, chart, lane);
            else AppendLaneItems(json, lane);
            json.Append("]}");
        }
        json.Append("],\"links\":[");
        var links = chart.GanttDependencies;
        for (var i = 0; i < links.Count; i++) {
            if (i > 0) json.Append(',');
            json.Append('[').Append(HtmlJsonString.Encode(links[i].PredecessorId.Value)).Append(',').Append(HtmlJsonString.Encode(links[i].SuccessorId.Value)).Append(']');
        }
        json.Append("],\"rows\":[");
        // Retain allocated rows even when the labels or marks are hidden.
        var rowBounds = drawing.Scene.Regions.Where(region => region.Role == "schedule-lane")
            .ToDictionary(region => region.Id, region => region.Bounds);
        var hasRow = false;
        for (var index = 0; index < chart.Series.Count; index++) {
            if (!rowBounds.TryGetValue("schedule-lane-" + index.ToString(CultureInfo.InvariantCulture), out var row)) continue;
            if (hasRow) json.Append(',');
            hasRow = true;
            json.Append("{\"id\":").Append(HtmlJsonString.Encode(chart.Series[index].Id.Value))
                .Append(",\"top\":").Append(FormatNumber(row.Top)).Append(",\"bottom\":").Append(FormatNumber(row.Bottom)).Append('}');
        }
        return json.Append("]}").ToString();
    }

    private static void AppendLaneItems(StringBuilder json, ChartSeries lane) {
        json.Append(",\"items\":[");
        for (var j = 0; j < lane.GanttLaneItems.Count; j++) {
            if (j > 0) json.Append(',');
            var item = lane.GanttLaneItems[j];
            AppendRange(json, item.Start, item.End, item.Category);
            AppendAuthoredText(json, lane, j);
            if (item.Label != null) json.Append(",\"label\":").Append(HtmlJsonString.Encode(item.Label));
            json.Append('}');
        }
    }

    // Contiguous segments in one state are drawn as one mark. The editor moves them together and exports each one with its own source.
    private static void AppendSegments(StringBuilder json, Chart chart, ChartSeries lane) {
        json.Append(",\"kind\":\"state\",\"items\":[");
        var runs = ChartStateTimelineModel.Runs(lane, new ChartStateCategoryLegend(chart));
        for (var j = 0; j < runs.Count; j++) {
            if (j > 0) json.Append(',');
            var run = runs[j];
            AppendRange(json, run.Start, run.End, run.State.Key);
            // Several joined segments are described by their lane, one segment by itself.
            AppendAuthoredText(json, lane, run.SourceIndices.Count == 1 ? run.SourceIndices[0] : -1);
            json.Append(",\"point\":").Append(run.PointIndex.ToString(CultureInfo.InvariantCulture)).Append(",\"parts\":[");
            for (var k = 0; k < run.SourceIndices.Count; k++) {
                if (k > 0) json.Append(',');
                var source = run.SourceIndices[k];
                var segment = lane.StateTimelineSegments[source];
                json.Append("{\"start\":").Append(FormatNumber(segment.Start)).Append(",\"end\":").Append(FormatNumber(segment.End))
                    .Append(",\"source\":").Append(source.ToString(CultureInfo.InvariantCulture)).Append('}');
            }
            json.Append("]}");
        }
    }

    private static void AppendTask(StringBuilder json, Chart chart, ChartSeries lane) {
        json.Append(",\"kind\":\"task\",\"items\":[");
        var task = lane.GanttItems[0];
        AppendRange(json, task.Start, task.IsOpenEnded ? null : task.End, HtmlScheduleEditState.TaskCategory(task));
        AppendAuthoredText(json, lane, 0);
        json.Append(",\"progress\":").Append(FormatNumber(task.Progress));
        if (task.IsOpenEnded) json.Append(",\"fill\":").Append(HtmlJsonString.Encode(
            ChartSeriesColours.Point(lane, chart.Series.ToList().IndexOf(lane), 0, chart.Options.ResolvedTheme.Colors).ToCss()));
        json.Append('}');
    }

    // The editor describes a changed item again and keeps the name and tooltip the chart's author gave it.
    private static void AppendAuthoredText(StringBuilder json, ChartSeries lane, int index) {
        var options = lane.ObservationMarkOptions(index) ?? lane.MarkOptions;
        var name = options?.AccessibleLabel ?? (options?.Href != null ? options.Tooltip : null);
        if (name != null) json.Append(",\"name\":").Append(HtmlJsonString.Encode(name));
        if (options?.Tooltip != null) json.Append(",\"tooltip\":").Append(HtmlJsonString.Encode(options.Tooltip));
    }

    private static void AppendRange(StringBuilder json, double start, double? end, string category) =>
        json.Append("{\"start\":").Append(FormatNumber(start)).Append(",\"end\":").Append(FormatNumber(end))
            .Append(",\"category\":").Append(HtmlJsonString.Encode(category));

    private static string FormatNumber(double? value) => value?.ToString("R", CultureInfo.InvariantCulture) ?? "null";
}
