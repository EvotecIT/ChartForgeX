using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>Reads a chart's observations once, unformatted, for data tables and data blocks.</summary>
internal sealed class ChartDataSource {
    private readonly Chart _chart;
    private readonly ChartAxis _category;
    private ChartAxisLabelIndex? _categoryLabels;

    internal ChartDataSource(Chart chart) {
        _chart = chart ?? throw new ArgumentNullException(nameof(chart));
        _category = ChartCartesianOrientation.CategoryAxis(chart);
        IsScatter = chart.Series.Count > 0 && chart.Series.All(series => series.Kind == ChartSeriesKind.Scatter);
        var lanes = chart.Series.Any(series => series.Kind is ChartSeriesKind.StateTimeline or ChartSeriesKind.GanttLane);
        var legend = lanes ? new ChartStateCategoryLegend(chart) : null;
        var plan = lanes ? new ChartLaneGroupPlan(chart) : null;
        for (var ordinal = 0; ordinal < chart.Series.Count; ordinal++) {
            var series = chart.Series[ordinal];
            if (series.SemanticRole == "point-callout") continue;
            if (legend != null && Lane(series, legend, plan!) is { } lane) Lanes.Add(lane);
            else if (legend == null && IsSupported(series)) Series.Add(new ChartDataSeriesSource(series, ordinal));
            else Unsupported.Add(new ChartDataUnsupported(series.Id.Value, series.Name, series.Kind));
        }
        Kind = lanes && Lanes.Count > 0 ? ChartDataTableKind.Periods
            : Series.Count > 0 || Unsupported.Count == 0 ? ChartDataTableKind.Series : ChartDataTableKind.Unsupported;
        IsTime = Kind == ChartDataTableKind.Periods || _category.Scale == ChartScaleKind.Time
            && Series.All(series => series.X.All(value => ChartDateTime.TryFromOrderedOaDate(value, out _)));
        if (IsTime && Kind == ChartDataTableKind.Series) Zone = ChartTimeScale.ZoneDesignator(_category);
        else if (IsTime) Zone = ChartTimeScale.ZoneDesignator(chart.Options.XAxis);
    }

    internal ChartDataTableKind Kind { get; }
    internal bool IsTime { get; }
    /// <summary>Gets whether every series is a scatter, whose rows are its points by x.</summary>
    internal bool IsScatter { get; }
    internal string? Zone { get; }
    internal ChartAxis TimeAxis => Kind == ChartDataTableKind.Periods ? _chart.Options.XAxis : _category;
    internal List<ChartDataSeriesSource> Series { get; } = new();
    internal List<ChartDataLaneSource> Lanes { get; } = new();
    internal List<ChartDataUnsupported> Unsupported { get; } = new();
    internal string Name => new[] { _chart.Accessibility.Name, _chart.Title, _chart.Options.Labels.UntitledChart }.First(text => !string.IsNullOrWhiteSpace(text))!;
    internal string CategoryTitle => TimeAxis.Title ?? string.Empty;
    internal string OpenText => _chart.Options.Labels.Ongoing;

    internal static bool IsLineLike(ChartSeriesKind kind) => kind is ChartSeriesKind.Line or ChartSeriesKind.StepLine
        or ChartSeriesKind.Area or ChartSeriesKind.StepArea or ChartSeriesKind.StackedArea;

    // Points alone have rows by their x; beside lines or bars, whose rows are categories, they have none.
    private bool IsSupported(ChartSeries series) => series.HistogramBinLayout == null
        && (IsScatter || IsLineLike(series.Kind) || series.Kind is ChartSeriesKind.Bar or ChartSeriesKind.HorizontalBar);

    internal string AxisTitle(ChartSeries series) => (series.AdditionalValueAxis != null ? series.AdditionalValueAxis.Title
        : ChartCartesianOrientation.ValueAxis(_chart, series.ValueAxis).Title) ?? string.Empty;

    /// <summary>Returns the readout text of a value, as marks carry it: the axis formatter or the chart's value format, with the unit.</summary>
    internal Func<double, string> ValueText(ChartSeries series) => ValueText(series, ChartNumericFormatter.FormatValue);

    /// <summary>Returns the text of a value in a data cell: as <see cref="ValueText(ChartSeries)"/>, but the automatic format
    /// writes every digit with grouping (15,618) where a mark caption would shorten it (15.6k).</summary>
    internal Func<double, string> CellText(ChartSeries series) {
        if (!IsScatter) return ValueText(series, ChartNumericFormatter.FormatTableValue);
        var decimals = _valueDecimals ??= Decimals(Series.SelectMany(item => item.Y).Where(value => value.HasValue).Select(value => value!.Value));
        return ValueText(series, (options, value) => options.ValueFormat.FormatInFull(value, decimals));
    }

