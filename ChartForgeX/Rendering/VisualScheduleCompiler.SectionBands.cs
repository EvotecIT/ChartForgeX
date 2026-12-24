using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    // A section name may take at most this share of the row-label gutter; task titles keep the rest.
    private const double SectionColumnShare = .45;
    // It may grow to this share when that lets every word of the names stay whole.
    private const double SectionWordShare = .5;
    // With a section column the row-label gutter may take this share of the chart instead of the usual one.
    private const double SectionedLabelShare = .45;

    /// <summary>The width a section column asks for, its widest name plus the gap before the task titles, and what its widest word needs.</summary>
    private static (double Name, double Word) RangeSectionWidth(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, IReadOnlyList<RangeItem> items) {
        if (!chart.Options.ShowAxes || !chart.Options.YAxis.Visible) return (0, 0);
        var style = SectionStyle(chart, context);
        var names = items.Where(item => !item.Marker).Select(item => chart.Series[item.Index].LaneGroup)
            .Where(group => !string.IsNullOrWhiteSpace(group)).Distinct().Select(group => SectionName(chart, group!)).ToArray();
        double Column(IEnumerable<string> texts) {
            var widest = texts.Select(text => builder.MeasureText(text, style).Width).DefaultIfEmpty(0).Max();
            return widest > 0 ? Math.Ceiling(widest) + context.Theme.Spacing : 0;
        }
        return (Column(names), Column(names.SelectMany(name => name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))));
    }

    /// <summary>The section column inside the final gutter. A squeezed gutter gives the section its share, or up to half for a whole word, and the titles the rest.</summary>
    private static double RangeSectionColumn(VisualRenderContext context, ChartRect viewport, ChartRect plot, (double Name, double Word) requested, double titles) {
        if (requested.Name <= 0) return 0;
        var gutter = Math.Max(0, plot.Left - viewport.Left - context.Theme.Spacing);
        return Math.Min(requested.Name, Math.Max(Math.Max(gutter * SectionColumnShare, gutter - titles), Math.Min(requested.Word, gutter * SectionWordShare)));
    }

    /// <summary>A section shows its registered lane group's label, or its own text.</summary>
    private static string SectionName(Chart chart, string group) => chart.Options.StateTimeline.Groups.Count == 0 ? group : new ChartLaneGroupPlan(chart).Path(group);

    /// <summary>
    /// Describes a section's name to the browser as a top-level lane group header. The header takes no row of its own, so a
    /// collapsed section keeps one row-height slot for its name.
    /// </summary>
    private static Dictionary<string, string>? SectionMetadata(Chart chart, VisualRenderContext context, string group, double logicalTop, double slot) {
        var metadata = new Dictionary<string, string> {
            [ChartDomRoles.LaneGroupAttribute] = group, [ChartDomRoles.LaneGroupIdAttribute] = group, [ChartDomRoles.LaneGroupLevelAttribute] = "1",
            ["data-cfx-lane-group-label"] = SectionName(chart, group),
            [ChartLaneGroupPlan.SectionSlotAttribute] = slot.ToString("0.###", CultureInfo.InvariantCulture),
            ["data-cfx-section-line"] = TextLayoutEngine.Layout("X", double.MaxValue, SectionStyle(chart, context)).Metrics.LineHeight.ToString("0.###", CultureInfo.InvariantCulture)
        };
        if (chart.Options.StateTimeline.Groups.Any(registered => registered.Id == group && registered.Collapsed)) metadata[ChartDomRoles.LaneGroupCollapsedAttribute] = "true";
        SectionRowGeometry(metadata, chart, logicalTop);
        return metadata;
    }

    private static void SectionRowGeometry(Dictionary<string, string> metadata, Chart chart, double logicalTop) {
        metadata[ChartLaneGroupPlan.RowTopAttribute] = logicalTop.ToString("0.###", CultureInfo.InvariantCulture);
        if (chart.Options.YAxis.Reversed) metadata[ChartLaneGroupPlan.RowsReversedAttribute] = "true";
    }

    private static TextStyle SectionStyle(Chart chart, VisualRenderContext context) {
        var style = VisualStateSceneTools.TickStyle(chart, context).Clone();
        style.Font = style.Font.Clone(); style.Font.Weight = Math.Max(style.Font.Weight, 600);
        return style;
    }

    private static void RangeSectionBands(Chart chart, VisualRenderContext context, VisualSceneBuilder builder,
        ChartRect viewport, ChartRect plot, IReadOnlyList<RangeItem> items, double slot, double column, bool collapsible) {
        var colors = context.Theme.Resolve(context.ThemeMode);
        var section = 0;
        for (var index = 0; index < items.Count; index++) {
            var first = items[index];
            var group = chart.Series[first.Index].LaneGroup;
            if (first.Marker || string.IsNullOrWhiteSpace(group)) continue;
            var last = first;
            while (index + 1 < items.Count && !items[index + 1].Marker && chart.Series[items[index + 1].Index].LaneGroup == group)
                last = items[++index];
            var a = ScheduleRowCenter(chart, plot, (first.Row + .5) * slot);
            var b = ScheduleRowCenter(chart, plot, (last.Row + .5) * slot);
            var fill = DiagramTheme.SectionBandFill(colors, section);
            var paint = DiagramTheme.SectionBandPaint(colors, section++);
            var band = new ChartRect(viewport.Left, Math.Min(a, b) - slot / 2, viewport.Width, Math.Abs(b - a) + slot);
            using (builder.PushGroup("gantt-section-" + section, "gantt-section", new Dictionary<string, string> { ["data-section"] = group! })) {
                builder.Rect(band, fill, role: "gantt-section-band", paint: VisualChartPaint.Fill(paint));
                if (column <= 0) continue;
                using (collapsible ? builder.PushGroup(null, null, SectionMetadata(chart, context, group!, plot.Top + first.Row * slot, slot)) : null)
                    SectionLabel(chart, context, builder, SectionName(chart, group!), new ChartRect(viewport.Left, band.Top, column, band.Height), section);
            }
        }
    }

    /// <summary>Names a section once, beside its band; a narrow column wraps the name at whole words, or shortens it when a word is wider.</summary>
    /// <remarks>The name is fitted without the gap before the task titles but may run into it, so a browser whose font is a
    /// little wider than the measured one doesn't cut off the last letter.</remarks>
    private static void SectionLabel(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, string name, ChartRect bounds, int section) {
        var style = SectionStyle(chart, context);
        var width = Math.Max(1, bounds.Width - context.Theme.Spacing);
        var wrapped = TextLayoutEngine.Layout(name, width, style);
        string? displayed;
        if (wrapped.Lines.Count > 1 && WrapsWholeWords(name, wrapped) && wrapped.Metrics.Height <= bounds.Height)
            displayed = string.Join("\n", wrapped.Lines.Select(line => line.Text));
        else {
            // A large font shrinks before the name is shortened. Nothing else on the page shows this name, so even a short
            // beginning is better than none.
            style = VisualTextFitting.FitOversized(builder, style, bounds.Height, fitted => {
                var metrics = builder.MeasureText(name, fitted);
                return metrics.Width <= width && metrics.Height <= bounds.Height;
            });
            displayed = ChartTextFitting.FitEnd(name, width, text => builder.MeasureText(text, style).Width, "…", 1);
        }
        if (displayed.Length == 0) displayed = null;
        VisualStateSceneTools.Text(builder, name, bounds, style, "gantt-section-label", "gantt-section-label-" + section, displayedText: displayed);
    }
}
