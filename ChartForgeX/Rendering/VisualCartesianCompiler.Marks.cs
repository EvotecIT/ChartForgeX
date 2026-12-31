using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private static void DrawPoints(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot, ChartMapper map,
        ChartStackLayout stacks, int index, VisualThemeColors colors, List<LabelPlacementRequest> labels, List<LabelObstacle> obstacles, ChartSeriesColorSurface? colorSurface = null, bool clipMarks = true,
        ChartAxisWindow? xViewport = null, ChartAxisWindow? yViewport = null, IReadOnlyList<ResolvedPointLabel>? pointLabels = null, CartesianXZoomLayers? zoom = null, bool crowded = false) {
        var series = chart.Series[index];
        var horizontal = ChartCartesianOrientation.IsHorizontalLine(chart, series);
        var points = new List<ChartPoint>(series.RenderPoints.Count);
        var isArea = series.Kind is ChartSeriesKind.Area or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea;
        var lower = new List<ChartPoint>(isArea ? series.RenderPoints.Count : 0);
        for (var pointIndex = 0; pointIndex < series.RenderPoints.Count; pointIndex++) {
            var point = series.RenderPoints[pointIndex];
            var stack = stacks.Point(index, pointIndex);
            points.Add(horizontal ? new ChartPoint(map.X(point.Y), map.Y(point.X), point.BreakBefore)
                : new ChartPoint(map.X(point.X), map.Y(stack.End), point.BreakBefore));
            if (isArea)
                lower.Add(new ChartPoint(map.X(point.X), series.Kind == ChartSeriesKind.StackedArea ? map.YOrBaseline(stack.Base) : map.YBaseline(), point.BreakBefore));
        }
        var contour = points;
        var aligned = stacks.AreaVertices(index);
        if (aligned != null) {
            contour = aligned.Select(vertex => new ChartPoint(map.X(vertex.X),
                vertex.SourcePoint.HasValue ? map.Y(vertex.End) : map.YOrBaseline(vertex.End), vertex.BreakBefore)).ToList();
            lower = aligned.Select(vertex => new ChartPoint(map.X(vertex.X), map.YOrBaseline(vertex.Base), vertex.BreakBefore)).ToList();
        }
        var dense = IsStaticDense(context, series);
        var condenses = dense && CondensesContour(series);
        var color = Color(series, index, colors);
        var stroke = VisualSeriesStroke.Width(series, context.Theme.SeriesStrokeWidth);
        // Steps close their outer tread within the plot; a point already on the plot edge has none to draw.
        (double, double)? treads = (plot.Left, plot.Right);
        if (series.Kind != ChartSeriesKind.Scatter && contour.Count > 0) {
            using (clipMarks ? builder.PushClip(plot) : null) {
                if (isArea) {
                    // Each disconnected segment closes independently; smoothing uses the existing path algorithm.
                    var offset = 0; var segmentIndex = 0;
                    var segmentCount = ChartPointSegments.Split(contour).Count();
                    foreach (var segment in ChartPointSegments.Split(contour)) {
                        var baseline = segment.Count == lower.Count ? lower : lower.GetRange(offset, segment.Count);
                        // Only the series' outer ends close a tread; a segment edge at a gap stays open.
                        var outer = series.StepPosition == ChartStepPosition.Start ? segmentIndex == 0
                            : series.StepPosition == ChartStepPosition.End && segmentIndex == segmentCount - 1;
                        segmentIndex++;
                        var segmentTreads = outer ? treads : null;
                        IReadOnlyList<ChartPoint> upper = condenses ? DensePolyline.Condense(segment, StaticDenseColumn) : segment;
                        if (condenses) baseline = DensePolyline.Condense(baseline, StaticDenseColumn);
                        var upperPath = ChartPathBuilder.FromFixedPoints(upper, series.Interpolation, series.StepPosition, segmentTreads).Flatten(12);
                        var lowerPath = ChartPathBuilder.FromFixedPoints(baseline, series.Interpolation, series.StepPosition, segmentTreads).Flatten(12);
                        if (upperPath.Count > 0) {
                            var outline = new ChartPoint[upperPath.Count + lowerPath.Count];
                            for (var point = 0; point < upperPath.Count; point++) outline[point] = new ChartPoint(upperPath[point].X, upperPath[point].Y);
                            for (var point = 0; point < lowerPath.Count; point++) outline[outline.Length - 1 - point] = new ChartPoint(lowerPath[point].X, lowerPath[point].Y);
                            var area = ChartPathBuilder.FromFixedPoints(outline);
                            var fill = ChartColorMath.WithOpacity(color, context.Theme.AreaWash(context.ThemeMode));
                            using (aligned == null ? FillSegment(builder, offset, segment.Count) : AlignedAreaSegment(builder, aligned, offset, segment.Count)) {
                                builder.Path(area, fill, role: "area", close: true, paint: VisualChartPaint.Fill(VisualChartPaint.Series(series, color).WithOpacity(fill, context.Theme.AreaWash(context.ThemeMode))));
                                DrawPattern(builder, area, series.FillPattern, fill, ChartStateMark.Backdrop(chart.Options, colors, context.Frame), "area-pattern");
                            }
                        }
                        offset += segment.Count;
                    }
                }
                ChartPath LinePath(IReadOnlyList<ChartPoint> vertices) => horizontal && series.Interpolation == ChartInterpolation.Step
                    ? ChartPathBuilder.FromPoints(vertices.Select(point => new ChartPoint(point.Y, point.X, point.BreakBefore)).ToArray(),
                        series.Interpolation, series.StepPosition, false, (plot.Top, plot.Bottom)).Transpose()
                    : ChartPathBuilder.FromFixedPoints(vertices, series.Interpolation, series.StepPosition, treads);
                var linePath = LinePath(condenses ? DensePolyline.Condense(contour, StaticDenseColumn, horizontal) : contour);
                VisualSeriesStroke.DrawSegmentedPath(chart, builder, series, linePath, color, VisualChartPaint.Series(series, color), stroke, "line",
                    horizontal ? map.Y : map.X, horizontal);
                if (chart.Series.Any(item => item.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false))
                    || chart.Annotations.Any(annotation => annotation.ShowLabel && annotation.Label.Length > 0)) {
                    // Labels avoid the complete contour, so they take the same places in every output.
                    var contours = ChartPointSegments.Split((condenses ? LinePath(contour) : linePath).Flatten(12)).Select(segment => segment.ToList()).ToArray();
                    obstacles.Add(new LabelObstacle(SeriesId(index) + "-line", new LabelMarkShape(contours, false, stroke, clipMarks ? plot : null)));
                }
            }
        }
        var seriesRadius = ResolveMarkerRadius(series, context);
        var quantitativeOutline = VisualMarkerScene.QuantitativeOutline(series, colors);
        var labelStyle = SeriesLabelStyle(chart, context, series, colors);
        // Points without their own colour share one resolved series paint.
        SvgPaint? seriesPaint = null;
        // Pixels carry no captions for points without a visible label, and an unmarked point without mark options paints nothing.
        var captionless = builder.PixelsOnly && series.SemanticRole != "point-callout"
            && !(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false));
        var hasPlainPoints = (dense || builder.PixelsOnly) && MayHavePlainPoints(chart, series, colorSurface);
        var backdrop = ChartStateMark.Backdrop(chart.Options, colors, context.Frame);
        var markerRole = series.Kind == ChartSeriesKind.Scatter && !string.IsNullOrWhiteSpace(series.SemanticRole) ? series.SemanticRole! : "marker";
        var plainMarkers = !hasPlainPoints || series.Kind != ChartSeriesKind.Scatter || zoom != null ? null
            : PlainMarkers.Create(builder, series, target => VisualMarkerScene.Draw(target, series, -1, 0, 0, seriesRadius, color,
                VisualChartPaint.Series(series, color), markerRole, pattern: series.FillPattern, backdrop: backdrop, patternRole: "marker-pattern",
                quantitativeOutline: quantitativeOutline, markerOptions: series.Markers, crowded: crowded));
        // Plain points show their markers together, except that the last one can have a marker of its own.
        // One name for all of them: nothing tells plain points apart.
        var plainObstacle = plainMarkers == null ? null : SeriesId(index) + "-point";
        // Every series adds to the same list, so it at least doubles: a chart of many scatters must not copy it for each one.
        if (plainMarkers != null && obstacles.Capacity < obstacles.Count + points.Count) obstacles.Capacity = Math.Max(obstacles.Count + points.Count, obstacles.Capacity * 2);
        var firstMarked = points.Count > 1 && hasPlainPoints && HasOnlyPlainPoints(series) && !ShowMarker(chart, series, 0) ? points.Count - 1 : 0;
        for (var pointIndex = firstMarked; pointIndex < points.Count; pointIndex++) {
            var plain = hasPlainPoints && IsPlainPoint(series, pointIndex);
            if (plain && !ShowMarker(chart, series, pointIndex)) continue;
            var point = points[pointIndex];
            var markers = series.ResolvePointMarkers(pointIndex);
            var radius = ReferenceEquals(markers, series.Markers) ? seriesRadius : VisualMarkerScene.Radius(series, context, markers);
            var sourceX = series.RenderPoints[pointIndex].X;
            var sourceY = horizontal ? sourceX : stacks.Point(index, pointIndex).End;
            var insideSourceX = ViewportObservationVisible(xViewport, yViewport, horizontal ? series.RenderPoints[pointIndex].Y : sourceX, sourceY, sourceY, map);
            var bounds = VisualMarkerScene.Bounds(series, point.X, point.Y, radius, markers, crowded);
            var inside = point.X >= plot.Left && point.X <= plot.Right && point.Y >= plot.Top && point.Y <= plot.Bottom;
            var visible = radius > 0 && insideSourceX && (!clipMarks || inside)
                && ShowMarker(chart, series, pointIndex);
            if (plain && plainMarkers != null) {
                if (!visible) continue;
                plainMarkers.Add(point);
                obstacles.Add(new LabelObstacle(plainObstacle!, bounds));
                continue;
            }
            plainMarkers?.Flush();
            if (captionless && !visible && series.MarkOptions == null && series.ObservationMarkOptions(pointIndex) == null) continue;
            var resolvedLabel = captionless ? default : pointLabels?[pointIndex] ?? ((CartesianLabels)labels).PointLabel(chart, series, pointIndex, labelStyle);
            var ownColor = ChartSeriesColours.PointOverride(series, pointIndex);
            var pointColor = ownColor ?? color;
            var pointPaint = ownColor.HasValue ? VisualChartPaint.Series(series, pointColor, pointIndex)
                : seriesPaint ??= VisualChartPaint.Series(series, color, pointIndex);
            if (colorSurface?.Scale != null) (pointColor, pointPaint) = colorSurface.Paint(series, index, pointIndex, colors);
            using (PointGroup(builder, series, index, pointIndex, bounds, resolvedLabel, chart.Options.Labels, stacks.IsStacked(index) ? stacks.Point(index, pointIndex) : null, colorSurface, visible: insideSourceX)) {
                using var sourcePaint = zoom == null ? null : builder.PushSourceX(CartesianXSourceAdmission.Point(sourceX));
                if (visible) {
                    var pattern = pointIndex < series.PointFillPatterns.Count && series.PointFillPatterns[pointIndex].HasValue
                        ? series.PointFillPatterns[pointIndex]!.Value : series.FillPattern;
                    VisualMarkerScene.Draw(builder, series, pointIndex, point.X, point.Y, radius, pointColor,
                        pointPaint,
                        markerRole, pattern: pattern, backdrop: backdrop, patternRole: "marker-pattern",
                        quantitativeOutline: quantitativeOutline, markerOptions: markers, crowded: crowded);
                }
            }
            if (visible && radius > 0) obstacles.Add(new LabelObstacle(PointId(index, pointIndex), bounds));
            // Off-window observations keep their source group, but cannot compete for a visible label lane.
            if (!insideSourceX) continue;
            var fill = colorSurface?.Scale != null || !ReferenceEquals(markers, series.Markers)
                ? VisualMarkerScene.ResolveFill(series, pointIndex, pointColor, pointPaint, markers) : ((ChartColor Color, SvgPaint Paint)?)null;
            var previousLabels = labels.Count;
            AddLabel(chart, context, series, index, pointIndex, point, bounds, resolvedLabel, labels,
                calloutMetrics: series.SemanticRole == "point-callout" ? builder.MeasureText(resolvedLabel.DisplayedText, DisplayedStyle(resolvedLabel.Style)) : null,
                barDirection: horizontal ? BarValueDirection(ChartCartesianOrientation.ValueAxis(chart, series.ValueAxis), series.RenderPoints[pointIndex].Y) : (double?)null,
                horizontal: horizontal, markFill: fill?.Color, markFillPaint: fill?.Paint);
            if (zoom != null) for (var label = previousLabels; label < labels.Count; label++) ((CartesianLabels)labels).SourceX[labels[label]] = sourceX;
        }
        plainMarkers?.Flush();
    }

    private static void DrawBars(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot, ChartBarCoordinateMap coordinates,
        ChartMapper map, ChartStackLayout stacks, int index, VisualThemeColors colors, List<LabelPlacementRequest> labels, List<LabelObstacle> obstacles) {
        var series = chart.Series[index];
        var layout = ResolveBarLayout(chart, context, plot, coordinates, map, stacks, index);
        var width = layout.Width;
        var offset = layout.Offset;
        var labelStyle = SeriesLabelStyle(chart, context, series, colors);
        var axis = ChartCartesianOrientation.ValueAxis(chart, series.ValueAxis);
        var style = chart.Options.Bars.ResolvePreparedVisualStyle();
        var plain = PlainBars.Create(chart, context, builder, stacks, index, colors, width, obstacles, horizontal: false);
        for (var pointIndex = 0; pointIndex < series.RenderPoints.Count; pointIndex++) {
            var point = series.RenderPoints[pointIndex];
            var stack = stacks.Point(index, pointIndex);
            var y = map.Y(stack.End);
            var baseY = stacks.IsStacked(index) || series.IsHistogramDensity ? map.YOrBaseline(stack.Base) : map.YBaseline();
            var left = map.X(point.X) + offset - width / 2;
            var barWidth = width;
            if (ChartHistogramBarSlot.TryResolve(chart, coordinates, stacks, index, pointIndex, map, out var histogramLeft, out var histogramWidth)) {
                left = histogramLeft;
                barWidth = histogramWidth;
            }
            var direction = MappedBarDirection(axis, stack.Value, baseY, y);
            var bounds = series.IsHistogramDensity ? new ChartRect(left, Math.Min(y, baseY), barWidth, Math.Abs(baseY - y))
                : VerticalBarBounds(style, left, barWidth, baseY, y, direction);
            if (plain?.TryAdd(pointIndex, bounds) == true) continue;
            var resolvedLabel = ((CartesianLabels)labels).PointLabel(chart, series, pointIndex, labelStyle);
            using (PointGroup(builder, series, index, pointIndex, bounds, resolvedLabel, chart.Options.Labels, stack)) {
                if (series.IsHistogramDensity) DrawDensityHistogramSurface(chart, context, builder, series, index, pointIndex, bounds, colors);
                else DrawBarSurface(chart, context, builder, series, pointIndex, bounds, PointColor(series, index, pointIndex, colors), colors, direction: direction,
                    stackBounds: stack.IsStacked && stack.Total != 0 ? new ChartRect(left, Math.Min(map.YOrBaseline(0), map.Y(stack.Total)),
                        barWidth, Math.Abs(map.YOrBaseline(0) - map.Y(stack.Total))) : null);
            }
            obstacles.Add(new LabelObstacle(PointId(index, pointIndex), bounds));
            AddLabel(chart, context, series, index, pointIndex, new ChartPoint(left + barWidth / 2, y), bounds, resolvedLabel, labels, barDirection: direction);
        }
        plain?.Flush();
    }

    private static (double Width, double Offset, double CaptionWidth) ResolveBarLayout(Chart chart, VisualRenderContext context, ChartRect plot, ChartBarCoordinateMap coordinates, ChartMapper map, ChartStackLayout stacks, int index) {
        var barIndices = Enumerable.Range(0, chart.Series.Count).Where(i => chart.Series[i].Kind == ChartSeriesKind.Bar && (!chart.Series[i].IsVisibilityPreparation || chart.Series[i].HasSourceData)
            && (chart.Series[i].HistogramBinLayout == null || chart.Series[i].HistogramBinLayout!.Minimum == chart.Series[i].HistogramBinLayout!.Maximum)).ToArray();
        var slot = stacks.Slot(barIndices, index);
        var sampleSlots = chart.Options.IsSparkline ? chart.Options.SparklineSampleCount : 0;
        var layout = ChartCategorySlotLayout.Create(barIndices.SelectMany(i => chart.Series[i].RenderPoints.Select((point, pointIndex) => map.X(coordinates.Resolve(i, pointIndex).Value))),
            plot.Width, context.Theme.Spacing, slot.Count, slot.Position, requireMinimumFootprint: false,
            maximumThickness: chart.Options.IsSparkline ? double.PositiveInfinity : chart.Options.Bars.MaxWidth ?? ChartMarkSurface.MaximumThickness(context.Theme.MaximumBarWidth, horizontal: false),
            minimumThickness: sampleSlots > 0 ? 0 : Math.Min(.1, chart.Options.Bars.MaxWidth ?? context.Theme.MaximumBarWidth),
            sampleSlots: sampleSlots, maximumPitch: map.CalendarBandPitch(horizontal: false));
        return (layout.Thickness, layout.Offset, slot.Count > 1 ? layout.Stride : layout.Pitch);
    }

    private static bool ShowMarker(Chart chart, ChartSeries series, int pointIndex) {
        var markers = series.ResolvePointMarkers(pointIndex);
        if (markers.Enabled.HasValue) return markers.Enabled.Value;
        if (series.Kind == ChartSeriesKind.Scatter) return true;
        if (chart.Options.IsSparkline) return false;
        // Design rule 5: no lone dot on the last point unless that point carries a label. A point the author singled out
        // (its own colour or label) is an emphasis and keeps its marker.
        if (!chart.Options.Lines.MarkerMode.HasValue && (pointIndex < series.PointColors.Count && series.PointColors[pointIndex].HasValue
            || pointIndex < series.PreparedLabels.Count && series.PreparedLabels[pointIndex] != null)) return true;
        var mode = chart.Options.Lines.MarkerMode ?? (series.ShowDataLabels ?? chart.Options.DataLabels.Visible ?? false
            ? ChartLineMarkerMode.Last : ChartLineMarkerMode.None);
        if (mode == ChartLineMarkerMode.None) return false;
        if (mode == ChartLineMarkerMode.All) return true;
        if (mode == ChartLineMarkerMode.Last) return pointIndex == series.RenderPoints.Count - 1;
        return false;
    }

    private static TextStyle SeriesLabelStyle(Chart chart, VisualRenderContext context, ChartSeries series, VisualThemeColors colors) =>
        series.DataLabelStyle.Resolve(chart.Options.DataLabelStyle.Resolve(new TextStyle {
            Font = context.FontWithWeight(context.Theme.Typography.DataLabelWeight), FontSize = context.Theme.Typography.DataLabelSize, Color = colors.Foreground
        }));

    // Only automatic captions of a series' own points share a unit; authored labels and histogram gaps keep their text.
    private static Func<double, string>? SeriesCaptionFormat(Chart chart, ChartSeries series) =>
        ChartNumericFormatter.SeriesCaptionFormat(chart.Options, series.RenderPoints.Select(point => point.Y));

    private static ResolvedPointLabel ResolvePointLabel(Chart chart, ChartSeries series, int pointIndex, TextStyle seriesStyle, Func<double, string>? seriesFormat) {
        var value = series.RenderPoints[pointIndex].Y;
        var authored = pointIndex < series.PreparedLabels.Count && series.PreparedLabels[pointIndex] != null;
        var numeric = !authored
            && !(series.HistogramBinLayout != null && !series.HistogramBins[pointIndex].Value.HasValue);
        var text = pointIndex < series.PreparedLabels.Count && series.PreparedLabels[pointIndex] != null
            ? series.PreparedLabels[pointIndex]! : series.HistogramBinLayout != null && !series.HistogramBins[pointIndex].Value.HasValue
                ? chart.Options.Labels.NoData : seriesFormat?.Invoke(value) ?? ChartNumericFormatter.FormatValue(chart.Options, value);
        var style = seriesStyle;
        if (pointIndex < series.PointDataLabelStyles.Count && series.PointDataLabelStyles[pointIndex] != null)
            style = series.PointDataLabelStyles[pointIndex]!.Resolve(style);
        return new ResolvedPointLabel(text, TextCaseTransformer.Apply(text, style.TextCase, System.Globalization.CultureInfo.InvariantCulture), style,
            numeric && chart.Options.ValueFormatter != null ? new Dictionary<string, string> { ["y"] = text } : null, authored);
    }

    private readonly struct ResolvedPointLabel {
        internal ResolvedPointLabel(string text, string displayedText, TextStyle style, IReadOnlyDictionary<string, string>? numericCaptions = null,
            bool authored = false, LabelFallbackRule? fallback = null) {
            Text = text; DisplayedText = displayedText; Style = style; NumericCaptions = numericCaptions; Authored = authored;
            Fallback = fallback ?? (authored ? LabelFallbackRule.EllipsisThenDrop : LabelFallbackRule.Drop);
        }
        internal string Text { get; }
        internal string DisplayedText { get; }
        internal TextStyle Style { get; }
        internal bool Authored { get; }
        // Custom endpoint text keeps its single-line shortening policy without enabling authored Auto wrapping.
        internal LabelFallbackRule Fallback { get; }
        private IReadOnlyDictionary<string, string>? NumericCaptions { get; }
        internal string? NumericCaption(string member) => NumericCaptions != null && NumericCaptions.TryGetValue(member, out var text) ? text : null;
    }

    private static void AddLabel(Chart chart, VisualRenderContext context, ChartSeries series, int seriesIndex, int pointIndex,
        ChartPoint anchor, ChartRect mark, ResolvedPointLabel resolvedLabel, List<LabelPlacementRequest> labels, double? observationValue = null, string? associatedId = null,
        TextMetrics? calloutMetrics = null, double? barDirection = null, bool horizontal = false, ChartColor? markFill = null, SvgColorRole? markFillRole = null, SvgPaint? markFillPaint = null,
        string? labelId = null, ChartValueLabelOptions? valueLabel = null) {
        if (valueLabel?.Visible == false) return;
        if (!(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false)) || resolvedLabel.Text.Length == 0) return;
        // An empty bin draws nothing, including a floating "0" caption; authored captions still paint.
        if (series.HistogramBinLayout != null && (!series.HistogramBins[pointIndex].Value.HasValue || series.HistogramBins[pointIndex].Count == 0) &&
            (pointIndex >= series.PreparedLabels.Count || series.PreparedLabels[pointIndex] == null)) return;
        var value = observationValue ?? series.RenderPoints[pointIndex].Y;
        var spacing = context.Theme.Spacing;
        var placement = valueLabel?.Placement ?? series.DataLabelPlacement ?? chart.Options.DataLabels.Placement;
        if (horizontal && valueLabel?.Placement.HasValue == true) {
            if (placement == ChartDataLabelPlacement.Above) anchor = new ChartPoint(anchor.X, mark.Top);
            if (placement == ChartDataLabelPlacement.Below) anchor = new ChartPoint(anchor.X, mark.Bottom);
        }
        var bar = series.Kind is ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar or ChartSeriesKind.Waterfall;
        // A column's value caption belongs to its bar end; the theme's layout spacing would float it away.
        // Horizontal bars keep the wider gap: their beside-captions must clear longer neighbouring rows.
        var endGap = bar && !horizontal ? BarLabelGap(context) : spacing;
        if (placement == ChartDataLabelPlacement.Auto && bar && ChartStackLayout.Participates(chart, series))
            placement = ChartDataLabelPlacement.Inside;
        var candidates = new List<LabelCandidate>();
        var leftOffset = mark.Left - anchor.X - spacing;
        var rightOffset = mark.Right - anchor.X + spacing;
        if (placement == ChartDataLabelPlacement.Inside || placement == ChartDataLabelPlacement.Center) {
            anchor = new ChartPoint(mark.X + mark.Width / 2, mark.Y + mark.Height / 2);
            candidates.Add(new LabelCandidate(0, 0, .5, .5));
        } else if (placement == ChartDataLabelPlacement.Left || placement == ChartDataLabelPlacement.Right) {
            var left = placement == ChartDataLabelPlacement.Left;
            candidates.Add(new LabelCandidate(left ? leftOffset : rightOffset, 0, left ? 1 : 0, .5));
            if (series.Kind is ChartSeriesKind.RangeBand or ChartSeriesKind.RangeArea or ChartSeriesKind.DifferenceArea) {
                candidates.Add(new LabelCandidate(left ? leftOffset : rightOffset, mark.Top - anchor.Y - spacing, left ? 1 : 0, 1));
                candidates.Add(new LabelCandidate(left ? leftOffset : rightOffset, mark.Bottom - anchor.Y + spacing, left ? 1 : 0, 0));
            }
        }
        else if (placement == ChartDataLabelPlacement.Below || placement == ChartDataLabelPlacement.Above) {
            var above = placement == ChartDataLabelPlacement.Above;
            foreach (var alignment in new[] { .5, 0, 1 }) candidates.Add(new LabelCandidate(0, above ? -endGap : endGap, alignment, above ? 1 : 0));
        }
        else if (horizontal) {
            var positive = barDirection.GetValueOrDefault(value) >= 0;
            var left = bar ? -spacing : leftOffset; var right = bar ? spacing : rightOffset;
            candidates.Add(new LabelCandidate(positive ? right : left, 0, positive ? 0 : 1, .5));
            candidates.Add(new LabelCandidate(positive ? left : right, 0, positive ? 1 : 0, .5));
            if (!bar) {
                foreach (var alignment in new[] { .5, 0, 1 }) {
                    candidates.Add(new LabelCandidate(0, mark.Top - anchor.Y - spacing, alignment, 1));
                    candidates.Add(new LabelCandidate(0, mark.Bottom - anchor.Y + spacing, alignment, 0));
                }
            }
        }
        else {
            var positive = barDirection.GetValueOrDefault(value) >= 0;
            // A box plot median and a candlestick or OHLC value sit on a body crossed by a stem or wick; a caption
            // above that anchor lands on the stem or the body edge. Try the sides of the mark first.
            if (series.Kind is ChartSeriesKind.BoxPlot or ChartSeriesKind.Candlestick or ChartSeriesKind.Ohlc) {
                candidates.Add(new LabelCandidate(rightOffset, 0, 0, .5));
                candidates.Add(new LabelCandidate(leftOffset, 0, 1, .5));
            }
            candidates.Add(new LabelCandidate(0, positive ? -endGap : endGap, .5, positive ? 1 : 0));
            if (bar && placement == ChartDataLabelPlacement.Auto) {
                // Keep a bar caption centered on its own mark before trying sideways fallbacks.
                candidates.Add(new LabelCandidate(mark.Left + mark.Width / 2 - anchor.X, mark.Top + mark.Height / 2 - anchor.Y, .5, .5));
            } else if (bar) {
                candidates.Add(new LabelCandidate(0, positive ? -endGap : endGap, 0, positive ? 1 : 0));
                candidates.Add(new LabelCandidate(0, positive ? -endGap : endGap, 1, positive ? 1 : 0));
            }
            candidates.Add(new LabelCandidate(rightOffset, 0, 0, .5));
            candidates.Add(new LabelCandidate(leftOffset, 0, 1, .5));
            // A label beside the value edge can fit above a sloping envelope even when a
            // centered side label would intersect it and the top lane lacks a full gap.
            candidates.Add(new LabelCandidate(rightOffset, 0, 0, positive ? 1 : 0));
            candidates.Add(new LabelCandidate(leftOffset, 0, 1, positive ? 1 : 0));
            candidates.Add(new LabelCandidate(rightOffset, positive ? -spacing : spacing, 0, positive ? 1 : 0));
            candidates.Add(new LabelCandidate(leftOffset, positive ? -spacing : spacing, 1, positive ? 1 : 0));
            // Local extrema can have strokes on both sides of the first candidate. Try a
            // second lane before shortening the label, then the opposite vertical side.
            candidates.Add(new LabelCandidate(0, positive ? -spacing * 2 : spacing * 2, .5, positive ? 1 : 0));
            candidates.Add(new LabelCandidate(0, positive ? spacing : -spacing, .5, positive ? 0 : 1));
            // A lollipop's mark includes its complete stem back to zero. Its value caption
            // must stay beside the endpoint; a stem-edge fallback can cross the baseline
            // and appear to label a different observation. Keep the full stem obstacle.
            if (series.Kind != ChartSeriesKind.Lollipop) foreach (var alignment in new[] { .5, 0, 1 }) {
                candidates.Add(new LabelCandidate(0, mark.Top - anchor.Y - spacing, alignment, 1));
                candidates.Add(new LabelCandidate(0, mark.Bottom - anchor.Y + spacing, alignment, 0));
            }
        }
        if (series.SemanticRole == "point-callout" && placement != ChartDataLabelPlacement.Auto
            && placement != ChartDataLabelPlacement.Inside && placement != ChartDataLabelPlacement.Center) {
            // Callouts commonly mark a first/last extremum. Preserve the requested side
            // first, then keep the full caption beside its point when that side is outside.
            // Vertical lanes start at the marker's edges: a larger marker must not consume the spacing.
            var below = mark.Bottom - anchor.Y + spacing; var above = mark.Top - anchor.Y - spacing;
            foreach (var alignment in new[] { .5, 0, 1 }) {
                candidates.Add(new LabelCandidate(0, below, alignment, 0));
                candidates.Add(new LabelCandidate(0, above, alignment, 1));
            }
            candidates.Add(new LabelCandidate(leftOffset, 0, 1, .5));
            candidates.Add(new LabelCandidate(rightOffset, 0, 0, .5));
            if (calloutMetrics.HasValue) {
                // A broad caption at an endpoint can cross the adjacent sloping stroke in
                // the first lane. Try half and full measured text heights inward: jumping
                // straight to a full height can skip the clear band between two lines.
                // Placement still rejects every collision and out-of-bounds candidate.
                foreach (var fraction in new[] { .5, 1d }) {
                    var lane = calloutMetrics.Value.Height * fraction;
                    foreach (var direction in new[] { 1d, -1d }) {
                        var alignment = direction > 0 ? 0 : 1;
                        var offset = direction > 0 ? below + lane : above - lane;
                        candidates.Add(new LabelCandidate(leftOffset, offset, 1, alignment));
                        candidates.Add(new LabelCandidate(rightOffset, offset, 0, alignment));
                        candidates.Add(new LabelCandidate(0, offset, 1, alignment));
                        candidates.Add(new LabelCandidate(0, offset, 0, alignment));
                    }
                }
            }
        }
        var inside = placement == ChartDataLabelPlacement.Inside || placement == ChartDataLabelPlacement.Center;
        var autoInside = placement == ChartDataLabelPlacement.Auto && bar;
        if (autoInside) candidates.Add(new LabelCandidate(mark.Left + mark.Width / 2 - anchor.X, mark.Top + mark.Height / 2 - anchor.Y, .5, .5));
        var style = valueLabel == null ? resolvedLabel.Style : valueLabel.Style.Resolve(resolvedLabel.Style);
        var insideStyle = style;
        Themes.SvgPaint? paint = null;
        Themes.SvgPaint? insidePaint = null;
        if ((inside || autoInside)
            && valueLabel?.Style.Color == null
            && !chart.Options.DataLabelStyle.Color.HasValue && !series.DataLabelStyle.Color.HasValue
            && !(pointIndex < series.PointDataLabelStyles.Count && series.PointDataLabelStyles[pointIndex]?.Color != null)) {
            var colors = context.Theme.Resolve(context.ThemeMode);
            // Waterfall steps and their derived total can use status fills independently of the series palette.
            var fill = markFill ?? PointColor(series, seriesIndex, pointIndex, colors);
            if (bar || series.Kind == ChartSeriesKind.RangeBar) {
                var barStyle = chart.Options.Bars.ResolvePreparedVisualStyle();
                if (barStyle.Kind == ChartBarStyle.SegmentedCapsule) fill = ChartColorMath.WithOpacity(fill, barStyle.BodyOpacity);
            }
            var backdrop = ChartStateMark.Backdrop(chart.Options, colors, context.Frame);
            var ink = ChartMarkText.OnPreparedMark(fill, markFillRole ?? VisualChartPaint.SeriesRole(series, pointIndex), backdrop);
            insideStyle = style.Clone(); insideStyle.Color = ink.Color;
            insidePaint = fill.A == 255 && markFillPaint.HasValue ? SvgPaint.Contrast(fill, markFillPaint.Value) : ink.Paint;
        }
        if (inside) { style = insideStyle; paint = insidePaint; }
        var request = new LabelPlacementRequest(resolvedLabel.Text, anchor, style, candidates) {
            AssociatedMarkId = associatedId ?? PointId(seriesIndex, pointIndex), Paint = paint,
            AllowWrapping = resolvedLabel.Authored && placement == ChartDataLabelPlacement.Auto,
            AutoPointMarkBounds = resolvedLabel.Authored && placement == ChartDataLabelPlacement.Auto
                && (series.Kind is ChartSeriesKind.Line or ChartSeriesKind.StepLine or ChartSeriesKind.Area
                    or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea or ChartSeriesKind.Scatter) ? mark : null,
            AutoPointSpacing = spacing,
            Fallback = resolvedLabel.Fallback
        };
        if (labelId != null) ((CartesianLabels)labels).LabelIds.Add(request, labelId);
        if (inside) request.Bounds = mark;
        if (autoInside) ((CartesianLabels)labels).ContainedInk.Add(request, (mark, insideStyle, insidePaint));
        if (series.Kind is ChartSeriesKind.Line or ChartSeriesKind.StepLine or ChartSeriesKind.Area or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea or ChartSeriesKind.Scatter)
            ((CartesianLabels)labels).Outlined.Add(request);
        labels.Add(request);
    }

    private static void DrawDataLabels(VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot,
        List<LabelPlacementRequest> labels, List<LabelObstacle> obstacles, CartesianXZoomLayers? zoom = null, ChartRect? outputPlot = null) {
        FitOversizedDataLabels(builder, plot, labels, obstacles);
        foreach (var request in labels) request.MeasuredSize ??= builder.MeasureText(request.Text, request.Style);
        var placed = new LabelPlacementService().Place(labels, plot, obstacles, 2, builder.MeasureText);
        if (placed.Any(label => label.IsDropped || label.IsEllipsized))
            builder.AddDiagnostic(new VisualDiagnostic("cartesian.data-label-overflow", "Data labels were shortened or omitted to avoid marks and other labels within the available plot."));
        foreach (var label in placed) {
            var ink = ((CartesianLabels)labels).ContainedInk;
            var contained = ink.TryGetValue(label.Request, out var insideInk) && LabelPlacementService.Contains(insideInk.Bounds, label.Bounds);
            var displayedStyle = DisplayedStyle(contained ? insideInk.Style : label.Request.Style);
            var outlined = ((CartesianLabels)labels).Outlined.Contains(label.Request);
            var surface = context.Theme.Resolve(context.ThemeMode).Surface;
            var total = label.Request.AssociatedMarkId?.StartsWith("stack-total-", StringComparison.Ordinal) == true;
            var labelId = ((CartesianLabels)labels).LabelIds.TryGetValue(label.Request, out var distinctId) ? distinctId : label.Request.AssociatedMarkId;
            void Paint(VisualSceneBuilder target) {
                using (target.PushGroup(labelId + "-label-source", total ? "stack-total-label-source" : "data-label-source",
                    VisualMarkLabel.Metadata(label.Request.Text, total ? null : label.Request.AssociatedMarkId))) {
                    target.Text(label.Text, label.Bounds.Left, label.Bounds.Top + target.TextAscent(displayedStyle), displayedStyle,
                        role: total ? "stack-total-label" : "data-label",
                        id: labelId + "-label", paint: (contained ? insideInk.Paint : label.Request.Paint) ?? VisualChartPaint.Text(displayedStyle),
                        stroke: outlined ? surface : null, strokeWidth: outlined ? ChartTextHalo.SvgStrokeWidth(displayedStyle.EffectiveFontSize, displayedStyle.Font.Weight >= 700) : 0,
                        strokePaint: outlined ? SvgPaint.Of(surface, SvgColorRole.Surface) : null);
                }
            }
            if (zoom != null) zoom.Caption(CartesianXMotion.XTrack, outputPlot!.Value, labelId + "-label", label, Paint,
                ((CartesianLabels)labels).SourceX.TryGetValue(label.Request, out var sourceX) ? CartesianXSourceAdmission.Point(sourceX) : null);
            else if (!label.IsDropped) Paint(builder);
        }
    }

    private static TextStyle DisplayedStyle(TextStyle original) {
        var displayed = original.Clone();
        displayed.FontSize = original.EffectiveFontSize;
        displayed.Baseline = TextBaseline.Normal;
        displayed.TextCase = TextCaseTransform.None;
        return displayed;
    }
}
