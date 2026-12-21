using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

/// <summary>Native state marks and measured text shared by matrix and lane producers.</summary>
internal static class VisualStateSceneTools {
    internal static TextStyle TickStyle(Chart chart, VisualRenderContext context) => chart.Options.TickLabelStyle.Resolve(new TextStyle {
        Font = context.FontWithWeight(context.Theme.Typography.TickWeight), FontSize = context.Theme.Typography.AxisSize, Color = context.Theme.Resolve(context.ThemeMode).MutedForeground
    });

    internal static TextStyle DataStyle(Chart chart, VisualRenderContext context, ChartSeries series, int index, ChartColor color) {
        var style = series.DataLabelStyle.Resolve(chart.Options.DataLabelStyle.Resolve(new TextStyle {
            Font = context.FontWithWeight(context.Theme.Typography.DataLabelWeight), FontSize = context.Theme.Typography.DataLabelSize, Color = color
        }));
        return index >= 0 && index < series.PointDataLabelStyles.Count && series.PointDataLabelStyles[index] != null
            ? series.PointDataLabelStyles[index]!.Resolve(style) : style;
    }

    internal static ChartColor SeriesColor(ChartSeries series, int index, VisualThemeColors colors) => ChartSeriesColours.Resolve(series, index, colors);

    internal static SvgPaint DataPaint(Chart chart, ChartSeries series, int index, TextStyle style, SvgPaint? defaultPaint = null) =>
        chart.Options.DataLabelStyle.Color.HasValue || series.DataLabelStyle.Color.HasValue
            || index >= 0 && index < series.PointDataLabelStyles.Count && series.PointDataLabelStyles[index]?.Color != null
            ? VisualChartPaint.Text(style) : defaultPaint ?? SvgPaint.Literal(style.Color);

    internal static string Value(Chart chart, ChartSeries series, int index, double value) =>
        index >= 0 && index < series.PreparedLabels.Count && series.PreparedLabels[index] != null
            ? series.PreparedLabels[index]! : ChartNumericFormatter.FormatValue(chart.Options, value);

    internal static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    internal static string SourceId(int series, int point) => "series-" + series.ToString(CultureInfo.InvariantCulture) + "-point-" + point.ToString(CultureInfo.InvariantCulture);

    internal static IDisposable Mark(VisualSceneBuilder builder, string id, string role, ChartRect bounds, string label,
        Dictionary<string, string>? metadata = null, string? href = null) {
        builder.AddRegion(new VisualSemanticRegion(id, role, bounds, label));
        metadata ??= new Dictionary<string, string>();
        metadata["aria-label"] = label;
        metadata["role"] = "img";
        return new MarkScope(builder.PushGroup(id, role, metadata), href == null
            ? builder.PushTooltip(label) : builder.PushLink(href, role: role + "-link", tooltip: label));
    }

    internal static void StateRect(VisualSceneBuilder builder, ChartRect bounds, ChartStateCategory state,
        VisualThemeColors colors, double radius, string role) {
        StateRect(builder, bounds, ChartStateMark.For(state, colors.Background), radius, role);
    }

    internal static void StateRect(VisualSceneBuilder builder, ChartRect bounds, ChartStateMark mark, double radius, string role) {
        var fill = ChartColorMath.WithOpacity(mark.Color, mark.FillOpacity);
        builder.Rect(bounds, fill, radius: radius, role: role,
            paint: VisualChartPaint.Fill(SvgPaint.Of(mark.Color, SvgColorRole.Status).WithOpacity(fill, mark.FillOpacity)));
        // The same clipped numeric contour drives patterns and outline dashes in both backends.
        StateLines(builder, RoundedRect(bounds, radius), mark, role);
    }

    internal static ChartPath Diamond(ChartRect bounds) {
        double x = bounds.Left + bounds.Width / 2, y = bounds.Top + bounds.Height / 2;
        return new ChartPath(new[] { ChartPathCommand.MoveTo(x, bounds.Top), ChartPathCommand.LineTo(bounds.Right, y), ChartPathCommand.LineTo(x, bounds.Bottom), ChartPathCommand.LineTo(bounds.Left, y) });
    }

