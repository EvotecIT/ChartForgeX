using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

/// <summary>One measured numeric key scene for matrix and Cartesian color dimensions.</summary>
internal static partial class VisualColorScaleLegendScene {
    /// <summary>Measures the optional heading lane shared by modern and legacy numeric key owners.</summary>
    internal static double HeadingHeight(VisualSceneBuilder builder, TextStyle style, double gap, string? heading) =>
        heading == null ? 0 : builder.MeasureText("Mg", style).Height + gap;

    /// <summary>Draws a heading within the caller's measured key bounds, preserving its complete semantic caption.</summary>
    internal static void Heading(VisualSceneBuilder builder, ChartRect bounds, TextStyle style, string prefix, string? heading) {
        if (heading == null) return;
        VisualStateSceneTools.Text(builder, heading,
            new ChartRect(bounds.Left, bounds.Top, bounds.Width, Math.Min(builder.MeasureText("Mg", style).Height, bounds.Height)),
            style, prefix + "-title", prefix + "-title");
    }

    // Bands read as a key: a square swatch with its caption beside it, rather than long bars with captions underneath.
    private const double BandSwatch = 12;

    private static double BandRow(double row) => Math.Max(BandSwatch, row);

    /// <summary>The natural width of each key entry: a swatch, a gap and its caption; the no-data entry comes last.</summary>
    private static double[] BandItems(VisualSceneBuilder builder, IReadOnlyList<string> captions, ChartLabels labels, TextStyle style, double gap, bool missing) {
        var row = builder.MeasureText("Mg", style).Height;
        var widths = captions.Select(caption => BandSwatch + gap / 2 + builder.MeasureText(caption, style).Width).ToList();
        if (missing) widths.Add(row + builder.MeasureText(labels.NoData, style).Width);
        return widths.ToArray();
    }

    /// <summary>Lays key entries out like a series legend: natural widths, left to right, wrapping only when a row is full.</summary>
    private static (double Left, int Row, double Width)[] BandFlow(double[] items, double gap, double width) {
        var placed = new (double Left, int Row, double Width)[items.Length];
        var spacing = gap * 3; var x = 0d; var row = 0;
        for (var index = 0; index < items.Length; index++) {
            var item = Math.Min(items[index], width);
            if (x > 0 && x + item > width + .000001) { row++; x = 0; }
            placed[index] = (x, row, item);
            x += item + spacing;
        }
        return placed;
    }

    private static double BandFlowHeight((double Left, int Row, double Width)[] flow, double row, double gap) =>
        (flow.Length == 0 ? 0 : (flow.Max(item => item.Row) + 1) * (BandRow(row) + gap)) + gap;

    /// <summary>Whether the no-data entry moves beside the key heading because it would otherwise cost a row of its own.</summary>
    private static bool BandMissingInHeading(VisualSceneBuilder builder, IReadOnlyList<string> captions, ChartLabels labels, TextStyle style,
        double gap, double width, double headingHeight, string? heading, double availableHeight) {
        var row = builder.MeasureText("Mg", style).Height;
        if (heading == null || headingHeight + .000001 < row) return false;
        var full = BandFlow(BandItems(builder, captions, labels, style, gap, true), gap, width);
        if (BandFlowHeight(full, row, gap) <= availableHeight + .000001) return false;
        var rows = BandFlow(BandItems(builder, captions, labels, style, gap, false), gap, width).Max(item => item.Row);
        var withMissing = BandFlow(BandItems(builder, captions, labels, style, gap, true), gap, width).Max(item => item.Row);
        var missingWidth = row + builder.MeasureText(labels.NoData, style).Width + gap / 2;
        return withMissing > rows && width - missingWidth - gap >= builder.MeasureText("…", style).Width;
    }