    // Points are told apart by smaller steps than a table of periods needs: at least a hundred-thousandth of their spread.
    private int? _valueDecimals, _categoryDecimals;
    private static int Decimals(IEnumerable<double> values) {
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach (var value in values) { low = Math.Min(low, value); high = Math.Max(high, value); }
        return high > low ? Math.Max(3, Math.Min(12, 5 - (int)Math.Floor(Math.Log10(high - low)))) : 3;
    }

    private Func<double, string> ValueText(ChartSeries series, Func<ChartOptions, double, string> format) {
        var axis = series.AdditionalValueAxis?.Axis ?? ChartCartesianOrientation.ValueAxis(_chart, series.ValueAxis);
        var authored = axis.LabelFormatter != null || axis.Scale == ChartScaleKind.Time;
        var labels = ChartAxisLabelIndex.For(axis.Labels);
        return value => labels.Find(value) is { } label ? _chart.Options.WithUnit(label, null)
            : _chart.Options.WithUnit(authored ? ChartAxisValueFormatter.Format(axis, value) : format(_chart.Options, value), axis.ValueFormat ?? _chart.Options.ValueFormat);
    }

    internal string CategoryText(double value) {
        if (IsTime) return InstantText(value);
        _categoryLabels ??= ChartAxisLabelIndex.For(ChartCartesianOrientation.CategoryLabels(_chart));
        if (_categoryLabels.Find(value) is { } label) return label;
        if (_category.LabelFormatter != null) return _category.LabelFormatter(value) ?? string.Empty;
        if (!IsScatter) return ChartValueFormat.ExistingValue.Format(value);
        _categoryDecimals ??= Decimals(Series.SelectMany(series => series.X));
        return (_category.ValueFormat ?? ChartValueFormat.ExistingValue).FormatInFull(value, _categoryDecimals.Value);
    }

    internal string InstantText(double value) => ChartTimeScale.FormatInstant(TimeAxis, value);

    /// <summary>Returns the rows of all series in axis order: each position once, or as often as one series repeats it.</summary>
    internal ChartDataKey[] Keys() => Series.SelectMany(series => series.Keys()).Distinct().OrderBy(key => key.X).ThenBy(key => key.Occurrence).ToArray();

    /// <summary>Returns the kept part of the ordered rows: the newest on time axes, otherwise the first.</summary>
    internal (int Start, int Count) Window(int total, int? maxRows) {
        var count = Math.Min(total, maxRows ?? total);
        return (IsTime ? total - count : 0, count);
    }

    /// <summary>Returns the kept periods, newest start first and then in lane order, and the number selected before the limit.</summary>
    internal (List<(ChartDataLaneSource Lane, ChartDataPeriodSource Period)> Periods, int Total) Periods(int? maxRows, Func<ChartDataState, bool>? include) {
        var all = Lanes.SelectMany((lane, index) => lane.Periods.Where(period => include == null || include(period.State))
            .Select(period => (Lane: lane, Period: period, Index: index))).OrderByDescending(entry => entry.Period.Start).ThenBy(entry => entry.Index).ToArray();
        return (all.Take(maxRows ?? all.Length).Select(entry => (entry.Lane, entry.Period)).ToList(), all.Length);
    }

    internal string DurationText(ChartDataPeriodSource period) {
        if (period.End == period.Start || period.Duration is not { } duration) return string.Empty;
        var text = ChartStateTimelineModel.FormatDuration(duration.TotalDays);
        return period.End.HasValue ? text : text + " " + _chart.Options.Labels.SoFar;
    }

    internal ChartDataTable Table(int? maxRows, Func<ChartDataState, bool>? include) {
        var table = new ChartDataTable(Kind, Name) { CategoryTitle = CategoryTitle, TimeZoneLabel = Zone, Unsupported = Unsupported.AsReadOnly() };
        if (Kind == ChartDataTableKind.Series) AddRows(table, maxRows);
        else if (Kind == ChartDataTableKind.Periods) AddPeriods(table, maxRows, include);
        return table;
    }

