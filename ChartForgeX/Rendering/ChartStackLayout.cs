using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>
/// Compiles stack membership, source-independent geometry, slot identities and totals once.
/// Bounds, marks and labels consume the same snapshot rather than recalculating stack rules.
/// </summary>
internal sealed partial class ChartStackLayout {
    private readonly ChartStackPoint[][] _points;
    private readonly double[][] _sourceValues;
    private readonly StackGroup[] _seriesGroups;
    private readonly ChartStackTotal[] _totals;

    private ChartStackLayout(ChartStackPoint[][] points, double[][] sourceValues, StackGroup[] seriesGroups, ChartStackTotal[] totals, int zeroTotalCount, double[] horizontalCategories) {
        _points = points; _sourceValues = sourceValues; _seriesGroups = seriesGroups; _totals = totals; ZeroTotalCount = zeroTotalCount; HorizontalCategories = horizontalCategories;
    }

    internal IReadOnlyList<ChartStackTotal> Totals => _totals;
    /// <summary>One source representative per horizontal coordinate identity, including unstacked observations.</summary>
    internal IReadOnlyList<double> HorizontalCategories { get; }
    internal int ZeroTotalCount { get; }
    internal bool HasBarStacks => _seriesGroups.Any(group => group != null && group.Stacked && group.Kind != ChartSeriesKind.StackedArea);
    internal ChartStackPoint Point(int seriesIndex, int pointIndex) => _points[seriesIndex].Length > 0
        ? _points[seriesIndex][pointIndex] : new ChartStackPoint(_sourceValues[seriesIndex][pointIndex]);
    internal bool IsStacked(int seriesIndex) => _seriesGroups[seriesIndex]?.Stacked == true;
    internal static bool Participates(Chart chart, ChartSeries series) => Supports(series.Kind)
        && (series.Kind == ChartSeriesKind.StackedArea || series.StackGroup != null || chart.Options.Bars.Mode == ChartBarMode.Stacked);

    internal static ChartStackLayout Create(Chart chart, ChartBarCoordinateMap coordinates) {
        var points = chart.Series.Select(_ => Array.Empty<ChartStackPoint>()).ToArray();
        var sourceValues = chart.Series.Select(_ => Array.Empty<double>()).ToArray();
        var groups = new List<StackGroup>();
        var seriesGroups = new StackGroup[chart.Series.Count];
        var coordinateIds = CoordinateIds(chart, coordinates, out var horizontalCategories);
        var buckets = new Dictionary<(int Group, int Coordinate, bool Positive), StackBucket>();
        var positions = new PositionNames();
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++) {
            var series = chart.Series[seriesIndex];
            if (!Supports(series.Kind)) { sourceValues[seriesIndex] = series.RenderPoints.Select(point => point.Y).ToArray(); continue; }
            var stacked = Participates(chart, series);
            if (!stacked && series.NormalizedTo.HasValue)
                throw new InvalidOperationException("Stack normalization requires stacked bars or an explicit StackGroup.");
            var group = groups.FirstOrDefault(candidate => candidate.Matches(series, stacked));
            if (group == null) {
                group = new StackGroup(groups.Count, seriesIndex, series, stacked);
                groups.Add(group);
            } else group.Validate(series);
            seriesGroups[seriesIndex] = group;
            if (stacked) points[seriesIndex] = new ChartStackPoint[series.RenderPoints.Count];
            else sourceValues[seriesIndex] = Enumerable.Range(0, series.RenderPoints.Count).Select(series.RenderedPointValue).ToArray();
            var sides = stacked && series.Kind == ChartSeriesKind.StackedArea ? new AreaSides(series.RenderPoints) : null;
            for (var pointIndex = 0; pointIndex < series.RenderPoints.Count; pointIndex++) {
                var point = series.RenderPoints[pointIndex];
                if (!stacked) continue;
                positions.Add(series.Kind, coordinateIds[seriesIndex][pointIndex], point.X);
                var positive = sides == null ? point.Y >= 0 : !sides.Below(pointIndex, pointIndex);
                var key = (group.Id, coordinateIds[seriesIndex][pointIndex], positive);
                if (!buckets.TryGetValue(key, out var bucket)) {
                    bucket = new StackBucket(group, seriesIndex, pointIndex, coordinateIds[seriesIndex][pointIndex], point.X, positive);
                    buckets.Add(key, bucket);
                }
                bucket.Add(seriesIndex, pointIndex, series.RenderedPointValue(pointIndex), point.Y);
            }
        }

