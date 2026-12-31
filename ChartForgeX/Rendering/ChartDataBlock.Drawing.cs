using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>What the browser renderer needs to draw a chart from its data block: its type, size and names.</summary>
internal sealed class ChartDataDrawing {
    internal ChartDataDrawing(string type, double height, string? title, string? description) {
        Type = type;
        Height = height;
        Title = title;
        Description = description;
    }

    internal string Type { get; }
    internal double Height { get; }
    internal string? Title { get; }
    internal string? Description { get; }

    /// <summary>Gets or sets the colour variables the native drawing paints with, for a chart that follows the page's theme.
    /// Paints are then written as the same custom property expressions; without them they are literal colours.</summary>
    internal SvgColorVariables? Variables { get; set; }

    /// <summary>Gets or sets the most periods and the longest age, in milliseconds, that appended live data keeps.</summary>
    internal (int? Points, double? Age) Live { get; set; }

    /// <summary>Gets or sets the axes of a scatter.</summary>
    internal ChartDataScatter? Scatter { get; set; }

    /// <summary>Gets or sets whether readers can zoom into a period or, in a scatter, an area, the group of charts that follow it, and the name of the reset control.</summary>
    internal (string? Group, string Label)? Range { get; set; }
}

internal sealed partial class ChartDataBlock {
    /// <summary>The most rows, columns, cells and states of a categorical heatmap the browser renderer draws.</summary>
    internal const int MaximumHeatmapRows = 5000, MaximumHeatmapColumns = 1000, MaximumHeatmapCells = 250_000, MaximumHeatmapStates = 64;

    /// <summary>The most series and categories of a series chart the browser renderer draws.</summary>
    internal const int MaximumSeries = 32, MaximumCategories = 10000;

    /// <summary>The most categories of a line or area chart, which the browser draws as one shape per series, and the most values of a series chart.</summary>
    internal const int MaximumPathCategories = 250_000, MaximumValues = 1_000_000;

    // Hatch lines are drawn in the backdrop colour at this opacity, as the native pattern tiles draw them.
    private const double HatchOpacity = .45;

    /// <summary>Gets or sets the drawing the block also describes, written as its <c>d</c> member.</summary>
    internal ChartDataDrawing? Drawing { get; set; }

