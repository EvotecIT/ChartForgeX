using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

/// <summary>
/// Lays out a directed graph in ranks without wrapping them: ranks follow the shortest total edge length, every rank is
/// ordered to reduce crossings, parents line up with their children, and edges run through the free space between ranks.
/// Coordinates are flow-neutral: <c>cross</c> runs along a rank and <c>main</c> runs from one rank to the next.
/// </summary>
/// <remarks>
/// An edge that skips ranks holds a place in every rank it passes, and a labelled edge gets a place as large as its label
/// between two ranks. Straight runs therefore only ever cross a rank through space reserved for that edge.
/// </remarks>
internal sealed partial class AlignedRankGraph {
    // A graph whose edges pass this many ranks in total is left to the wrapped layout, which does not reserve lanes.
    private const int MaximumPassingItems = 60000;
    private const double LoopReach = 20;

    private readonly AlignedRankSpacing _spacing;
    private readonly List<AlignedRankNode> _nodes = new();
    private readonly List<AlignedRankEdge> _edges = new();
    private List<Item>[] _ranks = Array.Empty<List<Item>>();
    private readonly List<Path> _paths = new();
    private readonly List<Link> _links = new();
    private bool[] _labelRank = Array.Empty<bool>();

    internal AlignedRankGraph(AlignedRankSpacing spacing) => _spacing = spacing;

    internal IReadOnlyList<AlignedRankNode> Nodes => _nodes;
    internal IReadOnlyList<AlignedRankEdge> Edges => _edges;

    /// <summary>Gets the extent of the placed nodes, routes and reserved label space.</summary>
    internal ChartRect Bounds { get; private set; }

    internal AlignedRankNode AddNode(double crossSize, double mainSize, double portRoom) {
        var node = new AlignedRankNode(_nodes.Count, crossSize, mainSize, portRoom);
        _nodes.Add(node);
        return node;
    }

    /// <summary>Adds the point where an edge leaves the graph, on the border before its first rank or after its last one.</summary>
    internal AlignedRankNode AddBorder(bool after) {
        var node = AddNode(0, 0, 0);
        node.Border = after ? 1 : -1;
        return node;
    }

    internal AlignedRankEdge AddEdge(AlignedRankNode source, AlignedRankNode target, int minimumSpan) {
        var edge = new AlignedRankEdge(source, target, Math.Max(1, minimumSpan));
        _edges.Add(edge);
        return edge;
    }

    /// <summary>Places every node and edge. Returns false when the edges pass too many ranks to reserve a lane in each.</summary>
    internal bool Layout() {
        if (_nodes.Count == 0) return true;
        foreach (var edge in _edges.Where(edge => edge.IsLoop)) {
            edge.LoopOffset = edge.Source.CrossAfter + LoopReach + edge.LabelCross / 2;
            edge.Source.CrossAfter = edge.LoopOffset + edge.LabelCross / 2;
        }
        foreach (var node in _nodes) { node.CrossBefore += node.BesideBefore; node.CrossAfter += node.BesideAfter; }
        BreakCycles();
        foreach (var edge in _edges) if (!edge.IsLoop) _paths.Add(new Path(edge));
        // An edge passes at least the ranks it asks for, so an excessive request is turned down before any rank is numbered.
        if (_paths.Sum(path => path.Edge.MinimumSpan - 1L) > MaximumPassingItems) return false;
        AssignRanks();
        PlaceBorders();
        if (!BuildItems()) return false;
        OrderRanks();
        PlaceCross();
        PlacePorts();
        PlaceMain();
        ComposeRoutes();
        return true;
    }

    private bool BuildItems() {
        var rankCount = _nodes.Max(node => node.Rank) + 1;
        // Labels sit in a rank of their own between two node ranks, so a label never covers a card or another edge.
        var labelGaps = new bool[rankCount];
        foreach (var path in _paths) {
            if (path.Edge.LabelCross <= 0) continue;
            path.LabelGap = path.Edge.Low.Rank + (path.Edge.High.Rank - path.Edge.Low.Rank - 1) / 2;
            labelGaps[path.LabelGap] = true;
        }
        var expanded = new int[rankCount];
        for (int rank = 0, next = 0; rank < rankCount; rank++) {
            expanded[rank] = next;
            next += labelGaps[rank] ? 2 : 1;
        }
        var total = expanded[rankCount - 1] + 1;
        _labelRank = new bool[total];
        for (var rank = 0; rank < rankCount; rank++) if (labelGaps[rank]) _labelRank[expanded[rank] + 1] = true;

        long passing = 0;
        foreach (var path in _paths) passing += expanded[path.Edge.High.Rank] - expanded[path.Edge.Low.Rank] - 1;
        if (passing > MaximumPassingItems) return false;

        _ranks = new List<Item>[total];
        for (var rank = 0; rank < total; rank++) _ranks[rank] = new List<Item>();
        var items = new Item[_nodes.Count];
        foreach (var node in _nodes) {
            node.Layer = node.Rank;
            node.Rank = expanded[node.Rank];
            items[node.Index] = new Item(node, null, node.Rank, node.CrossBefore, node.CrossAfter);
        }
        foreach (var path in _paths) {
            var edge = path.Edge;
            var labelRank = edge.LabelCross > 0 ? expanded[path.LabelGap] + 1 : -1;
            var previous = items[edge.Low.Index];
            for (var rank = edge.Low.Rank + 1; rank < edge.High.Rank; rank++) {
                var half = rank == labelRank ? edge.LabelCross / 2 : 0;
                var item = new Item(null, path, rank, half, half);
                if (rank == labelRank) path.LabelItem = item;
                path.Passing.Add(item);
                Connect(path, previous, item);
                previous = item;
            }
            Connect(path, previous, items[edge.High.Index]);
        }
        SeedOrder(items);
        return true;

        void Connect(Path path, Item low, Item high) {
            var link = new Link(path, low, high);
            low.Next.Add(link); high.Previous.Add(link);
            path.Links.Add(link); _links.Add(link);
        }
    }

