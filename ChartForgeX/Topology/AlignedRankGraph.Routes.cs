using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Topology;

internal sealed partial class AlignedRankGraph {
    private const double PortSpacing = 16;
    private const double MinimumPortSpacing = 6;
    // A bend shorter than this reads as a kink, so the ends of the edge move onto one line instead.
    private const double KinkLength = 16;
    private const double TrackSpacing = 10;
    private const double TrackClearance = 8;
    // Room between a card and the first crossing run: enough for an arrowhead or an open marker.
    private const double NodeStub = 20;
    private const double LabelStub = 8;

    private double[] _rankMain = Array.Empty<double>();

    /// <summary>Spreads the edges of each node along its side in the order of their other ends.</summary>
    private void PlacePorts() {
        foreach (var rank in _ranks) foreach (var item in rank) {
            if (item.Node == null) {
                item.Previous[0].HighPort = item.Cross; item.Next[0].LowPort = item.Cross;
                continue;
            }
            Spread(item, item.Next, low: true);
            Spread(item, item.Previous, low: false);
        }
        foreach (var link in _links) RemoveKink(link);
    }

    private static void Spread(Item item, List<Link> links, bool low) {
        links.Sort((a, b) => {
            var first = low ? a.High : a.Low; var second = low ? b.High : b.Low;
            return first.Order != second.Order ? first.Order.CompareTo(second.Order) : 0;
        });
        var spacing = links.Count < 2 ? 0 : Math.Min(Math.Max(PortSpacing, PortSpacing / 2 + links.Max(link => low ? link.Path.Edge.LowCaption : link.Path.Edge.HighCaption)), item.Node!.PortRoom * 2 / (links.Count - 1));
        for (var i = 0; i < links.Count; i++) {
            var port = item.Cross + ((low ? links[i].LowOffset : links[i].HighOffset) ?? (i - (links.Count - 1) / 2d) * spacing);
            if (low) links[i].LowPort = port; else links[i].HighPort = port;
        }
    }

    private void RemoveKink(Link link) {
        if (link.IsStraight || Math.Abs(link.LowPort - link.HighPort) >= KinkLength) return;
        if (MoveBorder(link.High, link.LowPort) || MoveBorder(link.Low, link.HighPort)) link.LowPort = link.HighPort = MovedBorder(link);
        else if (CanMove(link.Low, link.Low.Next, link, link.HighPort, low: true)) link.LowPort = link.HighPort;
        else if (CanMove(link.High, link.High.Previous, link, link.LowPort, low: false)) link.HighPort = link.LowPort;
    }

    // A point on the border may slide anywhere its neighbours leave free.
    private bool MoveBorder(Item item, double port) {
        if (item.Node == null || item.Node.Border == 0) return false;
        var (low, high) = FreeSpace(item);
        if (port < low || port > high) return false;
        item.Cross = item.Node.Cross = port;
        return true;
    }

    private static double MovedBorder(Link link) => link.High.Node?.Border > 0 ? link.High.Cross : link.Low.Cross;

    private static bool CanMove(Item item, List<Link> links, Link link, double port, bool low) {
        if ((low ? link.LowOffset : link.HighOffset) != null) return false;
        if (item.Node == null || Math.Abs(port - item.Cross) > item.Node.PortRoom) return false;
        var index = links.IndexOf(link);
        double At(int i) => low ? links[i].LowPort : links[i].HighPort;
        return (index == 0 || port - At(index - 1) >= MinimumPortSpacing) && (index == links.Count - 1 || At(index + 1) - port >= MinimumPortSpacing);
    }

    /// <summary>Stacks the ranks along the flow with room between them for every run that crosses the gap.</summary>
    private void PlaceMain() {
        _rankMain = new double[_ranks.Length];
        var sizes = new double[_ranks.Length];
        foreach (var node in _nodes) sizes[node.Rank] = Math.Max(sizes[node.Rank], node.MainExtent);
        foreach (var path in _paths) if (path.LabelItem != null) sizes[path.LabelItem.Rank] = Math.Max(sizes[path.LabelItem.Rank], path.Edge.LabelMain);
        var links = new List<Link>[_ranks.Length];
        for (var rank = 0; rank < links.Length; rank++) links[rank] = new List<Link>();
        foreach (var link in _links) links[link.Low.Rank].Add(link);

        var start = 0d;
        for (var rank = 0; rank < _ranks.Length; rank++) {
            _rankMain[rank] = start + sizes[rank] / 2;
            var end = start + sizes[rank];
            if (rank + 1 == _ranks.Length) break;
            var tracks = AssignTracks(links[rank], out var trackCount);
            var lowStub = _labelRank[rank] ? LabelStub : NodeStub;
            var highStub = _labelRank[rank + 1] ? LabelStub : NodeStub;
            foreach (var link in links[rank]) {
                if (link.Low.Node != null) lowStub = Math.Max(lowStub, NodeStub + link.Path.Edge.LowClearance);
                if (link.High.Node != null) highStub = Math.Max(highStub, NodeStub + link.Path.Edge.HighClearance);
            }
            var needed = lowStub + highStub + Math.Max(0, trackCount - 1) * TrackSpacing;
            if (links[rank].Any(link => link.Low.Node?.Border < 0 || link.High.Node?.Border > 0)) {
                // The region's own padding already keeps its border clear of the cards; only bends and captions need more.
                needed = trackCount == 0 && lowStub <= NodeStub && highStub <= NodeStub ? 0 : needed;
                foreach (var item in tracks) foreach (var link in item.Links) link.Track = end + lowStub + item.Track * TrackSpacing;
                start = end + needed;
                continue;
            }
            // A label rank splits one gap in two, so each half keeps half of the requested distance.
            var gap = Math.Max(needed, _labelRank[rank] || _labelRank[rank + 1] ? _spacing.Rank / 2 : _spacing.Rank);
            var first = end + lowStub + (gap - needed) / 2;
            foreach (var item in tracks) foreach (var link in item.Links) link.Track = first + item.Track * TrackSpacing;
            start = end + gap;
        }
        foreach (var node in _nodes) node.Main = _rankMain[node.Rank];
    }

