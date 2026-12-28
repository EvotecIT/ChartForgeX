using System;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    /// <summary>
    /// Finds the pixel rows a band of a stroke covers from side to side, and whether there are any. The pieces of a stroke are convex
    /// and wind the same way, so whatever columns a piece covers at the top and at the bottom of a row it covers in between, and no
    /// other piece takes them away. In a crowded stroke these are most rows, and scanning them would visit every edge to learn that.
    /// </summary>
    private bool FindCoveredRows(FillScratch scratch, FillBand band, RasterContours pieces, FillBandMembers members, int index) {
        int left = band.Left, right = band.Right;
        var size = _pixelHeight + 1;
        var lefts = scratch.CoveredLefts ??= new double[size]; var rights = scratch.CoveredRights ??= new double[size];
        var pieceLefts = scratch.PieceLefts ??= new double[size]; var pieceRights = scratch.PieceRights ??= new double[size];
        for (var y = 0; y < size; y++) { lefts[y] = double.PositiveInfinity; rights[y] = double.NegativeInfinity; }
        var points = pieces.Points;
        for (var member = members.Starts[index]; member < members.Starts[index + 1]; member++) {
            var piece = pieces.Start(members.Contours[member]);
            // Segment bodies; joins and caps are too small to span a row of a band by themselves.
            if (pieces.End(members.Contours[member]) - piece != 4) continue;
            var top = Math.Min(Math.Min(points[piece].Y, points[piece + 1].Y), Math.Min(points[piece + 2].Y, points[piece + 3].Y));
            var bottom = Math.Max(Math.Max(points[piece].Y, points[piece + 1].Y), Math.Max(points[piece + 2].Y, points[piece + 3].Y));
            if (!(bottom - top >= 1) || !(bottom >= 0) || !(top <= _pixelHeight)) continue;
            var first = (int)Math.Ceiling(Math.Max(0, top));
            var last = (int)Math.Floor(Math.Min(_pixelHeight, bottom));
            if (last <= first) continue;
            for (var y = first; y <= last; y++) { pieceLefts[y] = double.PositiveInfinity; pieceRights[y] = double.NegativeInfinity; }
            for (var i = 0; i < 4; i++) {
                var a = points[piece + i]; var b = points[piece + (i + 1) % 4];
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

        var above = scratch.CoveredRowsAbove ??= new int[size];
        if (band.CoveredRows.Length < _pixelHeight) band.CoveredRows = new bool[_pixelHeight];
        var covered = band.CoveredRows;
        for (var y = 0; y < _pixelHeight; y++) {
            covered[y] = lefts[y] <= left && rights[y] >= right;
            above[y + 1] = above[y] + (covered[y] ? 1 : 0);
            if (covered[y]) band.LastCoveredRow = y;
        }
        return band.LastCoveredRow >= 0;
    }

    /// <summary>Whether an edge only crosses rows the band covers whole, or none on the canvas, so no scanline would look at it.</summary>
    private static bool IsInsideCoveredRows(int[] coveredRowsAbove, double top, double bottom) {
        var height = coveredRowsAbove.Length - 1;
        var first = (int)Math.Floor(Math.Max(0, Math.Min(height, top)));
        var last = (int)Math.Ceiling(Math.Max(0, Math.Min(height, bottom)));
        return coveredRowsAbove[last] - coveredRowsAbove[first] == last - first;
    }
}
