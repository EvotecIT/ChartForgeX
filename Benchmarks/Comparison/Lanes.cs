using System.Text;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Drawing.Geometries;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.SKCharts;
using LiveChartsCore.SkiaSharpView.VisualElements;
using SkiaSharp;
using Chart = ChartForgeX.Core.Chart;

// Each lane builds the model and exports it, using the library's defaults except for size, title and legend.

internal static class ChartForgeXLane {
    internal static byte[] Render(Scenario scenario, bool png, bool adaptive) {
        var chart = Chart.Create().Size(Scenario.Width, Scenario.Height).Title(Scenario.Title).Legend();
        for (var series = 0; series < scenario.Y.Length; series++) {
            var points = new ChartPoint[scenario.X.Length]; var name = "S" + series;
            for (var i = 0; i < points.Length; i++) points[i] = new ChartPoint(scenario.X[i], scenario.Y[series][i]);
            _ = (scenario.Kind, adaptive) switch {
                (MarkKind.Bar, _) => chart.AddBar(name, points),
                (MarkKind.Scatter, true) => chart.AddAdaptiveScatter(name, points, Scenario.Width),
                (MarkKind.Scatter, false) => chart.AddScatter(name, points),
                (_, true) => chart.AddAdaptiveLine(name, points, Scenario.Width),
                _ => chart.AddLine(name, points)
            };
        }
        return png ? chart.ToPng() : Encoding.UTF8.GetBytes(chart.ToSvg());
    }
}

internal static class ScottPlotLane {
    internal static byte[] Render(Scenario scenario, bool png) {
        var plot = new ScottPlot.Plot();
        plot.Title(Scenario.Title);
        for (var series = 0; series < scenario.Y.Length; series++) {
            var name = "S" + series; var offset = series;
            if (scenario.Kind == MarkKind.Bar)
                plot.Add.Bars(scenario.X.Select(x => x * (scenario.Y.Length + 1) + offset).ToArray(), scenario.Y[series]).LegendText = name;
            else if (scenario.Kind == MarkKind.Scatter) plot.Add.ScatterPoints(scenario.X, scenario.Y[series]).LegendText = name;
            else plot.Add.ScatterLine(scenario.X, scenario.Y[series]).LegendText = name;
        }
        plot.ShowLegend();
        return png ? plot.GetImageBytes(Scenario.Width, Scenario.Height, ScottPlot.ImageFormat.Png)
            : Encoding.UTF8.GetBytes(plot.GetSvgXml(Scenario.Width, Scenario.Height));
    }
}

internal static class OxyPlotLane {
    internal static byte[] Render(Scenario scenario, bool png) {
        var model = new OxyPlot.PlotModel { Title = Scenario.Title, Background = OxyPlot.OxyColors.White };
        model.Legends.Add(new OxyPlot.Legends.Legend());
        // OxyPlot 2 draws bars horizontally.
        if (scenario.Kind == MarkKind.Bar) model.Axes.Add(new OxyPlot.Axes.CategoryAxis { Position = OxyPlot.Axes.AxisPosition.Left });
        for (var index = 0; index < scenario.Y.Length; index++) {
            var name = "S" + index; var values = scenario.Y[index];
            if (scenario.Kind == MarkKind.Bar) {
                var bars = new OxyPlot.Series.BarSeries { Title = name };
                foreach (var value in values) bars.Items.Add(new OxyPlot.Series.BarItem(value));
                model.Series.Add(bars);
            } else if (scenario.Kind == MarkKind.Scatter) {
                var scatter = new OxyPlot.Series.ScatterSeries { Title = name, MarkerType = OxyPlot.MarkerType.Circle, MarkerSize = 3 };
                for (var i = 0; i < values.Length; i++) scatter.Points.Add(new OxyPlot.Series.ScatterPoint(scenario.X[i], values[i]));
                model.Series.Add(scatter);
            } else {
                var line = new OxyPlot.Series.LineSeries { Title = name };
                for (var i = 0; i < values.Length; i++) line.Points.Add(new OxyPlot.DataPoint(scenario.X[i], values[i]));
                model.Series.Add(line);
            }
        }
        using var stream = new MemoryStream();
        if (png) OxyPlot.SkiaSharp.PngExporter.Export(model, stream, Scenario.Width, Scenario.Height);
        else new OxyPlot.SkiaSharp.SvgExporter { Width = Scenario.Width, Height = Scenario.Height }.Export(model, stream);
        return stream.ToArray();
    }
}

internal static class LiveChartsLane {
    internal static byte[] Render(Scenario scenario, bool png) {
        var series = new List<ISeries>();
        for (var index = 0; index < scenario.Y.Length; index++) {
            var name = "S" + index; var values = scenario.Y[index];
            if (scenario.Kind == MarkKind.Bar) { series.Add(new ColumnSeries<double> { Values = values, Name = name }); continue; }
            var points = new ObservablePoint[values.Length];
            for (var i = 0; i < points.Length; i++) points[i] = new ObservablePoint(scenario.X[i], values[i]);
            series.Add(scenario.Kind == MarkKind.Scatter ? new ScatterSeries<ObservablePoint> { Values = points, Name = name, GeometrySize = 6 }
                : new LineSeries<ObservablePoint> { Values = points, Name = name, GeometrySize = 0, Fill = null, LineSmoothness = 0 });
        }
        var chart = new SKCartesianChart {
            Width = Scenario.Width, Height = Scenario.Height, Series = series, LegendPosition = LiveChartsCore.Measure.LegendPosition.Top,
            Title = new DrawnLabelVisual(new LabelGeometry { Text = Scenario.Title, TextSize = 16, Paint = new SolidColorPaint(SKColors.Black) })
        };
        if (png) {
            using var image = chart.GetImage();
            using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
            return encoded.ToArray();
        }
        using var stream = new MemoryStream();
        using (var canvas = SKSvgCanvas.Create(SKRect.Create(Scenario.Width, Scenario.Height), stream)) chart.DrawOnCanvas(canvas);
        return stream.ToArray();
    }
}