    private void AddRows(ChartDataTable table, int? maxRows) {
        table.Columns = Series.Select(series => new ChartDataColumn(series.Source.Id.Value, series.Source.Name, series.Source.Kind,
            AxisTitle(series.Source), series.Count, Math.Max(series.Count, series.Source.SourcePointCount))).ToArray();
        var keys = Keys();
        var (start, count) = Window(keys.Length, maxRows);
        var texts = Series.Select(series => CellText(series.Source)).ToArray();
        var cursors = Series.Select(series => count == 0 ? 0 : series.LowerBound(keys[start])).ToArray();
        var rows = new List<ChartDataRow>(count);
        for (var row = start; row < start + count; row++) {
            var key = keys[row];
            var cells = new ChartDataCell[Series.Count];
            for (var index = 0; index < cells.Length; index++) {
                var series = Series[index];
                if (cursors[index] < series.X.Length && series.KeyAt(cursors[index]).Equals(key)) {
                    var value = series.Y[cursors[index]++];
                    cells[index] = value.HasValue ? new ChartDataCell(ChartDataCellKind.Value, value, texts[index](value.Value)) : new ChartDataCell(ChartDataCellKind.Gap);
                } else if (series.BreaksAt(cursors[index])) cells[index] = new ChartDataCell(ChartDataCellKind.Gap);
            }
            rows.Add(new ChartDataRow(key.X, IsTime ? ChartDateTime.FromOrderedOaDate(key.X) : null, CategoryText(key.X), cells));
        }
        if (IsTime) rows.Reverse();
        table.Rows = rows;
        table.TotalCount = keys.Length;
    }

    private void AddPeriods(ChartDataTable table, int? maxRows, Func<ChartDataState, bool>? include) {
        var (periods, total) = Periods(maxRows, include);
        table.Periods = periods.Select(entry => new ChartDataPeriod(entry.Lane.Key, entry.Lane.Name, entry.Lane.GroupKey, entry.Lane.Group, entry.Period.State) {
            Start = ChartDateTime.FromOrderedOaDate(entry.Period.Start), StartText = InstantText(entry.Period.Start),
            End = entry.Period.End.HasValue ? ChartDateTime.FromOrderedOaDate(entry.Period.End.Value) : null,
            EndText = entry.Period.End.HasValue ? InstantText(entry.Period.End.Value) : OpenText, IsOpen = !entry.Period.End.HasValue,
            Duration = entry.Period.Duration,
            DurationText = DurationText(entry.Period), Label = entry.Period.Label, Detail = entry.Period.Detail, Href = entry.Period.Href
        }).ToArray();
        table.TotalCount = total;
    }

    private ChartDataLaneSource? Lane(ChartSeries series, ChartStateCategoryLegend legend, ChartLaneGroupPlan plan) {
        List<ChartDataPeriodSource> periods;
        if (series.Kind == ChartSeriesKind.StateTimeline) {
            periods = ChartStateTimelineModel.Runs(series, legend).Select(run => new ChartDataPeriodSource(run.Start, run.End, null,
                State(run.State), null, run.Detail, (series.ObservationMarkOptions(run.PointIndex) ?? series.MarkOptions)?.Href)).ToList();
        } else if (series.Kind == ChartSeriesKind.GanttLane) {
            periods = series.GanttLaneItems.OrderBy(item => item.Start).ThenBy(item => item.End ?? double.MaxValue).Select(item => new ChartDataPeriodSource(item.Start, item.End,
                _chart.Options.Gantt.Today, State(legend.Resolve(item.Category)), item.Label, item.Detail, (item.MarkOptions ?? series.MarkOptions)?.Href)).ToList();
        } else return null;
        // Lanes may hold plain numbers; only instants have dates to list.
        if (periods.Any(period => !ChartDateTime.TryFromOrderedOaDate(period.Start, out _) || period.End.HasValue && !ChartDateTime.TryFromOrderedOaDate(period.End.Value, out _))) return null;
        return new ChartDataLaneSource(series.Id.Value, series.Name, series.LaneGroup, series.LaneGroup == null ? null : plan.Path(series.LaneGroup), periods);
    }

    private readonly Dictionary<string, ChartDataState> _states = new(StringComparer.Ordinal);
    internal IEnumerable<ChartDataState> States => _states.Values;
    private ChartDataState State(ChartStateCategory category) {
        if (!_states.TryGetValue(category.Key, out var state)) _states.Add(category.Key, state = new ChartDataState(category));
        return state;
    }
}

