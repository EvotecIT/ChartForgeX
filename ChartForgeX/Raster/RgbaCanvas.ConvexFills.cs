using System;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    // Scratch of the convex fill, reused by every ellipse on this canvas.
    private double[] _convexX = Array.Empty<double>(), _convexY = Array.Empty<double>();
    private double[] _slabLefts = Array.Empty<double>(), _slabRights = Array.Empty<double>(), _slabWeights = Array.Empty<double>();
    // The directions of the last ring's vertices. The markers of a chart share their size, and so their vertex count.
    private double[] _ringCosines = Array.Empty<double>(), _ringSines = Array.Empty<double>();

    /// <summary>
    /// Fills an ellipse with exactly the coverage of <see cref="ScanFillCoverage"/>. Two edges cross every scanline of a convex ring, so
    /// nothing is sorted, and a crowded scatter costs a fraction of the general scan. False leaves the ellipse to that scan.
    /// </summary>
    private bool TryFillEllipse(double cx, double cy, double rx, double ry, ChartColor color) {
        const double limit = 1e9;
        if (ReserveFillSamples != null || !(Math.Abs(cx) < limit && Math.Abs(cy) < limit && rx < limit && ry < limit)) return false;
        var count = ChartCurveFlattening.EllipseSegments(rx, ry, _scale);
        if (_ringCosines.Length != count) {
            _ringCosines = new double[count]; _ringSines = new double[count];
            for (var i = 0; i < count; i++) {
                var angle = Math.PI * 2 * i / count;
                _ringCosines[i] = Math.Cos(angle); _ringSines[i] = Math.Sin(angle);
            }
        }
        if (_convexX.Length < count) { _convexX = new double[count]; _convexY = new double[count]; }
        for (var i = 0; i < count; i++) {
            _convexX[i] = (cx + _ringCosines[i] * rx) * _scale;
            _convexY[i] = (cy + _ringSines[i] * ry) * _scale;
        }
        return TryFillConvex(_convexX, _convexY, count, color);
    }

    private bool TryFillConvex(double[] xs, double[] ys, int count, ChartColor color) {
        int top = 0, bottom = 0;
        for (var i = 1; i < count; i++) { if (ys[i] < ys[top]) top = i; if (ys[i] > ys[bottom]) bottom = i; }
        // Both sides must run down all the way, whatever rounding did to neighbouring vertices.
        for (var i = top; i != bottom; i = (i + 1) % count) if (ys[(i + 1) % count] < ys[i]) return false;
        for (var i = top; i != bottom; i = (i + count - 1) % count) if (ys[(i + count - 1) % count] < ys[i]) return false;
        if (!(ys[bottom] > ys[top])) return true;
        var samples = _scale == 1 ? UnscaledFillSubScanlines : 1;
        if (_slabWeights.Length < count + samples + 1) {
            _slabLefts = new double[count + samples + 1]; _slabRights = new double[count + samples + 1]; _slabWeights = new double[count + samples + 1];
        }
        var scratch = TakeFillScratch();
        var coverage = scratch.CoverageRow(_pixelWidth);
        var forward = new ConvexSide(xs, ys, count, 1, top, bottom);
        var backward = new ConvexSide(xs, ys, count, count - 1, top, bottom);
        var yStart = (int)Math.Max(0, Math.Min(_pixelHeight, Math.Floor(ys[top])));
        var yEnd = (int)Math.Max(-1, Math.Min(_pixelHeight - 1, Math.Ceiling(ys[bottom])));
        for (var y = yStart; y <= yEnd; y++) {
            var slabs = 0;
            // Upright sides that span the row need one scanline.
            var rowSamples = samples > 1 && forward.IsUprightThrough(y) && backward.IsUprightThrough(y) ? 1 : samples;
            var sample = 0;
            for (double above = y; above < y + 1;) {
                while (y + sample / (double)rowSamples <= above) sample++;
                var below = Math.Min(y + sample / (double)rowSamples, Math.Min(forward.NextVertex(above), backward.NextVertex(above)));
                var weight = below - above;
                var scanY = (below + above) / 2;
                above = below;
                if (!forward.Advance(scanY) || !backward.Advance(scanY)) continue;
                double first = forward.Crossing(scanY), second = backward.Crossing(scanY);
                var left = Math.Max(0, Math.Min(first, second));
                var right = Math.Min(_pixelWidth, Math.Max(first, second));
                if (right <= left) continue;
                _slabLefts[slabs] = left; _slabRights[slabs] = right; _slabWeights[slabs++] = weight;
            }
            if (slabs > 0) PaintSlabs(y, slabs, coverage, color);
        }
        KeepFillScratch(scratch);
        return true;
    }

    /// <summary>Paints one pixel row of spans. The pixels every span covers whole share one coverage, so only the ends accumulate.</summary>
    private void PaintSlabs(int y, int slabs, double[] coverage, ChartColor color) {
        int rowFirst = int.MaxValue, rowLast = -1, innerFirst = 0, innerLast = int.MaxValue;
        var inner = 0d;
        for (var i = 0; i < slabs; i++) {
            var first = (int)_slabLefts[i];
            var last = Math.Min(_pixelWidth - 1, (int)Math.Ceiling(_slabRights[i]) - 1);
            rowFirst = Math.Min(rowFirst, first); rowLast = Math.Max(rowLast, Math.Max(first, last));
            innerFirst = Math.Max(innerFirst, first + 1); innerLast = Math.Min(innerLast, last - 1);
            inner += _slabWeights[i];
        }
        if (innerFirst > innerLast) { innerFirst = rowLast + 1; innerLast = rowLast; }
        for (var i = 0; i < slabs; i++) {
            double left = _slabLefts[i], right = _slabRights[i], weight = _slabWeights[i];
            var first = (int)left;
            var last = Math.Min(_pixelWidth - 1, (int)Math.Ceiling(right) - 1);
            if (first >= last) { coverage[first] += (right - left) * weight; continue; }
            coverage[first] += (first + 1 - left) * weight;
            for (var x = first + 1; x < last && x < innerFirst; x++) coverage[x] += weight;
            for (var x = Math.Max(first, innerLast) + 1; x < last; x++) coverage[x] += weight;
            coverage[last] += (right - last) * weight;
        }
        PaintCoverage(y, rowFirst, Math.Min(rowLast, innerFirst - 1), coverage, color);
        if (innerFirst > innerLast) return;
        FillPixelRun(y, innerFirst, innerLast, inner >= FullCoverage ? color : WithOpacity(color, inner));
        PaintCoverage(y, innerLast + 1, rowLast, coverage, color);
    }

    private void PaintCoverage(int y, int first, int last, double[] coverage, ChartColor color) {
        for (var x = first; x <= last; x++) {
            var share = coverage[x];
            coverage[x] = 0;
            if (share > 0) BlendPixel(x, y, share >= FullCoverage ? color : WithOpacity(color, share));
        }
    }

    /// <summary>One side of a convex ring, from its top vertex down to its bottom vertex.</summary>
    private struct ConvexSide {
        private readonly double[] _xs, _ys;
        private readonly int _count, _step, _bottom;
        private int _vertex, _from, _to;
        private double _x, _slope;

        internal ConvexSide(double[] xs, double[] ys, int count, int step, int top, int bottom) {
            _xs = xs; _ys = ys; _count = count; _step = step; _bottom = bottom;
            _vertex = _from = top; _to = (top + step) % count;
            _x = _slope = 0;
            Measure();
        }

        private void Measure() {
            _x = _xs[_from];
            _slope = _ys[_to] > _ys[_from] ? (_xs[_to] - _xs[_from]) / (_ys[_to] - _ys[_from]) : 0;
        }

        /// <summary>The first vertex below an ordinate.</summary>
        internal double NextVertex(double y) {
            while (_ys[_vertex] <= y) {
                if (_vertex == _bottom) return double.PositiveInfinity;
                _vertex = (_vertex + _step) % _count;
            }
            return _ys[_vertex];
        }

        /// <summary>Moves to the edge that crosses a scanline; false above and below the ring.</summary>
        internal bool Advance(double scanY) {
            if (_ys[_from] > scanY) return false;
            while (_ys[_to] <= scanY) {
                if (_to == _bottom) return false;
                _from = _to; _to = (_to + _step) % _count;
                Measure();
            }
            return true;
        }

        internal readonly bool IsUprightThrough(int y) => _slope == 0 && _ys[_from] <= y && _ys[_to] >= y + 1;

        internal readonly double Crossing(double scanY) => _x + (scanY - _ys[_from]) * _slope;
    }
}
