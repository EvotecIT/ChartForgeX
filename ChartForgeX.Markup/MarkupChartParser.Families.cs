using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Markup;

public sealed partial class MarkupChartParser {
    private static Chart BuildChart(ChartState state) {
        var chart = new Chart()
            .Title(state.Title)
            .Subtitle(state.Subtitle)
            .Size(state.Width, state.Height);
        if (state.Labels.Count > 0) chart.XLabels(state.Labels.ToArray());

        if (!BuildTypedChart(chart, state)) {
            if (state.Series.Count == 0) {
                var points = BuildSeriesPoints(state.Type, state.Values);
                AddSeries(chart, state.SeriesName, state.Type, points, null, state);
            } else {
                foreach (var series in state.Series) {
                    var type = string.IsNullOrWhiteSpace(series.Type) ? state.Type : series.Type;
                    var points = BuildSeriesPoints(type, series.Values);
                    AddSeries(chart, series.Name, type, points, series.Color, state);
                }
            }
        }

        if (chart.Series.Any(series => series.Kind == ChartSeriesKind.Gauge) && chart.Series.Count != 1)
            throw new ArgumentException("Gauge charts support exactly one series.");
        if (chart.Series.Any(series => series.Kind == ChartSeriesKind.Heatmap) && chart.Series.Any(series => series.Kind != ChartSeriesKind.Heatmap))
            throw new ArgumentException("Heatmap charts cannot be mixed with other series kinds in the same chart.");
        // Markup has one default stack per kind; source-unit and percentage members cannot share it.
        foreach (var stack in chart.Series.Where(series => series.Kind is ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar or ChartSeriesKind.StackedArea).GroupBy(series => series.Kind)) {
            if (stack.Select(series => series.NormalizedTo).Distinct().Count() > 1)
                throw new ArgumentException("Every series in the same stack must use the same NormalizedTo target, including null for source units.");
        }
        ApplyChartOptions(chart, state);
        ApplyAnnotations(chart, state);
        return chart;
    }

    private static void AddSeries(Chart chart, string name, string type, IEnumerable<ChartPoint> points, string? color, ChartState state) {
        var before = chart.Series.Count;
        switch (SourceText.Key(type)) {
            case "line":
                chart.Line(name, points, ParseColor(color));
                break;
            case "smoothline":
                chart.SmoothLine(name, points, ParseColor(color));
                break;
            case "stepline":
                chart.StepLine(name, points, ParseColor(color));
                break;
            case "area":
                chart.Area(name, points, ParseColor(color));
                break;
            case "smootharea":
                chart.SmoothArea(name, points, ParseColor(color));
                break;
            case "steparea":
                chart.StepArea(name, points, ParseColor(color));
                break;
            case "percentstackedarea":
                chart.StackedArea(name, points, ParseColor(color));
                chart.Series[chart.Series.Count - 1].NormalizedTo(100);
                break;
            case "smoothpercentstackedarea":
                chart.SmoothStackedArea(name, points, ParseColor(color));
                chart.Series[chart.Series.Count - 1].NormalizedTo(100);
                break;
            case "stackedbar":
            case "percentstackedbar":
                chart.Bars(b => b.Stacked()).Bar(name, points, ParseColor(color));
                if (SourceText.Key(type) == "percentstackedbar") chart.Series[chart.Series.Count - 1].NormalizedTo(100);
                break;
            case "stackedhorizontalbar":
            case "percentstackedhorizontalbar":
                chart.Bars(b => b.Stacked()).HorizontalBar(name, points, ParseColor(color));
                if (SourceText.Key(type) == "percentstackedhorizontalbar") chart.Series[chart.Series.Count - 1].NormalizedTo(100);
                break;
            case "heatmap":
                chart.HeatmapRow(name, points, ParseColor(color));
                break;
            case "gauge":
            case "lineargauge":
                var values = points.ToArray();
                if (values.Length != 1) throw new ArgumentException("Gauge series must declare exactly one numeric value.");
                if (SourceText.Key(type) == "lineargauge") chart.LinearGauge(name, values[0].Y, state.GaugeMinimum, state.GaugeMaximum, ParseColor(color));
                else chart.Gauge(name, values[0].Y, state.GaugeMinimum, state.GaugeMaximum, ParseColor(color));
                break;
            case "stackedarea":
                chart.StackedArea(name, points, ParseColor(color));
                break;
            case "smoothstackedarea":
                chart.SmoothStackedArea(name, points, ParseColor(color));
                break;
            case "scatter":
                chart.Scatter(name, points, ParseColor(color));
                break;
            case "lollipop":
                chart.Lollipop(name, points, ParseColor(color));
                break;
            case "dumbbell":
                AddDumbbellMarkupSeries(chart, name, points, color);
                break;
            case "radar":
                chart.Radar(name, points, ParseColor(color));
                break;
            case "funnel":
                chart.Funnel(name, points, ParseColor(color));
                break;
            case "pyramid":
                chart.Pyramid(name, points, ParseColor(color));
                break;
            case "polararea":
                chart.PolarArea(name, points);
                break;
            case "polar":
                chart.Polar(name, points, ParseColor(color));
                break;
            case "donut":
                chart.Legend(l => l.ShowPoints()).DataLabels().Pie(p => p.SliceLabelContent(ChartPieSliceLabelContent.LabelAndPercent)).Donut(name, points);
                break;
            case "pie":
                chart.Legend(l => l.ShowPoints()).DataLabels().Pie(p => p.SliceLabelContent(ChartPieSliceLabelContent.LabelAndPercent)).Pie(name, points);
                break;
            case "horizontalbar":
            case "hbar":
                chart.HorizontalBar(name, points, ParseColor(color));
                break;
            case "waterfall":
                chart.Waterfall(name, points, ParseColor(color));
                break;
            case "bar":
            case "column":
                chart.Bar(name, points, ParseColor(color));
                break;
            default:
                throw new ArgumentException("Unknown chart type '" + type + "'.");
        }

        if (!string.IsNullOrWhiteSpace(color) && chart.Series.Count > before && chart.Series[chart.Series.Count - 1].Color == null) {
            chart.Series[chart.Series.Count - 1].Color = ParseColor(color);
        }
    }

}