    /// <summary>Gives the runs of one gap their tracks. Edges without captions that fan out from one end share a run; others stay
    /// apart, in the order that crosses least and never draws one edge along another's stub.</summary>
    private static List<Bundle> AssignTracks(List<Link> links, out int trackCount) {
        var bundles = new Dictionary<(object Hub, bool IsReversed), Bundle>();
        var ordered = new List<Bundle>();
        foreach (var link in links) {
            // Edges that meet a border at places of their own have nothing to share there, and a caption names one line alone.
            object hub = link.Path.Edge.LabelCross > 0 ? link : link.LowOffset == null && (link.Low.Next.Count > 1 || link.High.Previous.Count <= 1) ? link.Low
                : link.HighOffset == null && link.High.Previous.Count > 1 ? link.High : link;
            // An edge that runs back never shares a run with one that runs forward, or a pair of opposite edges would read as one.
            var key = (hub, link.Path.Edge.IsReversed);
            if (!bundles.TryGetValue(key, out var bundle)) { bundles[key] = bundle = new Bundle(); ordered.Add(bundle); }
            bundle.Add(link);
        }
        ordered.RemoveAll(bundle => bundle.Links.All(link => link.IsStraight));
        ordered.Sort((a, b) => a.From != b.From ? a.From.CompareTo(b.From) : a.To.CompareTo(b.To));
        var pull = new int[ordered.Count];
        for (var i = 0; i < ordered.Count; i++) {
            for (var j = i + 1; j < ordered.Count; j++) {
                var first = ordered[i]; var second = ordered[j];
                if (!first.Overlaps(second)) { if (second.From > first.To + TrackClearance) break; continue; }
                var above = first.CrossingsAbove(second); var below = second.CrossingsAbove(first);
                first.Neighbours.Add(j); second.Neighbours.Add(i);
                if (above == below) continue;
                var (upper, lower) = above < below ? (i, j) : (j, i);
                var weight = Math.Abs(above - below);
                ordered[upper].Before.Add((lower, weight)); pull[lower] += weight; pull[upper] -= weight;
                ordered[lower].Waiting++;
            }
        }
        trackCount = 0;
        for (var placed = 0; placed < ordered.Count; placed++) {
            // Take a run nothing has to precede; when runs wait for each other, take the one that gives up least.
            var next = -1;
            for (var i = 0; i < ordered.Count; i++) {
                if (ordered[i].Track >= 0) continue;
                if (next < 0 || ordered[i].Waiting == 0 && ordered[next].Waiting > 0
                    || (ordered[i].Waiting == 0) == (ordered[next].Waiting == 0) && ordered[next].Waiting > 0 && pull[i] < pull[next]) next = i;
                if (ordered[next].Waiting == 0) break;
            }
            var bundle = ordered[next];
            var track = bundle.Earliest;
            while (bundle.Neighbours.Any(other => ordered[other].Track == track)) track++;
            bundle.Track = track; trackCount = Math.Max(trackCount, track + 1);
            foreach (var (lower, weight) in bundle.Before) {
                ordered[lower].Waiting--; pull[lower] -= weight;
                ordered[lower].Earliest = Math.Max(ordered[lower].Earliest, track + 1);
            }
        }
        return ordered;
    }

    /// <summary>The links of one gap that share a run.</summary>
    private sealed class Bundle {
        // Two stubs on one line would draw one edge over the other, which is worse than any number of crossings.
        private const int SharedStub = 1000;

        internal List<Link> Links { get; } = new();
        internal double From { get; private set; } = double.PositiveInfinity;
        internal double To { get; private set; } = double.NegativeInfinity;
        internal List<int> Neighbours { get; } = new();
        internal List<(int Lower, int Weight)> Before { get; } = new();
        internal int Waiting { get; set; }
        internal int Earliest { get; set; }
        internal int Track { get; set; } = -1;

        internal void Add(Link link) {
            Links.Add(link);
            From = Math.Min(From, Math.Min(link.LowPort, link.HighPort)); To = Math.Max(To, Math.Max(link.LowPort, link.HighPort));
        }

        internal bool Overlaps(Bundle other) => From < other.To + TrackClearance && other.From < To + TrackClearance;

        /// <summary>Counts the crossings when this run lies nearer the low rank than the other one.</summary>
        internal int CrossingsAbove(Bundle other) {
            var count = 0;
            foreach (var link in Links) if (link.HighPort > other.From && link.HighPort < other.To) count++;
            foreach (var link in other.Links) if (link.LowPort > From && link.LowPort < To) count++;
            foreach (var link in Links) foreach (var foreign in other.Links) if (Math.Abs(link.HighPort - foreign.LowPort) < 3) count += SharedStub;
            return count;
        }
    }
}
