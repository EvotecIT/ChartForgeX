using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

internal static partial class ExpressiveExamples {
    private static ChartGrid CreateFunnelSurfaceShowcase() {
        var values = new[] { new ChartPoint(1, 80), new ChartPoint(2, 55), new ChartPoint(3, 30) };
        var ink = ChartColor.FromRgba(37, 99, 235, 144);
        var palette = MarkSurfaceChart("Palette · diagonal shading").XLabels("Visit", "Try", "Buy").Funnel("Stages", values);
        var series = MarkSurfaceChart("Series colour · solid fill").XLabels("Visit", "Try", "Buy").Funnel("Stages", values, ink);
        var points = MarkSurfaceChart("Point colours · shaded transparency").XLabels("Visit", "Try", "Buy").Funnel("Stages", values);
        points.Series[0].PointColor(0, ink).PointColor(1, ChartColor.FromRgba(234, 88, 12, 144)).PointColor(2, ChartColor.FromRgba(22, 163, 74, 144));
        return new ChartGrid().Title("Funnel colour surfaces").Subtitle("Palette, series and point colours retain the same paint policy in SVG and PNG")
            .Theme(VisualTheme.Graphite()).Columns(3).PanelSize(360, 280).Padding(24)
            .Add(palette).Add(series).Add(points);
    }

    private static ChartGrid CreateMarkSurfaceShowcase() {
        var color = ChartColor.FromRgba(37, 99, 235, 144);
        var box = MarkSurfaceChart("Distribution · translucent body").BoxPlot("Latency", new[] {
            new ChartBoxPlot(1, 12, 28, 43, 58, 76), new ChartBoxPlot(2, 18, 34, 51, 67, 91)
        }, color);
        var price = MarkSurfaceChart("Price · centered outlines").Candlestick("Price", new[] {
            new ChartCandlestick(1, 32, 74, 19, 63), new ChartCandlestick(2, 68, 88, 31, 42)
        });
        var error = MarkSurfaceChart("Confidence · range and caps").ErrorBar("Estimate", new[] {
            new ChartErrorBar(1, 42, yBounds: new ChartErrorBounds(21, 65)), new ChartErrorBar(2, 64, yBounds: new ChartErrorBounds(39, 85))
        }, color);
        var band = MarkSurfaceChart("Interval · uniform surface").RangeBand("Expected", new[] {
            new ChartRangeBand(1, 20, 62), new ChartRangeBand(2, 30, 74), new ChartRangeBand(3, 38, 88)
        }, color);
        var bars = MarkSurfaceChart("Crosshatch · chart-relative pattern").Bar("Value", Points(42, 68, 81), color);
        bars.Series[0].FillPattern(ChartFillPattern.Crosshatch);
        var pie = MarkSurfaceChart("Parts · complete slice borders").Pie("Parts", Points(35, 45, 20));
        pie.Options.Theme = pie.Options.Theme.Configure(builder => { builder.Light.Palette = builder.Dark.Palette = new[] { color, ChartColor.FromRgba(234, 88, 12, 144), ChartColor.FromRgba(22, 163, 74, 144) }; });
        pie.Series[0].PointSliceOffset(0, 0.08);
        return new ChartGrid().Title("Chart mark surfaces").Subtitle("Shared opacity, fills, hatching and closed outlines in SVG and PNG")
            .Theme(VisualTheme.Graphite()).PanelThemes().Columns(2).PanelSize(600, 382).Padding(24)
            .Add(box).Add(price).Add(error).Add(band).Add(bars).Add(pie);
    }

    private static Chart MarkSurfaceChart(string title) {
        var chart = new Chart().Title(title).Theme(VisualTheme.Graphite()).Legend(false).ShowCard(false).DataLabels(false);
        chart.Options.ShowAxes = false;
        return chart;
    }
}