    private static int Columns(VisualSceneBuilder builder, TextStyle style, double width, double gap, string[]? captions) {
        if (captions == null) return 1;
        var widest = captions.Max(text => builder.MeasureText(text, style).Width);
        return Math.Max(1, Math.Min(captions.Length, (int)Math.Floor(width / Math.Max(1, widest + gap))));
    }

    /// <summary>Measures the same caption rows that Draw emits, using the caller's numeric formatting policy.</summary>
    internal static double Height(VisualSceneBuilder builder, ChartColorScale scale, ChartLabels labels, TextStyle style,
        double gap, double width, double maximum, bool missing, Func<IReadOnlyList<double>, string[]> formatValues, bool hasDomain = true,
        bool compact = false, double min = 0, double max = 0, bool inlineMissing = false, string? heading = null,
        ChartColorLegendStyle legendStyle = ChartColorLegendStyle.Auto, string? unit = null, ChartValueFormat? unitFormat = null) {
        if (scale.Captions.Count > 0) return CaptionedHeight(builder, scale, labels, style, gap, width, maximum, missing,
            formatValues, hasDomain, min, max, inlineMissing, heading, legendStyle);
        var row = builder.MeasureText("Mg", style).Height;
        var headingHeight = Math.Max(0, Math.Min(maximum, HeadingHeight(builder, style, gap, heading)));
        maximum = Math.Max(0, maximum - headingHeight);
        if (!hasDomain) return headingHeight + (inlineMissing ? 0 : Math.Max(0, Math.Min(maximum, row + gap)));
        var captions = scale.Mode == ChartColorScaleMode.Discrete ? ChartColorScaleLegend.BandCaptions(labels, scale, formatValues, unit, unitFormat, hasDomain ? max : null) : null;
        if (captions != null) {
            var flowMissing = missing && !inlineMissing && !BandMissingInHeading(builder, captions, labels, style, gap, width, headingHeight, heading, maximum);
            return headingHeight + Math.Max(0, Math.Min(maximum, BandFlowHeight(BandFlow(BandItems(builder, captions, labels, style, gap, flowMissing), gap, width), row, gap)));
        }
        var inlineMidpoint = compact && InlineMidpoint(builder, scale, labels, style, gap, width, min, max, formatValues, legendStyle);
        var plan = PlanLegacyLayout(builder, labels, style, gap, width, headingHeight, maximum, captions,
            scale.MidpointLabel != null && !inlineMidpoint, missing && !inlineMissing, heading);
        return headingHeight + Math.Max(0, Math.Min(maximum, plan.Height));
    }