    private void ComposeRoutes() {
        var left = double.MaxValue; var top = double.MaxValue; var right = double.MinValue; var bottom = double.MinValue;
        void Include(double cross, double main) {
            left = Math.Min(left, cross); right = Math.Max(right, cross);
            top = Math.Min(top, main); bottom = Math.Max(bottom, main);
        }
        foreach (var node in _nodes) {
            Include(node.Cross - node.CrossBefore, node.Main - node.MainExtent / 2);
            Include(node.Cross + node.CrossAfter, node.Main + node.MainExtent / 2);
        }
        foreach (var edge in _edges) {
            if (!edge.IsLoop) continue;
            var node = edge.Source;
            var side = node.Cross + node.CrossSize / 2;
            var reach = node.Cross + edge.LoopOffset;
            var rise = node.MainSize * .22;
            edge.Points.Add(new ChartPoint(side, node.Main - rise));
            edge.Points.Add(new ChartPoint(reach, node.Main - rise));
            edge.Points.Add(new ChartPoint(reach, node.Main + rise));
            edge.Points.Add(new ChartPoint(side, node.Main + rise));
            if (edge.LabelCross > 0) edge.LabelCenter = new ChartPoint(reach, node.Main);
        }
        foreach (var path in _paths) {
            var edge = path.Edge; var points = edge.Points; var links = path.Links;
            AddPoint(points, links[0].LowPort, edge.Low.Main + edge.Low.MainSize / 2);
            foreach (var link in links) {
                if (link.IsStraight) continue;
                AddPoint(points, link.LowPort, link.Track);
                AddPoint(points, link.HighPort, link.Track);
            }
            AddPoint(points, links[links.Count - 1].HighPort, edge.High.Main - edge.High.MainSize / 2);
            if (edge.IsReversed) points.Reverse();
            if (path.LabelItem != null) edge.LabelCenter = new ChartPoint(path.LabelItem.Cross, _rankMain[path.LabelItem.Rank]);
        }
        foreach (var edge in _edges) {
            foreach (var point in edge.Points) Include(point.X, point.Y);
            if (edge.LabelCenter is not { } center) continue;
            Include(center.X - edge.LabelCross / 2, center.Y - edge.LabelMain / 2);
            Include(center.X + edge.LabelCross / 2, center.Y + edge.LabelMain / 2);
        }
        Bounds = new ChartRect(left, top, right - left, bottom - top);
    }

    // Keeps only the corners of a route, so the stretches of a straight run read as one segment.
    internal static void AddPoint(List<ChartPoint> points, double cross, double main) {
        var point = new ChartPoint(cross, main);
        if (points.Count > 0 && Same(points[points.Count - 1].X, cross) && Same(points[points.Count - 1].Y, main)) return;
        if (points.Count > 1) {
            var last = points[points.Count - 1]; var before = points[points.Count - 2];
            if (Same(before.X, last.X) && Same(last.X, cross) || Same(before.Y, last.Y) && Same(last.Y, main)) {
                points[points.Count - 1] = point;
                return;
            }
        }
        points.Add(point);
    }

    private static bool Same(double first, double second) => Math.Abs(first - second) < .01;

    /// <summary>A node, or the place an edge holds in a rank it passes.</summary>
    private sealed class Item {
        internal Item(AlignedRankNode? node, Path? path, int rank, double before, double after) {
            Node = node; Path = path; Rank = rank; Before = before; After = after;
        }

        internal AlignedRankNode? Node { get; }
        internal Path? Path { get; }
        /// <summary>Gets whether only an edge stands here, not a card.</summary>
        internal bool IsPassing => Node == null || Node.Border != 0;
        internal int Rank { get; }
        internal double Before { get; }
        internal double After { get; }
        internal int Order { get; set; }
        internal double SortKey { get; set; }
        internal double Cross { get; set; }
        internal List<Link> Previous { get; } = new();
        internal List<Link> Next { get; } = new();
    }

    /// <summary>The places and stretches of one edge, from its lower rank to its higher one.</summary>
    private sealed class Path {
        internal Path(AlignedRankEdge edge) => Edge = edge;

        internal AlignedRankEdge Edge { get; }
        internal int LabelGap { get; set; }
        internal Item? LabelItem { get; set; }
        internal List<Item> Passing { get; } = new();
        internal List<Link> Links { get; } = new();
    }

