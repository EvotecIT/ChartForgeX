using System;
using System.Collections;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>
/// The commands of straight lines through points, read from the points themselves. A command is more than twice the size of a point, so a
/// long series would otherwise hold its contour several times over.
/// </summary>
internal sealed class PolylineCommands : IReadOnlyList<ChartPathCommand> {
    private readonly IReadOnlyList<ChartPoint> _points;

    private PolylineCommands(IReadOnlyList<ChartPoint> points) => _points = points;

    /// <summary>The points when they are straight lines without isolated points, which take a command more than they have points; otherwise null.</summary>
    /// <param name="points">Points nobody changes afterwards.</param>
    internal static PolylineCommands? Create(IReadOnlyList<ChartPoint> points) {
        for (var index = 0; index < points.Count; index++) {
            var starts = index == 0 || points[index].BreakBefore;
            if (starts && (index + 1 == points.Count || points[index + 1].BreakBefore)) return null;
        }

        return new PolylineCommands(points);
    }

    public int Count => _points.Count;

    public ChartPathCommand this[int index] {
        get {
            var point = _points[index];
            return index == 0 || point.BreakBefore ? ChartPathCommand.MoveTo(point.X, point.Y) : ChartPathCommand.LineTo(point.X, point.Y);
        }
    }

    public IEnumerator<ChartPathCommand> GetEnumerator() {
        for (var index = 0; index < Count; index++) yield return this[index];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