    /// <summary>Draws shared canonical stops or bands, retaining full captions and domains independently of viewport fit.</summary>
    internal static void Draw(VisualSceneBuilder builder, ChartColorScale scale, ChartLabels labels, TextStyle style, double gap,
        ChartRect bounds, double min, double max, string prefix, bool missing, ChartMissingLook missingLook,
        Func<IReadOnlyList<double>, string[]> formatValues, string diagnosticCode = "matrix.scale-overflow", bool hasDomain = true,
        bool compact = false, ChartRect? missingBounds = null, string? heading = null, string? valueName = null,
        ChartColorLegendStyle legendStyle = ChartColorLegendStyle.Auto, string? unit = null, ChartValueFormat? unitFormat = null, bool showStepLabels = false, bool numericIntervals = false) {
        if (scale.Captions.Count > 0) {
            DrawCaptioned(builder, scale, labels, style, gap, bounds, min, max, prefix, missing, missingLook, formatValues,
                diagnosticCode, hasDomain, missingBounds, heading, valueName, legendStyle);
            return;
        }
        var row = builder.MeasureText("Mg", style).Height;
        var fullBounds = bounds;
        var headingHeight = Math.Max(0, Math.Min(bounds.Height, HeadingHeight(builder, style, gap, heading)));
        if (heading != null) bounds = new ChartRect(bounds.Left, bounds.Top + headingHeight, bounds.Width, Math.Max(0, bounds.Height - headingHeight));
        var captions = scale.Mode == ChartColorScaleMode.Discrete ? ChartColorScaleLegend.BandCaptions(labels, scale, formatValues, unit, unitFormat, hasDomain ? max : null) : null;
        var inlineMidpoint = hasDomain && compact && InlineMidpoint(builder, scale, labels, style, gap, bounds.Width, min, max, formatValues, legendStyle);
        var plan = PlanLegacyLayout(builder, labels, style, gap, bounds.Width, headingHeight, bounds.Height, captions,
            scale.MidpointLabel != null && !inlineMidpoint, hasDomain && missing && !missingBounds.HasValue, heading);
        var columns = plan.Columns; var rows = plan.Rows;
        var extra = (scale.MidpointLabel != null && !inlineMidpoint ? row + gap : 0) + (missing && !missingBounds.HasValue ? row + gap : 0);
        // A band key places its no-data entry in its own flow, so it never moves to the heading lane or a grid cell.
        var headingMissing = captions != null && hasDomain && missing && !missingBounds.HasValue
            && BandMissingInHeading(builder, captions, labels, style, gap, bounds.Width, headingHeight, heading, bounds.Height);
        var missingPlacement = captions == null ? plan.Missing
            : headingMissing ? new LegacyMissingPlacement(row + builder.MeasureText(labels.NoData, style).Width + gap / 2) : default;
        var missingHeadingWidth = missingPlacement.HeadingWidth;
        var flowMissing = captions != null && hasDomain && missing && !missingBounds.HasValue && !headingMissing;
        var flow = captions != null ? BandFlow(BandItems(builder, captions, labels, style, gap, flowMissing), gap, bounds.Width) : null;
        if (flow != null && hasDomain && BandFlowHeight(flow, row, gap) > bounds.Height + .000001)
            builder.AddDiagnostic(new VisualDiagnostic(diagnosticCode, "The numeric color key does not fit the viewport; complete scale values and captions remain in descriptive regions."));
        if (missingPlacement.Inline) extra -= row + gap;
        var available = Math.Max(0, bounds.Height - gap - extra);
        if (captions == null && hasDomain && rows * (12 + row + gap) > available + .000001)
            builder.AddDiagnostic(new VisualDiagnostic(diagnosticCode, "The numeric color key does not fit the viewport; complete scale values and captions remain in descriptive regions."));
        var pitchY = available / rows; var swatchHeight = Math.Min(12, Math.Max(0, pitchY - row - gap));
        var y = bounds.Top + gap; var midpointX = bounds.Left + bounds.Width / 2;
        var metadata = new Dictionary<string, string> { ["data-cfx-scale-mode"] = scale.Mode.ToString().ToLowerInvariant() };
        if (legendStyle != ChartColorLegendStyle.Auto) metadata["data-cfx-legend-style"] = legendStyle.ToString().ToLowerInvariant();
        if (captions == null && hasDomain) {
            metadata["data-cfx-min-value"] = VisualStateSceneTools.Number(scale.EffectiveMinimum(min));
            metadata["data-cfx-max-value"] = VisualStateSceneTools.Number(scale.EffectiveMaximum(max));
            metadata["data-cfx-midpoint-value"] = VisualStateSceneTools.Number(scale.EffectiveMidpoint(min, max));
        }
        builder.AddRegion(new VisualSemanticRegion(prefix, prefix, fullBounds, !hasDomain ? labels.NoData : captions != null ? string.Join("; ", captions)
            : string.Join(" – ", formatValues(new[] { scale.EffectiveMinimum(min), scale.EffectiveMaximum(max) }))));
        using (builder.PushGroup(prefix, prefix, metadata)) {
            var headingBounds = missingHeadingWidth > 0
                ? new ChartRect(fullBounds.Left, fullBounds.Top, fullBounds.Width - missingHeadingWidth - gap, fullBounds.Height) : fullBounds;
            Heading(builder, headingBounds, style, prefix, heading);
            if (missingHeadingWidth > 0) {
                var lane = new ChartRect(fullBounds.Right - missingHeadingWidth, fullBounds.Top, missingHeadingWidth, row);
                using (builder.PushClip(lane)) Missing(lane.Top, lane);
            }
            PositionedStops(builder, scale, fullBounds, prefix, formatValues, valueName);
            if (missing && missingBounds.HasValue) using (builder.PushClip(missingBounds.Value)) Missing(missingBounds.Value.Top, missingBounds);
            using (builder.PushClip(bounds)) {
                if (!hasDomain) {
                    if (!missingBounds.HasValue) Missing(bounds.Top);
                    return;
                }
                if (captions != null && flow != null) {
                    var line = BandRow(row);
                    for (var index = 0; index < flow.Length; index++) {
                        var left = bounds.Left + flow[index].Left; var top = y + flow[index].Row * (line + gap); var width = flow[index].Width;
                        if (index == captions.Length) {
                            Missing(top + (line - row) / 2, new ChartRect(left, top + (line - row) / 2, width, row));
                            continue;
                        }
                        var band = scale.Bands[index];
                        var source = new Dictionary<string, string> {
                            ["data-cfx-band"] = index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["data-cfx-label"] = captions[index],
                            ["data-cfx-lower-bound"] = index == 0 ? "" : VisualStateSceneTools.Number(scale.Bands[index - 1].UpperBound!.Value),
                            ["data-cfx-upper-bound"] = band.UpperBound.HasValue ? VisualStateSceneTools.Number(band.UpperBound.Value) : "",
                            ["data-cfx-lower-inclusive"] = "true", ["data-cfx-upper-exclusive"] = "true"
                        };
                        if (band.Label != null) source["data-cfx-band-label"] = band.Label;
                        Tile(index, new ChartRect(left, top + (line - BandSwatch) / 2, BandSwatch, BandSwatch),
                            ChartColorBlend.Solid(band.Color, SvgColorRole.Ramp), captions[index], source);
                        Caption(captions[index], new ChartRect(left + BandSwatch + gap / 2, top + (line - row) / 2, Math.Max(0, width - BandSwatch - gap / 2), row),
                            "band-" + index, TextAlignment.Left);
                    }
                    return;
                }
                {
                    var ticks = NumericTicks(scale.EffectiveMinimum(min), scale.EffectiveMaximum(max));
                    var intervalKey = numericIntervals && !scale.HasPositionedStops && legendStyle != ChartColorLegendStyle.Swatches && ticks.Length > 1;
                    var steps = ChartColorScaleLegend.Steps(scale, min, max); var width = bounds.Width / steps.Length;
                    if (scale.Mode == ChartColorScaleMode.Diverging && scale.EffectiveMaximum(max) > scale.EffectiveMinimum(min))
                        midpointX = legendStyle == ChartColorLegendStyle.Gradient || intervalKey ? bounds.Left + bounds.Width * ChartColorScaleLegend.MidpointRatio(scale, min, max)
                            : bounds.Left + (ChartColorScaleLegend.MidpointStep(scale, min, max, steps.Length) + .5) * width;
                    if (legendStyle == ChartColorLegendStyle.Gradient)
                        Gradient(builder, scale, new ChartRect(bounds.Left, y, bounds.Width, swatchHeight), min, max, prefix + "-gradient");
                    else if (intervalKey) {
                        // Numeric captions name interval boundaries. Sample each interval's
                        // colour at its midpoint instead of putting stop captions under swatch centres.
                        var boundaryLabels = formatValues(ticks);
                        for (var index = 0; index < ticks.Length - 1; index++) {
                            var value = ChartMath.InterpolateRange(ticks[index], ticks[index + 1], .5);
                            var left = bounds.Left + bounds.Width * ChartMath.Normalize(ticks[index], ticks[0], ticks[ticks.Length - 1]);
                            var right = bounds.Left + bounds.Width * ChartMath.Normalize(ticks[index + 1], ticks[0], ticks[ticks.Length - 1]);
                            Tile(index, new ChartRect(left, y, right - left, swatchHeight), scale.BlendFor(value, min, max),
                                boundaryLabels[index] + "–" + boundaryLabels[index + 1], new Dictionary<string, string> {
                                    ["data-cfx-value"] = VisualStateSceneTools.Number(value),
                                    ["data-cfx-formatted-value"] = formatValues(new[] { value })[0],
                                    ["data-cfx-lower-bound"] = VisualStateSceneTools.Number(ticks[index]),
                                    ["data-cfx-upper-bound"] = VisualStateSceneTools.Number(ticks[index + 1])
                                });
                        }
                    } else {
                        var stepLabels = formatValues(steps);
                        for (var index = 0; index < steps.Length; index++)
                            Tile(index, new ChartRect(bounds.Left + index * width, y, width, swatchHeight), scale.BlendFor(steps[index], min, max), stepLabels[index],
                                new Dictionary<string, string> { ["data-cfx-value"] = VisualStateSceneTools.Number(steps[index]) });
                    }
                    var endpoints = formatValues(new[] { scale.EffectiveMinimum(min), scale.EffectiveMaximum(max) });
                    Caption((scale.LowLabel ?? labels.Less) + " · " + endpoints[0],
                        new ChartRect(bounds.Left, y + swatchHeight + gap / 2, bounds.Width / 2, row), "low", TextAlignment.Left);
                    Caption((scale.HighLabel ?? labels.More) + " · " + endpoints[1],
                        new ChartRect(bounds.Left + bounds.Width / 2, y + swatchHeight + gap / 2, bounds.Width / 2, row), "high", TextAlignment.Right);
                    if (showStepLabels && steps[0] != steps[steps.Length - 1]) {
                        var positions = ticks.Select(value => bounds.Left + bounds.Width *
                            ChartMath.Normalize(value, scale.EffectiveMinimum(min), scale.EffectiveMaximum(max))).ToArray();
                        ChartRect? midpoint = null;
                        if (inlineMidpoint) {
                            var size = builder.MeasureText(scale.MidpointLabel + " · " + formatValues(new[] { scale.EffectiveMidpoint(min, max) })[0], style);
                            midpoint = new ChartRect(midpointX - size.Width / 2, y + swatchHeight + gap / 2, size.Width, row);
                        }
                        StepLabels(builder, positions, formatValues(ticks), style,
                            new ChartRect(bounds.Left, y + swatchHeight + gap / 2, bounds.Width, row),
                            builder.MeasureText((scale.LowLabel ?? labels.Less) + " · " + endpoints[0], style).Width,
                            builder.MeasureText((scale.HighLabel ?? labels.More) + " · " + endpoints[1], style).Width, gap, prefix, midpoint);
                    }
                    if (inlineMidpoint) Midpoint(y + swatchHeight + gap / 2);
                }
                y += rows * pitchY;
                if (scale.MidpointLabel != null && !inlineMidpoint) {
                    Midpoint(y);
                    y += row + gap;
                }
                if (missing && !missingBounds.HasValue && !missingPlacement.Inline) Missing(y);
            }
        }

        void Midpoint(double top) {
            var text = scale.MidpointLabel + " · " + formatValues(new[] { scale.EffectiveMidpoint(min, max) })[0];
            var lane = MidpointCaptionLane(builder, text, style, new ChartRect(bounds.Left, top, bounds.Width, row), midpointX,
                inwardEdges: legendStyle == ChartColorLegendStyle.Gradient || (numericIntervals && !scale.HasPositionedStops && legendStyle != ChartColorLegendStyle.Swatches));
            Caption(text, lane.Bounds, "midpoint", lane.Alignment);
        }

        void Missing(double top, ChartRect? target = null) {
            var lane = target ?? bounds;
            var box = new ChartRect(lane.Left, top + row * .15, row * .7, row * .7);
            using (VisualStateSceneTools.Mark(builder, prefix + "-empty", prefix + "-empty", box, labels.NoData,
                new Dictionary<string, string> { ["data-cfx-empty"] = "true" })) {
                VisualMissingDataScene.Swatch(builder, box, missingLook, prefix, style.Color);
            }
            Caption(labels.NoData, new ChartRect(lane.Left + row, top, Math.Max(0, lane.Width - row), row), "missing", TextAlignment.Left);
        }

        void Tile(int index, ChartRect box, ChartColorBlend blend, string label, Dictionary<string, string> source) {
            if (valueName != null && source.ContainsKey("data-cfx-value")) {
                if (!source.ContainsKey("data-cfx-formatted-value")) source["data-cfx-formatted-value"] = label;
                source["data-cfx-label-value"] = valueName;
            }
            using (VisualStateSceneTools.Mark(builder, prefix + "-" + index, prefix + "-step", box, label, source))
                builder.Rect(box, blend.Color, radius: 1, role: prefix + "-swatch", paint: VisualChartPaint.Fill(blend.Paint));
        }
        void Caption(string text, ChartRect box, string id, TextAlignment alignment) {
            if (id == "low" || id == "high") {
                // Endpoint ink can extend beyond its measured advance. Keep the key's
                // existing half-gap inside each caption lane, as for its swatch captions.
                var inset = Math.Min(gap / 2, box.Width / 2);
                box = new ChartRect(box.Left + inset, box.Top, Math.Max(0, box.Width - inset * 2), box.Height);
            }
            var captionStyle = captions != null || id == "midpoint" ? FitCaptionStyle(builder, text, style, box.Width) : style;
            VisualStateSceneTools.Text(builder, text, box, captionStyle, prefix + "-label", prefix + "-label-" + id, alignment);
        }
    }

