using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChartForgeX.Raster;

internal enum RasterFillRule {
    EvenOdd,
    NonZero
}

internal sealed partial class RgbaCanvas {
    // A canvas without supersampling takes this many scanlines per pixel row, so a horizontal
    // edge or a stem thinner than a pixel is weighted by the rows it covers instead of being
    // kept or dropped whole. Supersampled canvases already average several rows per output pixel.
    private const int UnscaledFillSubScanlines = 8;
    // Strokes take at least eight sub-scanlines per output pixel row at any supersampling, so a
    // line keeps its exact width whether it runs across the rows or along them.
    private int StrokeSubScanlines => Math.Max(1, (UnscaledFillSubScanlines + _supersamplingScale - 1) / _supersamplingScale);
    private const double FullCoverage = 0.999999;
    // Shorter spans cost less through the shared coverage row than through a separate call.
    private const int MinimumSolidRun = 8;
    /// <summary>Optionally charges device-pixel coverage visits to the canvas owner's shared work budget.</summary>
    internal Action<long>? ReserveFillSamples { get; set; }

    /// <summary>Receives one pixel row of accumulated coverage for the pixels from <paramref name="xStart"/> through <paramref name="xEnd"/>.</summary>
    private delegate void FillCoverageRow(int y, int xStart, int xEnd, double[] coverage);

    /// <summary>Receives the pixels of one row that one span covers completely.</summary>
    private delegate void FillSolidRow(int y, int xStart, int xEnd);

    /// <summary>
    /// Scan-converts closed contours into per-pixel coverage. Horizontal coverage is exact on
    /// every scanline; vertical coverage comes from the sub-scanlines of each pixel row.
    /// A crowded fill is scanned in groups of columns, on several threads where there are any. The groups share no pixel, so
    /// <paramref name="row"/> and <paramref name="solidRow"/> may only touch the pixels they are given, and the result is the same however the groups run.
    /// </summary>
    private void ScanFillCoverage(RasterContours contours, RasterFillRule fillRule, FillCoverageRow row, int subScanlines = 0, int secondContourStart = int.MaxValue, FillSolidRow? solidRow = null, bool strokePieces = false) {
        var samples = subScanlines > 0 ? subScanlines : _scale == 1 ? UnscaledFillSubScanlines : 1;
        var members = SplitIntoBands(contours, secondContourStart);
        if (members == null) {
            var scratch = TakeFillScratch();
            scratch.BandCount = 0;
            AddFillBand(scratch, contours, null, 0, fillRule, secondContourStart, 0, _pixelWidth, false);
            ScanFillBands(scratch, fillRule, row, samples, solidRow);
            KeepFillScratch(scratch);
            return;
        }

        // A work budget is charged row by row across the whole fill, so it always runs out at the same place.
        var groupSize = ReserveFillSamples == null ? FillBandGroup : members.BandCount;
        void ScanGroup(int group, FillScratch scratch) {
            scratch.BandCount = 0;
            var end = Math.Min(members.BandCount, (group + 1) * groupSize);
            for (var index = group * groupSize; index < end; index++) {
                if (members.Starts[index] == members.Starts[index + 1]) continue;
                var left = index * FillBandWidth;
                // A work budget counts what a full scan visits.
                AddFillBand(scratch, contours, members, index, fillRule, int.MaxValue, left, Math.Min(_pixelWidth, left + FillBandWidth), strokePieces && ReserveFillSamples == null);
            }
            ScanFillBands(scratch, fillRule, row, samples, solidRow);
        }

        var groups = (members.BandCount + groupSize - 1) / groupSize;
        var threads = Math.Min(groups, FillThreads ?? Math.Min(MaximumFillThreads, Environment.ProcessorCount));
        if (threads < 2) {
            var scratch = TakeFillScratch();
            for (var group = 0; group < groups; group++) ScanGroup(group, scratch);
            KeepFillScratch(scratch);
            return;
        }

        Parallel.For(0, groups, new ParallelOptions { MaxDegreeOfParallelism = threads },
            TakeFillScratch,
            (group, _, scratch) => { ScanGroup(group, scratch); return scratch; },
            KeepFillScratch);
    }

