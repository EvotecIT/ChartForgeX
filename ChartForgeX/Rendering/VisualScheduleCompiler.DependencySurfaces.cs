using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class VisualScheduleCompiler {
    /// <summary>The painted marks links must avoid, ordered from top to bottom so a link only visits the rows it passes.</summary>
    internal sealed class DependencySurfaces {
        private readonly ChartRect[] _bounds;
        private readonly double[] _tops;
        private readonly double _tallest;

        internal DependencySurfaces(ChartRect[] bounds) {
            _bounds = bounds;
            _tops = new double[bounds.Length];
            for (var i = 0; i < bounds.Length; i++) {
                _tops[i] = bounds[i].Top;
                _tallest = Math.Max(_tallest, bounds[i].Bottom - bounds[i].Top);
                Right = Math.Max(Right, bounds[i].Right);
            }
            Array.Sort(_tops, _bounds);
        }

        /// <summary>The right edge of the furthest mark, or negative infinity without marks.</summary>
        internal double Right { get; } = double.NegativeInfinity;

        /// <summary>The marks that reach strictly between two heights.</summary>
        internal IEnumerable<ChartRect> Between(double top, double bottom) {
            // One unit of slack keeps a mark whose rounded height differs from the tallest one.
            for (var i = FirstBelow(top - _tallest - 1); i < _bounds.Length && _tops[i] < bottom; i++)
                if (_bounds[i].Bottom > top) yield return _bounds[i];
        }

        private int FirstBelow(double top) {
            var low = 0; var high = _tops.Length;
            while (low < high) {
                var middle = (low + high) / 2;
                if (_tops[middle] < top) low = middle + 1; else high = middle;
            }
            return low;
        }
    }
}