        var totals = new List<ChartStackTotal>(); var zeroTotalCount = 0;
        foreach (var bucket in buckets.Values.OrderBy(value => value.Group.Kind).ThenBy(value => value.Group.Axis)
            .ThenBy(value => value.Coordinate).ThenBy(value => value.Group.Id).ThenByDescending(value => value.Positive)) {
            var target = bucket.Group.NormalizedTo;
            var total = target.HasValue && bucket.SourceTotal != 0 ? (bucket.Positive ? target.Value : -target.Value) : bucket.Total;
            var baseline = 0d;
            var position = positions.Find(bucket.Group.Kind, coordinateIds[bucket.SeriesIndex][bucket.PointIndex]);
            var lastNonzero = bucket.Points.FindLastIndex(point => point.Value != 0);
            for (var index = 0; index < bucket.Points.Count; index++) {
                var source = bucket.Points[index];
                var value = !target.HasValue || bucket.SourceTotal == 0 ? source.Value : source.Value / Math.Abs(bucket.SourceTotal) * target.Value;
                var end = target.HasValue && index == lastNonzero ? total : baseline + value;
                if (!ChartMath.IsFinite(end)) throw new InvalidOperationException("Stack values exceed the finite rendering range.");
                value = end - baseline;
                points[source.Series][source.Point] = new ChartStackPoint(value, baseline, total, bucket.SourceTotal, bucket.Group.Key, target, position);
                baseline = end;
            }
            // A zero that only closes a negative area is no total of its own beside the positive stack.
            if (!bucket.Positive && bucket.SourceTotal == 0 && buckets.ContainsKey((bucket.Group.Id, bucket.CoordinateId, true))) continue;
            if (target.HasValue && bucket.SourceTotal == 0) zeroTotalCount++;
            totals.Add(new ChartStackTotal(bucket.SeriesIndex, bucket.PointIndex, bucket.Group.Kind, bucket.Group.Axis,
                bucket.Group.Key, bucket.Coordinate, bucket.Positive, total, bucket.SourceTotal, target, position));
        }
        var layout = new ChartStackLayout(points, sourceValues, seriesGroups, totals.ToArray(), zeroTotalCount, horizontalCategories);
        layout.PrepareAreaAlignment(chart, coordinateIds);
        layout.ValidateHistogramDensity(chart, coordinates);
        return layout;
    }

    /// <summary>Resolves distinct stack or standalone-series slots within the supplied physical participants.</summary>
    internal (int Count, int Position) Slot(IReadOnlyList<int> participants, int seriesIndex) {
        var identities = new List<StackGroup>();
        foreach (var participant in participants) {
            var group = _seriesGroups[participant];
            if (group != null && !identities.Contains(group)) identities.Add(group);
        }
        return (Math.Max(1, identities.Count), Math.Max(0, identities.IndexOf(_seriesGroups[seriesIndex])));
    }

    private static bool Supports(ChartSeriesKind kind) => kind == ChartSeriesKind.Bar || kind == ChartSeriesKind.HorizontalBar || kind == ChartSeriesKind.StackedArea
        || kind == ChartSeriesKind.RadialBar || kind == ChartSeriesKind.RadialColumn;

    private sealed class StackGroup {
        internal StackGroup(int id, int seriesIndex, ChartSeries series, bool stacked) {
            Id = id; SeriesIndex = seriesIndex; Kind = series.Kind; Axis = series.ValueAxis;
            Key = series.StackGroup; NormalizedTo = series.NormalizedTo; Stacked = stacked;
            Interpolation = series.Interpolation; StepPosition = series.StepPosition;
            MissingData = series.StackedAreaMissingData;
            HistogramEncoding = series.HistogramEncoding; HistogramAggregation = series.HistogramAggregation;
        }
        internal int Id { get; }
        internal int SeriesIndex { get; }
        internal ChartSeriesKind Kind { get; }
        internal ChartAxisSide Axis { get; }
        internal string? Key { get; }
        internal double? NormalizedTo { get; }
        internal bool Stacked { get; }
        internal ChartStackedAreaMissingDataPolicy MissingData { get; }
        private ChartInterpolation Interpolation { get; }
        private ChartStepPosition StepPosition { get; }
        private ChartHistogramEncoding? HistogramEncoding { get; }
        private ChartHistogramAggregation? HistogramAggregation { get; }
        internal bool Matches(ChartSeries series, bool stacked) => Stacked && stacked && Kind == series.Kind && Axis == series.ValueAxis
            && string.Equals(Key, series.StackGroup, StringComparison.Ordinal);
        internal void Validate(ChartSeries series) {
            if (NormalizedTo != series.NormalizedTo)
                throw new InvalidOperationException("Every series in the same stack must use the same NormalizedTo target, including null for source units.");
            if (Kind == ChartSeriesKind.StackedArea && MissingData != series.StackedAreaMissingData)
                throw new InvalidOperationException("Every series in the same stacked-area group and axis must use the same StackedAreaMissingData policy.");
            if (Kind == ChartSeriesKind.StackedArea && (Interpolation != series.Interpolation || StepPosition != series.StepPosition))
                throw new InvalidOperationException("Every series in the same stacked-area group and axis must use the same Interpolation and StepPosition so shared boundaries align.");
            if ((HistogramEncoding == ChartHistogramEncoding.Density || HistogramEncoding == ChartHistogramEncoding.ProbabilityDensity
                || HistogramEncoding == ChartHistogramEncoding.Probability || series.IsHistogramDensity || series.IsHistogramProbability) &&
                (HistogramEncoding != series.HistogramEncoding || HistogramAggregation != series.HistogramAggregation))
                throw new InvalidOperationException("Histogram probability and density stacks require matching encodings and aggregations.");
        }
    }

    private sealed class StackBucket {
        internal StackBucket(StackGroup group, int seriesIndex, int pointIndex, int coordinateId, double coordinate, bool positive) {
            Group = group; SeriesIndex = seriesIndex; PointIndex = pointIndex; CoordinateId = coordinateId; Coordinate = coordinate; Positive = positive;
        }
        internal StackGroup Group { get; }
        internal int SeriesIndex { get; }
        internal int PointIndex { get; }
        internal int CoordinateId { get; }
        internal double Coordinate { get; }
        internal bool Positive { get; }
        internal double SourceTotal { get; private set; }
        internal double Total { get; private set; }
        internal List<(int Series, int Point, double Value)> Points { get; } = new();
        internal void Add(int series, int point, double value, double sourceValue) {
            Total += value; SourceTotal += sourceValue;
            if (!ChartMath.IsFinite(SourceTotal) || !ChartMath.IsFinite(Total)) throw new InvalidOperationException("Stack totals exceed the finite rendering range.");
            Points.Add((series, point, value));
        }
    }
}

