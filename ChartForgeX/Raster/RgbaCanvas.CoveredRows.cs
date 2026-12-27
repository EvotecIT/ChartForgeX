using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    // The columns certainly covered in each pixel row of the band being prepared, and a piece's sides at each row boundary.
    private double[]? _coveredLefts, _coveredRights, _pieceLefts, _pieceRights;
    // How many of the rows above each row the band covers whole.
    private int[]? _coveredRowsAbove;

    /// <summary>
    /// Finds the pixel rows a band of a stroke covers from side to side, or null when there are none. The pieces of a stroke are convex
    /// and wind the same way, so whatever columns a piece covers at the top and at the bottom of a row it covers in between, and no
    /// other piece takes them away. In a crowded stroke these are most rows, and scanning them would visit every edge to learn that.
    /// </summary>
    private bool[]? FindCoveredRows(IReadOnlyList<List<ChartPoint>> pieces, int left, int right) {
        var size = _pixelHeight + 1;
        var lefts = _coveredLefts ??= new double[size]; var rights = _coveredRights ??= new double[size];
        var pieceLefts = _pieceLefts ??= new double[size]; var pieceRights = _pieceRights ??= new double[size];
        for (var y = 0; y < size; y++) { lefts[y] = double.PositiveInfinity; rights[y] = double.NegativeInfinity; }
        foreach (var piece in pieces) {
            // Segment bodies; joins and caps are too small to span a row of a band by themselves.
            if (piece.Count != 4) continue;
            var top = Math.Min(Math.Min(piece[0].Y, piece[1].Y), Math.Min(piece[2].Y, piece[3].Y));
            var bottom = Math.Max(Math.Max(piece[0].Y, piece[1].Y), Math.Max(piece[2].Y, piece[3].Y));
            if (!(bottom - top >= 1) || !(bottom >= 0) || !(top <= _pixelHeight)) continue;
            var first = (int)Math.Ceiling(Math.Max(0, top));
            var last = (int)Math.Floor(Math.Min(_pixelHeight, bottom));
            if (last <= first) continue;
            for (var y = first; y <= last; y++) { pieceLefts[y] = double.PositiveInfinity; pieceRights[y] = double.NegativeInfinity; }
            for (var i = 0; i < 4; i++) {
                var a = piece[i]; var b = piece[(i + 1) % 4];
                if (a.Y == b.Y) continue;
                if (a.Y > b.Y) (a, b) = (b, a);
                var slope = (b.X - a.X) / (b.Y - a.Y);
                var end = Math.Min(last, (int)Math.Floor(Math.Min(_pixelHeight, b.Y)));
                for (var y = Math.Max(first, (int)Math.Ceiling(Math.Max(0, a.Y))); y <= end; y++) {
                    var x = a.X + (y - a.Y) * slope;
                    if (x < pieceLefts[y]) pieceLefts[y] = x;
                    if (x > pieceRights[y]) pieceRights[y] = x;
                }
            }
            for (var y = first; y < last; y++) {
                var from = Math.Max(pieceLefts[y], pieceLefts[y + 1]);
                var to = Math.Min(pieceRights[y], pieceRights[y + 1]);
                if (!(to > from) || to <= left || from >= right) continue;
                // The segments of a line follow each other, so one growing run of columns finds nearly every covered row.
                if (from <= rights[y] && to >= lefts[y]) {
                    if (from < lefts[y]) lefts[y] = from;
                    if (to > rights[y]) rights[y] = to;
                } else if (Math.Min(to, right) - Math.Max(from, left) > Math.Min(rights[y], right) - Math.Max(lefts[y], left)) {
                    lefts[y] = from; rights[y] = to;
                }
            }
        }

        bool[]? covered = null;
        var above = _coveredRowsAbove ??= new int[size];
        for (var y = 0; y < _pixelHeight; y++) {
            above[y + 1] = above[y];
            if (!(lefts[y] <= left && rights[y] >= right)) continue;
            (covered ??= new bool[_pixelHeight])[y] = true;
            above[y + 1]++;
        }
        return covered;
    }

    /// <summary>Whether an edge only crosses rows the band covers whole, or none on the canvas, so no scanline would look at it.</summary>
    private bool IsInsideCoveredRows(double top, double bottom) {
        var first = (int)Math.Floor(Math.Max(0, Math.Min(_pixelHeight, top)));
        var last = (int)Math.Ceiling(Math.Max(0, Math.Min(_pixelHeight, bottom)));
        return _coveredRowsAbove![last] - _coveredRowsAbove[first] == last - first;
    }
}
