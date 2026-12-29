using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyRenderPrimitives {
    private static void ApplyEndpointPortSpreading(TopologyChart chart, TopologyEdge edge, IReadOnlyDictionary<string, TopologyNode> nodes, TopologyNode source, TopologyNode target, List<ChartPoint> points, bool namedOnly = false) {
        if (points.Count < 2) return;
        // A direct segment has no independent legs for two named ports: adjusting either
        // endpoint would otherwise move the opposite endpoint through its adjacent point.
        if (UsesOrthogonalRoute(edge) && points.Count == 2 &&
            !string.IsNullOrWhiteSpace(edge.SourcePortId) && !string.IsNullOrWhiteSpace(edge.TargetPortId)) {
            var start = points[0];
            var end = points[1];
            if (Math.Abs(start.Y - end.Y) < 0.001) {
                var middleX = (start.X + end.X) / 2;
                points.Insert(1, new ChartPoint(middleX, start.Y));
                points.Insert(2, new ChartPoint(middleX, end.Y));
            } else if (Math.Abs(start.X - end.X) < 0.001) {
                var middleY = (start.Y + end.Y) / 2;
                points.Insert(1, new ChartPoint(start.X, middleY));
                points.Insert(2, new ChartPoint(end.X, middleY));
            }
        }
        var sourcePort = EffectiveEndpointPort(edge, source, target, true);
        var targetPort = EffectiveEndpointPort(edge, target, source, false);
        if (!string.IsNullOrWhiteSpace(edge.SourcePortId)) {
            ApplyNamedEndpoint(chart, source, edge.SourcePortId!, edge, points, 0, 1);
        } else if (!namedOnly && sourcePort != TopologyEdgePort.Auto && LegMatchesPort(chart, edge, points[0], points[1], sourcePort)) {
            var original = points[0];
            var spread = SpreadEndpoint(chart, edge, nodes, source, sourcePort, original);
            points[0] = spread;
            PreserveOrthogonalEndpointLeg(edge, points, 1, sourcePort, original, spread);
        }

        if (!string.IsNullOrWhiteSpace(edge.TargetPortId)) {
            ApplyNamedEndpoint(chart, target, edge.TargetPortId!, edge, points, points.Count - 1, points.Count - 2);
        } else if (!namedOnly && targetPort != TopologyEdgePort.Auto && LegMatchesPort(chart, edge, points[points.Count - 1], points[points.Count - 2], targetPort)) {
            var targetIndex = points.Count - 1;
            var original = points[targetIndex];
            var spread = SpreadEndpoint(chart, edge, nodes, target, targetPort, original);
            points[targetIndex] = spread;
            PreserveOrthogonalEndpointLeg(edge, points, targetIndex - 1, targetPort, original, spread);
        }
    }

    // In a readable dense layout an edge the route planner could not connect falls back to the corridor candidates,
    // which may leave through a different side than the inferred port; spreading along the recorded side would then
    // push the endpoint off the card, so it only applies when the end leg runs along the port's axis.
    private static bool LegMatchesPort(TopologyChart chart, TopologyEdge edge, ChartPoint end, ChartPoint next, TopologyEdgePort port) {
        if (!TopologyLayoutEngine.UsesReadableDenseLayout(chart) || edge.Routing != TopologyEdgeRouting.ObstacleAvoidingOrthogonal || edge.Waypoints.Count > 0) return true;
        var horizontal = Math.Abs(end.Y - next.Y) < 0.01;
        var vertical = Math.Abs(end.X - next.X) < 0.01;
        if (horizontal == vertical) return true;
        return port is TopologyEdgePort.Left or TopologyEdgePort.Right ? horizontal : vertical;
    }

    private static ChartPoint SpreadEndpoint(TopologyChart chart, TopologyEdge edge, IReadOnlyDictionary<string, TopologyNode> nodes, TopologyNode node, TopologyEdgePort port, ChartPoint point) {
        var related = EndpointPortPeers(chart, nodes, node.Id, port);
        if (related.Count < 2) return point;
        var index = related.FindIndex(candidate => ReferenceEquals(candidate, edge));
        if (index < 0) return point;
        // UML markers are wider than the fine lines on ordinary topology cards.
        var units = TopologyPreparedNodeBasis.Units(node);
        var spacing = (node.Shape.HasValue ? 16 : EdgePortFanSpacing) * units;
        var maximum = port is TopologyEdgePort.Top or TopologyEdgePort.Bottom
            ? Math.Max(0, node.Width / 2 - EdgeEndpointSidePadding * units)
            : Math.Max(0, node.Height / 2 - EdgeEndpointSidePadding * units);
        if (TopologyNodeShapeGeometry.IsActor(node)) maximum = Math.Min(maximum,
            (port is TopologyEdgePort.Top or TopologyEdgePort.Bottom ? 14 : 26) * TopologyNodeShapeGeometry.ActorScale(node));
        var offset = Clamp(FanOffset(related, index, spacing, maximum, node.Id, port, point), -maximum, maximum);
        var spread = port switch {
            TopologyEdgePort.Top or TopologyEdgePort.Bottom => new ChartPoint(point.X + offset, point.Y),
            TopologyEdgePort.Left or TopologyEdgePort.Right => new ChartPoint(point.X, point.Y + offset),
            _ => point
        };
        return spread;
    }

    // A planned route keeps its own end, so a fan that would land closer to one than its spacing opens on both sides of it instead.
    // On a crowded side the ends share the room that is left, so none of them is pushed onto another at the side's limit.
    private static double FanOffset(List<TopologyEdge> related, int index, double spacing, double room, string nodeId, TopologyEdgePort port, ChartPoint point) {
        double Even(int position) => (position - (related.Count - 1) / 2.0) * spacing;
        if (related[index].HasRouteEnds) return Even(index);
        var alongX = port is TopologyEdgePort.Top or TopologyEdgePort.Bottom;
        var held = new List<double>();
        var firstHeld = -1;
        for (var i = 0; i < related.Count; i++) {
            if (!related[i].HasRouteEnds) continue;
            if (firstHeld < 0) firstHeld = i;
            var waypoints = related[i].Waypoints;
            var end = waypoints[string.Equals(related[i].SourceNodeId, nodeId, StringComparison.Ordinal) ? 0 : waypoints.Count - 1];
            held.Add(alongX ? end.X - point.X : end.Y - point.Y);
        }

        // An even place beyond the side's limit would be drawn at the limit, so it is never free.
        bool Taken(int position) => held.Any(place => Math.Abs(place - Even(position)) < spacing - 0.01) || Math.Abs(Even(position)) > room + 0.01;
        if (held.Count == 0 || !related.Where((candidate, i) => !candidate.HasRouteEnds && Taken(i)).Any()) return Even(index);
        var free = related.Count - held.Count;
        var roomBefore = held.Min() + room;
        var roomAfter = room - held.Max();
        double Step(int before) => Math.Min(spacing, Math.Min(before == 0 ? spacing : roomBefore / before, before == free ? spacing : roomAfter / (free - before)));
        var split = Enumerable.Range(0, free + 1).OrderByDescending(before => Math.Round(Step(before), 3)).ThenBy(before => Math.Abs(before - firstHeld)).ThenBy(before => before).First();
        var rank = related.Take(index).Count(candidate => !candidate.HasRouteEnds);
        if (Step(split) < spacing - 0.01 && GapOffset(related, rank, held, spacing, room, Step(split)) is { } between) return between;
        return rank < split ? held.Min() - (split - rank) * Step(split) : held.Max() + (rank - split + 1) * Step(split);
    }

    // When the ends outside the planned ones would sit closer than their spacing, the gaps between planned ends take some of them
    // if that leaves every end more room. Each link stays as near to its own place in the order as the room allows.
    private static double? GapOffset(List<TopologyEdge> related, int rank, List<double> held, double spacing, double room, double outerStep) {
        var places = held.OrderBy(place => place).ToArray();
        var roomBefore = places[0] + room;
        var roomAfter = room - places[places.Length - 1];
        var free = related.Count - places.Length;
        int Capacity(int slot, double step) {
            if (slot == 0) return Whole(roomBefore / step);
            if (slot == places.Length) return Whole(roomAfter / step);
            // A planned end can lie past the room of a small curved side, where other links are not drawn.
            if (places[slot - 1] < -room - 0.01 || places[slot] > room + 0.01) return 0;
            return Math.Max(0, Whole((places[slot] - places[slot - 1]) / step) - 1);
        }
        static int Whole(double value) => Math.Max(0, (int)Math.Floor(value + 0.000001));

        var steps = Enumerable.Range(1, free).SelectMany(count => new[] { roomBefore / count, roomAfter / count })
            .Concat(places.Skip(1).Zip(places, (next, place) => next - place).SelectMany(gap => Enumerable.Range(2, free).Select(parts => gap / parts)))
            .Select(step => Math.Min(step, spacing)).Where(step => step > Math.Max(0, outerStep) + 0.01).Distinct().OrderByDescending(step => step);
        foreach (var step in steps) {
            var capacity = Enumerable.Range(0, places.Length + 1).Select(slot => Capacity(slot, step)).ToArray();
            if (capacity.Sum() < free) continue;
            var used = new int[capacity.Length];
            int current = 0, chosen = 0, order = 0, seen = 0;
            foreach (var candidate in related) {
                if (candidate.HasRouteEnds) { seen++; continue; }
                current = Math.Max(current, seen);
                while (current > 0 && capacity.Skip(current).Sum() - used[current] < free - order) current--;
                while (used[current] == capacity[current]) current++;
                used[current]++;
                if (order++ == rank) chosen = current;
            }

            var position = rank - used.Take(chosen).Sum();
            if (chosen == 0) return places[0] - (used[0] - position) * Math.Min(spacing, roomBefore / used[0]);
            if (chosen == places.Length) return places[places.Length - 1] + (position + 1) * Math.Min(spacing, roomAfter / used[chosen]);
            return places[chosen - 1] + (position + 1) * (places[chosen] - places[chosen - 1]) / (used[chosen] + 1);
        }

        return null;
    }

    private static void PreserveOrthogonalEndpointLeg(TopologyEdge edge, List<ChartPoint> points, int adjacentIndex, TopologyEdgePort port, ChartPoint original, ChartPoint spread) {
        if (!UsesOrthogonalRoute(edge) || adjacentIndex < 0 || adjacentIndex >= points.Count) return;
        var adjacent = points[adjacentIndex];
        if (port is TopologyEdgePort.Top or TopologyEdgePort.Bottom) {
            var deltaX = spread.X - original.X;
            if (Math.Abs(deltaX) > 0.0001 && Math.Abs(adjacent.X - original.X) < 0.0001) {
                points[adjacentIndex] = new ChartPoint(adjacent.X + deltaX, adjacent.Y);
            }

            return;
        }

        if (port is TopologyEdgePort.Left or TopologyEdgePort.Right) {
            var deltaY = spread.Y - original.Y;
            if (Math.Abs(deltaY) > 0.0001 && Math.Abs(adjacent.Y - original.Y) < 0.0001) {
                points[adjacentIndex] = new ChartPoint(adjacent.X, adjacent.Y + deltaY);
            }
        }
    }

    private static List<TopologyEdge> EndpointPortPeers(TopologyChart chart, IReadOnlyDictionary<string, TopologyNode> nodes, string nodeId, TopologyEdgePort port) {
        return chart.Edges
            .Where(candidate => EndpointUsesPort(candidate, nodeId, port, nodes))
            .OrderBy(candidate => EndpointPeerSortKey(candidate, nodeId, port, nodes))
            .ThenBy(candidate => candidate.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static bool EndpointUsesPort(TopologyEdge edge, string nodeId, TopologyEdgePort port, IReadOnlyDictionary<string, TopologyNode> nodes) {
        if (!nodes.TryGetValue(edge.SourceNodeId, out var source) || !nodes.TryGetValue(edge.TargetNodeId, out var target)) return false;
        return (string.Equals(edge.SourceNodeId, nodeId, StringComparison.Ordinal) && EffectiveEndpointPort(edge, source, target, true) == port)
            || (string.Equals(edge.TargetNodeId, nodeId, StringComparison.Ordinal) && EffectiveEndpointPort(edge, target, source, false) == port);
    }

    private static TopologyEdgePort EffectiveEndpointPort(TopologyEdge edge, TopologyNode node, TopologyNode other, bool fromSource) {
        var port = fromSource ? edge.SourcePort : edge.TargetPort;
        if (port != TopologyEdgePort.Auto || edge.Routing != TopologyEdgeRouting.Orthogonal || edge.Waypoints.Count > 0) return port;
        if (!string.IsNullOrWhiteSpace(fromSource ? edge.SourcePortId : edge.TargetPortId)) return port;
        var toward = TopologyNodeShapeGeometry.RoutingCenter(other);
        var horizontal = OrthogonalRouteIsHorizontal(node, other, edge.SourcePort, edge.TargetPort);
        return OrthogonalEndpointPort(node, port, horizontal, toward);
    }

    // Route construction and fan grouping must choose the same physical side, including
    // ordinary rectangular cards whose Shape is null. A diagonal ray can hit another side.
    private static TopologyEdgePort OrthogonalEndpointPort(TopologyNode node, TopologyEdgePort port, bool horizontal, ChartPoint toward) {
        if (port != TopologyEdgePort.Auto) return port;
        var center = TopologyNodeShapeGeometry.RoutingCenter(node);
        return horizontal ? (toward.X >= center.X ? TopologyEdgePort.Right : TopologyEdgePort.Left)
            : (toward.Y >= center.Y ? TopologyEdgePort.Bottom : TopologyEdgePort.Top);
    }

    private static double EndpointPeerSortKey(TopologyEdge edge, string nodeId, TopologyEdgePort port, IReadOnlyDictionary<string, TopologyNode> nodes) {
        var otherId = string.Equals(edge.SourceNodeId, nodeId, StringComparison.Ordinal) ? edge.TargetNodeId : edge.SourceNodeId;
        if (!nodes.TryGetValue(nodeId, out var node) || !nodes.TryGetValue(otherId, out var other)) return 0;
        var horizontalCrossAxis = port is TopologyEdgePort.Top or TopologyEdgePort.Bottom;
        var center = horizontalCrossAxis ? CenterX(node) : CenterY(node);
        // Fan offsets increase along the port's cross axis. Angular order reverses that order on
        // some sides, while the first cross-axis turn of an authored route identifies its corridor.
        var fromSource = string.Equals(edge.SourceNodeId, nodeId, StringComparison.Ordinal);
        for (var i = 0; i < edge.Waypoints.Count; i++) {
            var point = edge.Waypoints[fromSource ? i : edge.Waypoints.Count - 1 - i];
            var cross = horizontalCrossAxis ? point.X : point.Y;
            if (Math.Abs(cross - center) > 0.0001) return cross;
        }
        return horizontalCrossAxis ? CenterX(other) : CenterY(other);
    }

}
