using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>The axes of a scatter as the native renderer prepares them: ends, ticks with their captions, and how to write the ticks of a zoomed part.</summary>
internal sealed class ChartDataScatter {
    internal ChartDataScatter(ChartDataAxisProjection x, ChartDataAxisProjection y, double[] radii, ChartDataNumberRule? xRule, ChartDataNumberRule? yRule, bool zooms) {
        X = x; Y = y; Radii = radii; XRule = xRule; YRule = yRule; Zooms = zooms;
    }

    internal ChartDataAxisProjection X { get; }
    internal ChartDataAxisProjection Y { get; }
    internal double[] Radii { get; }
    internal ChartDataNumberRule? XRule { get; }
    internal ChartDataNumberRule? YRule { get; }

    /// <summary>Gets whether the browser can write the ticks of any part of both axes, so readers can zoom.</summary>
    internal bool Zooms { get; }
}

internal sealed partial class ChartDataBlock {
    /// <summary>The largest point radius the browser renderer draws.</summary>
    internal const double MaximumPointRadius = 100;

    /// <summary>
    /// Returns the axes of a scatter the browser draws as the native renderer does, or null for any other: points with a shape, fill or outline of
    /// their own, visible data labels, named positions on the horizontal axis, additional axes or axes that aren't linear, and settings
    /// the browser doesn't draw keep the native drawings.
    /// </summary>
    internal static ChartDataScatter? Scatter(Chart chart) {
        var options = chart.Options;
        if (chart.Series.Count is 0 or > MaximumSeries || chart.Series.Any(series => series.Kind != ChartSeriesKind.Scatter)) return null;
        if (chart.Series.Any(series => series.RenderPoints.Count > MaximumPathCategories) || chart.Series.Sum(series => (long)series.RenderPoints.Count) is 0 or > MaximumValues) return null;
        chart = WithPointTexts(chart);
        // What surrounds the points, and what the browser has no place for.
        if (!options.ShowAxes || !options.ShowGrid || options.IsSparkline || !options.ClipMarksToPlot
            || options.Legend.ItemFormatter != null || options.Legend.Items.Count > 0 || options.Legend.ShowPoints) return null;
        if (!PointAxis(options.XAxis) || !PointAxis(options.YAxis) || options.YAxis.Scale != ChartScaleKind.Linear || options.XAxis.Labels.Count > 0) return null;
        if (!Fits(options.XAxis.Title) || !Fits(options.YAxis.Title) || !ReferencesDrawable(chart, ChartAxisSide.Primary)) return null;
        var series = chart.Series.Select(item => Effective(chart, item)).ToArray();
        if (series.Any(item => !PointsAlike(item) || (item.ShowDataLabels ?? options.DataLabels.Visible ?? false))
            || ChartLegendVisibility.ForSeries(chart) && series.Any(item => !item.ShowInLegend)) return null;
        if (series.Any(item => item.PreparedLabels.Concat(item.PreparedTooltips).Any(text => text?.Length > 1800))
            // An empty tooltip suppresses it, which the browser does for no single point.
            || series.Any(item => item.PreparedTooltips.Any(text => text != null && string.IsNullOrWhiteSpace(text)))
            // Texts are listed by the points that were authored, which a decimated series no longer draws one by one.
            || series.Any(item => item.DecimationMode.HasValue && (item.PreparedLabels.Count > 0 || item.PreparedTooltips.Count > 0))) return null;
        ChartDataProjection? projection;
        double[] radii;
        try {
            // The ends of the data decide the axes, so a chart of a few points per series has the axes of the whole.
            var thin = chart.WithPreparationSeries(series.Select(Ends));
            var context = VisualExportRequest.ForChart(thin).Context;
            radii = series.Select(item => VisualMarkerScene.Radius(item, context)).ToArray();
            projection = thin.Prepare(context).Scene.DataProjection;
        } catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException) { return null; }
        if (projection?.Y is not { } y || radii.Any(radius => !(radius > 0 && radius <= MaximumPointRadius))) return null;
        var x = projection.X;
        if (!TicksDrawable(x) || !TicksDrawable(y)) return null;
        var time = options.XAxis.Scale == ChartScaleKind.Time;
        if (time) {
            // The browser picks the ticks of a time axis for its width and writes them itself.
            if (options.XAxis.ValueFormat != null || options.XAxis.TimeTickLabelFormatter != null || options.XAxis.HasExplicitTickCount || options.XAxis.HasTickPolicy) return null;
            // It reads instants to the millisecond, and writes them in the zone's numeric date order.
            foreach (var item in series) foreach (var point in item.RenderPoints)
                if (!ChartDateTime.TryFromOrderedOaDate(point.X, out _) || ChartDataTimeRule.Unix(point.X) % 10 != 0) return null;
            if (new[] { x.Minimum, x.Maximum }.Concat(x.DisplayTicks.Select(tick => tick.Value)).Any(value => !ChartDateTime.TryFromOrderedOaDate(value, out _))) return null;
            if (ChartDataTimeRule.Create(options.XAxis, x.Minimum, x.Maximum) == null) return null;
        }
        var xRule = time ? null : TickRule(options.XAxis, x);
        var yRule = TickRule(options.YAxis, y);
        return new ChartDataScatter(x, y, radii, xRule, yRule, yRule != null
            && (time || xRule != null));
    }

    /// <summary>Returns a scatter with the texts its label and tooltip callbacks write, and any other chart as it is.</summary>
    internal static Chart WithPointTexts(Chart chart) => chart.Series.Any(series => series.HasFormatters)
        && chart.Series.All(series => series.Kind == ChartSeriesKind.Scatter && !series.HasItemStyler)
            ? chart.CaptureCallbackPresentation(VisualExportRequest.ForChart(chart).Context) : chart;

    // An axis with the line, grid and captions the browser draws.
    private static bool PointAxis(ChartAxis axis) => axis.Visible && !axis.Reversed && axis.Scale is ChartScaleKind.Linear or ChartScaleKind.Time
        && axis.TimeSpacing == null && axis.TimeSessions == null && axis.CrossingCoordinate == null && axis.Grid == null && axis.MinorTickCount == 0
        && !(axis.HasExplicitLine && axis.ShowLine) && !axis.HasExplicitLabelAngle && axis.LabelOrientation == ChartAxisLabelOrientation.Fixed
        && !axis.MinimumTickSpacing.HasValue && !axis.MaximumTickSpacing.HasValue && axis.LabelDensity == ChartLabelDensity.Auto
        && axis.Labels.All(label => label.Groups.Count == 0);

    // Points that differ in place alone: one colour and radius a series, drawn as dots.
    private static bool PointsAlike(ChartSeries series) => series.ValueAxis == ChartAxisSide.Primary && series.AdditionalValueAxis == null
        && !series.Markers.HasNonRadiusConfiguration && !series.HasPointMarkers && series.Fill == null && series.FillPattern == ChartFillPattern.None
        && series.PointFillPatterns.All(pattern => !pattern.HasValue) && series.PointStrokeColors.All(color => !color.HasValue)
        && series.ColorScale == null && !series.ColorDimension.HasOverrides && string.IsNullOrWhiteSpace(series.SemanticRole) && series.StateRole == ChartSeriesState.None;

    private static bool TicksDrawable(ChartDataAxisProjection axis) {
        var ticks = axis.DisplayTicks;
        if (ticks.Count is < 2 or > 21 || !(axis.Maximum > axis.Minimum) || !ChartMath.IsFinite(axis.Maximum - axis.Minimum)) return false;
        for (var index = 0; index < ticks.Count; index++)
            if (!Fits(ticks[index].Text) || ticks[index].Value < axis.Minimum || ticks[index].Value > axis.Maximum || index > 0 && !(ticks[index].Value > ticks[index - 1].Value)) return false;
        return true;
    }

    // The points that hold the ends of both axes, and the first of each axis that isn't a whole number: axes over counts have whole ticks.
    private static ChartSeries Ends(ChartSeries series) {
        var points = series.RenderPoints;
        var kept = new SortedSet<int>();
        int left = 0, right = 0, low = 0, high = 0, brokenX = -1, brokenY = -1;
        for (var index = 0; index < points.Count; index++) {
            var (x, y) = (points[index].X, points[index].Y);
            if (x < points[left].X) left = index;
            if (x > points[right].X) right = index;
            if (y < points[low].Y) low = index;
            if (y > points[high].Y) high = index;
            if (brokenX < 0 && Math.Abs(x - Math.Round(x)) > 1e-9) brokenX = index;
            if (brokenY < 0 && Math.Abs(y - Math.Round(y)) > 1e-9) brokenY = index;
        }
        foreach (var index in new[] { left, right, low, high, brokenX, brokenY }) if (index >= 0 && index < points.Count) kept.Add(index);
        var ends = new ChartSeries(series.Id, series.Name, ChartSeriesKind.Scatter, kept.Select(index => new ChartPoint(points[index].X, points[index].Y))) {
            Color = series.Color, ShowInLegend = series.ShowInLegend, ShowDataLabels = false
        };
        if (series.MarkerRadius is double radius) ends.MarkerRadius = radius;
        return ends;
    }

    // The rule that writes any value of the axis as its ticks are written, or null where a formatter follows none. The automatic
    // captions shorten large ticks, which a zoomed axis can't, so their rule writes plain grouped numbers.
    private static ChartDataNumberRule? TickRule(ChartAxis axis, ChartDataAxisProjection projection) {
        if (axis.Labels.Count > 0) return null;
        if (axis.ValueFormat is not { } format) return new ChartDataNumberRule(string.Empty, string.Empty, 0, 0, true, ".", ",");
        var values = projection.DisplayTicks.Select(tick => tick.Value).ToList();
        for (var index = 0; index < values.Count; index++) if (format.Format(values[index]) != projection.DisplayTicks[index].Text) return null;
        // Uneven shares of the axis, so decimals a format cuts or keeps show.
        for (var probe = 1; probe <= 16; probe++) values.Add(projection.Minimum + (projection.Maximum - projection.Minimum) * (probe / 17.3));
        var texts = new ChartDataTexts(format.Culture);
        return texts.Numbers(values, values.Select(format.Format).ToArray()).All(reference => reference == -1) ? texts.Rules[0] : null;
    }

    private void WriteScatter(Json json, ChartDataDrawing drawing) {
        var scatter = drawing.Scatter!;
        double Place(double value) => _source.IsTime ? ChartDataTimeRule.Unix(value) / 10d : value;
        void Ticks(string ticks, string captions, ChartDataAxisProjection axis) {
            json.Name(ticks).Open('[');
            foreach (var tick in axis.DisplayTicks) json.Number(tick.Value);
            json.Close(']').Name(captions).Run(axis.DisplayTicks.Select(tick => (long?)_texts.Entry(tick.Text)));
        }
        json.Name("xd").Open('[').Number(Place(scatter.X.Minimum)).Number(Place(scatter.X.Maximum)).Close(']');
        if (!_source.IsTime) Ticks("xv", "xt", scatter.X);
        json.Name("yd").Open('[').Number(scatter.Y.Minimum).Number(scatter.Y.Maximum).Close(']');
        Ticks("vv", "vt", scatter.Y);
        // Authored ends stay when the page replaces a series; others follow the data.
        var chosen = new[] { _chart.Options.XAxis.Min, _chart.Options.XAxis.Max, _chart.Options.YAxis.Min, _chart.Options.YAxis.Max };
        if (chosen.Any(end => end.HasValue)) {
            json.Name("fix").Open('[');
            foreach (var end in chosen) json.Number(end.HasValue ? 1 : 0);
            json.Close(']');
        }
        var title = ChartTimeScale.DecorateTitle(_chart.Options.XAxis, _chart.Options.XAxis.Title);
        if (!string.IsNullOrWhiteSpace(title)) json.Name("xn").Text(title!);
        if (!string.IsNullOrWhiteSpace(_chart.Options.YAxis.Title)) json.Name("yn").Text(_chart.Options.YAxis.Title);
        json.Name("r").Open('[');
        foreach (var radius in scatter.Radii) json.Number(radius);
        json.Close(']');
        if (!ChartLegendVisibility.ForSeries(_chart)) json.Name("nolegend").Number(1);
        if (drawing.Range == null) return;
        if (scatter.XRule != null) WriteRule(json.Name("xf"), scatter.XRule);
        WriteRule(json.Name("yf"), scatter.YRule!);
    }

    // The identities, labels and tooltips of a scatter's points, in the order of its samples.
    private void WritePoints(Json json, ChartDataSeriesSource series, int first, int end) {
        var (source, order) = (series.Source, series.Order!);
        // A dictionary keeps texts that many points share once.
        int[] References(IReadOnlyList<string?> texts) => Enumerable.Range(first, end - first)
            .Select(at => order[at] >= 0 && order[at] < texts.Count && !string.IsNullOrWhiteSpace(texts[order[at]]) ? _texts.Entry(texts[order[at]]!) : -1).ToArray();
        if (source.DecimationMode.HasValue) return;
        WriteReferences(json, "l", References(source.PreparedLabels));
        WriteReferences(json, "tt", References(source.PreparedTooltips));
        // Identities apply when every point has one; otherwise points go by their places.
        if (end == first || Enumerable.Range(first, end - first).Any(at => !source.ObservationIds.ContainsKey(order[at]))) return;
        json.Name("id").Open('[');
        for (var at = first; at < end; at++) json.Text(source.ObservationIds[order[at]].Value);
        json.Close(']');
    }
}