    /// <summary>Work buffers no fill is using. There are at most as many as fills of this canvas ran threads at once, and they go with it.</summary>
    private readonly Stack<FillScratch> _fillScratch = new(1);

    private FillScratch TakeFillScratch() {
        lock (_fillScratch) return _fillScratch.Count > 0 ? _fillScratch.Pop() : new FillScratch();
    }

    private void KeepFillScratch(FillScratch scratch) {
        lock (_fillScratch) _fillScratch.Push(scratch);
    }

    /// <summary>Paints the bands prepared in <paramref name="scratch"/> row by row.</summary>
    private void ScanFillBands(FillScratch scratch, RasterFillRule fillRule, FillCoverageRow row, int samples, FillSolidRow? solidRow) {
        var bands = scratch.Bands;
        var bandCount = scratch.BandCount;
        if (bandCount == 0) return;
        double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
        for (var i = 0; i < bandCount; i++) {
            minY = Math.Min(minY, bands[i].Top);
            maxY = Math.Max(maxY, bands[i].Bottom);
        }
        var yStart = (int)Math.Max(0, Math.Min(_pixelHeight, Math.Floor(minY)));
        var yEnd = (int)Math.Max(-1, Math.Min(_pixelHeight - 1, Math.Ceiling(maxY)));
        if (yStart > yEnd) return;

        var reserveSamples = ReserveFillSamples;
        var coverage = scratch.CoverageRow(_pixelWidth);
        var spans = scratch.Spans;
        spans.Count = spans.SolidCount = 0;
        // Bands join the scan at the row of their first edge and leave once every edge has ended, so a row only
        // visits the bands that can cover it. Bands own disjoint columns, so their order within a row is free.
        bands.Sort(0, bandCount, FillBandTopComparer.Instance);
        var live = scratch.Live;
        live.Clear();
        var nextBand = 0;
        for (var y = yStart; y <= yEnd; y++) {
            while (nextBand < bandCount && bands[nextBand].Top < y + 1) live.Add(bands[nextBand++]);
            var kept = 0;
            for (var i = 0; i < live.Count; i++) {
                var band = live[i];
                if (band.LastCoveredRow >= y && band.CoveredRows[y]) AddSpanCoverage(coverage, band.Left, band.Right, 1, spans, band.Left, band.Right, null, false);
                else ScanBandRow(band, y, samples, fillRule, coverage, spans, ref scratch.RowBoundaries, reserveSamples, solidRow != null);
                if (band.Count > 0 || band.Next < band.EdgeCount || y < band.LastCoveredRow) live[kept++] = band;
            }
            live.RemoveRange(kept, live.Count - kept);
            FlushRowSpans(y, spans, coverage, row);
            for (var i = 0; i < spans.SolidCount; i++) solidRow!(y, spans.SolidFirsts[i], spans.SolidLasts[i]);
            spans.SolidCount = 0;
        }
    }

