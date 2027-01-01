using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private sealed class VerticalStackCaption {
        internal VerticalStackCaption(ChartStackTotal total, string text, TextStyle style, TextMetrics metrics) { Total = total; Text = text; Style = style; Metrics = metrics; }
        internal ChartStackTotal Total { get; }
        internal string Text { get; }
        internal TextStyle Style { get; }
        internal TextMetrics Metrics { get; }
    }

    private static IReadOnlyList<VerticalStackCaption> ResolveVerticalTotals(
        Chart chart, VisualRenderContext context, VisualSceneBuilder builder, VisualThemeColors colors, ChartStackLayout stacks) {
        var captions = new List<VerticalStackCaption>();
        foreach (var total in stacks.Totals.Where(total => total.Kind == ChartSeriesKind.Bar)) {
            if (total.Value == 0) continue;
            var text = ChartNumericFormatter.FormatValue(chart.Options, total.Value);
            var style = chart.Options.DataLabelStyle.Resolve(new TextStyle {
                Font = context.FontWithWeight(context.Theme.Typography.DataLabelWeight), FontSize = context.Theme.Typography.DataLabelSize, Color = colors.Foreground
            });
            captions.Add(new VerticalStackCaption(total, text, style, builder.MeasureText(text, style)));
        }
        return captions;
    }

    private static ChartRect ReserveVerticalTotalGutters(Chart chart, ChartRect bounds,
        IReadOnlyList<VerticalStackCaption> totals, double spacing) {
        spacing = Math.Max(2, spacing);
        var top = 0d; var bottom = 0d;
        foreach (var total in totals) {
            var axis = total.Total.Axis == ChartAxisSide.Secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
            if (BarValueDirection(axis, total.Total.Value) > 0) top = Math.Max(top, total.Metrics.Height + spacing);
            else bottom = Math.Max(bottom, total.Metrics.Height + spacing);
        }
        // Retain measured space outside the value mapper rather than relying on its
        // numeric range padding. Tall or multiline fonts must leave a useful subset
        // of totals, with the same bounded overflow policy as horizontal stacks.
        return InsetVerticalLabelGutters(bounds, top, bottom, spacing);
    }

    private static void AddStackTotals(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot,
        ChartBarCoordinateMap coordinates, ChartStackLayout stacks, ChartMapper primary, ChartMapper? secondary, List<LabelPlacementRequest> labels,
        IReadOnlyList<VerticalStackCaption> captions) {
        var ordinal = 0;
        foreach (var caption in captions) {
            var total = caption.Total;
            var value = total.Value;
            var axis = total.Axis == ChartAxisSide.Secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
            var positive = BarValueDirection(axis, value) > 0;
            var mapper = total.Axis == ChartAxisSide.Secondary ? secondary! : primary;
            var layout = ResolveBarLayout(chart, context, plot, coordinates, mapper, stacks, total.SeriesIndex);
            var center = mapper.X(total.Coordinate) + layout.Offset;
            var left = center - layout.Width / 2; var right = center + layout.Width / 2;
            if (ChartHistogramBarSlot.TryResolve(chart, coordinates, stacks, total.SeriesIndex, total.PointIndex, mapper, out var histogramLeft, out var width)) {
                left = histogramLeft; right = left + width; center = left + width / 2;
            }
            var anchor = new ChartPoint(center, mapper.Y(value));
            var text = caption.Text;
            var style = caption.Style;
            var metrics = caption.Metrics;
            var availableWidth = Math.Max(0, layout.CaptionWidth - 2);
            if (!chart.Options.DataLabelStyle.FontSize.HasValue && style.EffectiveFontSize <= VisualTextFitting.MaximumOrdinaryFontSize
                && metrics.Width > availableWidth) {
                // Adjacent stack groups share a caption row. Fit automatic totals to their real stride,
                // keeping the ordinary readability floor and any explicitly authored size intact.
                var fitted = style.Clone();
                var minimum = Math.Min(style.FontSize, VisualTextFitting.MinimumOrdinaryFontSize * style.FontSize / style.EffectiveFontSize);
                fitted.FontSize = ChartTextFitting.FitFontSize(minimum, style.FontSize, size => {
                    fitted.FontSize = size;
                    return builder.MeasureText(text, fitted).Width <= availableWidth;
                });
                var fittedMetrics = builder.MeasureText(text, fitted);
                if (fittedMetrics.Width <= availableWidth) { style = fitted; metrics = fittedMetrics; }
            }
            var displayed = TextCaseTransformer.Apply(text, style.TextCase, System.Globalization.CultureInfo.InvariantCulture);
            var id = "stack-total-" + total.Axis.ToString().ToLowerInvariant() + "-" + Number(ordinal++);
            builder.AddRegion(new VisualSemanticRegion(id, "stack-total", new ChartRect(anchor.X, anchor.Y, 0, 0), displayed));
            var facts = new Dictionary<string, string> {
                ["data-cfx-x"] = Number(total.Coordinate), ["data-cfx-y"] = Number(value), ["data-cfx-label"] = displayed,
                ["data-cfx-source-total"] = Number(total.SourceValue), ["data-cfx-stack-group"] = total.Group ?? string.Empty,
                ["data-cfx-axis"] = total.Axis.ToString().ToLowerInvariant()
            };
            ChartStackLayout.AddPosition(facts, total.Position);
            using (builder.PushGroup(id, "stack-total", facts)) { }
            labels.Add(new LabelPlacementRequest(text, anchor, style, new[] {
                new LabelCandidate(0, positive ? -context.Theme.Spacing : context.Theme.Spacing, .5, positive ? 1 : 0),
                new LabelCandidate(right - anchor.X + context.Theme.Spacing, 0, 0, positive ? 0 : 1),
                new LabelCandidate(left - anchor.X - context.Theme.Spacing, 0, 1, positive ? 0 : 1)
            }, priority: 1) { AssociatedMarkId = id, MeasuredSize = metrics, Fallback = LabelFallbackRule.Drop });
        }
    }
}