    /// <summary>
    /// Returns the browser renderer's type for the chart, or null when the renderer can't draw it as the native renderer does:
    /// mixed or unsupported series kinds, smooth or differently stepped series, a subtitle, visible data labels, tooltips, hidden axes or grids, mark options, item styles or point colours, annotations, plot regions, additional value
    /// axes, a value axis that isn't linear or has set bounds, line breaks the data doesn't mark, uneven category positions, or more
    /// rows, columns, cells, states or series than the renderer takes. A chart of scatters alone has rules of its own (<see cref="Scatter(Chart)"/>).
    /// </summary>
    internal static string? DrawingType(Chart chart) {
        var all = chart.Series;
        // The browser has no place for a subtitle.
        if (all.Count == 0 || ChartAxisBreakValidation.HasBreaks(chart) || chart.PlotRegions.Count > 0 || !string.IsNullOrWhiteSpace(chart.Subtitle)) return null;
        // Mark options, item styles and point colours change single marks, which the data form draws alike.
        if (all.Any(item => item.MarkOptions != null || item.HasItemStyler || item.PointColors.Any(color => color.HasValue)
            || item.RenderPoints.Any(point => point.MarkOptions != null))) return null;
        // The browser takes names and cell texts of at most 2,000 characters, and draws axes in their usual direction.
        var name = chart.Accessibility.Name ?? (!string.IsNullOrWhiteSpace(chart.Title) ? chart.Title : chart.Options.Labels.UntitledChart);
        if (!Fits(name, true) || !Fits(chart.Title) || all.Any(item => !Fits(item.Name)) || chart.Options.XAxis.Reversed || chart.Options.YAxis.Reversed
            || chart.Options.SecondaryXAxis.Reversed || chart.Options.SecondaryYAxis.Reversed) return null;
        if (all.All(series => series.Kind == ChartSeriesKind.Heatmap && series.IsCategoricalHeatmapRow))
            return chart.Annotations.Count == 0 && HeatmapDrawable(chart) ? "heatmap" : null;
        if (all.All(series => series.Kind == ChartSeriesKind.Scatter)) return Scatter(chart) != null ? "scatter" : null;
        var source = new ChartDataSource(chart);
        if (source.Kind == ChartDataTableKind.Periods) return TimelineDrawable(chart, source) ? "timeline" : null;
        if (source.Kind != ChartDataTableKind.Series || source.Unsupported.Count > 0 || source.Series.Count is 0 or > MaximumSeries) return null;
        // Each series as the native renderer draws it: authored settings, else the theme's defaults for its kind, such as a curve.
        var series = source.Series.Select(item => Effective(chart, item.Source)).ToArray();
        if (series.Length != all.Count) return null;
        // What the native drawing shows beside the marks and the browser has no place for.
        var options = chart.Options;
        if (!options.ShowAxes || !options.ShowGrid || options.IsSparkline
            || options.Legend.ItemFormatter != null || options.Legend.Items.Count > 0 || options.Legend.ShowPoints
            || series.Any(item => (item.ShowDataLabels ?? options.DataLabels.Visible ?? false) || item.TooltipFormatter != null || item.PreparedTooltips.Any(text => text != null))
            || !HidesLegend(chart) && series.Any(item => !item.ShowInLegend)) return null;
        var first = series[0];
        // The browser draws solid segments, straight or stepped alike in every series, stacks values as they are and spaces time
        // by elapsed time. Step lines and areas are lines and areas that step.
        if (series.Any(item => Family(item.Kind) != Family(first.Kind) || item.ValueAxis != first.ValueAxis || item.AdditionalValueAxis != null
                || item.HistogramBinLayout != null || item.Interpolation is not (ChartInterpolation.Linear or ChartInterpolation.Step)
                || item.Interpolation != first.Interpolation || item.Interpolation == ChartInterpolation.Step && item.StepPosition != first.StepPosition
                || item.NormalizedTo != null || item.StrokeStyle != null || item.StrokeSegments.Count > 0)
            || chart.Options.XAxis.TimeSpacing != null || chart.Options.XAxis.TimeSessions != null
            || chart.Options.YAxis.TimeSpacing != null || chart.Options.YAxis.TimeSessions != null)
            return null;
        var horizontal = ChartCartesianOrientation.IsHorizontal(chart);
        var stacked = chart.Options.Bars.Mode == ChartBarMode.Stacked;
        string? type = first.Kind switch {
            ChartSeriesKind.Line or ChartSeriesKind.StepLine when !horizontal => "line",
            ChartSeriesKind.Area or ChartSeriesKind.StepArea when !horizontal => "area",
            ChartSeriesKind.StackedArea when !horizontal && series.All(item => item.StackGroup == first.StackGroup) => "stacked-area",
            // A chart-wide stacked mode stacks bars without a named group, which the browser draws only for columns in one group.
            ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar when horizontal => series.All(item => item.StackGroup == null) && !stacked ? "bar" : null,
            ChartSeriesKind.Bar when series.All(item => item.StackGroup == null) => stacked ? "stacked" : "column",
            ChartSeriesKind.Bar when series.All(item => item.StackGroup != null && item.StackGroup == first.StackGroup) => "stacked",
            _ => null
        };
        // Limits and bands across the plot are drawn from their values; other annotations keep the native drawings.
        if (chart.Annotations.Count > 0 && (type == "bar" || !ReferencesDrawable(chart, first.ValueAxis))) return null;
        // Only lines and areas step; a stepped bar series isn't drawn from its data.
        if (type == null || type is not ("line" or "area" or "stacked-area") && first.Interpolation != ChartInterpolation.Linear) return null;
        // The browser places values on a linear axis from zero over the data, and draws a line through every sample.
        var axis = ChartCartesianOrientation.ValueAxis(chart, first.ValueAxis);
        if (!axis.Visible || !ChartCartesianOrientation.CategoryAxis(chart).Visible) return null;
        if (axis.Scale != ChartScaleKind.Linear || axis.Max.HasValue || axis.Min is double min && (min != 0 || series.Any(item => item.RenderPoints.Any(point => point.Y < 0))))
            return null;
        // The native drawing fits its value ticks to measured spacing and label density; the browser doesn't measure them.
        if (axis.MinimumTickSpacing.HasValue || axis.MaximumTickSpacing.HasValue || axis.LabelDensity != ChartLabelDensity.Auto) return null;
        // Categories take their positions from the data: a logarithmic category axis or one with set bounds keeps its drawings.
        var categoryAxis = ChartCartesianOrientation.CategoryAxis(chart);
        if (categoryAxis.Scale is not (ChartScaleKind.Linear or ChartScaleKind.Time) || categoryAxis.Min.HasValue || categoryAxis.Max.HasValue) return null;
        var keys = source.Keys();
        if (keys.Length == 0 || keys.Length > (type is "line" or "area" or "stacked-area" ? MaximumPathCategories : MaximumCategories)
            || (long)keys.Length * series.Length > MaximumValues || keys.Any(key => key.Occurrence > 0)) return null;
        // One stacked-area group, stacked as the native layout stacks it (ChartStackLayout). Its aligned missing-data policies add
        // vertices where a member has no value, which the browser doesn't; with a value in every row they draw alike.
        if (type == "stacked-area" && first.StackedAreaMissingData != ChartStackedAreaMissingDataPolicy.Independent
            && series.Any(item => item.RenderPoints.Count != keys.Length)) return null;
        // The browser breaks a line at every row a series has no value in. A missing value is such a row, so the break is drawn;
        // a break between neighbouring rows, or rows that only another series has between two joined samples, would be drawn
        // differently, so those charts keep their drawings. The browser joins samples in row order and the native drawing in the
        // series' order, so a series whose samples aren't in row order keeps its drawing too.
        if (type is "line" or "area" or "stacked-area") {
            var position = new Dictionary<double, int>();
            for (var index = 0; index < keys.Length; index++) position[keys[index].X] = index;
            foreach (var item in series) {
                var points = item.RenderPoints;
                for (var index = 1; index < points.Count; index++) {
                    if (!position.TryGetValue(points[index].X, out var at) || !position.TryGetValue(points[index - 1].X, out var before)) return null;
                    if (at <= before || points[index].BreakBefore != at - before > 1) return null;
                }
            }
        }
        // Lines and areas over time are placed by instant; everything else takes one equal band per category.
        // The browser reads instants to the millisecond, so a sample between two milliseconds would move there (and could meet
        // its neighbour). Time axes keep instants to a tenth of a millisecond, so whole milliseconds are exact.
        if (source.IsTime) {
            // Samples closer than a tenth of a millisecond would share one instant there.
            var instants = keys.Select(key => ChartDataTimeRule.Unix(key.X)).ToArray();
            for (var index = 0; index < instants.Length; index++)
                if (instants[index] % 10 != 0 || index > 0 && instants[index] <= instants[index - 1]) return null;
            return type is "line" or "area" or "stacked-area" ? type : null;
        }
        for (var index = 1; index < keys.Length; index++) if (keys[index].X - keys[index - 1].X != 1) return null;
        if (keys.Any(key => !Fits(source.CategoryText(key.X)))) return null;
        return type;
    }