    /// <summary>
    /// Adds one pixel row of one band's coverage. The sub-scanlines are the fixed samples plus every
    /// edge end inside the row, so each slab between them is crossed by straight, unbroken edges.
    /// </summary>
    private static void ScanBandRow(FillBand band, int y, int samples, RasterFillRule fillRule, double[] coverage,
        FillSpans spans, ref double[] rowBoundaries, Action<long>? reserveSamples, bool separateSolid) {
        var edges = band.Edges;
        var active = band.Active;
        // Nothing crosses the row and nothing starts in it, so every sub-scanline would find no crossings.
        if (band.Count == 0 && (band.Next >= band.EdgeCount || edges[band.Next].Top >= y + 1)) return;
        var uniform = (samples > 1 || separateSolid) && RowIsUniform(band, y);
        var rowSamples = uniform ? 1 : samples;
        // A uniform row takes one scanline of weight one, and only the ends of its spans can share a pixel.
        var solid = uniform && separateSolid;
        var started = band.Next;
        while (started < band.EdgeCount && edges[started].Top < y + 1) started++;
        var most = rowSamples + 1 + band.Count + 2 * (started - band.Next);
        if (rowBoundaries.Length < most) rowBoundaries = new double[Math.Max(most, rowBoundaries.Length * 2)];
        var boundaries = rowBoundaries;
        var boundaryCount = 0;
        for (int sample = 0; sample <= rowSamples; sample++) boundaries[boundaryCount++] = y + sample / (double)rowSamples;
        for (var index = 0; index < band.Count; index++) {
            var bottom = edges[active[index]].Bottom;
            if (bottom > y && bottom < y + 1) boundaries[boundaryCount++] = bottom;
        }
        for (int edgeIndex = band.Next; edgeIndex < started; edgeIndex++) {
            ref readonly var edge = ref edges[edgeIndex];
            if (edge.Top > y) boundaries[boundaryCount++] = edge.Top;
            if (edge.Bottom > y && edge.Bottom < y + 1) boundaries[boundaryCount++] = edge.Bottom;
        }
        SortBoundaries(boundaries, boundaryCount);
        // A narrow band reports its columns once for the row instead of once for every slab.
        var narrow = band.Right - band.Left <= FillBandWidth;
        var any = spans.Count;
        for (var sample = 1; sample < boundaryCount; sample++) {
            double weight = boundaries[sample] - boundaries[sample - 1];
            if (weight <= 0) continue;
            var scanY = (boundaries[sample] + boundaries[sample - 1]) / 2;
            AdvanceActiveEdges(band, scanY);
            var count = band.Count;
            if (count < 2) continue;
            var intersections = band.Crossings;
            if (fillRule == RasterFillRule.EvenOdd) {
                for (var i = 0; i + 1 < count; i += 2)
                    AddSpanCoverage(coverage, intersections[i].X, intersections[i + 1].X, weight, spans, band.Left, band.Right, reserveSamples, solid);
            } else {
                var winding = 0;
                var secondWinding = 0;
                var left = 0.0;
                for (var i = 0; i < count; i++) {
                    bool previous = winding != 0 || secondWinding != 0;
                    if (intersections[i].SecondShape) secondWinding += intersections[i].Winding;
                    else winding += intersections[i].Winding;
                    bool inside = winding != 0 || secondWinding != 0;
                    if (!previous && inside) left = intersections[i].X;
                    else if (previous && !inside)
                        AddSpanCoverage(coverage, left, intersections[i].X, weight, spans, band.Left, band.Right, reserveSamples, solid);
                }
            }
            if (narrow) spans.JoinFrom(any);
        }
    }

    /// <summary>Sorts the few ordinates of one row; longer lists take the library sort.</summary>
    private static void SortBoundaries(double[] values, int count) {
        if (count > 32) { Array.Sort(values, 0, count); return; }
        for (var i = 1; i < count; i++) {
            var value = values[i];
            var j = i - 1;
            for (; j >= 0 && values[j] > value; j--) values[j + 1] = values[j];
            values[j + 1] = value;
        }
    }

    /// <summary>Hands each run of covered pixels to <paramref name="row"/> and clears it, skipping the gaps between runs.</summary>
    private static void FlushRowSpans(int y, FillSpans spans, double[] coverage, FillCoverageRow row) {
        if (spans.Count == 0) return;
        spans.SortAndMerge(coverage.Length);
        var first = spans.Firsts[0];
        var last = spans.Lasts[0];
        for (var i = 1; i <= spans.Count; i++) {
            if (i < spans.Count && spans.Firsts[i] <= last + 1) {
                if (spans.Lasts[i] > last) last = spans.Lasts[i];
                continue;
            }

            row(y, first, last, coverage);
            Array.Clear(coverage, first, last - first + 1);
            if (i == spans.Count) break;
            first = spans.Firsts[i];
            last = spans.Lasts[i];
        }

        spans.Count = 0;
    }

