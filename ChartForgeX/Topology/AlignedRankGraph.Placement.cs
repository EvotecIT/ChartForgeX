using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Topology;

internal sealed partial class AlignedRankGraph {
    // Free space beside an edge that passes a rank, and between two of them.
    private const double PassingNodeGap = 18;
    private const double PassingGap = 12;
    private const double LabelGap = 12;
    // A passing edge is pulled harder than a node, so a long edge stays straight and its bends move to its ends.
    private const double PassingWeight = 4;
    private const int PlacementRounds = 10;

    private double Separation(Item left, Item right) {
        var gap = !left.IsPassing && !right.IsPassing ? _spacing.Node
            : !left.IsPassing || !right.IsPassing ? Math.Min(_spacing.Node, PassingNodeGap)
            : left.After > 0 || right.Before > 0 ? LabelGap : PassingGap;
        return left.After + gap + right.Before;
    }

    /// <summary>Lines every item up with the middle one of its neighbours while the items of a rank keep their order and space.</summary>
    private void PlaceCross() {
        foreach (var rank in _ranks) {
            var cross = 0d;
            for (var i = 0; i < rank.Count; i++) {
                if (i > 0) cross += Separation(rank[i - 1], rank[i]);
                rank[i].Cross = cross;
            }
            // Ranks start centred on each other instead of flush at one side.
            foreach (var item in rank) item.Cross -= cross / 2;
        }
        for (var round = 0; round < PlacementRounds; round++) {
            for (var rank = 1; rank < _ranks.Length; rank++) AlignRank(_ranks[rank], previous: true);
            for (var rank = _ranks.Length - 2; rank >= 0; rank--) AlignRank(_ranks[rank], previous: false);
        }
        for (var pass = 0; pass < 2; pass++) foreach (var path in _paths) Straighten(path);
        foreach (var node in _ranks.SelectMany(rank => rank)) if (node.Node != null) node.Node.Cross = node.Cross;
    }

    // The middle neighbour, or halfway between the two middle ones: a parent stands over its middle child, joined by a straight line.
    private static double Middle(List<Link> links, bool previous) {
        // Edges with a set place on a group's border line up there, not at the middle of the group.
        double At(Link link) => previous ? link.Low.Cross + (link.LowOffset ?? 0) - (link.HighOffset ?? 0) : link.High.Cross + (link.HighOffset ?? 0) - (link.LowOffset ?? 0);
        var sorted = links.Select(At).OrderBy(cross => cross).ToArray();
        return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
    }

    // Least-squares positions under fixed order and spacing: neighbouring items that would overlap merge into a block that
    // settles at the weighted mean of what its members want.
    private void AlignRank(List<Item> rank, bool previous) {
        if (rank.Count == 0) return;
        var offsets = new double[rank.Count];
        var starts = new int[rank.Count]; var means = new double[rank.Count]; var weights = new double[rank.Count];
        var blocks = 0;
        for (var i = 0; i < rank.Count; i++) {
            if (i > 0) offsets[i] = offsets[i - 1] + Separation(rank[i - 1], rank[i]);
            var item = rank[i]; var links = previous ? item.Previous : item.Next; var count = links.Count;
            // An item with nothing to line up with stays where it is unless a neighbour needs the space.
            var wanted = count == 0 ? item.Cross : Middle(links, previous);
            var weight = count == 0 ? .01 : item.IsPassing ? PassingWeight : count;
            starts[blocks] = i; means[blocks] = wanted - offsets[i]; weights[blocks] = weight; blocks++;
            while (blocks > 1 && means[blocks - 2] > means[blocks - 1]) {
                var sum = weights[blocks - 2] + weights[blocks - 1];
                means[blocks - 2] = (means[blocks - 2] * weights[blocks - 2] + means[blocks - 1] * weights[blocks - 1]) / sum;
                weights[blocks - 2] = sum; blocks--;
            }
        }
        for (var block = 0; block < blocks; block++) {
            var end = block + 1 < blocks ? starts[block + 1] : rank.Count;
            for (var i = starts[block]; i < end; i++) rank[i].Cross = means[block] + offsets[i];
        }
    }

    /// <summary>Moves the places an edge holds onto as few lines as their free space allows.</summary>
    private void Straighten(Path path) {
        var items = path.Passing;
        for (var start = 0; start < items.Count;) {
            var (low, high) = FreeSpace(items[start]);
            var end = start + 1;
            for (; end < items.Count; end++) {
                var (nextLow, nextHigh) = FreeSpace(items[end]);
                if (Math.Max(low, nextLow) > Math.Min(high, nextHigh)) break;
                low = Math.Max(low, nextLow); high = Math.Min(high, nextHigh);
            }
            double mean = 0;
            for (var i = start; i < end; i++) mean += items[i].Cross;
            mean /= end - start;
            // Ending on the line of a node saves the last bend as well.
            var before = path.Links[start].Low; var after = path.Links[end].High;
            var target = mean;
            if (Fits(after.Cross + (path.Links[end].HighOffset ?? 0)) && Lone(after, after.Previous)) target = after.Cross + (path.Links[end].HighOffset ?? 0);
            else if (Fits(before.Cross + (path.Links[start].LowOffset ?? 0)) && Lone(before, before.Next)) target = before.Cross + (path.Links[start].LowOffset ?? 0);
            target = Math.Min(high, Math.Max(low, target));
            for (var i = start; i < end; i++) items[i].Cross = target;
            start = end;
            bool Fits(double cross) => cross >= low && cross <= high;
        }
    }

    // Several edges on one side spread out, so only a lone one, or one with a set place, meets the middle.
    private static bool Lone(Item item, List<Link> links) => item.Node == null || links.Count == 1;

    private (double Low, double High) FreeSpace(Item item) {
        var rank = _ranks[item.Rank];
        var low = item.Order > 0 ? rank[item.Order - 1].Cross + Separation(rank[item.Order - 1], item) : double.NegativeInfinity;
        var high = item.Order + 1 < rank.Count ? rank[item.Order + 1].Cross - Separation(item, rank[item.Order + 1]) : double.PositiveInfinity;
        // Rounding can leave a tight place a hair short; it then keeps its present position.
        return low > high ? (item.Cross, item.Cross) : (low, high);
    }
}
