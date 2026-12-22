using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyLayoutEngine {
    // Space kept between a routed edge and the cards it passes.
    private const double WrappedRouteClearance = 12;
    // Distance between edges that share a channel or a gap outside the cards.
    private const double WrappedRouteSpacing = 12;

    /// <summary>
    /// Routes edges between neighbouring ranks around the other lines of a rank that wrapped into several rows (top to
    /// bottom) or columns (left to right). A straight or curved line to a card in a later row would otherwise run behind the
    /// cards of the earlier rows and read as a flow between them. Such an edge leaves its card into the gap after its own
    /// line, follows a channel between the cards of the later lines to the gap between ranks, and enters its target the
    /// same way.
    /// </summary>
    private static void ApplyWrappedRankRoutes(TopologyChart chart, IReadOnlyList<LayerPlacement> layers, ISet<int> gridRanks, ISet<string> automatic, bool horizontal) {
        // Staggered sibling rows replace the wrapped rows afterwards and route their own links.
        if (chart.SiblingGrouping is { StaggerCount: > 0 }) return;
        var ranks = new Dictionary<string, WrappedRankSlot>(StringComparer.Ordinal);
        var lines = new List<List<TopologyNode>[]>();
        for (var rank = 0; rank < layers.Count; rank++) {
            var layer = layers[rank];
            var perLine = horizontal ? layer.Rows : layer.Columns;
            var count = gridRanks.Contains(rank) ? (int)Math.Ceiling(layer.Nodes.Count / (double)perLine) : 1;
            var rankLines = Enumerable.Range(0, Math.Max(1, count)).Select(_ => new List<TopologyNode>()).ToArray();
            for (var i = 0; i < layer.Nodes.Count; i++) {
                var line = count > 1 ? i / perLine : 0;
                rankLines[line].Add(layer.Nodes[i]);
                ranks[layer.Nodes[i].Id] = new WrappedRankSlot(rank, line);
            }
            lines.Add(rankLines);
        }

        if (lines.All(rankLines => rankLines.Length < 2)) return;
        var nodesById = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var fixedRanks = new HashSet<int>(Enumerable.Range(0, layers.Count).Where(rank => layers[rank].Nodes.Any(node => !automatic.Contains(node.Id))));
        var routes = new List<WrappedRoute>();
        var direct = new List<WrappedRoute>();
        foreach (var edge in chart.Edges) {
            if (edge.Waypoints.Count > 0 || edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal || IsHierarchyParentChildEdge(edge)) continue;
            if (edge.SourcePort != TopologyEdgePort.Auto || edge.TargetPort != TopologyEdgePort.Auto
                || !string.IsNullOrWhiteSpace(edge.SourcePortId) || !string.IsNullOrWhiteSpace(edge.TargetPortId)) continue;
            if (!automatic.Contains(edge.SourceNodeId) || !automatic.Contains(edge.TargetNodeId)) continue;
            if (!ranks.TryGetValue(edge.SourceNodeId, out var source) || !ranks.TryGetValue(edge.TargetNodeId, out var target)) continue;
            if (Math.Abs(source.Rank - target.Rank) != 1) continue;
            // Only grid ranks are known row by row; hierarchy buckets and lanes stack their cards in their own way.
            if (!gridRanks.Contains(source.Rank) || !gridRanks.Contains(target.Rank)) continue;
            // A rank whose other cards keep authored positions isn't a grid of rows, so its gaps can't be inferred.
            if (fixedRanks.Contains(source.Rank) || fixedRanks.Contains(target.Rank)) continue;
            var reversed = source.Rank > target.Rank;
            var low = reversed ? target : source;
            var high = reversed ? source : target;
            var route = new WrappedRoute(edge, reversed, nodesById[reversed ? edge.TargetNodeId : edge.SourceNodeId], nodesById[reversed ? edge.SourceNodeId : edge.TargetNodeId], low, high);
            if (low.Line == lines[low.Rank].Length - 1 && high.Line == 0) direct.Add(route);
            else routes.Add(route);
        }

        if (routes.Count == 0) return;
        // Cards are kept clear with everything they draw: captions and styled subtitles count, as they do for the router.
        var footprints = chart.Nodes.GroupBy(node => node.Id, StringComparer.Ordinal).ToDictionary(group => group.Key,
            group => TopologyNodeFootprint.RouteBounds(chart, group.First()), StringComparer.Ordinal);
        double Start(TopologyNode node) => horizontal ? footprints[node.Id].Left : footprints[node.Id].Top;
        double End(TopologyNode node) => horizontal ? footprints[node.Id].Right : footprints[node.Id].Bottom;
        double Cross(TopologyNode node) => horizontal ? node.Y + node.Height / 2 : node.X + node.Width / 2;
        double LineStart(int rank, int line) => lines[rank][line].Min(Start);
        double LineEnd(int rank, int line) => line == lines[rank].Length - 1 ? lines[rank].Max(nodes => nodes.Max(End)) : lines[rank][line].Max(End);

        // An actor's caption hangs below the figure. The end of a route that would leave or enter through the caption (the
        // low end top to bottom, the high end bottom to top) uses the side facing its route instead and runs past the
        // caption into the gap.
        var captionBelowLow = chart.LayoutDirection != TopologyLayoutDirection.BottomToTop;
        bool UnderCaption(TopologyNode node, bool low) => !horizontal && low == captionBelowLow && TopologyNodeShapeGeometry.IsActor(node)
            && footprints[node.Id].Bottom > node.Y + node.Height + 0.5;
        double Span(WrappedRoute route) => Start(route.High) - End(route.Low);
        (double From, double To)[] Free(IEnumerable<TopologyNode> blockers) =>
            FreeStretches(blockers.Select(node => footprints[node.Id]).Select(box => horizontal ? (box.Top, box.Bottom) : (box.Left, box.Right)));

        // Channels and gaps are shared by every edge that uses them, so their tracks are spread before any route is built.
        // A gap is the space after one line of a rank; the gap after a rank's last line is the bus to the next rank.
        var channels = new Dictionary<(double From, double To), List<(WrappedRoute Route, bool Low)>>();
        var gaps = new Dictionary<(int Rank, int Line), List<(WrappedRoute Route, bool Low)>>();
        void Join<TKey, T>(Dictionary<TKey, List<T>> map, TKey key, T item) where TKey : notnull {
            if (!map.TryGetValue(key, out var list)) map[key] = list = new List<T>();
            list.Add(item);
        }

        // The cheapest stretch wins; between equally cheap ones the less used wins, so a single column of cards gets
        // channels on both of its sides.
        (double From, double To) Pick(IEnumerable<((double From, double To) Stretch, double Cost)> options) {
            var list = options.ToList();
            var best = list.Min(option => option.Cost);
            return list.Where(option => option.Cost <= best + 0.5)
                .OrderBy(option => channels.TryGetValue(option.Stretch, out var users) ? users.Count : 0).First().Stretch;
        }

        foreach (var route in routes) {
            var lowFree = route.LowBlocked(lines) ? Free(lines[route.LowSlot.Rank].Skip(route.LowSlot.Line + 1).SelectMany(line => line)) : null;
            var highFree = route.HighSlot.Line > 0 ? Free(lines[route.HighSlot.Rank].Take(route.HighSlot.Line).SelectMany(line => line)) : null;
            if (lowFree != null) Join(gaps, (route.LowSlot.Rank, route.LowSlot.Line), (route, true));
            if (highFree != null) Join(gaps, (route.HighSlot.Rank, route.HighSlot.Line - 1), (route, false));
            if (lowFree != null && highFree != null) {
                // Where one stretch is free past both ranks, a single corridor carries the edge without a turn at the bus.
                var shared = (from low in lowFree from high in highFree
                              let stretch = (From: Math.Max(low.From, high.From), To: Math.Min(low.To, high.To))
                              where stretch.To - stretch.From > 1
                              select (stretch, Distance(stretch, Cross(route.Low)) + Distance(stretch, Cross(route.High)))).ToList();
                if (shared.Count > 0) {
                    var stretch = Pick(shared);
                    Join(channels, stretch, (route, true));
                    Join(channels, stretch, (route, false));
                    route.Shared = true;
                    continue;
                }
            }

            if (lowFree != null) Join(channels, Pick(lowFree.Select(stretch => (stretch, Distance(stretch, Cross(route.Low))))), (route, true));
            if (highFree != null) Join(channels, Pick(highFree.Select(stretch => (stretch, Distance(stretch, Cross(route.High))))), (route, false));
            Join(gaps, (route.LowSlot.Rank, lines[route.LowSlot.Rank].Length - 1), (route, true));
        }

        // Direct edges from the last line of a rank to the first line of the next cross the same bus. An orthogonal one
        // would turn in the middle of it, on a routed track, so it takes a bus track of its own. The others keep their
        // line, but leave and enter on the sides the routed edges use, so their ends are spread with them.
        var buses = new HashSet<int>(routes.Select(route => route.LowSlot.Rank));
        var sides = new HashSet<(string Id, bool Low)>(routes.SelectMany(route => new[] { (route.Low.Id, true), (route.High.Id, false) }));
        var spreadOnly = new List<WrappedRoute>();
        foreach (var route in direct) {
            if (route.Edge.Routing == TopologyEdgeRouting.Orthogonal && buses.Contains(route.LowSlot.Rank)) {
                routes.Add(route);
                Join(gaps, (route.LowSlot.Rank, lines[route.LowSlot.Rank].Length - 1), (route, true));
            } else if ((sides.Contains((route.Low.Id, true)) || sides.Contains((route.High.Id, false)))
                && !UnderCaption(route.Low, true) && !UnderCaption(route.High, false)) {
                // An actor's own endpoint routing keeps a direct edge off its caption, so its ports stay automatic.
                spreadOnly.Add(route);
            }
        }

        // Distinct stretches can overlap, for example the gutter between narrow cards around the gutter between wide ones,
        // so every track is checked against all tracks already laid in an overlapping stretch, its own included. Tracks only
        // need to be apart where their edges run alongside each other, so a channel in another stretch of ranks reuses them.
        var taken = new List<WrappedTrack>();
        double BusEnd(WrappedRoute route) => lines[route.HighSlot.Rank].Min(next => next.Min(Start));
        (double From, double To) Along(WrappedRoute route, bool isLow) => route.Shared
            ? (LineEnd(route.LowSlot.Rank, route.LowSlot.Line), LineStart(route.HighSlot.Rank, route.HighSlot.Line))
            : isLow ? (LineEnd(route.LowSlot.Rank, route.LowSlot.Line), BusEnd(route))
            : (LineEnd(route.LowSlot.Rank, lines[route.LowSlot.Rank].Length - 1), LineStart(route.HighSlot.Rank, route.HighSlot.Line));
        foreach (var pair in channels.OrderBy(pair => pair.Key.To - pair.Key.From)) {
            var free = pair.Key;
            // A shared corridor is listed for both of its ends; it takes one track.
            var users = pair.Value.Where(item => item.Low || !item.Route.Shared).ToList();
            // Beyond the outermost cards the longest edges run furthest out, so shorter ones turn in without crossing them.
            var ordered = double.IsInfinity(free.From) || double.IsInfinity(free.To)
                ? users.OrderBy(item => Span(item.Route)).ThenBy(item => item.Route.Edge.Id, StringComparer.Ordinal).ToList()
                : users.OrderBy(item => Cross(item.Low ? item.Route.High : item.Route.Low)).ThenBy(item => Cross(item.Low ? item.Route.Low : item.Route.High)).ToList();
            for (var i = 0; i < ordered.Count; i++) {
                var (route, isLow) = ordered[i];
                // Beyond the outermost cards a track starts next to them and moves out only past tracks it runs alongside.
                var value = double.IsNegativeInfinity(free.From) ? free.To
                    : double.IsPositiveInfinity(free.To) ? free.From
                    : free.From + (free.To - free.From) * (i + 1) / (ordered.Count + 1);
                var along = Along(route, isLow);
                value = WrappedChannelTrack(taken, value, free, along);
                taken.Add(new WrappedTrack(value, free, along));
                if (isLow) route.LowChannel = value;
                if (!isLow || route.Shared) route.HighChannel = value;
            }
        }

        // On the bus, an edge coming down at the same place as another goes on to its card must turn above it, or the two
        // run down the same line between their tracks. Otherwise the tracks follow the order of their targets.
        List<(WrappedRoute Route, bool Low)> BusOrder(List<(WrappedRoute Route, bool Low)> items) {
            double Down(WrappedRoute route) => route.LowChannel ?? Cross(route.Low);
            double Up(WrappedRoute route) => route.HighChannel ?? Cross(route.High);
            bool Above(WrappedRoute first, WrappedRoute second) => !first.Shared && !second.Shared
                && Math.Abs(Down(first) - Up(second)) < WrappedRouteSpacing - 0.01 && Math.Abs(Down(second) - Up(first)) >= WrappedRouteSpacing - 0.01;
            var result = new List<(WrappedRoute Route, bool Low)>();
            var left = items.ToList();
            while (left.Count > 0) {
                var next = left.FirstOrDefault(item => !left.Any(other => !ReferenceEquals(other.Route, item.Route) && Above(other.Route, item.Route)));
                if (next.Route == null) next = left[0];
                result.Add(next);
                left.Remove(next);
            }
            return result;
        }

        foreach (var pair in gaps) {
            var (rank, line) = pair.Key;
            var bus = line == lines[rank].Length - 1;
            var from = LineEnd(rank, line);
            var to = bus ? lines[rank + 1].Min(next => next.Min(Start)) : LineStart(rank, line + 1);

            // Tracks stay in the middle half of the gap, so the turns into and out of a card keep a visible stub. Leaving a
            // card, the edge with the furthest channel turns first; entering one, it turns last, so the turns don't cross
            // the channels of the edges beside them.
            var middle = (from + to) / 2;
            var span = Math.Min(Math.Max(0, (to - from) / 2), Math.Max(0, pair.Value.Count - 1) * WrappedRouteSpacing);
            var ordered = bus
                ? BusOrder(pair.Value.OrderBy(item => Cross(item.Route.High)).ThenBy(item => Cross(item.Route.Low)).ToList())
                : pair.Value.OrderBy(item => item.Low ? 0 : 1)
                    .ThenBy(item => item.Low ? -Math.Abs((item.Route.LowChannel ?? 0) - Cross(item.Route.Low)) : Math.Abs((item.Route.HighChannel ?? 0) - Cross(item.Route.High))).ToList();
            for (var i = 0; i < ordered.Count; i++) {
                var value = ordered.Count == 1 ? middle : middle - span / 2 + span * i / (ordered.Count - 1);
                var (route, isLow) = ordered[i];
                if (bus) route.Bus = value;
                else if (isLow) route.LowGap = value;
                else route.HighGap = value;
            }
        }

        void SetWrappedRoutePorts(WrappedRoute route) {
            var lowPort = horizontal ? TopologyEdgePort.Right : TopologyEdgePort.Bottom;
            var highPort = horizontal ? TopologyEdgePort.Left : TopologyEdgePort.Top;
            route.Edge.SourcePort = route.Reversed ? highPort : lowPort;
            route.Edge.TargetPort = route.Reversed ? lowPort : highPort;
            route.Edge.LayoutInference |= TopologyEdgeLayoutInference.SourcePort | TopologyEdgeLayoutInference.TargetPort;
        }

        foreach (var route in spreadOnly) SetWrappedRoutePorts(route);
        ChartPoint At(double cross, double main) => horizontal ? new ChartPoint(main, cross) : new ChartPoint(cross, main);

        // Replaces the end point at the given index, which sits under the actor at the height of a gap, with a point beside
        // the figure and one beside the caption at that height, and returns the side the edge now uses.
        TopologyEdgePort AroundCaption(TopologyNode actor, double toward, List<ChartPoint> points, int index, int insertAt) {
            var right = toward >= Cross(actor);
            var side = right ? footprints[actor.Id].Right + WrappedRouteClearance : footprints[actor.Id].Left - WrappedRouteClearance;
            var gap = points[index].Y;
            var beside = new ChartPoint(side, TopologyNodeShapeGeometry.RoutingCenter(actor).Y);
            points[index] = new ChartPoint(side, gap);
            points.Insert(insertAt == 0 ? 0 : points.Count, beside);
            return right ? TopologyEdgePort.Right : TopologyEdgePort.Left;
        }

        foreach (var route in routes) {
            var points = new List<ChartPoint>();
            if (route.LowGap is { } lowGap && route.LowChannel is { } lowChannel) {
                points.Add(At(Cross(route.Low), lowGap));
                points.Add(At(lowChannel, lowGap));
                if (!route.Shared) points.Add(At(lowChannel, route.Bus));
            } else {
                points.Add(At(Cross(route.Low), route.Bus));
            }

            if (route.HighGap is { } highGap && route.HighChannel is { } highChannel) {
                if (!route.Shared) points.Add(At(highChannel, route.Bus));
                points.Add(At(highChannel, highGap));
                points.Add(At(Cross(route.High), highGap));
            } else {
                points.Add(At(Cross(route.High), route.Bus));
            }

            var lowSide = UnderCaption(route.Low, true) ? AroundCaption(route.Low, route.LowChannel ?? Cross(route.High), points, 0, 0) : (TopologyEdgePort?)null;
            var highSide = UnderCaption(route.High, false) ? AroundCaption(route.High, route.HighChannel ?? Cross(route.Low), points, points.Count - 1, points.Count) : (TopologyEdgePort?)null;
            if (route.Reversed) points.Reverse();
            var edge = route.Edge;
            edge.Waypoints.Clear();
            foreach (var point in points) {
                if (edge.Waypoints.Count > 0 && Math.Abs(edge.Waypoints[edge.Waypoints.Count - 1].X - point.X) < 0.01 && Math.Abs(edge.Waypoints[edge.Waypoints.Count - 1].Y - point.Y) < 0.01) continue;
                edge.Waypoints.Add(point);
            }

            SetWrappedRoutePorts(route);
            if (lowSide is { } lowPort) {
                if (route.Reversed) edge.TargetPort = lowPort;
                else edge.SourcePort = lowPort;
            }

            if (highSide is { } highPort) {
                if (route.Reversed) edge.SourcePort = highPort;
                else edge.TargetPort = highPort;
            }

            // A curved edge keeps soft corners on its channel route.
            if (edge.Routing == TopologyEdgeRouting.Curved && edge.Interpolation == null && edge.PathGeometry == null) edge.Interpolation = TopologyEdgeInterpolation.Rounded;
            edge.Metadata["layout.route"] = "wrapped-rank-channel";
        }
    }

    // The stretches of the cross axis left free once the blocking cards, widened by the clearance, are taken out. Stretches
    // beyond the outermost cards are open-ended.
    private static (double From, double To)[] FreeStretches(IEnumerable<(double From, double To)> blockers) {
        var merged = new List<(double From, double To)>();
        foreach (var blocker in blockers.Select(b => (From: b.From - WrappedRouteClearance, To: b.To + WrappedRouteClearance)).OrderBy(b => b.From)) {
            if (merged.Count > 0 && blocker.From <= merged[merged.Count - 1].To) merged[merged.Count - 1] = (merged[merged.Count - 1].From, Math.Max(merged[merged.Count - 1].To, blocker.To));
            else merged.Add(blocker);
        }

        var free = new List<(double From, double To)> { (double.NegativeInfinity, merged[0].From) };
        for (var i = 1; i < merged.Count; i++) free.Add((merged[i - 1].To, merged[i].From));
        free.Add((merged[merged.Count - 1].To, double.PositiveInfinity));
        return free.ToArray();
    }

    /// <summary>
    /// Returns the track nearest the wanted one inside the stretch that stays a full spacing from every track already laid
    /// in an overlapping stretch along an overlapping part of the main axis. A stretch too narrow for that gets the track
    /// furthest from its neighbours.
    /// </summary>
    internal static double WrappedChannelTrack(IReadOnlyList<WrappedTrack> taken, double wanted, (double From, double To) stretch, (double From, double To) along) {
        double Nearest(double value) => taken.Where(other => other.Stretch.To > stretch.From && other.Stretch.From < stretch.To
                && other.Along.To > along.From && other.Along.From < along.To)
            .Select(other => Math.Abs(other.Value - value)).DefaultIfEmpty(double.MaxValue).Min();
        var best = wanted;
        var bestDistance = -1d;
        // A stretch beyond the outermost cards always has room further out, so its search goes on until it finds a free track.
        var open = double.IsInfinity(stretch.From) || double.IsInfinity(stretch.To);
        for (var step = 0; step <= 64 || open; step++) {
            foreach (var candidate in step == 0 ? new[] { wanted } : new[] { wanted + step * WrappedRouteSpacing / 2, wanted - step * WrappedRouteSpacing / 2 }) {
                if (candidate < stretch.From || candidate > stretch.To) continue;
                var distance = Nearest(candidate);
                if (distance >= WrappedRouteSpacing - 0.01) return candidate;
                if (distance > bestDistance + 0.01) {
                    best = candidate;
                    bestDistance = distance;
                }
            }
        }
        return best;
    }

    private static double Distance((double From, double To) stretch, double value) =>
        value < stretch.From ? stretch.From - value : value > stretch.To ? value - stretch.To : 0;

    internal readonly struct WrappedTrack {
        public WrappedTrack(double value, (double From, double To) stretch, (double From, double To) along) {
            Value = value;
            Stretch = stretch;
            Along = along;
        }

        // Position on the cross axis.
        public double Value { get; }
        // The free stretch the track was laid in.
        public (double From, double To) Stretch { get; }
        // The part of the main axis the edge runs along.
        public (double From, double To) Along { get; }
    }

    private readonly struct WrappedRankSlot {
        public WrappedRankSlot(int rank, int line) {
            Rank = rank;
            Line = line;
        }

        public int Rank { get; }
        public int Line { get; }
    }

    private sealed class WrappedRoute {
        public WrappedRoute(TopologyEdge edge, bool reversed, TopologyNode low, TopologyNode high, WrappedRankSlot lowSlot, WrappedRankSlot highSlot) {
            Edge = edge;
            Reversed = reversed;
            Low = low;
            High = high;
            LowSlot = lowSlot;
            HighSlot = highSlot;
        }

        public TopologyEdge Edge { get; }
        public bool Reversed { get; }
        public TopologyNode Low { get; }
        public TopologyNode High { get; }
        public WrappedRankSlot LowSlot { get; }
        public WrappedRankSlot HighSlot { get; }
        public double? LowChannel { get; set; }
        public double? HighChannel { get; set; }
        public double? LowGap { get; set; }
        public double? HighGap { get; set; }
        public double Bus { get; set; }
        public bool Shared { get; set; }

        public bool LowBlocked(IReadOnlyList<List<TopologyNode>[]> lines) => LowSlot.Line < lines[LowSlot.Rank].Length - 1;
    }
}
