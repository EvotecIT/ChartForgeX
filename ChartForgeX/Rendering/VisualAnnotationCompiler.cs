using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualAnnotationCompiler {
    private static string Number(double value) => value.ToString("G17", CultureInfo.InvariantCulture);
    // A caller that already describes its mark can reuse annotation painting without a nested interaction target.
    internal static void Draw(IReadOnlyList<ChartAnnotation> annotations, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot, Func<double, double> mapX, Func<double, double> mapY, VisualThemeColors colors, bool bands, List<LabelObstacle> obstacles, Func<ChartAnnotation, bool>? include = null, string overflowCode = "cartesian.annotation-label-overflow", string idScope = "annotation-", bool describeAnnotations = true, SvgColorRole colorRole = SvgColorRole.Axis, Func<ChartAnnotation, ChartAnnotationKind>? kindSelector = null, Func<ChartAnnotation, bool>? isVisible = null, ChartRect? labelBounds = null, bool clipGeometry = false, CartesianXZoomLayers? zoom = null, ChartRect? outputPlot = null, Func<double, double>? secondaryMapY = null, (double Minimum, double Maximum)? window = null) {
        for (var index = 0; index < annotations.Count; index++) {
            var annotation = annotations[index];
            if (annotation.HasSourceGeometry || annotation.IsBand != bands || (include != null && !include(annotation))) continue;
            var kind = kindSelector != null ? kindSelector(annotation) : annotation.Kind;
            var horizontal = kind == ChartAnnotationKind.HorizontalLine || kind == ChartAnnotationKind.HorizontalBand;
            var visible = isVisible == null || isVisible(annotation);
            var secondary = annotation.ValueAxis == ChartAxisSide.Secondary && secondaryMapY != null;
            var valueY = secondary ? secondaryMapY! : mapY;
            var mapped = horizontal ? valueY(annotation.Value) : mapX(annotation.Value);
            var mappedEnd = !annotation.EndValue.HasValue ? mapped : horizontal ? valueY(annotation.EndValue.Value) : mapX(annotation.EndValue.Value);
            // A reference beyond the scale has no position in the plot. Painting it at the edge would state a wrong value.
            // A schedule maps every value into its window, so the window itself has to answer.
            var outside = window is { } range && IsOutside(annotation.Value, annotation.EndValue ?? annotation.Value, range.Minimum, range.Maximum, 0) || IsOutside(mapped, mappedEnd, horizontal ? plot.Top : plot.Left, horizontal ? plot.Bottom : plot.Right);
            if (outside && visible) builder.AddDiagnostic(new VisualDiagnostic("annotation.outside-scale", "An annotation lies outside the axis range and was not drawn."));
            visible &= !outside;
            var position = horizontal ? Math.Max(plot.Top, Math.Min(plot.Bottom, mapped)) : Math.Max(plot.Left, Math.Min(plot.Right, mapped));
            var color = annotation.UsesThemeColor ? colors.MutedForeground : annotation.Color;
            var annotationColorRole = annotation.UsesThemeColor ? SvgColorRole.Text : colorRole;
            var bounds = horizontal ? new ChartRect(plot.Left, position, plot.Width, 0) : new ChartRect(position, plot.Top, 0, plot.Height);
            var id = annotation.Id is ChartAnnotationId authoredId && describeAnnotations
                ? VisualAnnotationIdentity.SourceIdFor(authoredId) : idScope + Number(index);
            var description = kind + (secondary ? " (secondary axis)" : string.Empty) + ": " + Number(annotation.Value)
                + (annotation.EndValue.HasValue ? " to " + Number(annotation.EndValue.Value) : string.Empty)
                + (annotation.Label.Length > 0 ? ": " + annotation.Label : string.Empty)
                + (outside ? " (outside the axis range)" : string.Empty);
            var metadata = new Dictionary<string, string> {
                ["data-cfx-kind"] = kind.ToString(), ["data-cfx-value"] = Number(annotation.Value),
                ["data-cfx-end-value"] = annotation.EndValue.HasValue ? Number(annotation.EndValue.Value) : string.Empty,
                ["data-cfx-label"] = annotation.Label, ["data-cfx-show-label"] = annotation.ShowLabel ? "true" : "false", ["aria-label"] = description
            };
            if (secondary) metadata["data-cfx-value-axis"] = "Secondary";
            if (annotation.Id is ChartAnnotationId sourceId && describeAnnotations) metadata[VisualAnnotationIdentity.Attribute] = sourceId.Value;
            CartesianXSourceAdmission? sourceX = zoom == null || horizontal ? null : bands
                ? CartesianXSourceAdmission.Range(Math.Min(annotation.Value, annotation.EndValue!.Value), Math.Max(annotation.Value, annotation.EndValue.Value))
                : CartesianXSourceAdmission.Point(annotation.Value);
            using (describeAnnotations ? builder.PushGroup(id, "annotation", metadata) : null) {
            using (clipGeometry ? builder.PushClip(plot) : null) {
            using var sourcePaint = sourceX.HasValue ? builder.PushSourceX(sourceX.Value) : null;
            if (annotation.EndValue.HasValue) {
                var end = horizontal ? Math.Max(plot.Top, Math.Min(plot.Bottom, mappedEnd)) : Math.Max(plot.Left, Math.Min(plot.Right, mappedEnd));
                bounds = horizontal ? new ChartRect(plot.Left, Math.Min(position, end), plot.Width, Math.Abs(end - position))
                    : new ChartRect(Math.Min(position, end), plot.Top, Math.Abs(end - position), plot.Height);
                if (visible) builder.Rect(bounds, ChartColorMath.WithOpacity(color, annotation.Opacity), role: "annotation-band",
                    paint: VisualChartPaint.Fill(SvgPaint.Of(color, annotationColorRole).WithOpacity(ChartColorMath.WithOpacity(color, annotation.Opacity), annotation.Opacity)));
            } else if (visible) {
                var start = horizontal ? new ChartPoint(plot.Left, position) : new ChartPoint(position, plot.Top);
                var end = horizontal ? new ChartPoint(plot.Right, position) : new ChartPoint(position, plot.Bottom);
                var stroke = VisualReferenceStroke.Paint(annotation.StrokeStyle, color, annotationColorRole, out var strokeColor);
                builder.Path(new ChartPath(new[] { ChartPathCommand.MoveTo(start.X, start.Y), ChartPathCommand.LineTo(end.X, end.Y) }),
                    stroke: strokeColor, strokeWidth: annotation.StrokeStyle?.Width ?? context.Theme.AxisStrokeWidth, role: "annotation-line", cap: VisualStrokeCap.Butt,
                    dash: annotation.StrokeStyle?.ResolveDash(new[] { ChartVisualPrimitives.AnnotationLineDash, ChartVisualPrimitives.AnnotationLineGap })
                        ?? new[] { ChartVisualPrimitives.AnnotationLineDash, ChartVisualPrimitives.AnnotationLineGap }, paint: stroke);
            }
            }
            if (describeAnnotations) builder.AddRegion(new VisualSemanticRegion(id, "annotation", bounds, description));
            if (visible && annotation.ShowLabel && !string.IsNullOrEmpty(annotation.Label)) {
                var plate = new ChartColorBlend(colors.Surface, SvgColorRole.Surface, color, annotationColorRole, .12);
                var backplate = plate.Color;
                var ink = ChartColorBlend.Contrast(plate);
                var style = new TextStyle { Font = context.Font, FontSize = context.Theme.Typography.AxisSize, Color = ink.Color };
                var anchor = new ChartPoint(horizontal ? plot.Left + context.Theme.Spacing : position,
                    horizontal ? position : plot.Top + context.Theme.Spacing);
                const double labelPadding = 4;
                var metrics = builder.MeasureText(annotation.Label, style);
                var available = labelBounds ?? plot;
                var candidates = AnnotationCandidates(horizontal, bands, anchor, plot, available, context.Theme.Spacing,
                    metrics.Width + labelPadding * 2, metrics.Height + labelPadding * 2);
                var request = new LabelPlacementRequest(annotation.Label, anchor, style, candidates) {
                    Padding = labelPadding, MeasuredSize = metrics,
                    Fallback = LabelFallbackRule.Drop
                };
                var placement = new LabelPlacementService();
                var preferred = available.Top < plot.Top
                    ? new ChartRect(available.Left, plot.Top, available.Width, available.Bottom - plot.Top) : available;
                ChartRect? titleStrip = available.Top < preferred.Top
                    ? new ChartRect(available.Left, available.Top, available.Width, preferred.Top - available.Top) : null;
                var label = placement.Place(new[] { request }, preferred, obstacles, 2, builder.MeasureText)[0];
                if (label.IsDropped && titleStrip.HasValue)
                    label = placement.Place(new[] { request }, titleStrip.Value, obstacles, 2, builder.MeasureText)[0];
                // Candidate alignments must remain available when a multiline caption
                // shortens to fewer rows. Its original height cannot prefilter them.
                if (label.IsDropped && annotation.Label.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > 2) {
                    request.Fallback = LabelFallbackRule.EllipsisThenDrop;
                    label = placement.Place(new[] { request }, preferred, obstacles, 2, builder.MeasureText)[0];
                    if (label.IsDropped && titleStrip.HasValue)
                        label = placement.Place(new[] { request }, titleStrip.Value, obstacles, 2, builder.MeasureText)[0];
                }
                if (label.IsDropped || label.IsEllipsized) builder.AddDiagnostic(new VisualDiagnostic(overflowCode, "An annotation label was shortened or omitted to avoid marks and other labels within the plot."));
                if (!label.IsDropped) obstacles.Add(new LabelObstacle(id + "-label", label.Bounds));
                void Paint(VisualSceneBuilder target) {
                    if (horizontal && (label.Bounds.Left > plot.Right || label.Bounds.Top > position + context.Theme.Spacing + .001
                        || label.Bounds.Bottom < position - context.Theme.Spacing - .001)) {
                        var guideX = Math.Min(plot.Right, label.Bounds.Left + label.Bounds.Width / 2);
                        var endpoint = new ChartPoint(Math.Max(label.Bounds.Left, Math.Min(label.Bounds.Right, guideX)),
                            Math.Max(label.Bounds.Top, Math.Min(label.Bounds.Bottom, position)));
                        target.Path(new ChartPath(new[] { ChartPathCommand.MoveTo(guideX, position), ChartPathCommand.LineTo(endpoint.X, endpoint.Y) }),
                            stroke: color, strokeWidth: context.Theme.AxisStrokeWidth, role: "annotation-label-leader",
                            paint: VisualChartPaint.Stroke(SvgPaint.Of(color, annotationColorRole)));
                    }
                    target.Rect(label.Bounds, backplate, ChartColorMath.WithOpacity(color, .36), radius: Math.Min(4, context.Theme.BarRadius),
                        role: "annotation-label-backplate", paint: new VisualScenePaintBinding(
                            fill: plate.Paint,
                            stroke: SvgPaint.Of(color, annotationColorRole).WithOpacity(ChartColorMath.WithOpacity(color, .36), .36)));
                    target.Text(label.Text, label.Bounds.Left + labelPadding, label.Bounds.Top + labelPadding + target.TextAscent(style), style,
                        role: "annotation-label", paint: ink.Paint);
                                }
                if (zoom != null) zoom.Caption(horizontal ? CartesianXMotion.Fixed : CartesianXMotion.XTrack,
                    outputPlot!.Value, id + "-label", label, Paint, sourceX);
                else if (!label.IsDropped) Paint(builder);
            }
            }
        }
    }

    private static bool IsOutside(double start, double end, double minimum, double maximum, double tolerance = .01) {
        var first = Math.Min(start, end); var last = Math.Max(start, end);
        // A band that only touches the edge from outside has nothing to show there, unlike a line on the edge.
        return last < minimum - tolerance || first > maximum + tolerance
            || last - first > tolerance && (last <= minimum + tolerance || first >= maximum - tolerance);
    }

    /// <summary>Keeps captions close to their guide, then tries measured parallel lanes before shortening.</summary>
    private static IReadOnlyList<LabelCandidate> AnnotationCandidates(bool horizontal, bool band, ChartPoint anchor,
        ChartRect plot, ChartRect available, double spacing, double width, double height) {
        var candidates = new List<LabelCandidate>();
        if (horizontal) {
            candidates.Add(new LabelCandidate(0, band ? spacing : -spacing, 0, band ? 0 : 1));
            candidates.Add(new LabelCandidate(0, spacing, 0, 0));
            var right = plot.Right - spacing - anchor.X;
            candidates.Add(new LabelCandidate(right, band ? spacing : -spacing, 1, band ? 0 : 1));
            candidates.Add(new LabelCandidate(right, spacing, 1, 0));
            // Search complete measured captions from both ends of the guide, rather than
            // treating a collision at its corners as evidence that the words cannot fit.
            var travel = Math.Max(0, plot.Width - spacing * 2 - width);
            var steps = Math.Min(128, (int)Math.Ceiling(travel / Math.Max(2, spacing)));
            for (var lane = 0; lane <= 4; lane++) {
                var away = spacing + height * lane / 4;
                for (var step = 0; step <= steps; step++) {
                    var offset = steps == 0 ? 0 : travel * step / steps;
                    foreach (var x in new[] { offset, travel - offset }) {
                        candidates.Add(new LabelCandidate(x, -away, 0, 1));
                        candidates.Add(new LabelCandidate(x, away));
                    }
                }
            }
            if (available.Right > plot.Right + spacing + width) {
                var outside = plot.Right + spacing - anchor.X;
                candidates.Add(new LabelCandidate(outside, 0, 0, .5));
            }
            // A shallow plot can have room for the complete caption with a smaller
            // guide gap than the preferred spacing. Search its measured upper and
            // lower edges before treating those unused pixels as overflow.
            foreach (var top in new[] { plot.Top, plot.Bottom - height }) {
                if (!(top + height <= anchor.Y - 2 || top >= anchor.Y + 2)) continue;
                for (var step = 0; step <= steps; step++) {
                    var offset = steps == 0 ? 0 : travel * step / steps;
                    candidates.Add(new LabelCandidate(offset, top - anchor.Y));
                    candidates.Add(new LabelCandidate(travel - offset, top - anchor.Y));
                }
            }
            // A complete caption can use unused space beside a painted axis title.
            // The caller supplies the captured axis text as collision obstacles.
            if (available.Top < plot.Top && available.Top + height <= anchor.Y - 2) {
                for (var step = 0; step <= steps; step++) {
                    var offset = steps == 0 ? 0 : travel * step / steps;
                    candidates.Add(new LabelCandidate(offset, available.Top - anchor.Y));
                    candidates.Add(new LabelCandidate(travel - offset, available.Top - anchor.Y));
                }
            }
            return candidates;
        }
        // The caption follows the vertical guide's upper edge. Left and right retain
        // its relationship to the same x coordinate, even when a nearby peak is tall.
        candidates.Add(new LabelCandidate(spacing, 0));
        candidates.Add(new LabelCandidate(-spacing, 0, 1, 0));
        foreach (var lane in new[] { height + spacing, (height + spacing) * 2 }) {
            candidates.Add(new LabelCandidate(spacing, lane));
            candidates.Add(new LabelCandidate(-spacing, lane, 1, 0));
        }
        var bottom = plot.Bottom - spacing - anchor.Y;
        candidates.Add(new LabelCandidate(spacing, bottom, 0, 1));
        candidates.Add(new LabelCandidate(-spacing, bottom, 1, 1));
        // A full plot (stacked columns under a line) leaves no lane beside the guide. The
        // strip above the plot keeps the caption at the same x, clear of the axis titles.
        if (available.Top < plot.Top) {
            candidates.Add(new LabelCandidate(spacing, available.Top - anchor.Y));
            candidates.Add(new LabelCandidate(-spacing, available.Top - anchor.Y, 1, 0));
        }
        return candidates;
    }
}