    // The series with the theme's defaults for its kind resolved, as chart preparation resolves them (Chart.PresentationView).
    private static ChartSeries Effective(Chart chart, ChartSeries series) => series.WithThemeDefaults(chart.Options.Theme, chart.Options, chart.Series.ToList().IndexOf(series));

    private static ChartSeriesKind Family(ChartSeriesKind kind) => kind switch {
        ChartSeriesKind.StepLine => ChartSeriesKind.Line,
        ChartSeriesKind.StepArea => ChartSeriesKind.Area,
        _ => kind
    };

    private static bool HeatmapDrawable(Chart chart) {
        var rows = chart.Series;
        var columns = Columns(chart);
        if (rows.Count > MaximumHeatmapRows || columns.Length is 0 or > MaximumHeatmapColumns || (long)rows.Count * columns.Length > MaximumHeatmapCells) return false;
        // Every state a cell resolves to is listed, registered or not.
        var legend = new ChartStateCategoryLegend(chart);
        var states = new HashSet<string>(legend.Categories.Select(state => state.Key), StringComparer.Ordinal);
        foreach (var row in rows) foreach (var cell in row.HeatmapCells) if (cell.HasValue) states.Add(legend.Resolve(cell.Value.State).Key);
        if (states.Count is 0 or > MaximumHeatmapStates) return false;
        var format = ChartAxisValueFormatter.Create(chart.Options.XAxis, columns);
        if (columns.Any(column => !Fits(format(column))) || rows.Any(row => !Fits(row.Name, true) || !Fits(row.LaneGroup))) return false;
        if (legend.Categories.Concat(rows.SelectMany(row => row.HeatmapCells).Where(cell => cell.HasValue).Select(cell => legend.Resolve(cell!.Value.State)))
                .Any(state => !Fits(state.Key, true) || !Fits(state.Label, true))) return false;
        // A link keeps its text as written, and the browser takes no control characters in it.
        if (rows.Any(row => row.HeatmapCells.Any(cell => cell.HasValue && (!Fits(cell.Value.Tooltip) || !Fits(cell.Value.Text)
                || !Fits(cell.Value.Href) || cell.Value.Href?.Any(char.IsControl) == true)))) return false;
        if (rows.Any(row => row.RenderPoints.Any(point => point.X != Math.Floor(point.X) || point.X < 1) || row.HeatmapCells.Any(cell => cell?.MarkOptions != null))) return false;
        return ChartCategoryGroupPlan.TryCreateMatrix(chart.Options.XAxis, columns, horizontal: false) == null
            && ChartCategoryGroupPlan.TryCreateMatrix(chart.Options.YAxis, Enumerable.Range(1, rows.Count).Select(index => (double)index), horizontal: true) == null;
    }

