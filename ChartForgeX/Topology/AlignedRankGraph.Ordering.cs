using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Topology;

internal sealed partial class AlignedRankGraph {
    private const int MaximumOrderingSweeps = 24;
    private const int IdleOrderingSweeps = 4;
    private const int MaximumExchangePasses = 8;

    /// <summary>Starts from the order in which the nodes are reached, so a tree starts without crossings in its declared order.</summary>
    private void SeedOrder(Item[] items) {
        var reached = new HashSet<Item>();
        var stack = new Stack<Item>();
        foreach (var root in items.OrderBy(item => item.Rank).ThenBy(item => item.Node!.Index)) {
            if (reached.Contains(root)) continue;
            stack.Push(root);
            while (stack.Count > 0) {
                var item = stack.Pop();
                if (!reached.Add(item)) continue;
                item.Order = _ranks[item.Rank].Count; _ranks[item.Rank].Add(item);
                for (var i = item.Next.Count - 1; i >= 0; i--) stack.Push(item.Next[i].High);
            }
        }
    }

    /// <summary>Reorders every rank by the average place of its neighbours, keeps the best sweep, then swaps neighbours that still cross.</summary>
    private void OrderRanks() {
        var best = CountCrossings();
        if (best == 0) return;
        var order = Snapshot();
        for (int sweep = 0, idle = 0; sweep < MaximumOrderingSweeps && idle < IdleOrderingSweeps && best > 0; sweep++, idle++) {
            if (sweep % 2 == 0) for (var rank = 1; rank < _ranks.Length; rank++) SortRank(_ranks[rank], fromPrevious: true);
            else for (var rank = _ranks.Length - 2; rank >= 0; rank--) SortRank(_ranks[rank], fromPrevious: false);
            ExchangeNeighbours();
            var crossings = CountCrossings();
            if (crossings >= best) continue;
            best = crossings; order = Snapshot(); idle = -1;
        }
        foreach (var rank in order) Renumber(rank);
        _ranks = order;
    }

    private List<Item>[] Snapshot() => _ranks.Select(rank => new List<Item>(rank)).ToArray();

    private static void Renumber(List<Item> rank) { for (var i = 0; i < rank.Count; i++) rank[i].Order = i; }

    // An item without neighbours on that side keeps its place; the others are sorted into the remaining places.
    private static void SortRank(List<Item> rank, bool fromPrevious) {
        var places = new List<int>(); var moving = new List<Item>();
        for (var i = 0; i < rank.Count; i++) {
            var links = fromPrevious ? rank[i].Previous : rank[i].Next;
            if (links.Count == 0) continue;
            double total = 0;
            foreach (var link in links) total += (fromPrevious ? link.Low : link.High).Order;
            rank[i].SortKey = total / links.Count;
            places.Add(i); moving.Add(rank[i]);
        }
        // Ties keep the present order, which is the declared one until a sweep improves on it.
        moving.Sort((a, b) => a.SortKey != b.SortKey ? a.SortKey.CompareTo(b.SortKey) : a.Order.CompareTo(b.Order));
        for (var i = 0; i < places.Count; i++) rank[places[i]] = moving[i];
        Renumber(rank);
    }

    private void ExchangeNeighbours() {
        var improved = true;
        for (var pass = 0; improved && pass < MaximumExchangePasses; pass++) {
            improved = false;
            foreach (var rank in _ranks) {
                for (var i = 0; i + 1 < rank.Count; i++) {
                    var left = rank[i]; var right = rank[i + 1];
                    var kept = Crossings(left.Previous, right.Previous, low: true) + Crossings(left.Next, right.Next, low: false);
                    if (kept == 0) continue;
                    var swapped = Crossings(right.Previous, left.Previous, low: true) + Crossings(right.Next, left.Next, low: false);
                    if (swapped >= kept) continue;
                    rank[i] = right; rank[i + 1] = left; right.Order = i; left.Order = i + 1;
                    improved = true;
                }
            }
        }
    }

    private static int Crossings(List<Link> left, List<Link> right, bool low) {
        var count = 0;
        foreach (var a in left) foreach (var b in right) if ((low ? a.Low : a.High).Order > (low ? b.Low : b.High).Order) count++;
        return count;
    }

    private long CountCrossings() {
        long total = 0;
        var ends = new List<int>();
        for (var rank = 0; rank + 1 < _ranks.Length; rank++) {
            ends.Clear();
            foreach (var item in _ranks[rank]) {
                var start = ends.Count;
                foreach (var link in item.Next) ends.Add(link.High.Order);
                ends.Sort(start, ends.Count - start, null);
            }
            // Every pair of links whose far ends are out of order crosses once.
            var seen = new int[_ranks[rank + 1].Count + 1];
            for (var i = 0; i < ends.Count; i++) {
                var after = i;
                for (var place = ends[i] + 1; place > 0; place -= place & -place) after -= seen[place];
                total += after;
                for (var place = ends[i] + 1; place < seen.Length; place += place & -place) seen[place]++;
            }
        }
        return total;
    }
}
