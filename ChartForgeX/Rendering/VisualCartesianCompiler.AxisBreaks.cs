using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private const double BreakTooth = 3, BreakPitch = 12, BreakOverhang = 4;

    /// <summary>Settles the visible domain and gap width of every broken axis for one plot size, before anything is placed on it.</summary>
    private static void PrepareAxisBreaks(Chart chart, AxisLabelCache? labels, ChartRect plot, ChartRange range, ChartRange? secondaryRange,
        bool horizontal, ChartRange data, ChartRange? secondaryData) {
        if (!ChartAxisBreakValidation.HasBreaks(chart)) return;
        var options = chart.Options;
        PrepareX(options.XAxis, range, data);
        PrepareY(options.YAxis, range, data);
        if (secondaryRange != null && secondaryData != null) {
            if (horizontal) PrepareX(options.SecondaryXAxis, secondaryRange, secondaryData); else PrepareY(options.SecondaryYAxis, secondaryRange, secondaryData);
            // The shared axis has one domain; a secondary range only repeats it.
            if (horizontal && options.YAxis.HasBreaks) secondaryRange.SetYBounds(range.MinY, range.MaxY);
            if (!horizontal && options.XAxis.HasBreaks) secondaryRange.SetXBounds(range.MinX, range.MaxX);
        }
        if (labels?.HorizontalValueAxis is { } value) value.PreparedBreaks = options.XAxis.PreparedBreaks;
        if (labels?.HorizontalCategoryAxis is { } category) category.PreparedBreaks = options.YAxis.PreparedBreaks;

        void PrepareX(ChartAxis axis, ChartRange target, ChartRange source) {
            if (!axis.HasBreaks) return;
            var minimum = target.MinX; var maximum = target.MaxX;
            ChartAxisBreakMap.KeepEnds(axis, ref minimum, ref maximum, source.MinX, source.MaxX);
            target.SetXBounds(minimum, maximum);
            ChartAxisBreakMap.Prepare(axis, minimum, maximum, plot.Width);
        }
        void PrepareY(ChartAxis axis, ChartRange target, ChartRange source) {
            if (!axis.HasBreaks) return;
            var minimum = target.MinY; var maximum = target.MaxY;
            ChartAxisBreakMap.KeepEnds(axis, ref minimum, ref maximum, source.MinY, source.MaxY);
            target.SetYBounds(minimum, maximum);
            ChartAxisBreakMap.Prepare(axis, minimum, maximum, plot.Height);
        }
    }

    /// <summary>Chooses one readable step for all kept ranges of a linear axis, ending an automatic value axis on whole steps.</summary>
    private static void FitBrokenAxisTicks(VisualSceneBuilder builder, ChartAxis axis, double minimum, double maximum, double length,
        bool horizontal, TextStyle style, double gap, Func<double, string>? fallback, AxisLabelCache labels) {
        var snap = labels.SnapAxes.Contains(axis) && ChartValueAxisRange.Applies(axis);
        labels.SnappedDomains.Remove(axis);
        if (snap && labels.FreezeDomains && axis.PreparedValueTickStep is double frozen && frozen > 0 && ChartAxisBreakMap.KeptSpan(axis, minimum, maximum) / frozen <= 1000) {
            labels.SetFittedTicks(axis, ChartAxisBreakTicks.Stepped(axis, minimum, maximum, frozen));
            return;
        }
        var policy = axis.Clone(); var kept = ChartAxisBreakMap.KeptSpan(axis, minimum, maximum);
        if (labels.CountAxes.Contains(axis) && kept >= 2) policy.IntegerTicks = true;
        double Position(double value) => ChartScaleTransform.Normalize(value, minimum, maximum, axis) * length;
        var first = NumericFittingCount(axis, 0, kept, length, horizontal, style);
        if (axis.MaximumTickSpacing is double widest) first = WidestSpacingCount(policy, minimum, maximum, widest, Position);
        first = SpacingFittingCount(axis, first, length, raise: false);
        IReadOnlyList<double> ticks = Array.Empty<double>();
        for (var count = first; count >= 2; count--) {
            var low = minimum; var high = maximum;
            var step = ChartAxisBreakTicks.Step(policy, minimum, maximum, count);
            ticks = snap && !labels.FreezeDomains ? ChartAxisBreakTicks.Snap(policy, ref low, ref high, step) : ChartAxisBreakTicks.Stepped(policy, minimum, maximum, step);
            if (snap && !labels.FreezeDomains) { labels.SnappedDomains[axis] = (low, high); axis.PreparedValueTickStep = step > 0 ? step : null; ChartAxisBreakMap.Prepare(axis, low, high, length); }
            if (TickSpacingFits(axis, ticks, SnappedPosition) && AxisLabelSequenceFits(builder, axis, ticks, SnappedPosition, horizontal, style, gap, fallback, labels)) break;
            double SnappedPosition(double value) => ChartScaleTransform.Normalize(value, low, high, axis) * length;
        }
        labels.SetFittedTicks(axis, ticks);
    }

    /// <summary>Locates each visible break in the plot.</summary>
    private static List<PlacedAxisBreak> PlaceAxisBreaks(Chart chart, ChartRange range, ChartMapper map, ChartRange? secondaryRange, ChartMapper? secondaryMap, bool horizontal) {
        var result = new List<PlacedAxisBreak>();
        if (!ChartAxisBreakValidation.HasBreaks(chart)) return result;
        var options = chart.Options;
        Add(options.XAxis, ChartAxisDimension.X, "x", range.MinX, range.MaxX, map.X);
        Add(options.YAxis, ChartAxisDimension.Y, "y", range.MinY, range.MaxY, map.Y);
        if (secondaryRange == null || secondaryMap == null) return result;
        if (horizontal) Add(options.SecondaryXAxis, ChartAxisDimension.X, "secondary-x", secondaryRange.MinX, secondaryRange.MaxX, secondaryMap.X);
        else Add(options.SecondaryYAxis, ChartAxisDimension.Y, "secondary-y", secondaryRange.MinY, secondaryRange.MaxY, secondaryMap.Y);
        return result;

        void Add(ChartAxis axis, ChartAxisDimension dimension, string name, double minimum, double maximum, Func<double, double> project) {
            foreach (var item in axis.Breaks) {
                if (!item.Within(minimum, maximum)) continue;
                var from = project(item.From); var to = project(item.To);
                result.Add(new PlacedAxisBreak(ChartAxisBreakValidation.Facts(axis, dimension, item), name, item, Math.Min(from, to), Math.Max(from, to)));
            }
        }
    }

    /// <summary>Keeps captions out of the gaps, which are painted after everything that crosses them.</summary>
    private static void ReserveAxisBreaks(List<PlacedAxisBreak> breaks, VisualSceneBuilder builder, ChartRect plot, List<LabelObstacle> obstacles) {
        builder.AxisBreaks = breaks.Select(item => item.Facts).ToArray();
        foreach (var item in breaks)
            obstacles.Add(new LabelObstacle("axis-break-" + item.Name + "-" + Number(item.Range.From), item.Facts.Axis == ChartAxisDimension.X
                ? new ChartRect(item.Start, plot.Top, item.End - item.Start, plot.Height) : new ChartRect(plot.Left, item.Start, plot.Width, item.End - item.Start)));
    }

    /// <summary>Interrupts everything drawn so far at each visible break with a gap in the plot's own background, edged by two zigzag lines.</summary>
    private static void DrawAxisBreaks(List<PlacedAxisBreak> breaks, Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartRect plot, VisualThemeColors colors) {
        if (breaks.Count == 0) return;
        var surface = ChartStateMark.PaintedBackdrop(chart.Options, colors, context.Frame);
        foreach (var item in breaks) {
            var caption = chart.Options.Labels.Describe(new ChartDescriptionFacts(ChartDescriptionKind.AxisBreak, chart.Title, Array.Empty<string>(), 1, axisBreaks: new[] { item.Facts }));
            using (builder.PushGroup(null, "axis-break", new Dictionary<string, string> {
                ["data-cfx-axis"] = item.Name, ["data-cfx-break-from"] = Number(item.Range.From), ["data-cfx-break-to"] = Number(item.Range.To), ["role"] = "img", ["aria-label"] = caption })) {
                var tooth = Math.Min(BreakTooth, (item.End - item.Start) / 4);
                var vertical = item.Facts.Axis == ChartAxisDimension.X;
                var first = Edge(vertical, item.Start, item.Start + tooth); var last = Edge(vertical, item.End - tooth, item.End);
                builder.Path(Outline(first.Concat(last.Reverse())), fill: surface, role: "axis-break-gap", paint: VisualChartPaint.Fill(surface, SvgColorRole.Surface));
                foreach (var edge in new[] { first, last })
                    builder.Path(Outline(edge), stroke: colors.MutedForeground, strokeWidth: 1, role: "axis-break-edge", paint: VisualChartPaint.Stroke(colors.MutedForeground, SvgColorRole.Axis));
            }
        }

        static ChartPath Outline(IEnumerable<ChartPoint> points) =>
            new(points.Select((point, index) => index == 0 ? ChartPathCommand.MoveTo(point.X, point.Y) : ChartPathCommand.LineTo(point.X, point.Y)).ToArray());

        // A zigzag along the break, reaching a little over the axis rules at both ends of the plot.
        ChartPoint[] Edge(bool vertical, double low, double high) {
            var from = (vertical ? plot.Top : plot.Left) - BreakOverhang; var to = (vertical ? plot.Bottom : plot.Right) + BreakOverhang;
            var teeth = Math.Max(2, (int)Math.Round((to - from) / BreakPitch) * 2);
            return Enumerable.Range(0, teeth + 1).Select(index => {
                var along = from + (to - from) * index / teeth; var across = index % 2 == 0 ? low : high;
                return vertical ? new ChartPoint(across, along) : new ChartPoint(along, across);
            }).ToArray();
        }
    }

    /// <summary>One visible break with its extent across the plot.</summary>
    private sealed class PlacedAxisBreak {
        internal PlacedAxisBreak(ChartAxisBreakFacts facts, string name, ChartAxisBreak range, double start, double end) {
            Facts = facts; Name = name; Range = range; Start = start; End = end;
        }
        internal ChartAxisBreakFacts Facts { get; }
        internal string Name { get; }
        internal ChartAxisBreak Range { get; }
        internal double Start { get; }
        internal double End { get; }
    }
}