    private readonly struct LegacyMissingPlacement {
        internal LegacyMissingPlacement(double headingWidth, int? cell = null) { HeadingWidth = headingWidth; Cell = cell; }
        internal double HeadingWidth { get; }
        internal int? Cell { get; }
        internal bool Inline => HeadingWidth > 0 || Cell.HasValue;
    }

    private readonly struct LegacyLayout {
        internal LegacyLayout(int columns, int rows, double height, LegacyMissingPlacement missing) {
            Columns = columns; Rows = rows; Height = height; Missing = missing;
        }
        internal int Columns { get; }
        internal int Rows { get; }
        internal double Height { get; }
        internal LegacyMissingPlacement Missing { get; }
    }

    /// <summary>Preserves comfortable keys, then finds the fewest readable band columns that retain their complete missing entry.</summary>
    private static LegacyLayout PlanLegacyLayout(VisualSceneBuilder builder, ChartLabels labels, TextStyle style, double gap,
        double width, double headingHeight, double bodyHeight, string[]? captions, bool midpoint, bool missing, string? heading) {
        var row = builder.MeasureText("Mg", style).Height;
        var columns = Columns(builder, style, width, gap, captions);
        var natural = Candidate(columns);
        if (!missing || captions == null || natural.Height <= bodyHeight + .000001) return natural;
        var missingLane = Math.Max(0, width - row);
        if (builder.MeasureText(labels.NoData, FitCaptionStyle(builder, labels.NoData, style, missingLane)).Width > missingLane + .000001)
            return natural;
        for (var candidate = columns + 1; candidate <= captions.Length; candidate++) {
            var cellWidth = width / candidate - gap / 2;
            if (captions.Any(text => builder.MeasureText(text, FitCaptionStyle(builder, text, style, cellWidth)).Width > cellWidth + .000001)) continue;
            var fitted = Candidate(candidate);
            if (fitted.Height <= bodyHeight + .000001) return fitted;
        }
        return natural;

        LegacyLayout Candidate(int count) {
            var rows = captions == null ? 1 : (int)Math.Ceiling(captions.Length / (double)count);
            var height = rows * (12 + row + gap) + gap + (midpoint ? row + gap : 0) + (missing ? row + gap : 0);
            var placement = MissingPlacement(builder, labels, style, gap, width, headingHeight, bodyHeight, height,
                captions?.Length ?? 0, count, rows, missing, heading);
            return new LegacyLayout(count, rows, placement.Inline ? height - row - gap : height, placement);
        }
    }

