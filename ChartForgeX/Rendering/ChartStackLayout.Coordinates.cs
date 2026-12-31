using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

internal sealed partial class ChartStackLayout {
    private static int[][] CoordinateIds(Chart chart, ChartBarCoordinateMap bars, out double[] horizontalCategories) {
        var ids = chart.Series.Select(series => Supports(series.Kind) ? new int[series.RenderPoints.Count] : Array.Empty<int>()).ToArray();
        var horizontal = new List<double>();
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++) {
            if (chart.Series[seriesIndex].Kind != ChartSeriesKind.Bar && chart.Series[seriesIndex].Kind != ChartSeriesKind.RadialBar
                && chart.Series[seriesIndex].Kind != ChartSeriesKind.RadialColumn) continue;
            for (var point = 0; point < ids[seriesIndex].Length; point++) ids[seriesIndex][point] = bars.Resolve(seriesIndex, point).Id;
        }
        // A kind namespaces these identities. Adjacent numeric equivalents share a
        // coordinate, while repeated positions in one source series remain distinct.
        foreach (var kind in new[] { ChartSeriesKind.HorizontalBar, ChartSeriesKind.StackedArea }) {
            var active = new List<CoordinateGroup>(); var ordinal = 0;
            var observations = Enumerable.Range(0, chart.Series.Count).Where(index => chart.Series[index].Kind == kind)
                .SelectMany(series => Enumerable.Range(0, chart.Series[series].RenderPoints.Count)
                    .Select(point => (Series: series, Point: point, Coordinate: CategoryCoordinate(chart, chart.Series[series].RenderPoints[point].X))))
                .OrderBy(point => point.Coordinate).ThenBy(point => point.Series).ThenBy(point => point.Point);
            foreach (var observation in observations) {
                active.RemoveAll(group => !ChartMath.SameCoordinate(group.Last, observation.Coordinate));
                var group = active.FirstOrDefault(candidate => !candidate.Series.Contains(observation.Series));
                if (group == null) {
                    group = new CoordinateGroup(ordinal++); active.Add(group);
                    if (kind == ChartSeriesKind.HorizontalBar) horizontal.Add(observation.Coordinate);
                }
                group.Last = observation.Coordinate; group.Series.Add(observation.Series);
                ids[observation.Series][observation.Point] = group.Id;
            }
        }
        horizontalCategories = horizontal.ToArray();
        return ids;
    }

    private static double CategoryCoordinate(Chart chart, double source) {
        var domain = ChartCartesianOrientation.CategoryAxis(chart).PreparedTimeDomain;
        return domain?.Unit == true ? domain.Inverse(domain.Forward(source)) : source;
    }

    /// <summary>
    /// Finds the positions a raw X cannot name: 0.3 and 0.1 + 0.2 share one position, while a repeated X in one series makes two.
    /// </summary>
    private sealed class PositionNames {
        private readonly Dictionary<(ChartSeriesKind Kind, int Id), double> _coordinates = new();
        private readonly Dictionary<(ChartSeriesKind Kind, double Coordinate), int> _ids = new();
        private readonly HashSet<(ChartSeriesKind Kind, int Id)> _named = new();

        internal void Add(ChartSeriesKind kind, int id, double coordinate) {
            if (!_coordinates.TryGetValue((kind, id), out var known)) _coordinates.Add((kind, id), coordinate);
            else if (known != coordinate) _named.Add((kind, id));
            if (!_ids.TryGetValue((kind, coordinate), out var owner)) _ids.Add((kind, coordinate), id);
            else if (owner != id) { _named.Add((kind, id)); _named.Add((kind, owner)); }
        }

        internal int? Find(ChartSeriesKind kind, int id) => _named.Contains((kind, id)) ? id : null;
    }

    private sealed class CoordinateGroup {
        internal CoordinateGroup(int id) { Id = id; }
        internal int Id { get; }
        internal double Last { get; set; }
        internal HashSet<int> Series { get; } = new();
    }
}