    // Without a request the browser names every series, also a single one.
    private static bool HidesLegend(Chart chart) => !chart.Options.Legend.Visible || chart.Series.All(series => !series.ShowInLegend);

    // Texts the browser renderer takes: at most 2,000 characters, and not blank where it needs one.
    private static bool Fits(string? text, bool required = false) =>
        text == null ? !required : text.Length <= 2000 && (!required || !string.IsNullOrWhiteSpace(text));

    private static double[] Columns(Chart chart) {
        var count = chart.Series.Select(row => Math.Max(row.HeatmapCells.Count, row.HeatmapColumnCount ?? 0)).DefaultIfEmpty(0).Max();
        return Enumerable.Range(1, count).Select(index => (double)index).ToArray();
    }

    private Json WriteDrawing(ChartDataDrawing drawing) {
        var json = new Json().Name("d").Open('{').Name("type").Text(drawing.Type).Name("h").Number(Math.Round(drawing.Height, 1));
        if (!string.IsNullOrWhiteSpace(drawing.Title)) json.Name("title").Text(drawing.Title!);
        if (!string.IsNullOrWhiteSpace(drawing.Description)) json.Name("desc").Text(drawing.Description!);
        // Steps change value where the native path changes it (ChartPathBuilder): every series steps alike.
        var first = drawing.Type is "line" or "area" or "stacked-area" ? Effective(_chart, _chart.Series[0]) : null;
        if (first?.Interpolation == ChartInterpolation.Step)
            json.Name("step").Text(first.StepPosition switch { ChartStepPosition.Start => "start", ChartStepPosition.Middle => "middle", _ => "end" });
        // Text, axis text and grid lines, painted as the native drawing paints them.
        var theme = _chart.Options.ThemeMode == ThemeMode.Auto ? _chart.Options.Theme.ResolvePresentation(ThemeMode.Light) : _chart.Options.ResolvedTheme;
        json.Name("ink").Open('[').Text(Paint(drawing, theme.Text, 1, SvgColorRole.Text)).Text(Paint(drawing, theme.Text2, 1, SvgColorRole.Text))
            .Text(Paint(drawing, theme.Grid, 1, SvgColorRole.Grid));
        // The rings around points are drawn in the colour behind them.
        if (drawing.Scatter != null) json.Text(Paint(drawing, ChartStateMark.Backdrop(_chart), 1, SvgColorRole.Surface));
        json.Close(']');
        if (drawing.Type == "heatmap") WriteHeatmap(json, drawing);
        else if (drawing.Type == "timeline") WriteTimeline(json, drawing);
        else {
            if (drawing.Scatter != null) WriteScatter(json, drawing);
            else {
                WriteValueTicks(json, drawing);
                if (HidesLegend(_chart)) json.Name("nolegend").Number(1);
            }
            WriteReferences(json, drawing);
        }
        if (drawing.Live.Points.HasValue || drawing.Live.Age.HasValue) {
            json.Name("live").Open('{');
            if (drawing.Live.Points is int points) json.Name("max").Number(points);
            if (drawing.Live.Age is double age) json.Name("span").Number(age);
            json.Close('}');
        }
        if (drawing.Range is { } range) {
            json.Name("range").Open('{').Name("label").Text(range.Label);
            if (range.Group != null) json.Name("group").Text(range.Group);
            json.Close('}');
        }
        return json.Close('}');
    }