    /// <summary>The part of an edge between two neighbouring ranks.</summary>
    private sealed class Link {
        internal Link(Path path, Item low, Item high) { Path = path; Low = low; High = high; }

        internal Path Path { get; }
        internal Item Low { get; }
        internal Item High { get; }
        internal double LowPort { get; set; }
        internal double HighPort { get; set; }
        internal double Track { get; set; }
        /// <summary>Gets the authored distance between the middle of the low node and this edge, when it has one.</summary>
        internal double? LowOffset => Low.Node == null ? null : Path.Edge.LowPort;
        internal double? HighOffset => High.Node == null ? null : Path.Edge.HighPort;
        internal bool IsStraight => Same(LowPort, HighPort);
    }
}

/// <summary>Distances kept by <see cref="AlignedRankGraph"/>.</summary>
internal readonly struct AlignedRankSpacing {
    internal AlignedRankSpacing(double node, double rank) { Node = node; Rank = rank; }

    /// <summary>Gets the free space between two nodes of one rank.</summary>
    internal double Node { get; }
    /// <summary>Gets the least free space between two ranks.</summary>
    internal double Rank { get; }
}

/// <summary>A measured node; <see cref="Cross"/> and <see cref="Main"/> hold its centre after layout.</summary>
internal sealed class AlignedRankNode {
    internal AlignedRankNode(int index, double crossSize, double mainSize, double portRoom) {
        Index = index; CrossSize = crossSize; MainSize = mainSize; PortRoom = portRoom;
        CrossBefore = CrossAfter = crossSize / 2; MainExtent = mainSize;
    }

    internal int Index { get; }
    internal double CrossSize { get; }
    internal double MainSize { get; }
    /// <summary>Gets how far from its centre an edge may meet this node.</summary>
    internal double PortRoom { get; }
    /// <summary>Gets or sets the room its rank gives the node along the flow, which a taller companion beside it can widen.</summary>
    internal double MainExtent { get; set; }
    /// <summary>Gets or sets the room kept at the node's side, before it along the rank, for what belongs to it.</summary>
    internal double BesideBefore { get; set; }
    /// <summary>Gets or sets the room kept at the node's other side.</summary>
    internal double BesideAfter { get; set; }
    internal double CrossBefore { get; set; }
    internal double CrossAfter { get; set; }
    /// <summary>Gets or sets -1 for a point on the border before the first rank, 1 for one after the last, and 0 for a node.</summary>
    internal int Border { get; set; }
    internal int Rank { get; set; }
    /// <summary>Gets the rank before ranks were added for labels: the one the source describes.</summary>
    internal int Layer { get; set; }
    internal double Cross { get; set; }
    internal double Main { get; set; }
}

/// <summary>A measured edge; <see cref="Points"/> holds its corners from source to target after layout.</summary>
internal sealed class AlignedRankEdge {
    internal AlignedRankEdge(AlignedRankNode source, AlignedRankNode target, int minimumSpan) {
        Source = source; Target = target; MinimumSpan = minimumSpan;
    }

    internal AlignedRankNode Source { get; }
    internal AlignedRankNode Target { get; }
    internal int MinimumSpan { get; }
    internal double LabelCross { get; set; }
    internal double LabelMain { get; set; }
    /// <summary>Gets or sets extra room for a caption beside the source end of the edge.</summary>
    internal double SourceClearance { get; set; }
    /// <summary>Gets or sets extra room for a caption beside the target end of the edge.</summary>
    internal double TargetClearance { get; set; }
    /// <summary>Gets or sets where the edge meets its source, from the node's middle; null leaves it to the layout.</summary>
    internal double? SourcePort { get; set; }
    /// <summary>Gets or sets where the edge meets its target, from the node's middle; null leaves it to the layout.</summary>
    internal double? TargetPort { get; set; }
    internal double? LowPort => IsReversed ? TargetPort : SourcePort;
    internal double? HighPort => IsReversed ? SourcePort : TargetPort;
    internal double LoopOffset { get; set; }
    internal bool IsLoop => ReferenceEquals(Source, Target);
    /// <summary>Gets or sets whether the edge closes a cycle and so runs against the flow.</summary>
    internal bool IsReversed { get; set; }
    internal AlignedRankNode Low => IsReversed ? Target : Source;
    internal AlignedRankNode High => IsReversed ? Source : Target;
    /// <summary>Gets or sets the room along the rank for the caption at the source end, which the next edge there keeps clear of.</summary>
    internal double SourceCaption { get; set; }
    /// <summary>Gets or sets the room along the rank for the caption at the target end.</summary>
    internal double TargetCaption { get; set; }
    internal double LowCaption => IsReversed ? TargetCaption : SourceCaption;
    internal double HighCaption => IsReversed ? SourceCaption : TargetCaption;
    internal double LowClearance => IsReversed ? TargetClearance : SourceClearance;
    internal double HighClearance => IsReversed ? SourceClearance : TargetClearance;
    internal List<ChartPoint> Points { get; } = new();
    internal ChartPoint? LabelCenter { get; set; }
}