    /// <summary>Reuses measured free space before a missing row can collapse colors or force narrower band captions.</summary>
    private static LegacyMissingPlacement MissingPlacement(VisualSceneBuilder builder, ChartLabels labels,
        TextStyle style, double gap, double width, double headingHeight, double bodyHeight, double wantedBodyHeight,
        int bandCount, int columns, int rows, bool missing, string? heading) {
        if (!missing || wantedBodyHeight <= bodyHeight + .000001) return default;
        var row = builder.MeasureText("Mg", style).Height;
        var missingWidth = row + builder.MeasureText(labels.NoData, style).Width + gap / 2;
        // Retain this grid only when its full 12px strips and caption rows fit without the extra missing row.
        if (bandCount > 0 && columns * rows > bandCount
            && wantedBodyHeight - row - gap <= bodyHeight + .000001 && missingWidth <= width / columns - gap / 2)
            return new LegacyMissingPlacement(0, bandCount);
        if (heading == null || headingHeight + .000001 < row) return default;
        // The heading uses the existing bounded text fitter; its full caption stays in the semantic region.
        return width - missingWidth - gap >= builder.MeasureText("…", style).Width ? new LegacyMissingPlacement(missingWidth) : default;
    }

    /// <summary>Keeps the numeric anchor centered when readable; edge captions face inward within the measured key.</summary>
    internal static (ChartRect Bounds, TextAlignment Alignment) MidpointCaptionLane(VisualSceneBuilder builder,
        string text, TextStyle style, ChartRect lane, double anchor, bool inwardEdges = true) {
        anchor = Math.Max(lane.Left, Math.Min(lane.Right, anchor));
        var symmetric = Math.Max(0, 2 * Math.Min(anchor - lane.Left, lane.Right - anchor));
        if (!inwardEdges || symmetric > 0 && builder.MeasureText(text, FitCaptionStyle(builder, text, style, symmetric)).Width <= symmetric) {
            var left = Math.Max(lane.Left, anchor - symmetric / 2);
            return (new ChartRect(left, lane.Top, Math.Min(symmetric, Math.Max(0, lane.Right - left)), lane.Height), TextAlignment.Center);
        }
        return anchor <= lane.Left + lane.Width / 2
            ? (new ChartRect(anchor, lane.Top, Math.Max(0, lane.Right - anchor), lane.Height), TextAlignment.Left)
            : (new ChartRect(lane.Left, lane.Top, Math.Max(0, anchor - lane.Left), lane.Height), TextAlignment.Right);
    }