    /// <summary>
    /// Moves the active edges to <paramref name="scanY"/>: drops the edges that ended, recomputes the
    /// crossings in their previous order and restores it with an insertion sort, then inserts the edges
    /// that start. The result is the crossings sorted by x and winding, as a full sort would give.
    /// </summary>
    private static void AdvanceActiveEdges(FillBand band, double scanY) {
        var edges = band.Edges;
        var active = band.Active;
        var crossings = band.Crossings;
        var kept = 0;
        for (var index = 0; index < band.Count; index++) {
            var edgeIndex = active[index];
            if (edges[edgeIndex].Bottom <= scanY) continue;
            active[kept] = edgeIndex;
            crossings[kept] = Crossing(edges[edgeIndex], scanY);
            kept++;
        }

        for (var i = 1; i < kept; i++) {
            var crossing = crossings[i];
            if (Compare(crossings[i - 1], crossing) <= 0) continue;
            var edgeIndex = active[i];
            var j = i - 1;
            while (j >= 0 && Compare(crossings[j], crossing) > 0) {
                crossings[j + 1] = crossings[j];
                active[j + 1] = active[j];
                j--;
            }

            crossings[j + 1] = crossing;
            active[j + 1] = edgeIndex;
        }

        // The edges that start are sorted on their own and merged in from the back, one pass for all of them.
        var next = band.Next;
        var started = band.StartedCrossings;
        var startedEdges = band.StartedEdges;
        var added = 0;
        for (; next < band.EdgeCount && edges[next].Top <= scanY; next++) {
            if (edges[next].Bottom <= scanY) continue;
            if (added == started.Length) band.GrowStarted(out started, out startedEdges);
            started[added] = Crossing(edges[next], scanY);
            startedEdges[added++] = next;
        }

        band.Next = next;
        band.Count = kept + added;
        if (added == 0) return;
        band.EnsureCapacity(kept + added);
        active = band.Active;
        crossings = band.Crossings;
        // Equal top-Y edges are not ordered by x. Sorting the batch once avoids quadratic
        // insertion work for dense caps while retaining the same x/winding ordering.
        Array.Sort(started, startedEdges, 0, added, FillIntersectionComparer.Instance);
        var left = kept - 1;
        var right = added - 1;
        for (var write = kept + added - 1; right >= 0; write--) {
            if (left >= 0 && Compare(crossings[left], started[right]) > 0) {
                crossings[write] = crossings[left];
                active[write] = active[left];
                left--;
            } else {
                crossings[write] = started[right];
                active[write] = startedEdges[right];
                right--;
            }
        }
    }

    private static FillIntersection Crossing(in FillEdge edge, double scanY) =>
        new(edge.X + (scanY - edge.Top) * edge.Slope, edge.Winding, edge.SecondShape);

    private static int Compare(in FillIntersection left, in FillIntersection right) =>
        left.X < right.X ? -1 : left.X > right.X ? 1 : left.Winding.CompareTo(right.Winding);

    /// <summary>True when every edge crossing the row is vertical and spans it, so one scanline describes the whole row.</summary>
    private static bool RowIsUniform(FillBand band, int y) {
        var edges = band.Edges;
        if (band.Next < band.EdgeCount && edges[band.Next].Top < y + 1) return false;
        for (var index = 0; index < band.Count; index++) {
            var edge = edges[band.Active[index]];
            if (edge.Slope != 0 || edge.Top > y || edge.Bottom < y + 1) return false;
        }

        return true;
    }

