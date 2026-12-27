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

    /// <summary>
    /// Whether a series can have plain points: observations without a marker, about which only the data says anything. Labels, mark
    /// options, item styles, measured colours and histogram bins speak for every point of their series.
    /// </summary>
    private static bool MayOmitPlainPoints(Chart chart, ChartSeries series, ChartSeriesColorSurface? colors) =>
        series.HistogramBinLayout == null && series.SemanticRole != "point-callout" && series.MarkOptions == null && !series.HasItemStyler
        && !(series.ShowDataLabels ?? (chart.Options.DataLabels.Visible ?? false))
        && (colors == null || colors.Scale == null && !colors.HasValues);

    private static bool IsPlainPoint(Chart chart, ChartSeries series, int index) {
        static bool Has<T>(IReadOnlyList<T?> overrides, int point) => point < overrides.Count && overrides[point] is not null;
        return !ShowMarker(chart, series, index) && series.ObservationMarkOptions(index) == null
            && !Has(series.PreparedLabels, index) && !Has(series.PreparedTooltips, index) && !Has(series.PointDataLabelStyles, index)
            && !Has(series.PointColors, index) && !Has(series.PointStrokeColors, index)
            && !Has(series.PointFillPatterns, index) && !series.PointFillOverrides.ContainsKey(index)
            && !series.ObservationIds.ContainsKey(index < series.SourcePointIndices.Count ? series.SourcePointIndices[index] : index);
    }
}