    /// <summary>Fits bounded key captions using the same measured, readable size policy for every consumer.</summary>
    internal static TextStyle FitCaptionStyle(VisualSceneBuilder builder, string text, TextStyle style, double width) {
        if (builder.MeasureText(text, style).Width <= width) return style;
        var fitted = style.Clone(); var minimum = Math.Min(VisualTextFitting.MinimumOrdinaryFontSize, style.EffectiveFontSize);
        fitted.FontSize = style.EffectiveFontSize; fitted.Baseline = TextBaseline.Normal;
        while (fitted.FontSize > minimum && builder.MeasureText(text, fitted).Width > width)
            fitted.FontSize = Math.Max(minimum, fitted.FontSize - .25);
        return fitted;
    }

    /// <summary>Retains every authored anchor as a source fact, independently of the bounded painted samples.</summary>
    internal static void PositionedStops(VisualSceneBuilder builder, ChartColorScale scale, ChartRect bounds, string prefix,
        Func<IReadOnlyList<double>, string[]> formatValues, string? valueName = null) {
        if (!scale.HasPositionedStops) return;
        var stops = scale.Stops;
        var values = formatValues(stops.Select(stop => stop.Value).ToArray());
        var captions = stops.Select((stop, index) => values[index] + " · " + stop.Color.ToHexRgba()).ToArray();
        var description = string.Join("; ", captions);
        builder.AddRegion(new VisualSemanticRegion(prefix + "-stops", prefix + "-stops", bounds, description));
        using (builder.PushGroup(prefix + "-stops", prefix + "-stops", new Dictionary<string, string> {
            ["data-cfx-positioning"] = "absolute", ["data-cfx-stop-count"] = VisualStateSceneTools.Number(stops.Count),
            ["aria-label"] = description
        })) for (var index = 0; index < stops.Count; index++) {
            var metadata = new Dictionary<string, string> {
                ["data-cfx-stop"] = VisualStateSceneTools.Number(index), ["data-cfx-value"] = VisualStateSceneTools.Number(stops[index].Value),
                ["data-cfx-color"] = stops[index].Color.ToHexRgba(), ["data-cfx-label"] = captions[index], ["aria-label"] = captions[index]
            };
            if (valueName != null) {
                metadata["data-cfx-formatted-value"] = values[index];
                metadata["data-cfx-label-value"] = valueName;
            }
            if (scale.Mode == ChartColorScaleMode.Diverging && scale.MidpointIndex == index) metadata["data-cfx-midpoint"] = "true";
            using (builder.PushGroup(prefix + "-stop-" + VisualStateSceneTools.Number(index), prefix + "-stop-source", metadata)) { }
        }
    }