    /// <summary>Adds a covered span, clipped to the pixels from <paramref name="minX"/> up to <paramref name="maxX"/>.</summary>
    private static void AddSpanCoverage(double[] coverage, double left, double right, double weight,
        FillSpans spans, int minX, int maxX, Action<long>? reserveSamples, bool solid) {
        if (left < minX) left = minX;
        if (right > maxX) right = maxX;
        if (right <= left) return;
        var first = (int)left;
        var last = Math.Min(maxX - 1, (int)Math.Ceiling(right) - 1);
        reserveSamples?.Invoke(Math.Max(1, last - first + 1));
        if (first >= last) {
            coverage[first] += (right - left) * weight;
            last = first;
        } else if (solid && last - first > MinimumSolidRun) {
            coverage[first] += (first + 1 - left) * weight;
            coverage[last] += (right - last) * weight;
            spans.Add(first, first);
            spans.Add(last, last);
            spans.AddSolid(first + 1, last - 1);
            return;
        } else {
            coverage[first] += (first + 1 - left) * weight;
            for (var x = first + 1; x < last; x++) coverage[x] += weight;
            coverage[last] += (right - last) * weight;
        }

        spans.Add(first, last);
    }

    /// <summary>Gives a band the edges of its contours, sorted by their upper end. Without <paramref name="members"/> those are all contours.</summary>
    private static void BuildFillEdges(FillScratch scratch, FillBand band, RasterContours contours, FillBandMembers? members, int index, RasterFillRule fillRule, int secondContourStart, int[]? coveredRowsAbove) {
        var maxY = double.NegativeInfinity;
        var points = contours.Points;
        int firstMember = members == null ? 0 : members.Starts[index], endMember = members == null ? contours.Count : members.Starts[index + 1];
        var count = members == null ? contours.PointCount : 0;
        if (members != null) for (var member = firstMember; member < endMember; member++) count += contours.End(members.Contours[member]) - contours.Start(members.Contours[member]);
        // Small shapes, such as the markers of a dense scatter, share their scratch arrays between fills.
        var edges = scratch.Edges;
        edges.Clear();
        if (edges.Capacity < count) edges.Capacity = count;
        for (var member = firstMember; member < endMember; member++) {
            var contour = members == null ? member : members.Contours[member];
            bool secondShape = contour >= secondContourStart;
            int start = contours.Start(contour), end = contours.End(contour);
            for (var i = start; i < end; i++) {
                var a = points[i];
                var b = points[i + 1 == end ? start : i + 1];
                var sum = a.X + a.Y + b.X + b.Y;
                if (a.Y == b.Y || double.IsNaN(sum) || double.IsInfinity(sum)) continue;
                var downward = b.Y > a.Y;
                var top = downward ? a : b;
                var bottom = downward ? b : a;
                if (coveredRowsAbove != null && IsInsideCoveredRows(coveredRowsAbove, top.Y, bottom.Y)) continue;
                edges.Add(new FillEdge(top.Y, bottom.Y, top.X, (bottom.X - top.X) / (bottom.Y - top.Y), fillRule == RasterFillRule.NonZero ? downward ? 1 : -1 : 0, secondShape));
                maxY = Math.Max(maxY, bottom.Y);
            }
        }

        // Sorting primitive keys with an index array is several times faster than a comparer over the structs.
        if (scratch.EdgeTops.Length < edges.Count) {
            scratch.EdgeTops = new double[Math.Max(edges.Count, scratch.EdgeTops.Length * 2)];
            scratch.EdgeOrder = new int[scratch.EdgeTops.Length];
        }

        var tops = scratch.EdgeTops;
        var order = scratch.EdgeOrder;
        for (var i = 0; i < edges.Count; i++) {
            tops[i] = edges[i].Top;
            order[i] = i;
        }

        Array.Sort(tops, order, 0, edges.Count);
        if (band.Edges.Length < edges.Count) band.Edges = new FillEdge[Math.Max(edges.Count, band.Edges.Length * 2)];
        var sorted = band.Edges;
        for (var i = 0; i < edges.Count; i++) sorted[i] = edges[order[i]];
        band.EdgeCount = edges.Count;
        band.Bottom = maxY;
    }