    // The browser draws the value axis from zero over the data (cfx-renderer domain()) on the ticks written here: the value
    // axis's clean steps, whole numbers for counts, out to the next clean tick beyond the data, as the native drawing ends its
    // axis (ChartValueAxisRange). Their labels take the axis's own format, so units, percentages and durations read alike.
    private void WriteValueTicks(Json json, ChartDataDrawing drawing) {
        double low = 0, high = 0;
        if (drawing.Type is "stacked" or "stacked-area") {
            foreach (var group in _chart.Series.SelectMany(series => series.RenderPoints).GroupBy(point => point.X)) {
                low = Math.Min(low, group.Where(point => point.Y < 0).Sum(point => point.Y));
                high = Math.Max(high, group.Where(point => point.Y > 0).Sum(point => point.Y));
            }
        } else {
            foreach (var point in _chart.Series.SelectMany(series => series.RenderPoints)) { low = Math.Min(low, point.Y); high = Math.Max(high, point.Y); }
        }
        // The axis reaches every limit, as the native one does.
        foreach (var item in _chart.Annotations) {
            low = Math.Min(low, Math.Min(item.Value, item.EndValue ?? item.Value)); high = Math.Max(high, Math.Max(item.Value, item.EndValue ?? item.Value));
        }
        if (low == high) { low = 0; high = 1; }
        var ticks = CleanValueTicks(drawing, ref low, ref high);
        if (ticks == null) ticks = Enumerable.Range(0, 5).Select(tick => low + (high - low) * (tick / 4.0)).ToArray();
        else {
            json.Name("vv").Open('[');
            foreach (var tick in ticks) json.Number(tick);
            json.Close(']');
        }
        var format = _source.ValueText(_chart.Series[0]);
        json.Name("vt").Run(ticks.Select(tick => (long?)_texts.Entry(format(tick))));
    }