    // Share a caption row only when actual glyph widths leave all three labels disjoint at their exact anchors.
    internal static bool InlineMidpoint(VisualSceneBuilder builder, ChartColorScale scale, ChartLabels labels, TextStyle style,
        double gap, double width, double min, double max, Func<IReadOnlyList<double>, string[]> formatValues, ChartColorLegendStyle legendStyle) {
        if (scale.Mode == ChartColorScaleMode.Discrete || scale.MidpointLabel == null || width <= 0) return false;
        var endpoints = formatValues(new[] { scale.EffectiveMinimum(min), scale.EffectiveMaximum(max) });
        var low = builder.MeasureText((scale.LowLabel ?? labels.Less) + " · " + endpoints[0], style).Width;
        var high = builder.MeasureText((scale.HighLabel ?? labels.More) + " · " + endpoints[1], style).Width;
        var midpoint = builder.MeasureText(scale.MidpointLabel + " · " + formatValues(new[] { scale.EffectiveMidpoint(min, max) })[0], style).Width;
        var x = MidpointAnchor(scale, min, max, width, legendStyle);
        return low + gap <= x - midpoint / 2 && x + midpoint / 2 + gap <= width - high;
    }

    /// <summary>The midpoint caption's centre from the key's left edge: under the midpoint of a diverging key, else centred.</summary>
    internal static double MidpointAnchor(ChartColorScale scale, double min, double max, double width, ChartColorLegendStyle legendStyle) {
        if (scale.Mode != ChartColorScaleMode.Diverging || scale.EffectiveMaximum(max) <= scale.EffectiveMinimum(min)) return width / 2;
        if (legendStyle == ChartColorLegendStyle.Gradient) return width * ChartColorScaleLegend.MidpointRatio(scale, min, max);
        var steps = ChartColorScaleLegend.Steps(scale, min, max).Length;
        return (ChartColorScaleLegend.MidpointStep(scale, min, max, steps) + .5) * width / steps;
    }
}