    private readonly struct FillEdge {
        public readonly double Top;
        public readonly double Bottom;
        public readonly double X;
        public readonly double Slope;
        public readonly int Winding;
        public readonly bool SecondShape;

        public FillEdge(double top, double bottom, double x, double slope, int winding, bool secondShape) {
            Top = top;
            Bottom = bottom;
            X = x;
            Slope = slope;
            Winding = winding;
            SecondShape = secondShape;
        }
    }

    private readonly struct FillIntersection {
        public readonly double X;
        public readonly int Winding;
        public readonly bool SecondShape;

        public FillIntersection(double x, int winding, bool secondShape) {
            X = x;
            Winding = winding;
            SecondShape = secondShape;
        }
    }

    /// <summary>The first and last pixels of the spans one pixel row added coverage to, kept as key arrays so they sort quickly.</summary>
    private sealed class FillSpans {
        public int[] Firsts = new int[16];
        public int[] Lasts = new int[16];
        public int Count;
        // The completely covered insides of wide spans. They never enter the coverage row.
        public int[] SolidFirsts = new int[4];
        public int[] SolidLasts = new int[4];
        public int SolidCount;
        private int[]? _ends;

        public void AddSolid(int first, int last) {
            if (SolidCount == SolidFirsts.Length) {
                Array.Resize(ref SolidFirsts, SolidCount * 2);
                Array.Resize(ref SolidLasts, SolidCount * 2);
            }

            SolidFirsts[SolidCount] = first;
            SolidLasts[SolidCount] = last;
            SolidCount++;
        }

        /// <summary>Orders the spans by their first pixel. A crowded row merges them in one pass over its pixels instead of sorting them.</summary>
        public void SortAndMerge(int width) {
            if (Count <= width / 8) {
                Array.Sort(Firsts, Lasts, 0, Count);
                return;
            }

            // Holds one past the last pixel of the longest span starting at each pixel, zero where none starts, and is left zeroed.
            var ends = _ends ??= new int[width];
            for (var i = 0; i < Count; i++) if (ends[Firsts[i]] <= Lasts[i]) ends[Firsts[i]] = Lasts[i] + 1;
            var count = 0;
            for (var x = 0; x < width; x++) {
                if (ends[x] == 0) continue;
                var last = ends[x] - 1;
                ends[x] = 0;
                if (count > 0 && x <= Lasts[count - 1] + 1) {
                    if (last > Lasts[count - 1]) Lasts[count - 1] = last;
                } else {
                    Firsts[count] = x;
                    Lasts[count++] = last;
                }
            }
            Count = count;
        }

        /// <summary>Makes one span of those added since <paramref name="start"/>. Columns between them hold no coverage and stay unpainted.</summary>
        public void JoinFrom(int start) {
            for (; Count > start + 1; Count--) {
                if (Firsts[Count - 1] < Firsts[start]) Firsts[start] = Firsts[Count - 1];
                if (Lasts[Count - 1] > Lasts[start]) Lasts[start] = Lasts[Count - 1];
            }
        }

        public void Add(int first, int last) {
            if (Count == Firsts.Length) {
                Array.Resize(ref Firsts, Count * 2);
                Array.Resize(ref Lasts, Count * 2);
            }

            Firsts[Count] = first;
            Lasts[Count] = last;
            Count++;
        }
    }

    private sealed class FillIntersectionComparer : IComparer<FillIntersection> {
        public static readonly FillIntersectionComparer Instance = new();

        public int Compare(FillIntersection left, FillIntersection right) =>
            left.X < right.X ? -1 : left.X > right.X ? 1 : left.Winding.CompareTo(right.Winding);
    }
}
