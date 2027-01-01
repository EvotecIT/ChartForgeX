using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal static partial class VisualMarkerScene {
    internal static Action<VisualSceneBuilder, ChartRect, VisualRenderContext>? Legend(Chart chart, ChartSeries series,
        ChartColor color, SvgPaint paint, int point = -1, ChartFillPattern pattern = ChartFillPattern.None, ChartBubbleSizeScale? bubbleScale = null) {
        if (!ChartSeriesKindTraits.SupportsMarkers(series.Kind)) return null;
        var markers = series.ResolvePointMarkers(point);
        if (series.Kind == ChartSeriesKind.Dumbbell && series.Dumbbell.IsConfigured) return DumbbellLegend(chart, series, color, paint, point, pattern);
        if (series.Kind == ChartSeriesKind.DifferenceArea) return DifferenceLegend(chart, series, color, paint, positive: true);
        var connected = series.Kind is ChartSeriesKind.Line or ChartSeriesKind.StepLine or ChartSeriesKind.Area
            or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea or ChartSeriesKind.RangeArea or ChartSeriesKind.RangeBand;
        var radarArea = series.Kind == ChartSeriesKind.Radar && series.Radar.Form == ChartLineAreaForm.Area
            && ChartRadarGeometry.HasClosedArea(chart, series);
        var polarArea = series.Kind == ChartSeriesKind.Polar && series.Polar.Form == ChartLineAreaForm.Area
            && ChartPolarPathGeometry.HasClosedArea(series);
        // Retain ordinary area/line swatches until their marker or radar paint is explicitly configured.
        if (series.StrokeStyle == null && series.StrokeSegments.Count == 0 && !series.Markers.IsConfigured && (connected || radarArea && !series.Radar.FillOpacity.HasValue && series.Radar.OutlineStroke == null)) return null;
        return (builder, bounds, context) => {
            var colors = context.Theme.Resolve(context.ThemeMode);
            var x = bounds.Left + bounds.Width / 2; var y = bounds.Top + bounds.Height / 2;
            var area = radarArea || polarArea || series.Kind is ChartSeriesKind.Area or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea
                or ChartSeriesKind.RangeArea or ChartSeriesKind.RangeBand;
            var line = ChartSeriesKindTraits.IsLineLikeLegendKind(series.Kind);
            if (area) {
                var opacity = radarArea ? series.Radar.FillOpacity ?? context.Theme.AreaWash(context.ThemeMode)
                    : polarArea ? series.Polar.FillOpacity ?? context.Theme.AreaWash(context.ThemeMode) : context.Theme.AreaWash(context.ThemeMode);
                var fill = ChartColorMath.WithOpacity(color, opacity);
                builder.Rect(bounds, fill, role: "legend-area", paint: VisualChartPaint.Fill(paint.WithOpacity(fill, opacity)));
                var hatchOpacity = radarArea || polarArea ? Math.Min(1, opacity / Math.Max(.000001, context.Theme.AreaWash(context.ThemeMode))) : 1;
                VisualFrameLayout.DrawLegendPattern(builder, bounds, pattern, context, hatchOpacity, "legend-area-pattern");
            }
            if (line) {
                // A segmented series shows its first two styles side by side, such as solid actuals then a dashed forecast.
                // The second starts on a gap so its pattern reads even in a short key.
                var styles = VisualSeriesStroke.SegmentStyles(series);
                var split = VisualSeriesStroke.LegendSplit(bounds, styles.Length);
                LegendLine(builder, series, styles[0].Style, color, paint, context, bounds.Left, split, y, bounds.Height);
                if (styles.Length > 1) LegendLine(builder, series, styles[1].Style, color, paint, context, split, bounds.Right, y, bounds.Height, startOnGap: true);
                // Segments alone keep the default key's plain line rather than adding a marker dot.
                if (connected && series.StrokeStyle == null && !series.Markers.IsConfigured) return;
            }
            var familyDefault = !connected || ShowsLineMarkers(chart, markers)
                || !chart.Options.IsSparkline && chart.Options.Lines.MarkerMode == ChartLineMarkerMode.Last;
            if (series.Kind is ChartSeriesKind.RangeBand or ChartSeriesKind.RangeArea)
                familyDefault = series.MarkerRadius.HasValue || series.PointColors.Any(value => value.HasValue)
                    || series.PointFillPatterns.Any(value => value.HasValue);
            var hasRadius = series.Kind == ChartSeriesKind.Bubble ? bubbleScale?.HasVisibleRadius ?? true : Radius(series, context, markers) > 0;
            if (!Enabled(series, familyDefault, markers) || !hasRadius) return;
            var strokeWidth = FamilyStrokeWidth(series); ChartColor? stroke = strokeWidth > 0 ? colors.Surface : null;
            SvgPaint? strokePaint = stroke.HasValue ? SvgPaint.Of(colors.Surface, SvgColorRole.Surface) : null;
            var markerFill = color; var markerPaint = paint;
            if (series.Kind == ChartSeriesKind.Bubble) {
                markerFill = ChartColorMath.WithOpacity(color, ChartVisualPrimitives.BubbleFillOpacity);
                markerPaint = paint.WithOpacity(markerFill, ChartVisualPrimitives.BubbleFillOpacity);
                stroke = ChartColorMath.WithOpacity(color, ChartVisualPrimitives.BubbleStrokeOpacity);
                strokePaint = paint.WithOpacity(stroke.Value, ChartVisualPrimitives.BubbleStrokeOpacity);
            }
            // Legend v2: a stroked series shows its line with a 6 px dot; a point series shows an 8 px dot.
            var radius = line ? Math.Min(bounds.Height * .3, VisualFrameLayout.LegendLineMarkerDiameter / 2) : Math.Min(bounds.Width, bounds.Height) * .4;
            Draw(builder, series, point, x, y, radius, markerFill, markerPaint,
                "legend-swatch", stroke, strokeWidth > 0 ? strokeWidth : 1, strokePaint, pattern,
                ChartStateMark.Backdrop(chart.Options, colors, context.Frame), "legend-pattern",
                quantitativeOutline: QuantitativeOutline(series, colors), markerOptions: markers);
        };
    }

    private static void LegendLine(VisualSceneBuilder builder, ChartSeries series, ChartStrokeStyle? outline, ChartColor color, SvgPaint paint,
        VisualRenderContext context, double left, double right, double y, double height, bool startOnGap = false) {
        var width = VisualReferenceStroke.PaintedWidth(outline, color, VisualSeriesStroke.Width(series, context.Theme.SeriesStrokeWidth));
        var source = outline?.Color ?? color;
        var opacity = outline?.Opacity ?? 1;
        var actual = ChartColorMath.WithOpacity(source, opacity);
        var outlinePaint = outline?.Color != null ? SvgPaint.Literal(source) : paint;
        var dash = outline?.ResolveDash(Array.Empty<double>());
        if (width > 0) builder.Line(left, y, right, y, actual, outline == null ? width : Math.Min(width, height),
            role: "legend-line", dash: dash, dashOffset: startOnGap && dash is { Length: > 0 } ? dash[0] : 0,
            paint: VisualChartPaint.Stroke(outlinePaint.WithOpacity(actual, opacity)));
    }
    /// <summary>One boundary of a difference area: the shading where it leads, its line and its marker.</summary>
    internal static Action<VisualSceneBuilder, ChartRect, VisualRenderContext> DifferenceLegend(Chart chart, ChartSeries series,
        ChartColor color, SvgPaint paint, bool positive, double[]? dash = null) => (builder, bounds, context) => {
            var colors = context.Theme.Resolve(context.ThemeMode);
            var (fill, fillPaint) = VisualCartesianCompiler.DifferenceFill(series, chart.IndexOfSeries(series), positive, colors, context);
            builder.Rect(bounds, fill, role: positive ? "legend-difference-positive" : "legend-difference-negative", paint: VisualChartPaint.Fill(fillPaint));
            if (fill.A > 0) VisualFrameLayout.DrawLegendPattern(builder, bounds, series.FillPattern, context, role: "legend-area-pattern");
            var y = bounds.Top + bounds.Height / 2;
            VisualSeriesStroke.DrawLine(builder, series, bounds.Left, y, bounds.Right, y, color, VisualSeriesStroke.Width(series, context.Theme.SeriesStrokeWidth),
                "legend-line", VisualChartPaint.Stroke(paint), dash);
            if (Enabled(series, series.MarkerRadius.HasValue || series.PointColors.Any(value => value.HasValue)
                || series.PointFillPatterns.Any(value => value.HasValue)) && Radius(series, context) > 0)
                Draw(builder, series, -1, bounds.Left + bounds.Width / 2, y, Math.Min(bounds.Width, bounds.Height) * .4,
                    color, paint, "legend-swatch", pattern: series.FillPattern, backdrop: ChartStateMark.Backdrop(chart.Options, colors, context.Frame));
        };

    /// <summary>Uses the same endpoint overrides as native comparisons while retaining the existing bounded legend swatch.</summary>
    private static Action<VisualSceneBuilder, ChartRect, VisualRenderContext> DumbbellLegend(Chart chart, ChartSeries series,
        ChartColor color, SvgPaint paint, int point, ChartFillPattern pattern) {
        var start = series.ResolvePointMarkers(point, series.ResolveDumbbellMarker(start: true));
        var end = series.ResolvePointMarkers(point, series.ResolveDumbbellMarker(start: false));
        return (builder, bounds, context) => {
            var colors = context.Theme.Resolve(context.ThemeMode);
            var firstRadius = Radius(series, context, start); var lastRadius = Radius(series, context, end);
            var maximum = Math.Max(firstRadius, lastRadius);
            var scale = maximum > 0 ? Math.Min(bounds.Width * .2, bounds.Height * .4) / maximum : 0;
            var firstX = bounds.Left + bounds.Width * .2; var lastX = bounds.Right - bounds.Width * .2;
            var y = bounds.Top + bounds.Height / 2;
            var connector = ChartColorMath.WithOpacity(color, ChartVisualPrimitives.DumbbellConnectorOpacity);
            var width = VisualSeriesStroke.Width(series, ChartVisualPrimitives.DumbbellConnectorStrokeWidth);
            VisualSeriesStroke.DrawLine(builder, series, firstX, y, lastX, y, connector, width, role: "legend-dumbbell-connector",
                paint: VisualChartPaint.Stroke(paint.WithOpacity(connector, ChartVisualPrimitives.DumbbellConnectorOpacity)), maximumWidth: bounds.Height / 3);
            Draw(builder, series, point, firstX, y, firstRadius * scale, colors.MutedForeground,
                SvgPaint.Of(colors.MutedForeground, SvgColorRole.Text), "legend-dumbbell-start", markerOptions: start);
            Draw(builder, series, point, lastX, y, lastRadius * scale, color, paint, "legend-dumbbell-end",
                pattern: pattern, backdrop: ChartStateMark.Backdrop(chart.Options, colors, context.Frame), markerOptions: end);
        };
    }

    /// <summary>One end of a dumbbell as its own legend glyph, so the legend names Before and After (design rule 8).</summary>
    internal static Action<VisualSceneBuilder, ChartRect, VisualRenderContext> DumbbellEndpointLegend(Chart chart, ChartSeries series,
        ChartColor color, SvgPaint paint, bool start) {
        var markers = series.ResolveDumbbellMarker(start);
        return (builder, bounds, context) => {
            var colors = context.Theme.Resolve(context.ThemeMode);
            var radius = Radius(series, context, markers);
            var scale = radius > 0 ? Math.Min(bounds.Width * .4, bounds.Height * .4) / radius : 0;
            Draw(builder, series, -1, bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2, radius * scale, color, paint,
                start ? "legend-dumbbell-start" : "legend-dumbbell-end", backdrop: start ? null : ChartStateMark.Backdrop(chart.Options, colors, context.Frame),
                markerOptions: markers);
        };
    }
}
