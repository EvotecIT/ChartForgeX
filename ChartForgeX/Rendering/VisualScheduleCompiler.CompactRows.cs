using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    private const double CompactCaptionPadding = 2;

    /// <summary>Consecutive tasks of one section, in source order. Vertical markers take no row and don't split a section.</summary>
    private static IEnumerable<IReadOnlyList<RangeItem>> SectionRuns(Chart chart, IEnumerable<RangeItem> items) {
        var run = new List<RangeItem>();
        foreach (var item in items) {
            if (item.Marker) continue;
            if (run.Count > 0 && chart.Series[run[0].Index].LaneGroup != chart.Series[item.Index].LaneGroup) { yield return run; run = new List<RangeItem>(); }
            run.Add(item);
        }
        if (run.Count > 0) yield return run;
    }

    /// <summary>Puts each task on the first row of its section that is free when the task starts, and returns the row count.</summary>
    private static int PackRangeRows(Chart chart, IReadOnlyList<RangeItem> items) {
        var rows = 0;
        foreach (var run in SectionRuns(chart, items)) {
            var ends = new List<double>(); var instants = new List<bool>();
            foreach (var item in run.OrderBy(item => item.Start).ThenBy(item => item.Index)) {
                // An item that starts where a milestone stands would cover it.
                var instant = item.End == item.Start; var row = 0;
                while (row < ends.Count && (item.Start < ends[row] || instants[row] && item.Start == ends[row])) row++;
                if (row == ends.Count) { ends.Add(item.End); instants.Add(instant); } else { ends[row] = item.End; instants[row] = instant; }
                item.Row = rows + row;
            }
            rows += ends.Count;
        }
        return rows;
    }

    /// <summary>Places every task name on its bar when it fits, otherwise beside it, and shortens it on the bar as a last resort.</summary>
    private static Dictionary<int, PlacedLabel> CompactCaptions(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot,
        IReadOnlyList<(RangeItem Item, ChartRect Bounds)> marks, ChartValueFormat completion) {
        var captions = new Dictionary<int, PlacedLabel>();
        var obstacles = marks.Select(mark => new LabelObstacle(VisualStateSceneTools.SourceId(mark.Item.Index, 0), mark.Bounds)).ToList();
        var requests = marks.Select(mark => {
            var series = chart.Series[mark.Item.Index]; var style = VisualStateSceneTools.TickStyle(chart, context); var text = series.Name;
            if (series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false)) text += " \u00b7 " + (series.PreparedLabel(0) ?? completion.Format(mark.Item.Progress));
            var fits = !mark.Item.Milestone && builder.MeasureText(text, style).Width + CompactCaptionPadding * 2 <= mark.Bounds.Width;
            var gap = context.Theme.Spacing / 2; var anchor = new ChartPoint(mark.Bounds.Left + mark.Bounds.Width / 2, mark.Bounds.Top + mark.Bounds.Height / 2);
            return new LabelPlacementRequest(text, anchor, style, fits ? new[] { new LabelCandidate(0, 0, .5, .5) }
                : new[] { new LabelCandidate(mark.Bounds.Width / 2 + gap, 0, 0, .5), new LabelCandidate(-mark.Bounds.Width / 2 - gap, 0, 1, .5) }) {
                AssociatedMarkId = VisualStateSceneTools.SourceId(mark.Item.Index, 0), Padding = CompactCaptionPadding, Fallback = LabelFallbackRule.Drop,
                MinimumFontSize = ChartRowText.MinimumFontSize
            };
        }).ToArray();
        var service = new LabelPlacementService(); var placed = service.Place(requests, plot, obstacles, 2, builder.MeasureText);
        for (var index = 0; index < marks.Count; index++) if (!placed[index].IsDropped) obstacles.Add(new LabelObstacle("caption-" + index, placed[index].Bounds));
        var shortened = false;
        for (var index = 0; index < marks.Count; index++) {
            var label = placed[index];
            if (label.IsDropped && !marks[index].Item.Milestone) {
                var request = requests[index];
                label = service.Place(new[] { new LabelPlacementRequest(request.Text, request.Anchor, request.Style, new[] { new LabelCandidate(0, 0, .5, .5) }) {
                    AssociatedMarkId = request.AssociatedMarkId, Padding = request.Padding, Fallback = LabelFallbackRule.EllipsisThenDrop,
                    MinimumFontSize = request.MinimumFontSize, Bounds = marks[index].Bounds
                } }, plot, obstacles, 2, builder.MeasureText)[0];
            }
            shortened |= label.IsDropped || label.IsEllipsized;
            captions.Add(marks[index].Item.Index, label);
        }
        if (shortened) builder.AddDiagnostic(new VisualDiagnostic("schedule.data-label-overflow",
            "Some task names were shortened or left out because the shared row has no room for them; their marks still carry the full names."));
        return captions;
    }

    private static void CompactCaption(Chart chart, VisualSceneBuilder builder, ChartSeries series, string id, PlacedLabel label, ChartRect mark,
        VisualThemeColors colors, Func<double, ChartColorBlend> markInk) {
        builder.AddRegion(new VisualSemanticRegion(id + "-caption", ChartDomRoles.ScheduleRowLabel, label.IsDropped ? mark : label.Bounds, series.Name));
        if (label.IsDropped) return;
        var inside = LabelPlacementService.Contains(mark, label.Bounds);
        var style = label.Style.Clone(); var ink = inside ? markInk(label.Bounds.Left + label.Bounds.Width / 2) : ChartColorBlend.Solid(colors.Foreground, SvgColorRole.Text);
        style.Color = chart.Options.TickLabelStyle.Color ?? ink.Color; style.Alignment = TextAlignment.Left;
        builder.Text(label.Text, label.Bounds.Left + CompactCaptionPadding, label.Bounds.Top + CompactCaptionPadding + builder.TextAscent(style), style,
            role: ChartDomRoles.ScheduleRowLabel, id: id + "-caption", paint: chart.Options.TickLabelStyle.Color.HasValue ? null : ink.Paint);
    }
}