    // The ticks the native drawing ends its value axis on, or null when the axis keeps authored labels or the scale is one the
    // browser can't follow; the browser then draws five even steps over the data. A vertical axis starts from the count the
    // native drawing would at the height the browser draws; a horizontal one, whose width only the page knows, from the axis's.
    private IReadOnlyList<double>? CleanValueTicks(ChartDataDrawing drawing, ref double low, ref double high) {
        var policy = ChartCartesianOrientation.ValueAxis(_chart, _chart.Series[0].ValueAxis).Clone();
        // A horizontal chart's categories may be named on its X axis; the native drawing moves them to the category axis.
        var horizontal = ChartCartesianOrientation.IsHorizontal(_chart);
        if (horizontal && ChartCartesianOrientation.UsesLegacyCategoryLabels(_chart)) policy.Labels.Clear();
        if (!ChartValueAxisRange.Applies(policy)) return null;
        if (high - low >= 2 && ChartValueAxisRange.IsCountData(_chart.Series.SelectMany(series => series.RenderPoints).Select(point => point.Y))) policy.IntegerTicks = true;
        // The browser's plot is its height less the title and legend above it and the category axis below (cfx-renderer drawing()).
        if (!horizontal && !policy.HasExplicitTickCount && !policy.IntegerTicks && !policy.HasFixedTicks)
            policy.TickCount = VisualCartesianCompiler.VerticalStartCount(policy.TickCount, drawing.Height - (string.IsNullOrWhiteSpace(drawing.Title) ? 42 : HidesLegend(_chart) ? 46 : 68) - 58);
        double start = low, end = high;
        IReadOnlyList<double> ticks;
        try { ticks = ChartValueAxisRange.Snap(policy, ref start, ref end, ChartTicks.GenerateInside(policy, low, high)); }
        catch (ArgumentException) { return null; }
        if (ticks.Count < 2 || ticks.Count > 21 || ticks[0] > low || ticks[ticks.Count - 1] < high) return null;
        // Steps such as 0.2 add up to 0.6000000000000001; the noise goes, and authored values such as 0.125 keep every digit.
        var step = ticks[1] - ticks[0];
        var clean = ticks.Select(tick => ChartAxisTickPolicy.Clean(tick, step)).ToArray();
        for (var index = 1; index < clean.Length; index++) if (!(clean[index] > clean[index - 1]) || !ChartMath.IsFinite(clean[index])) return null;
        low = clean[0]; high = clean[clean.Length - 1];
        return clean;
    }

    // The colour at an opacity, as the native drawing writes it: the custom property expression of a themed colour, else the colour.
    private static string Paint(ChartDataDrawing drawing, ChartColor color, double opacity, SvgColorRole role) {
        var alpha = color.A / 255.0 * opacity;
        if (drawing.Variables != null && drawing.Variables.TryPaint(color, alpha, role, out var paint)) return paint;
        return alpha >= 0.9995 ? color.WithAlpha(255).ToCss() : color.WithOpacity(Math.Max(0, Math.Min(1, alpha))).ToCss();
    }