    /// <summary>Draws a state in a closed shape, with the fill, outline and pattern its bars have.</summary>
    internal static void StateShape(VisualSceneBuilder builder, ChartPath path, ChartStateMark mark, string role) {
        var fill = ChartColorMath.WithOpacity(mark.Color, mark.FillOpacity);
        builder.Path(path, fill, role: role, close: true, paint: VisualChartPaint.Fill(SvgPaint.Of(mark.Color, SvgColorRole.Status).WithOpacity(fill, mark.FillOpacity)));
        StateLines(builder, path, mark, role);
    }

    private static void StateLines(VisualSceneBuilder builder, ChartPath path, ChartStateMark mark, string role) {
        if (mark.Outlined) builder.Path(path, stroke: ChartColorMath.WithOpacity(mark.Color, mark.OutlineOpacity), strokeWidth: ChartStateMark.OutlineWidth,
            role: role + "-outline", close: true, dash: new[] { ChartStateMark.OutlineDash, ChartStateMark.OutlineGap }, cap: VisualStrokeCap.Butt,
            paint: VisualChartPaint.Stroke(SvgPaint.Of(mark.Color, SvgColorRole.Status).WithOpacity(ChartColorMath.WithOpacity(mark.Color, mark.OutlineOpacity), mark.OutlineOpacity)));
        builder.Pattern(path, mark.Lines, ChartColorMath.WithOpacity(mark.LineColor, ChartStateCategoryLegend.HatchOpacity),
            ChartStateCategoryLegend.HatchSpacing, ChartStateMark.PatternLineWidth, role + "-hatch",
            SvgPaint.Of(mark.LineColor, SvgColorRole.Surface).WithOpacity(ChartColorMath.WithOpacity(mark.LineColor, ChartStateCategoryLegend.HatchOpacity), ChartStateCategoryLegend.HatchOpacity));
    }

    internal static Dictionary<string, string> StateMetadata(Chart chart, ChartStateCategory state) {
        return StateMetadata(chart.Options.StateTimeline.PinColorsInForcedColors, state);
    }

    internal static Dictionary<string, string> StateMetadata(bool pinStateColors, ChartStateCategory state) {
        var result = new Dictionary<string, string> { ["data-cfx-status"] = state.Key, ["data-cfx-state-label"] = state.Label,
            ["data-cfx-meta-state"] = state.Label };
        if (state.Pattern != ChartStatePattern.Solid) result["data-cfx-pattern"] = state.Pattern == ChartStatePattern.CrossHatched ? "cross-hatched" : state.Pattern.ToString().ToLowerInvariant();
        if (state.Emphasis == ChartStateEmphasis.Quiet) result["data-cfx-emphasis"] = "quiet";
        if (pinStateColors) result["data-cfx-pin-state-colors"] = "true";
        return result;
    }

