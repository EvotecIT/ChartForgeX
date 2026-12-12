using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal static partial class VisualPolarCompiler {
    private static void Area(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot, VisualThemeColors colors) {
        var series = chart.Series[0];
        var radius = Math.Max(0, Math.Min(plot.Width, plot.Height) / 2 - context.Theme.Spacing - context.Theme.SeriesStrokeWidth / 2);
        if (radius <= 0) { builder.AddDiagnostic(new VisualDiagnostic("polar.insufficient-space", "No radius remains for the polar area chart.")); return; }
        var cx = plot.Left + plot.Width / 2; var cy = plot.Top + plot.Height / 2;
        var max = series.RenderPoints.Max(point => point.Y); var total = new ChartPositiveSum(series.RenderPoints.Select(point => point.Y));
        if (!total.FiniteTotal.HasValue)
            builder.AddDiagnostic(new VisualDiagnostic("polar-area.total-overflow", "The total exceeds the finite numeric range. Proportions and authored source values remain available."));
        var sweep = Math.PI * 2 / series.RenderPoints.Count;
        var labels = new List<PolarLabel>();
        using (builder.PushClip(plot)) {
            if (chart.Options.ShowGrid) for (var ring = 1; ring <= ChartVisualPrimitives.PolarAreaGridRings; ring++)
                builder.Ellipse(cx, cy, radius * ring / ChartVisualPrimitives.PolarAreaGridRings, radius * ring / ChartVisualPrimitives.PolarAreaGridRings,
                    null, colors.Border, context.Theme.GridStrokeWidth, "polar-area-ring", paint: VisualChartPaint.Stroke(colors.Border, SvgColorRole.Grid));
            for (var index = 0; index < series.RenderPoints.Count; index++) {
                var point = series.RenderPoints[index]; var color = ChartSeriesColours.CategoryPoint(series, index, colors);
                var start = CategoryAngle(chart, index, series.RenderPoints.Count, sweep); var zero = point.Y == 0;
                var r = zero ? radius : radius * Math.Sqrt(point.Y / max); var inner = zero ? radius * ChartVisualPrimitives.PolarAreaZeroSlotInnerRadiusFactor : 0;
                var value = index < series.PreparedLabels.Count && series.PreparedLabels[index] != null ? series.PreparedLabels[index]! : ChartNumericFormatter.FormatValue(chart.Options, point.Y);
                var category = Category(chart, point.X); var role = zero ? "polar-area-zero-slot" : "polar-area-segment";
                var bounds = new ChartRect(cx - r, cy - r, r * 2, r * 2);
                builder.AddRegion(new VisualSemanticRegion(Id(0, index), role, bounds, category + ": " + value));
                var metadata = new Dictionary<string, string> {
                    ["data-cfx-series"] = "0",
                    ["data-cfx-point"] = N(index), ["data-cfx-label"] = category, ["data-cfx-full-label"] = value,
                    ["data-cfx-value"] = N(point.Y), ["data-cfx-percent"] = N(total.Fraction(point.Y))
                };
                if (!total.FiniteTotal.HasValue) metadata.Add("data-cfx-total-overflow", "true");
                using (builder.PushGroup(Id(0, index), "polar-area-point-source", metadata)) {
                    builder.Slice(cx, cy, r, inner, start, sweep, zero ? ChartColorMath.WithOpacity(color, ChartVisualPrimitives.PolarAreaZeroSlotFillOpacity) : color,
                        zero ? color : colors.Surface, context.Theme.GridStrokeWidth, role,
                        paint: new VisualScenePaintBinding(zero ? VisualChartPaint.Series(series, color, index).WithOpacity(ChartColorMath.WithOpacity(color, ChartVisualPrimitives.PolarAreaZeroSlotFillOpacity), ChartVisualPrimitives.PolarAreaZeroSlotFillOpacity) : VisualChartPaint.Series(series, color, index),
                            zero ? VisualChartPaint.Series(series, color, index) : SvgPaint.Of(colors.Surface, SvgColorRole.Surface)));
                    var pattern = Pattern(series, index);
                    if (!zero && pattern != ChartFillPattern.None) builder.PatternSlice(cx, cy, r, 0, start, sweep, pattern,
                        ChartColorMath.AccessibleTextOnBackground(color).WithAlpha(100), role: "polar-area-pattern");
                }
                if (!zero && (series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false))) {
                    var angle = start + sweep / 2; var position = new ChartPoint(cx + Math.Cos(angle) * r * .65, cy + Math.Sin(angle) * r * .65);
                    var ink = ChartMarkText.OnPaintedMark(color, VisualChartPaint.SeriesRole(series, index), VisualChartPaint.Series(series, color, index),
                        ChartStateMark.Backdrop(chart.Options, colors, context.Frame));
                    AddDataLabel(chart, context, builder, plot, labels, series, index, Id(0, index), value, position, angle, false, 0, 1,
                        area => InsideSector(area, cx, cy, r, start, sweep) ? ink : null);
                }
            }
            DrawLabels(builder, plot, labels, context.Theme.Spacing);
        }
        if (max == 0) builder.AddDiagnostic(new VisualDiagnostic("polar-area.all-zero", "All polar area values are zero; their category slots remain visible."));
    }

    private static bool InsideSector(ChartRect bounds, double cx, double cy, double radius, double start, double sweep) =>
        new[] { (bounds.Left, bounds.Top), (bounds.Right, bounds.Top), (bounds.Right, bounds.Bottom), (bounds.Left, bounds.Bottom) }.All(corner => {
            var dx = corner.Item1 - cx; var dy = corner.Item2 - cy;
            var turn = (Math.Atan2(dy, dx) - start) % (Math.PI * 2);
            return dx * dx + dy * dy <= radius * radius && (turn < 0 ? turn + Math.PI * 2 : turn) <= sweep;
        });
}