    // Cells as state indexes, one row each; tooltips, links and cell text as dictionary references. The states carry how the
    // native renderer paints them (ChartStateMark), so both drawings show the same colours, patterns and outlines.
    private void WriteHeatmap(Json json, ChartDataDrawing drawing) {
        var options = _chart.Options;
        var columns = Columns(_chart);
        var format = ChartAxisValueFormatter.Create(options.XAxis, columns);
        json.Name("cols").Run(columns.Select(column => (long?)_texts.Entry(format(column))));
        json.Name("gap").Number(Math.Max(0, options.Heatmap.CellGap ?? 2)).Name("r").Number(options.Heatmap.CellRadius ?? options.Theme.BarRadius);
        if (options.Heatmap.CellRadius.HasValue) json.Name("rr").Number(1);
        if (options.Heatmap.ColumnWindow == ChartHeatmapColumnWindow.Latest) json.Name("latest").Number(1);
        if (!options.ShowAxes || !options.XAxis.Visible || !options.Heatmap.ShowColumnLabels) json.Name("nocols").Number(1);
        if (!options.ShowAxes || !options.YAxis.Visible) json.Name("norows").Number(1);
        // The row axis title heads the row names in the chart's data table.
        if (!string.IsNullOrWhiteSpace(options.YAxis.Title)) json.Name("rt").Text(options.YAxis.Title);
        var legend = new ChartStateCategoryLegend(_chart);
        var states = new List<ChartStateCategory>(legend.Categories);
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < states.Count; i++) if (!index.ContainsKey(states[i].Key)) index[states[i].Key] = i;
        int StateOf(ChartHeatmapCell cell) {
            var state = legend.Resolve(cell.State);
            if (index.TryGetValue(state.Key, out var found)) return found;
            states.Add(state);
            return index[state.Key] = states.Count - 1;
        }
        var rows = new Json().Name("rows").Open('[');
        foreach (var row in _chart.Series) {
            var cells = Enumerable.Range(0, columns.Length).Select(column => column < row.HeatmapCells.Count ? row.HeatmapCells[column] : null).ToArray();
            rows.Open('{').Name("n").Text(row.Name);
            if (row.LaneGroup != null) rows.Name("g").Number(_texts.Entry(row.LaneGroup));
            rows.Name("k").Run(cells.Select(cell => cell.HasValue ? (long?)StateOf(cell.Value) : null));
            WriteReferences(rows, "tt", cells.Select(cell => cell?.Tooltip is { Length: > 0 } text ? _texts.Entry(text) : -1).ToArray());
            WriteReferences(rows, "hr", cells.Select(cell => cell?.Href is { Length: > 0 } href ? _texts.Entry(href) : -1).ToArray());
            WriteReferences(rows, "x", cells.Select(cell => cell?.Text is { Length: > 0 } text ? _texts.Entry(text) : -1).ToArray());
            rows.Close('}');
        }
        rows.Close(']');
        WriteStates(json, drawing, states);
        // The legend lists the registered categories, as the native legend does.
        json.Name("legend").Number(ChartLegendVisibility.ForEntries(_chart, legend.Categories.Count) ? legend.Categories.Count : 0);
        json.Append(rows);
    }

    // How the native renderer paints each state (ChartStateMark), in the order cells and periods refer to them.
    private void WriteStates(Json json, ChartDataDrawing drawing, IReadOnlyList<ChartStateCategory> states) {
        var backdrop = ChartStateMark.Backdrop(_chart);
        json.Name("states").Open('[');
        foreach (var state in states) {
            var mark = ChartStateMark.For(state, backdrop);
            var pattern = state.Pattern switch {
                ChartStatePattern.Hatched => 1, ChartStatePattern.CrossHatched => 2, ChartStatePattern.Outlined => 3, _ => 0
            };
            json.Open('[').Text(state.Key).Text(state.Label).Text(state.Color.ToHex()).Number(Math.Round(mark.FillOpacity, 3)).Number(pattern)
                .Number(Math.Round(mark.OutlineOpacity, 3)).Text(mark.LineColor.ToHex());
            // A chart that follows the page's theme also carries the fill, outline and hatch paints of its native drawing.
            if (drawing.Variables != null)
                json.Text(Paint(drawing, state.Color, mark.FillOpacity, SvgColorRole.Status)).Text(Paint(drawing, state.Color, mark.OutlineOpacity, SvgColorRole.Status))
                    .Text(Paint(drawing, mark.LineColor, HatchOpacity, SvgColorRole.Surface));
            json.Close(']');
        }
        json.Close(']');
    }
}
