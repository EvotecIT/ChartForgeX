using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    /// <summary>
    /// The column a static drawing condenses dense lines and areas in, in chart pixels: half a pixel at four times zoom, where any
    /// stroke is several pixels wide.
    /// </summary>
    internal const double StaticDenseColumn = .125;

    /// <summary>Whether this drawing keeps the shape and authored facts of a long series, but not every plain point.</summary>
    private static bool IsStaticDense(VisualRenderContext context, ChartSeries series) =>
        context.StaticDrawing && series.RenderPoints.Count >= DensePolyline.MinimumPoints;

    /// <summary>Dashes measure the complete contour and a smooth curve takes its slope from neighbouring points, so both keep every vertex.</summary>
    private static bool CondensesContour(ChartSeries series) => series.Interpolation != ChartInterpolation.Smooth
        && VisualSeriesStroke.SegmentStyles(series).All(segment => segment.Style?.Dash is not { Count: > 0 });

    /// <summary>Whether every observation of a line or area is a plain point, so its markers follow from their position alone.</summary>
    private static bool HasOnlyPlainPoints(ChartSeries series) =>
        series.Kind is ChartSeriesKind.Line or ChartSeriesKind.Area or ChartSeriesKind.StepLine or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea
        && series.PreparedLabels.Count == 0 && series.PreparedTooltips.Count == 0 && series.PointDataLabelStyles.Count == 0
        && series.PointColors.Count == 0 && series.PointStrokeColors.Count == 0 && series.PointFillPatterns.Count == 0
        && series.PointFillOverrides.Count == 0 && series.ObservationIds.Count == 0
        && series.Points.All(point => point.MarkOptions == null);

    /// <summary>
    /// Whether a series can have plain points: observations about which only the data says anything, unmarked or drawn with the marker
    /// of their series. Labels, mark options, item styles, measured colours and histogram bins speak for every point of their series.
    /// </summary>
    private static bool MayHavePlainPoints(Chart chart, ChartSeries series, ChartSeriesColorSurface? colors) =>
        series.HistogramBinLayout == null && series.SemanticRole != "point-callout" && series.MarkOptions == null && !series.HasItemStyler
        && !(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false))
        && (colors == null || colors.Scale == null && !colors.HasValues);

    private static bool IsPlainPoint(ChartSeries series, int index) {
        static bool Has<T>(IReadOnlyList<T?> overrides, int point) => point < overrides.Count && overrides[point] is not null;
        return ReferenceEquals(series.ResolvePointMarkers(index), series.Markers) && series.ObservationMarkOptions(index) == null
            && !Has(series.PreparedLabels, index) && !Has(series.PreparedTooltips, index) && !Has(series.PointDataLabelStyles, index)
            && !Has(series.PointColors, index) && !Has(series.PointStrokeColors, index)
            && !Has(series.PointFillPatterns, index) && !series.PointFillOverrides.ContainsKey(index)
            && !series.ObservationIds.ContainsKey(index < series.SourcePointIndices.Count ? series.SourcePointIndices[index] : index);
    }

    /// <summary>
    /// The consecutive plain markers of a scatter, drawn together. A point with facts of its own ends the run before it is drawn,
    /// so markers keep their order.
    /// </summary>
    private sealed class PlainMarkers {
        private readonly VisualSceneBuilder _builder;
        private readonly IReadOnlyList<VisualSceneMark> _template;
        private readonly bool _simple;
        private List<ChartPoint>? _centers;
        private int _expected;
        private PlainMarkers(VisualSceneBuilder builder, IReadOnlyList<VisualSceneMark> template, bool simple, int expected) { _builder = builder; _template = template; _simple = simple; _expected = expected; }

        /// <summary>Null when a marker is more than ellipses and paths, such as a hatched one, or takes its fill from its own bounds.</summary>
        internal static PlainMarkers? Create(VisualSceneBuilder builder, ChartSeries series, Action<VisualSceneBuilder> draw) {
            if (series.Fill != null) return null;
            var nodes = builder.Capture(draw);
            return nodes.Count == 0 || !nodes.All(VisualSceneMarkerRun.Supports) ? null : new PlainMarkers(builder, nodes.Cast<VisualSceneMark>().ToArray(),
                series.Markers.CustomPath == null && series.Markers.Shape != ChartMarkerShape.Pin, series.RenderPoints.Count);
        }

        internal void Add(ChartPoint center) => (_centers ??= new List<ChartPoint>(_expected)).Add(new ChartPoint(center.X, center.Y));

        internal void Flush() {
            if (_centers == null) return;
            // A run that ends early, or has most markers outside the plot, must not keep room for the whole series.
            if (_centers.Capacity / 2 > _centers.Count) _centers.TrimExcess();
            _builder.MarkerRun(new VisualSceneMarkerRun(_template, _centers, _simple));
            // The run keeps the list. Most series have one run; in one that points with marks of their own interrupt, the others grow as needed.
            _centers = null;
            _expected = 0;
        }
    }
}
