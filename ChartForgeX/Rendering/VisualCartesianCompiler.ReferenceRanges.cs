using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    private static void IncludeReferenceExtents(Chart chart, VisualRenderContext context,
        MarkerExtents x, MarkerExtents primaryY, MarkerExtents secondaryY, ChartAxis primaryAxis) {
        var horizontalValues = ChartCartesianOrientation.IsHorizontal(chart);
        foreach (var annotation in chart.Annotations) {
            if (annotation.IsBand || annotation.HasSourceGeometry) continue;
            var radius = VisualReferenceStroke.PaintedWidth(annotation.StrokeStyle, annotation.Color, context.Theme.AxisStrokeWidth) / 2;
            if (radius <= 0) continue;
            var kind = ChartCartesianOrientation.AnnotationKind(annotation, horizontalValues);
            if (kind != ChartAnnotationKind.HorizontalLine)
                x.Include(annotation.Value, radius, chart.Options.XAxis);
            else if (annotation.ValueAxis == ChartAxisSide.Secondary)
                secondaryY.Include(annotation.Value, radius, chart.Options.SecondaryYAxis);
            else
                primaryY.Include(annotation.Value, radius, primaryAxis);
        }
    }
}