/// <summary>One row position: the coordinate, and which repetition of it when a series repeats a coordinate.</summary>
internal readonly struct ChartDataKey : IEquatable<ChartDataKey> {
    internal ChartDataKey(double x, int occurrence) { X = x; Occurrence = occurrence; }
    internal double X { get; }
    internal int Occurrence { get; }
    public bool Equals(ChartDataKey other) => X.Equals(other.X) && Occurrence == other.Occurrence;
    public override bool Equals(object? obj) => obj is ChartDataKey other && Equals(other);
    public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Occurrence);
}

/// <summary>One series' samples in axis order. A null value is an authored missing observation.</summary>
internal sealed class ChartDataSeriesSource {
    internal ChartDataSeriesSource(ChartSeries source, int ordinal) {
        Source = source; Ordinal = ordinal;
        var samples = new List<(double X, double? Y, bool Break, int Index)>();
        for (var index = 0; index < source.RenderPoints.Count; index++) {
            var point = source.RenderPoints[index];
            var gap = false;
            foreach (var missing in point.MissingSlots?.Before ?? Array.Empty<double>()) { samples.Add((missing, null, false, -1)); gap = true; }
            // A listed gap already breaks the line there.
            samples.Add((point.X, point.Y, point.BreakBefore && !gap && samples.Count > 0, index));
            foreach (var missing in point.MissingSlots?.After ?? Array.Empty<double>()) samples.Add((missing, null, false, -1));
        }
        foreach (var missing in source.DetachedSampleSlots) samples.Add((missing, null, false, -1));
        var ordered = samples.OrderBy(sample => sample.X).ToArray();
        X = ordered.Select(sample => sample.X).ToArray();
        Y = ordered.Select(sample => sample.Y).ToArray();
        Breaks = ordered.Select(sample => sample.Break).ToArray();
        if (source.Kind == ChartSeriesKind.Scatter) Order = ordered.Select(sample => sample.Index).ToArray();
        _occurrences = new int[X.Length];
        for (var index = 1; index < X.Length; index++) if (X[index] == X[index - 1]) _occurrences[index] = _occurrences[index - 1] + 1;
    }

    private readonly int[] _occurrences;
    internal ChartSeries Source { get; }
    internal int Ordinal { get; }
    internal double[] X { get; }
    internal double?[] Y { get; }
    /// <summary>Gets the point of the series each sample of a scatter holds, or -1 for a missing observation; null for other kinds.</summary>
    internal int[]? Order { get; }
    /// <summary>Gets whether a new segment starts at each sample without a listed missing observation before it.</summary>
    internal bool[] Breaks { get; }
    internal int Count => Y.Count(value => value.HasValue);
    internal ChartDataKey KeyAt(int index) => new(X[index], _occurrences[index]);
    internal IEnumerable<ChartDataKey> Keys() => Enumerable.Range(0, X.Length).Select(KeyAt);

    /// <summary>Returns whether a position directly before the sample falls into a gap of the series.</summary>
    internal bool BreaksAt(int next) => next > 0 && next < X.Length && Breaks[next];

    internal int LowerBound(ChartDataKey key) {
        var low = 0; var high = X.Length;
        while (low < high) {
            var middle = low + (high - low) / 2;
            if (X[middle] < key.X || X[middle] == key.X && _occurrences[middle] < key.Occurrence) low = middle + 1; else high = middle;
        }
        return low;
    }
}

/// <summary>One lane with its periods in time order.</summary>
internal sealed class ChartDataLaneSource {
    internal ChartDataLaneSource(string key, string name, string? groupKey, string? group, IReadOnlyList<ChartDataPeriodSource> periods) {
        Key = key; Name = name; GroupKey = groupKey; Group = group; Periods = periods;
    }
    internal string Key { get; }
    internal string Name { get; }
    internal string? GroupKey { get; }
    internal string? Group { get; }
    internal IReadOnlyList<ChartDataPeriodSource> Periods { get; }
}

/// <summary>One unformatted period; the end is null while it is open.</summary>
internal sealed class ChartDataPeriodSource {
    internal ChartDataPeriodSource(double start, double? end, double? today, ChartDataState state, string? label, string? detail, string? href) {
        Start = start; End = end; _today = today; State = state; Label = label; Detail = detail; Href = href;
    }
    internal double Start { get; }
    internal double? End { get; }
    private readonly double? _today;
    internal TimeSpan? Duration => (End ?? _today) is { } through && through >= Start
        && ChartDateTime.TryFromOrderedOaDate(through, out var end) && ChartDateTime.TryFromOrderedOaDate(Start, out var start)
        ? end - start : null;
    internal ChartDataState State { get; }
    internal string? Label { get; }
    internal string? Detail { get; }
    internal string? Href { get; }
}