    internal static void Text(VisualSceneBuilder builder, string text, ChartRect bounds, TextStyle style, string role,
        string id, TextAlignment alignment = TextAlignment.Left, bool shrink = false, SvgPaint? paint = null, string? displayedText = null,
        ChartColor? stroke = null, double strokeWidth = 0, SvgPaint? strokePaint = null) {
        builder.AddRegion(new VisualSemanticRegion(id, role, bounds, text));
        var displayed = displayedText ?? text;
        if (bounds.Width <= 0 || bounds.Height <= 0 || displayed.Length == 0) {
            if (text.Length > 0) builder.AddDiagnostic(new VisualDiagnostic("text.overflow", "Text was shortened or omitted to fit the fixed viewport; complete text remains in descriptive regions."));
            return;
        }
        style = style.Clone();
        if (shrink) {
            var measured = builder.MeasureText(displayed, style);
            var ratio = Math.Min(1, Math.Min(bounds.Width / Math.Max(1, measured.Width), bounds.Height / Math.Max(1, measured.Height)));
            style.FontSize = Math.Max(1, style.EffectiveFontSize * ratio); style.Baseline = TextBaseline.Normal;
        } else if (style.EffectiveFontSize > VisualTextFitting.MaximumOrdinaryFontSize) style = VisualTextFitting.FitOversized(builder, style, bounds.Height, fitted => {
            var metrics = builder.MeasureText(displayed, fitted);
            return metrics.Width <= bounds.Width && metrics.Height <= bounds.Height;
        });
        var fit = ChartTextFitting.TrimEnd(displayed, style.EffectiveFontSize, bounds.Width, (value, _) => builder.MeasureText(value, style).Width);
        var height = builder.MeasureText(fit, style).Height;
        var omitted = height > bounds.Height + .000001;
        // A complete word-preserving reflow is lossless only when it is still drawn.
        if (omitted || fit != displayed || displayedText != null && !SameWords(text, displayed))
            builder.AddDiagnostic(new VisualDiagnostic("text.overflow", "Text was shortened or omitted to fit the fixed viewport; complete text remains in descriptive regions."));
        if (omitted || fit.Length == 0) return;
        style.Alignment = alignment;
        var x = alignment == TextAlignment.Center ? bounds.Left + bounds.Width / 2 : alignment == TextAlignment.Right ? bounds.Right : bounds.Left;
        var y = bounds.Top + (bounds.Height - height) / 2 + builder.TextAscent(style);
        // Shortened text keeps its complete value as an SVG tooltip; responsive hosts read it from there too.
        using (fit != text ? builder.PushTooltip(text) : null)
        using (builder.PushClip(bounds)) builder.Text(fit, x, y, style, role, id, paint ?? VisualChartPaint.Text(style), stroke, strokeWidth, strokePaint);
    }

    private static bool SameWords(string source, string displayed) =>
        string.Join(" ", source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        == string.Join(" ", displayed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    internal static ChartPath RoundedRect(ChartRect bounds, double radius) {
        // A rectangle's existing cubic contour owner also handles the zero-radius case.
        return ChartPathBuilder.RoundedRectangle(bounds, radius);
    }

    internal static void Connector(VisualSceneBuilder builder, ChartOptions options, ChartPoint start, ChartPoint end, ChartColor fallback,
        ChartDataLabelConnectorStyle? defaultStyle = null) {
        var style = options.DataLabels.HasConnectorStyle ? options.DataLabels.ConnectorStyle : defaultStyle ?? options.DataLabels.ConnectorStyle;
        var middle = start.X + (end.X - start.X) / 2;
        var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(start.X, start.Y) };
        if (style == ChartDataLabelConnectorStyle.Curve)
            commands.Add(ChartPathCommand.CubicTo(middle, start.Y, middle, end.Y, end.X, end.Y));
        else {
            if (style == ChartDataLabelConnectorStyle.Elbow) {
                commands.Add(ChartPathCommand.LineTo(middle, start.Y)); commands.Add(ChartPathCommand.LineTo(middle, end.Y));
            }
            commands.Add(ChartPathCommand.LineTo(end.X, end.Y));
        }
        var source = options.DataLabels.ConnectorColor ?? fallback; var color = ChartColorMath.WithOpacity(source, options.DataLabels.ConnectorOpacity);
        builder.Path(new ChartPath(commands), stroke: color, strokeWidth: options.DataLabels.ConnectorStrokeWidth, role: "data-label-connector",
            paint: VisualChartPaint.Stroke(SvgPaint.Of(source, options.DataLabels.ConnectorColor.HasValue ? SvgColorRole.Series : SvgColorRole.Text).WithOpacity(color, options.DataLabels.ConnectorOpacity)));
    }

    private sealed class MarkScope : IDisposable {
        private readonly IDisposable _group; private readonly IDisposable _annotation;
        internal MarkScope(IDisposable group, IDisposable annotation) { _group = group; _annotation = annotation; }
        public void Dispose() { _annotation.Dispose(); _group.Dispose(); }
    }
}
