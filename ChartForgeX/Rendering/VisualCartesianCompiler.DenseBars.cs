using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualCartesianCompiler {
    /// <summary>Bars at least this thick keep a shape of their own, including rounded ends.</summary>
    private const double SeparateBarThickness = 1;

    /// <summary>
    /// The plain bars of a dense series, drawn as one path. Bars inside one <see cref="StaticDenseColumn"/> become the area they cover
    /// together, so the lowest and the highest value of every column stay visible.
    /// </summary>
    private sealed class PlainBars {
        private readonly VisualSceneBuilder _builder;
        private readonly ChartSeries _series;
        private readonly ChartColor _color;
        private readonly List<LabelObstacle> _obstacles;
        private readonly string _obstacle, _role;
        private readonly bool _horizontal;
        private readonly Dictionary<double, Column> _columns = new();

        private PlainBars(VisualSceneBuilder builder, ChartSeries series, int index, ChartColor color, List<LabelObstacle> obstacles, bool horizontal) {
            _builder = builder; _series = series; _color = color; _obstacles = obstacles; _horizontal = horizontal;
            _obstacle = SeriesId(index) + "-bars"; _role = horizontal ? "horizontal-bar" : "bar";
        }

        /// <summary>Null when a bar shows more than its extent: in a stack, with a hatch, a gradient or caps, or thick enough to stand alone.</summary>
        internal static PlainBars? Create(Chart chart, VisualRenderContext context, VisualSceneBuilder builder, ChartStackLayout stacks, int index,
            VisualThemeColors colors, double thickness, List<LabelObstacle> obstacles, bool horizontal) {
            var series = chart.Series[index];
            var dense = IsStaticDense(context, series) || builder.PixelsOnly && series.RenderPoints.Count >= DensePolyline.MinimumPoints;
            return !dense || thickness >= SeparateBarThickness || stacks.IsStacked(index) || !MayHavePlainPoints(chart, series, null)
                || series.Fill != null || series.FillPattern != ChartFillPattern.None || chart.Options.Bars.VisualStyle.Kind != ChartBarStyle.Flat
                ? null : new PlainBars(builder, series, index, Color(series, index, colors), obstacles, horizontal);
        }

        /// <summary>Takes a bar without facts of its own. Any other bar is left to the caller, after the bars before it are drawn.</summary>
        internal bool TryAdd(int pointIndex, ChartRect bounds) {
            if (!IsPlainPoint(_series, pointIndex)) { Flush(); return false; }
            var bar = _horizontal ? new Column(bounds.Top, bounds.Bottom, bounds.Left, bounds.Right) : new Column(bounds.Left, bounds.Right, bounds.Top, bounds.Bottom);
            var key = Math.Floor((bar.Start + bar.End) / 2 / StaticDenseColumn);
            _columns[key] = _columns.TryGetValue(key, out var column) ? column.Union(bar) : bar;
            return true;
        }

        internal void Flush() {
            if (_columns.Count == 0) return;
            var columns = _columns.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToArray();
            _columns.Clear();
            var commands = new List<ChartPathCommand>(columns.Length * 4);
            for (var index = 0; index < columns.Length; index++) {
                var column = columns[index];
                // Overlapping rectangles in one path would cancel out, so neighbours share the middle of their overlap.
                if (index + 1 < columns.Length && columns[index + 1].Start < column.End) {
                    var middle = columns[index + 1].Start + (column.End - columns[index + 1].Start) / 2;
                    column = new Column(column.Start, Math.Max(column.Start, middle), column.Low, column.High);
                    columns[index + 1] = new Column(Math.Max(middle, column.Start), columns[index + 1].End, columns[index + 1].Low, columns[index + 1].High);
                }
                var bounds = _horizontal ? new ChartRect(column.Low, column.Start, column.High - column.Low, column.End - column.Start)
                    : new ChartRect(column.Start, column.Low, column.End - column.Start, column.High - column.Low);
                commands.AddRange(RectanglePath(bounds).Commands);
                _obstacles.Add(new LabelObstacle(_obstacle, bounds));
            }
            _builder.Path(new ChartPath(commands.ToArray()), _color, role: _role, close: true, paint: VisualChartPaint.Fill(VisualChartPaint.Series(_series, _color)));
        }

        private readonly struct Column {
            internal Column(double start, double end, double low, double high) { Start = start; End = end; Low = low; High = high; }
            internal double Start { get; }
            internal double End { get; }
            internal double Low { get; }
            internal double High { get; }
            internal Column Union(Column other) => new(Math.Min(Start, other.Start), Math.Max(End, other.End), Math.Min(Low, other.Low), Math.Max(High, other.High));
        }
    }
}