/// <summary>A source observation's compiled contribution and baseline in resolved stack units.</summary>
internal readonly struct ChartStackPoint {
    internal ChartStackPoint(double value) { Value = value; Base = 0; Total = value; SourceTotal = value; Group = null; NormalizedTo = null; Position = null; IsStacked = false; }
    internal ChartStackPoint(double value, double baseline, double total, double sourceTotal, string? group, double? normalizedTo, int? position) {
        Value = value; Base = baseline; Total = total; SourceTotal = sourceTotal; Group = group; NormalizedTo = normalizedTo; Position = position; IsStacked = true;
    }
    internal double Value { get; }
    internal double Base { get; }
    internal double End => Base + Value;
    internal double Total { get; }
    internal double SourceTotal { get; }
    internal string? Group { get; }
    internal double? NormalizedTo { get; }
    /// <summary>The stack position's own identity, present when the raw X alone does not tell it apart.</summary>
    internal int? Position { get; }
    internal bool IsStacked { get; }
}

/// <summary>A signed total of one stack at a single coordinate, with its original source total.</summary>
internal sealed class ChartStackTotal {
    internal ChartStackTotal(int seriesIndex, int pointIndex, ChartSeriesKind kind, ChartAxisSide axis, string? group,
        double coordinate, bool positive, double value, double sourceValue, double? normalizedTo, int? position) {
        SeriesIndex = seriesIndex; PointIndex = pointIndex; Kind = kind; Axis = axis; Group = group;
        Coordinate = coordinate; Positive = positive; Value = value; SourceValue = sourceValue; NormalizedTo = normalizedTo; Position = position;
    }
    internal int SeriesIndex { get; }
    internal int PointIndex { get; }
    internal ChartSeriesKind Kind { get; }
    internal ChartAxisSide Axis { get; }
    internal string? Group { get; }
    internal double Coordinate { get; }
    internal bool Positive { get; }
    internal double Value { get; }
    internal double SourceValue { get; }
    internal double? NormalizedTo { get; }
    /// <summary>The stack position's own identity, present when the raw X alone does not tell it apart.</summary>
    internal int? Position { get; }
}
