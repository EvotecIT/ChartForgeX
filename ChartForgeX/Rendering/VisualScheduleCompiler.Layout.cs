using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    // Room for a browser font that runs wider than the measured one.
    private const double CaptionSlack = 1.5;

    private static ScheduleLayout LaneLayout(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect viewport,
        IEnumerable<string> names, IEnumerable<string?> summaries, bool hasSummary, bool now, IReadOnlyList<double> ticks, Func<double, string> format, bool hasFixedTicks = false,
        double units = 0, double leadingWidth = 0) {
        if (chart.IsStrip) return new ScheduleLayout(viewport, false, viewport.Right, 0, viewport,
            VisualStateSceneTools.TickStyle(chart, context), format, hasFixedTicks);
        var cache = new Dictionary<double, string>(); var originalFormat = format;
        string Format(double value) {
            if (!cache.TryGetValue(value, out var text)) cache.Add(value, text = originalFormat(value));
            return text;
        }
        format = Format;
        var style = VisualStateSceneTools.TickStyle(chart, context); var gap = context.Theme.Spacing;
        style = VisualAxisText.FitOversized(builder, style, new ChartRect(0, 0, viewport.Width * .25, Math.Max(0, viewport.Height * .25 - gap)), ticks.Select(format).ToArray(), chart.Options.XAxis.LabelAngle);
        var lineHeight = builder.MeasureText("Mg", style).Height;
        var hasRowState = chart.Series.Any(series => HasRowState(series.RowOptions));
        var rowStyle = hasRowState ? EmphasizedRowStyle(style) : style;
        var nameWidth = names.Select(name => builder.MeasureText(name, rowStyle).Width).DefaultIfEmpty(0).Max() + (hasRowState ? 6 : 0) + leadingWidth;
        var summaryWidth = summaries.Select(summary => builder.MeasureText(summary ?? string.Empty, rowStyle).Width).DefaultIfEmpty(0).Max();
        // A whole-pixel reserve keeps right-edge subtraction from undercutting fractional measured advances.
        summaryWidth = Math.Ceiling(Math.Max(summaryWidth, builder.MeasureText(chart.Options.StateTimeline.SummaryHeader ?? string.Empty, style).Width));
        var angle = Math.Max(-80, Math.Min(80, chart.Options.XAxis.LabelAngle));
        var tickHeight = ticks.Select(tick => VisualAxisText.RotatedMetrics(builder.MeasureText(format(tick), style), angle).Height).DefaultIfEmpty(lineHeight).Max();
        var axisTitleStyle = chart.Options.AxisTitleStyle.Resolve(new TextStyle {
            Font = context.FontWithWeight(context.Theme.Typography.AxisTitleWeight), FontSize = context.Theme.Typography.AxisTitleSize, Color = context.Theme.Resolve(context.ThemeMode).MutedForeground
        });
        var axisTitle = ChartTimeScale.DecorateTitle(chart.Options.XAxis, chart.Options.XAxis.Title);
        axisTitleStyle = VisualAxisText.FitOversized(builder, axisTitleStyle, new ChartRect(0, 0, viewport.Width, viewport.Height * .15), new[] { axisTitle });
        var axisTitleHeight = builder.MeasureText(axisTitle, axisTitleStyle).Height;
        var top = now || chart.Options.YAxis.Title.Length > 0 ? Math.Min(viewport.Height * .15, lineHeight + gap) : 0;
        // A rotated ordinary caption needs its complete footprint, including the text beyond a quarter-width estimate.
        // Leave the title and a nonempty plotting lane intact; uncontainable captions retain semantics without clipped paint.
        var titleReserve = axisTitle.Length > 0 ? axisTitleHeight + gap : 0;
        var axisReserve = Math.Min(tickHeight + gap, Math.Max(0, viewport.Height - top - titleReserve - 1));
        var plot = ChartStateTimelineModel.LanePlotArea(chart, viewport, hasSummary, chart.Options.StateTimeline.SummaryHeader,
            nameWidth, summaryWidth, lineHeight, 0, top, axisReserve, axisTitleHeight + gap,
            // A leading section column shares the gutter with the row titles, so the gutter may grow a little.
            leadingWidth > 0 ? SectionedLabelShare : ChartStateTimelineModel.LabelColumnShare);
        var plotLeft = Math.Min(viewport.Right, plot.Left); var plotTop = Math.Min(viewport.Bottom, plot.Top);
        plot = new ChartRect(plotLeft, plotTop, Math.Max(0, Math.Min(viewport.Right, plot.Right) - plotLeft), Math.Max(0, Math.Min(viewport.Bottom, plot.Bottom) - plotTop));
        // Design rule 10: rows keep a fixed slot; the time axis follows the last row instead of the canvas bottom.
        // A very short schedule keeps three rows of height so markers, captions and outside labels still have room.
        if (units > 0) plot = new ChartRect(plot.Left, plot.Top, plot.Width, Math.Min(plot.Height, Math.Max(units, ChartRowDensity.MinimumScheduleRows) * ChartRowDensity.MaximumRow));
        var summaryLeft = hasSummary ? Math.Min(viewport.Right, plot.Right + ChartStateTimelineModel.ColumnGap) : viewport.Right;
        plot = ScheduleEndGutters(chart, builder, viewport, plot, ticks, format, style);
        return new ScheduleLayout(plot, hasSummary, summaryLeft, axisReserve, viewport, style, format, hasFixedTicks);
    }

    private static void Axis(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect viewport, ScheduleLayout layout,
        IReadOnlyList<double> ticks, Func<double, double> project, Func<double, string> format, double? minimum = null, double? maximum = null,
        double? calendarAnchor = null) {
        var colors = context.Theme.Resolve(context.ThemeMode); var plot = layout.Plot;
        var style = layout.TickStyle; var gap = context.Theme.Spacing;
        format = layout.FormatTick;
        ticks = ScheduleTicks(chart, context, builder, ticks, project, format, style, layout.HasFixedTicks, minimum, maximum, calendarAnchor);
        if (!layout.HasFixedTicks && chart.Options.XAxis.Labels.Count == 0 && chart.Options.XAxis.LabelDensity != ChartLabelDensity.All)
            style = GeneratedScheduleTickStyle(chart, context, builder, ticks, project, format, style);
        builder.DataProjection = builder.DataProjection?.WithDisplayTicks(ticks.Select(value => new ChartAxisLabel(value, format(value))).ToArray(), formatX: format);
        var grid = chart.Options.ResolvePreparedGridLineStyle();
        var gridWidth = chart.Options.HasPreparedGridStrokeWidth ? grid.StrokeWidth : context.Theme.GridStrokeWidth;
        var dash = grid.Dash > 0 && grid.Gap > 0 ? new[] { grid.Dash, grid.Gap } : null;
        for (var index = 0; index < ticks.Count; index++) {
            var x = project(ticks[index]);
            // Schedules read time across: tick guides are their value gridlines (design rule 2).
            if (chart.Options.ShowGrid && grid.ShowVerticalLines)
                builder.Line(x, plot.Top, x, plot.Bottom, colors.Border.WithOpacity(grid.VerticalOpacity), gridWidth, "schedule-grid", dash: dash,
                    paint: VisualChartPaint.Stroke(SvgPaint.Of(colors.Border, SvgColorRole.Grid).WithOpacity(colors.Border.WithOpacity(grid.VerticalOpacity), grid.VerticalOpacity)));
        }
        if (chart.Options.ShowAxes && chart.Options.XAxis.Visible) {
            TickLabels(chart, context, builder, viewport, layout, ticks, project, format, style);
            if (chart.Options.XAxis.ShowLine) builder.Line(plot.Left, plot.Bottom, plot.Right, plot.Bottom, colors.Border, context.Theme.AxisStrokeWidth, "schedule-axis", paint: VisualChartPaint.Stroke(colors.Border, SvgColorRole.Axis));
            var title = ChartTimeScale.DecorateTitle(chart.Options.XAxis, chart.Options.XAxis.Title);
            var titleStyle = chart.Options.AxisTitleStyle.Resolve(new TextStyle { Font = context.FontWithWeight(context.Theme.Typography.AxisTitleWeight), FontSize = context.Theme.Typography.AxisTitleSize, Color = colors.MutedForeground });
            var (titleLeft, titleWidth) = (plot.Left, plot.Width);
            if (chart.Options.XAxis.CaptionNamesTimeZone && title.Length > 0 && builder.MeasureText(title, titleStyle).Width * CaptionSlack > plot.Width) {
                // The only place that names the zone: let it run beside the plot, centred on it as far as the chart allows.
                titleWidth = Math.Min(viewport.Width, builder.MeasureText(title, titleStyle).Width * CaptionSlack);
                titleLeft = Math.Max(viewport.Left, Math.Min(viewport.Right - titleWidth, plot.Left + plot.Width / 2 - titleWidth / 2));
            }
            VisualStateSceneTools.Text(builder, title, new ChartRect(titleLeft, plot.Bottom + layout.AxisReserve, titleWidth, Math.Max(0, viewport.Bottom - plot.Bottom - layout.AxisReserve)),
                titleStyle, "schedule-x-axis-title", "schedule-x-title", TextAlignment.Center);
        }
        if (chart.Options.ShowAxes && chart.Options.YAxis.Visible && chart.Options.YAxis.Title.Length > 0)
            VisualStateSceneTools.Text(builder, chart.Options.YAxis.Title, new ChartRect(viewport.Left, viewport.Top, Math.Max(0, plot.Left - viewport.Left), Math.Max(0, plot.Top - viewport.Top)),
                chart.Options.AxisTitleStyle.Resolve(style), "schedule-y-axis-title", "schedule-y-title");
        if (layout.HasSummary && !string.IsNullOrWhiteSpace(chart.Options.StateTimeline.SummaryHeader))
            VisualStateSceneTools.Text(builder, chart.Options.StateTimeline.SummaryHeader!, new ChartRect(layout.SummaryLeft, viewport.Top,
                Math.Max(0, viewport.Right - layout.SummaryLeft), Math.Max(0, plot.Top - viewport.Top)), style, "lane-summary-header", "schedule-summary-header", TextAlignment.Right,
                shrink: (chart.Options.TickLabelStyle.FontSize ?? context.Theme.Typography.AxisSize) > VisualTextFitting.MaximumOrdinaryFontSize);
    }

    private static void LaneText(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect viewport, ScheduleLayout layout,
        string name, string? summary, double top, double height, int index, string? group = null, double pitch = 0, double leading = 0, double? rowTop = null, int depth = 0, bool section = false) {
        var style = VisualStateSceneTools.TickStyle(chart, context); var plot = layout.Plot; var gap = context.Theme.Spacing;
        var hasCollapseGeometry = rowTop.HasValue && (section || chart.Options.StateTimeline.Groups.Count > 0);
        if (chart.Options.ShowGrid) {
            var grid = chart.Options.ResolvePreparedGridLineStyle();
            // Schedules draw no row rules by default; an explicitly authored grid style keeps them.
            if (grid.ShowHorizontalLines && chart.Options.HasExplicitGridLineStyle) {
                using var gridRow = hasCollapseGeometry ? builder.PushGroup(null, null, LaneMetadata(chart, index, null)) : null;
                builder.Line(plot.Left, top + height / 2, plot.Right, top + height / 2,
                    context.Theme.Resolve(context.ThemeMode).Border.WithOpacity(grid.HorizontalOpacity), chart.Options.HasPreparedGridStrokeWidth ? grid.StrokeWidth : context.Theme.GridStrokeWidth,
                    "schedule-row-grid", dash: grid.Dash > 0 && grid.Gap > 0 ? new[] { grid.Dash, grid.Gap } : null,
                    paint: VisualChartPaint.Stroke(SvgPaint.Of(context.Theme.Resolve(context.ThemeMode).Border, SvgColorRole.Grid)
                        .WithOpacity(context.Theme.Resolve(context.ThemeMode).Border.WithOpacity(grid.HorizontalOpacity), grid.HorizontalOpacity)));
            }
        }
        // Hosts attach lane links and filters through this documented row group (ChartDomRoles).
        var showName = chart.Options.ShowAxes && chart.Options.YAxis.Visible && !string.IsNullOrWhiteSpace(name);
        var summaryText = summary ?? string.Empty;
        var showSummary = layout.HasSummary && !string.IsNullOrWhiteSpace(summaryText);
        if (!showName && !showSummary && !hasCollapseGeometry) return;
        var state = chart.Series[index].RowOptions;
        var emphasized = (showName || showSummary) && HasRowState(state);
        if (emphasized) {
            ScheduleRowState(chart, context, builder, viewport, plot, top, height, pitch, index, state!);
            style = EmphasizedRowStyle(style);
        }
        using var row = builder.PushGroup("schedule-lane-row-" + index, ChartDomRoles.ScheduleRow, LaneMetadata(chart, index, group, rowTop, section));
        if (showName) {
            var inset = (emphasized ? 6 : 0) + leading;
            var columnWidth = Math.Max(0, plot.Left - viewport.Left - gap - inset);
            // Leave at least a third of the column for names and give short labels more room in narrow charts.
            var reserved = Math.Max(columnWidth / 3, 2 * ChartRowText.MinimumFontSize);
            var indent = Math.Min(LaneIndent(depth), Math.Max(0, columnWidth - reserved));
            inset += indent;
            var alignment = depth > 0 ? TextAlignment.Left : TextAlignment.Right;
            var labelWidth = columnWidth - indent;
            var labelStyle = ChartRowText.Style(builder, style, name, height, labelWidth);
            var wrapped = TextLayoutEngine.Layout(name, Math.Max(1, labelWidth), labelStyle);
            var captionHeight = pitch > 0 ? Math.Max(height, pitch) : height;
            // A narrow gutter must not split a word across lines. Use the readable floor
            // for the complete name first; otherwise the name shortens on one line.
            if (wrapped.Lines.Count > 1 && !WrapsWholeWords(name, wrapped)) {
                var floor = labelStyle.Clone(); floor.FontSize = Math.Min(labelStyle.EffectiveFontSize, ChartRowText.MinimumFontSize);
                var refit = TextLayoutEngine.Layout(name, Math.Max(1, labelWidth), floor);
                if (WrapsWholeWords(name, refit) && refit.Metrics.Height <= captionHeight) { labelStyle = floor; wrapped = refit; }
                else wrapped = TextLayoutEngine.Layout(name, 1e6, labelStyle);
            }
            if (wrapped.Lines.Count > 1 && wrapped.Metrics.Height <= captionHeight) {
                var displayed = string.Join("\n", wrapped.Lines.Select(line => line.Text));
                VisualStateSceneTools.Text(builder, name, new ChartRect(viewport.Left + inset, top + (height - captionHeight) / 2, labelWidth, captionHeight), labelStyle,
                    ChartDomRoles.ScheduleRowLabel, "schedule-row-" + index, alignment, displayedText: displayed);
            } else {
                var fittedName = ChartTextFitting.TrimEnd(name, labelStyle.EffectiveFontSize, labelWidth,
                    (text, _) => builder.MeasureText(text, labelStyle).Width);
                if (fittedName.Length == 0) fittedName = name;
                VisualStateSceneTools.Text(builder, name, ChartRowText.Bounds(builder, labelStyle, fittedName, viewport.Left + inset, labelWidth, top, height, pitch), labelStyle,
                    ChartDomRoles.ScheduleRowLabel, "schedule-row-" + index, alignment, displayedText: fittedName);
            }
        }
        if (showSummary) {
            var summaryStyle = ChartRowText.Style(builder, style, summaryText, height, Math.Max(0, viewport.Right - layout.SummaryLeft));
            VisualStateSceneTools.Text(builder, summaryText, ChartRowText.Bounds(builder, summaryStyle, summaryText, layout.SummaryLeft, Math.Max(0, viewport.Right - layout.SummaryLeft), top, height, pitch), summaryStyle,
                ChartDomRoles.LaneSummary, "schedule-summary-" + index, TextAlignment.Right);
        }
    }

    private static bool WrapsWholeWords(string text, TextLayout layout) =>
        string.Join(" ", layout.Lines.Select(line => line.Text.Trim())) == string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void GroupHeader(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartLaneGroupHeader header, double left, double width, double top, double height,
        string role, string id) {
        // Nested levels step right so a site, its services and their hosts read as an outline.
        var indent = Math.Min(header.Depth * ChartLaneGroupPlan.LevelIndent, Math.Max(0, width / 3));
        GroupHeader(chart, context, builder, header.Label, left + indent, width - indent, top, height, role, id);
    }

    private static void GroupHeader(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, string name, double left, double width, double top, double height,
        string role, string id) {
        var style = ChartRowText.Style(builder, VisualStateSceneTools.TickStyle(chart, context), name, height, width).Clone();
        style.Font = style.Font.Clone(); style.Font.Weight = Math.Max(style.Font.Weight, 600);
        VisualStateSceneTools.Text(builder, name, ChartRowText.Bounds(builder, style, name, left, width, top, height, height), style, role, id);
    }

    private static void Now(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ScheduleLayout layout, double x, double now) {
        var colors = context.Theme.Resolve(context.ThemeMode); var plot = layout.Plot;
        var strokeStyle = chart.Options.Gantt.TodayStyle;
        var stroke = VisualReferenceStroke.Paint(strokeStyle, colors.Status.Critical.Fill, SvgColorRole.Status, out var strokeColor);
        using (builder.PushGroup("schedule-now", "gantt-now", new Dictionary<string, string> { ["data-cfx-value"] = VisualStateSceneTools.Number(now) }))
        using (builder.PushClip(plot))
            builder.Line(x, plot.Top, x, plot.Bottom, strokeColor, TodayWidth(chart, context), "gantt-now-line",
                dash: strokeStyle?.ResolveDash(new[] { 4d, 3d }) ?? new[] { 4d, 3d }, paint: stroke);
        if (chart.IsStrip) return;
        var style = VisualStateSceneTools.TickStyle(chart, context);
        var availableHeight = Math.Max(0, plot.Top - layout.Viewport.Top - 4);
        style = VisualAxisText.FitOversized(builder, style, new ChartRect(0, 0, plot.Width, availableHeight), new[] { chart.Options.Labels.Now });
        var measured = builder.MeasureText(chart.Options.Labels.Now, style);
        var width = Math.Min(plot.Width, measured.Width + 4); var left = Math.Max(plot.Left, Math.Min(plot.Right - width, x - width / 2));
        VisualStateSceneTools.Text(builder, chart.Options.Labels.Now, new ChartRect(left, Math.Max(layout.Viewport.Top, plot.Top - measured.Height - 4), width, Math.Min(availableHeight, measured.Height)), style,
            "gantt-now-label", "schedule-now-label", TextAlignment.Center);
    }

    private static void DataLabel(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartSeries series, int index,
        string text, ChartRect bounds, ChartRect viewport, VisualThemeColors colors, Func<double, ChartColorBlend> markInk) {
        if (!(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false))) return;
        var placement = series.DataLabelPlacement ?? chart.Options.DataLabels.Placement;
        var inside = placement is ChartDataLabelPlacement.Auto or ChartDataLabelPlacement.Center or ChartDataLabelPlacement.Inside;
        var ink = markInk(bounds.Left + bounds.Width / 2);
        var style = VisualStateSceneTools.DataStyle(chart, context, series, index, ink.Color);
        var measured = builder.MeasureText(text, style); var gap = context.Theme.Spacing / 2;
        if (inside) {
            var inner = new ChartRect(bounds.Left + 3, bounds.Top, Math.Max(0, bounds.Width - 6), bounds.Height);
            style = VisualTextFitting.FitOversized(builder, style, inner.Height, fitted => {
                var metrics = builder.MeasureText(text, fitted); return metrics.Width <= inner.Width && metrics.Height <= inner.Height;
            });
            measured = builder.MeasureText(text, style);
            if (measured.Width <= inner.Width && measured.Height <= inner.Height) {
                VisualStateSceneTools.Text(builder, text, inner, style, "data-label", VisualStateSceneTools.SourceId(chart.IndexOfSeries(series), index) + "-label", TextAlignment.Center,
                    paint: VisualStateSceneTools.DataPaint(chart, series, index, style, ink.Paint));
                return;
            }
            return;
        }
        var width = Math.Min(viewport.Width, measured.Width); var height = Math.Min(viewport.Height, measured.Height);
        var left = bounds.Left + (bounds.Width - width) / 2; var top = bounds.Top - gap - height;
        if (placement == ChartDataLabelPlacement.Below) top = bounds.Bottom + gap;
        if (placement == ChartDataLabelPlacement.Left) { left = bounds.Left - width - gap; top = bounds.Top + (bounds.Height - height) / 2; }
        if (placement is ChartDataLabelPlacement.Right or ChartDataLabelPlacement.Outside) { left = bounds.Right + gap; top = bounds.Top + (bounds.Height - height) / 2; }
        left = Math.Max(viewport.Left, Math.Min(viewport.Right - width, left)); top = Math.Max(viewport.Top, Math.Min(viewport.Bottom - height, top));
        // A label beside the mark is ordinary text on the plot. One the viewport pushed back onto the mark goes inside it where it
        // fits, rather than across its edge, and contrasts with its fill.
        if (left < bounds.Right && left + width > bounds.Left && top < bounds.Bottom && top + height > bounds.Top && width <= bounds.Width - 6 && height <= bounds.Height) {
            left = Math.Max(bounds.Left + 3, Math.Min(bounds.Right - 3 - width, left)); top = Math.Max(bounds.Top, Math.Min(bounds.Bottom - height, top));
        }
        var center = new ChartPoint(left + width / 2, top + height / 2);
        var onMark = center.X >= bounds.Left && center.X <= bounds.Right && center.Y >= bounds.Top && center.Y <= bounds.Bottom;
        ink = onMark ? markInk(center.X) : ChartColorBlend.Solid(colors.Foreground, SvgColorRole.Text);
        style = VisualStateSceneTools.DataStyle(chart, context, series, index, ink.Color);
        if (!onMark && placement is (ChartDataLabelPlacement.Left or ChartDataLabelPlacement.Right or ChartDataLabelPlacement.Outside))
            VisualStateSceneTools.Connector(builder, chart.Options, new ChartPoint(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2),
                center, colors.MutedForeground);
        VisualStateSceneTools.Text(builder, text, new ChartRect(left, top, width, height), style, "data-label",
            VisualStateSceneTools.SourceId(chart.IndexOfSeries(series), index) + "-label", TextAlignment.Center, paint: VisualStateSceneTools.DataPaint(chart, series, index, style, ink.Paint));
    }

    private sealed class ScheduleLayout {
        internal ScheduleLayout(ChartRect plot, bool hasSummary, double summaryLeft, double axisReserve, ChartRect viewport, TextStyle tickStyle, Func<double, string> formatTick, bool hasFixedTicks) {
            Plot = plot; HasSummary = hasSummary; SummaryLeft = summaryLeft; AxisReserve = axisReserve; Viewport = viewport;
            TickStyle = tickStyle; FormatTick = formatTick; HasFixedTicks = hasFixedTicks;
        }
        internal ChartRect Plot { get; } internal bool HasSummary { get; } internal double SummaryLeft { get; } internal double AxisReserve { get; }
        internal ChartRect Viewport { get; }
        internal TextStyle TickStyle { get; }
        internal Func<double, string> FormatTick { get; }
        internal bool HasFixedTicks { get; }
    }
}
