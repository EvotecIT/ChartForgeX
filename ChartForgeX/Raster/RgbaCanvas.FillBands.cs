using System;
using System.Collections.Generic;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    // A fill with this many outline points, such as a stroke of a long series, is scanned in
    // vertical bands. Each sub-scanline of a scan visits every active edge, and a row takes a
    // sub-scanline at every edge end inside it, so one scan of a dense outline grows with the
    // square of its size. A band keeps only the contours that reach it, which bounds both.
    // A band also takes sub-scanlines only at its own edge ends, so its coverage can differ from
    // a whole-canvas scan by rounding, at most a couple of alpha levels on a few edge pixels.
    private const int BandedFillPoints = 4096;
    // Only outlines this crowded, in points per pixel row they span, take far more sub-scanlines than the fixed samples.
    private const int BandedRowPoints = 64;
    private const int FillBandWidth = 4;
    // Neighbouring bands scanned together. Their rows join into longer runs, and their scratch arrays serve the next group.
    private const int FillBandGroup = 32;
    // A chart is one of many things its host does, so one fill leaves most of a large machine alone.
    private const int MaximumFillThreads = 4;
    // Keeps a contour in a band its computed crossings could reach through rounding.
    private const double FillBandMargin = 0.01;
    // Banding stops paying off once wide contours repeat across many bands.
    private const int MaximumBandRepeats = 4;

    /// <summary>Fixes how many threads a crowded fill may use; otherwise the processor count decides.</summary>
    internal int? FillThreads { get; set; }

    /// <summary>
    /// Splits a fill into bands of device-pixel columns. A closed contour adds no winding to the
    /// points beside its bounds, so a band keeps the contours whose bounds reach it and clips its coverage to its own columns. Small fills, fills of two winding shapes and
    /// fills of wide contours return null and keep one band across the canvas.
    /// </summary>
    private FillBandMembers? SplitIntoBands(RasterContours contours, int secondContourStart) {
        if (secondContourStart != int.MaxValue || _pixelWidth < FillBandWidth * 2 || contours.PointCount < BandedFillPoints) return null;
        var points = contours.Points;
        var top = double.PositiveInfinity;
        var bottom = double.NegativeInfinity;
        for (var i = 0; i < contours.PointCount; i++) {
            top = Math.Min(top, points[i].Y);
            bottom = Math.Max(bottom, points[i].Y);
        }

        if (!(contours.PointCount > BandedRowPoints * Math.Max(1, bottom - top))) return null;

        var bandCount = (_pixelWidth + FillBandWidth - 1) / FillBandWidth;
        var members = _bandMembers ??= new FillBandMembers(bandCount);
        members.Clear(contours.Count);
        long assigned = 0;
        for (var contour = 0; contour < contours.Count; contour++) {
            var minX = double.PositiveInfinity;
            var maxX = double.NegativeInfinity;
            for (var i = contours.Start(contour); i < contours.End(contour); i++) {
                minX = Math.Min(minX, points[i].X);
                maxX = Math.Max(maxX, points[i].X);
            }

            var firstBand = Math.Floor((minX - FillBandMargin) / FillBandWidth);
            var lastBand = Math.Floor((maxX + FillBandMargin) / FillBandWidth);
            // A contour wholly beside the canvas adds no winding inside it, and one without points has no bounds.
            if (!(lastBand >= 0) || !(firstBand < bandCount)) continue;
            var first = (int)Math.Max(0, firstBand);
            var last = (int)Math.Min(bandCount - 1, lastBand);
            members.Assign(contour, first, last);
            assigned += (long)(contours.End(contour) - contours.Start(contour)) * (last - first + 1);
            if (assigned > contours.PointCount * (long)MaximumBandRepeats) return null;
        }

        members.Arrange();
        return members;
    }

    // Reused by every crowded fill on this canvas.
    private FillBandMembers? _bandMembers;

    /// <summary>The contours that reach each band, in their order.</summary>
    private sealed class FillBandMembers {
        // Where the contours of a band start in Contours; the entry after it is where they end.
        public readonly int[] Starts;
        public int[] Contours = Array.Empty<int>();
        // The bands each contour reaches, from its first through its last.
        private int[] _firsts = Array.Empty<int>(), _lasts = Array.Empty<int>();
        private int _count;

        public FillBandMembers(int bandCount) => Starts = new int[bandCount + 1];

        public int BandCount => Starts.Length - 1;

        public void Clear(int contours) {
            _count = contours;
            if (_firsts.Length < contours) { _firsts = new int[contours]; _lasts = new int[contours]; }
            for (var i = 0; i < contours; i++) { _firsts[i] = 0; _lasts[i] = -1; }
        }

        public void Assign(int contour, int first, int last) { _firsts[contour] = first; _lasts[contour] = last; }

        public void Arrange() {
            Array.Clear(Starts, 0, Starts.Length);
            for (var i = 0; i < _count; i++) for (var band = _firsts[i]; band <= _lasts[i]; band++) Starts[band]++;
            var total = 0;
            for (var band = 0; band < Starts.Length; band++) { total += Starts[band]; Starts[band] = total; }
            if (Contours.Length < total) Contours = new int[total];
            // Every start is still its band's end. Filling from the last contour backwards leaves each at its first contour.
            for (var i = _count - 1; i >= 0; i--) for (var band = _firsts[i]; band <= _lasts[i]; band++) Contours[--Starts[band]] = i;
        }
    }

    private void AddFillBand(FillScratch scratch, RasterContours contours, FillBandMembers? members, int index, RasterFillRule fillRule, int secondContourStart, int left, int right, bool findCoveredRows) {
        if (scratch.BandCount == scratch.Bands.Count) scratch.Bands.Add(new FillBand());
        var band = scratch.Bands[scratch.BandCount];
        band.Reset(left, right);
        var covered = findCoveredRows && FindCoveredRows(scratch, band, contours, members!, index);
        BuildFillEdges(scratch, band, contours, members, index, fillRule, secondContourStart, covered ? scratch.CoveredRowsAbove : null);
        if (band.EdgeCount == 0 && !covered) return;
        band.Top = band.EdgeCount > 0 ? band.Edges[0].Top : double.PositiveInfinity;
        if (covered) {
            band.Top = Math.Min(band.Top, Array.IndexOf(band.CoveredRows, true));
            band.Bottom = Math.Max(band.Bottom, band.LastCoveredRow);
        }
        scratch.BandCount++;
    }

    /// <summary>The working memory of one thread that scans fills. The coverage row is left zeroed between fills.</summary>
    private sealed class FillScratch {
        public readonly List<FillBand> Bands = new();
        public int BandCount;
        public readonly List<FillBand> Live = new();
        public readonly List<FillEdge> Edges = new();
        public double[] EdgeTops = Array.Empty<double>();
        public int[] EdgeOrder = Array.Empty<int>();
        public readonly FillSpans Spans = new();
        public double[] RowBoundaries = new double[64];
        // The columns certainly covered in each pixel row of the band being prepared, a piece's sides at each row boundary,
        // and how many of the rows above each row the band covers whole.
        public double[]? CoveredLefts, CoveredRights, PieceLefts, PieceRights;
        public int[]? CoveredRowsAbove;
        private double[]? _coverage;

        public double[] CoverageRow(int width) => _coverage ??= new double[width];
    }

    private sealed class FillBandTopComparer : IComparer<FillBand> {
        public static readonly FillBandTopComparer Instance = new();

        public int Compare(FillBand? left, FillBand? right) => left!.Top.CompareTo(right!.Top);
    }

    /// <summary>One band's sorted edges and the scan state carried from one sub-scanline to the next.</summary>
    private sealed class FillBand {
        // Only the first EdgeCount edges belong to the band; the arrays keep their length from one fill to the next.
        public FillEdge[] Edges = Array.Empty<FillEdge>();
        public int EdgeCount;
        public int Left;
        public int Right;
        // The rows covered from side to side, which need no scan; the last of them is -1 when there are none.
        public bool[] CoveredRows = Array.Empty<bool>();
        public int LastCoveredRow;
        // Where the band's coverage starts and ends.
        public double Top;
        public double Bottom;
        // The active edges and their crossings stay sorted by x from one scanline to the next, so
        // each scanline only re-sorts the few edges that crossed and inserts the edges that start.
        public int[] Active = new int[16];
        public FillIntersection[] Crossings = new FillIntersection[16];
        public int Count;
        public int Next;
        // The edges that start on one sub-scanline, sorted on their own before they are merged in.
        public FillIntersection[] StartedCrossings = new FillIntersection[16];
        public int[] StartedEdges = new int[16];

        public void Reset(int left, int right) {
            Left = left;
            Right = right;
            Count = Next = EdgeCount = 0;
            LastCoveredRow = -1;
        }

        public void EnsureCapacity(int count) {
            if (Active.Length >= count) return;
            var capacity = Math.Max(count, Active.Length * 2);
            Array.Resize(ref Active, capacity);
            Array.Resize(ref Crossings, capacity);
        }

        public void GrowStarted(out FillIntersection[] crossings, out int[] edges) {
            Array.Resize(ref StartedCrossings, StartedCrossings.Length * 2);
            Array.Resize(ref StartedEdges, StartedCrossings.Length);
            crossings = StartedCrossings;
            edges = StartedEdges;
        }
    }
}
