using System;
using System.Linq;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

internal static partial class ChartGuards {
    private static void ValidateSourceAnnotations(Chart chart) {
        ValidateSecondaryValueAnnotations(chart);
        foreach (var annotation in chart.Annotations.Where(item => item.HasSourceGeometry)) {
            if (!chart.Series.All(series => VisualCartesianCompiler.Supports(series.Kind)) || ChartCartesianOrientation.IsHorizontal(chart))
                throw new NotSupportedException("Source-coordinate annotations require a vertical Cartesian coordinate system.");
            if (annotation.SourceYAxis == ChartAxisSide.Secondary && !chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary))
                throw new InvalidOperationException("A source annotation on the secondary Y axis requires a series owning that axis.");
            var yAxis = annotation.SourceYAxis == ChartAxisSide.Secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
            var start = annotation.SourceStart!.Value;
            var end = annotation.SourceEnd ?? start;
            if (chart.Options.XAxis.Scale == ChartScaleKind.Logarithmic && (!chart.Options.XAxis.IsInLogarithmicDomain(start.X) || !chart.Options.XAxis.IsInLogarithmicDomain(end.X)))
                throw new InvalidOperationException("Source annotations on a logarithmic X axis require " + chart.Options.XAxis.LogarithmicDomainName + " source X coordinates.");
            if (yAxis.Scale == ChartScaleKind.Logarithmic
                && (!yAxis.IsInLogarithmicDomain(start.Y) || !yAxis.IsInLogarithmicDomain(end.Y)
                    || !yAxis.IsInLogarithmicDomain(start.Y + annotation.ChannelOffset) || !yAxis.IsInLogarithmicDomain(end.Y + annotation.ChannelOffset)))
                throw new InvalidOperationException("Source annotations on a logarithmic Y axis require " + yAxis.LogarithmicDomainName + " source Y coordinates on both boundaries.");
        }
    }

    // A secondary reference line has no projection outside a vertical Cartesian chart that owns that axis;
    // reject it instead of drawing it in primary units.
    private static void ValidateSecondaryValueAnnotations(Chart chart) {
        if (!chart.Annotations.Any(item => !item.HasSourceGeometry && item.ValueAxis == ChartAxisSide.Secondary)) return;
        if (chart.Options.IsSparkline || !chart.Series.All(series => VisualCartesianCompiler.Supports(series.Kind)) || ChartCartesianOrientation.IsHorizontal(chart))
            throw new NotSupportedException("Secondary-axis reference lines and bands require a vertical Cartesian chart.");
        if (!chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary && series.AdditionalValueAxis == null))
            throw new InvalidOperationException("A reference line or band on the secondary Y axis requires a series owning that axis.");
    }
}
