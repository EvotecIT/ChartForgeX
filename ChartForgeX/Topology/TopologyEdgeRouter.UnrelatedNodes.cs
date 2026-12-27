using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyEdgeRouter {
    /// <summary>Reroutes automatic orthogonal edges whose plain path would run behind a card and seem to end there.</summary>
    internal static void AvoidUnrelatedNodes(TopologyChart chart) {
        var options = chart.RenderOptions ?? new TopologyRenderOptions();
        var nodes = chart.Nodes.GroupBy(node => node.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var cards = chart.Nodes.Where(node => !IsRouteTransparent(node, options)).Select(node => (node.Id, Box: NodeRouteBox(chart, node))).ToArray();
        var pinned = new List<(ChartPoint From, ChartPoint To)>();
        foreach (var edge in chart.Edges) {
            if (edge.Routing != TopologyEdgeRouting.Orthogonal || edge.Waypoints.Count > 0 || edge.PathGeometry != null
                || !nodes.TryGetValue(edge.SourceNodeId, out var source) || !nodes.TryGetValue(edge.TargetNodeId, out var target)) continue;
            var points = BasicEdgePoints(source, target, edge);
            if (!cards.Any(card => card.Id != source.Id && card.Id != target.Id && IntersectsRoute(points, card.Box))) continue;
            // The painted route includes the clearance steps that follow the corridor search.
            edge.Routing = TopologyEdgeRouting.ObstacleAvoidingOrthogonal;
            points = NormalizePoints(EdgePoints(chart, edge, nodes));
            if (points.Count < 3 || cards.Any(card => card.Id != source.Id && card.Id != target.Id && IntersectsRoute(points, card.Box))) continue;
            points = AvoidGroupBorders(chart, points, cards.Where(card => card.Id != source.Id && card.Id != target.Id).Select(card => card.Box).ToArray(), pinned);
            for (var i = 0; i + 1 < points.Count; i++) pinned.Add((points[i], points[i + 1]));
            edge.Routing = TopologyEdgeRouting.Orthogonal;
            // Naming the sides the route uses lets it take its own place beside the other lines there.
            if (edge.SourcePort == TopologyEdgePort.Auto) {
                edge.SourcePort = LegSide(points[0], points[1]); edge.LayoutInference |= TopologyEdgeLayoutInference.SourcePort;
            }
            if (edge.TargetPort == TopologyEdgePort.Auto) {
                edge.TargetPort = LegSide(points[points.Count - 1], points[points.Count - 2]); edge.LayoutInference |= TopologyEdgeLayoutInference.TargetPort;
            }
            edge.Waypoints.AddRange(points.Skip(1).Take(points.Count - 2));
        }
    }

    private static TopologyEdgePort LegSide(ChartPoint end, ChartPoint next) {
        if (Math.Abs(next.X - end.X) > Math.Abs(next.Y - end.Y)) return next.X > end.X ? TopologyEdgePort.Right : TopologyEdgePort.Left;
        return next.Y > end.Y ? TopologyEdgePort.Bottom : TopologyEdgePort.Top;
    }

    // A leg on a frame border cannot be told from the border. Slide it to the nearest clear place beside the frame; crossing one at a right angle is fine.
    private static List<ChartPoint> AvoidGroupBorders(TopologyChart chart, List<ChartPoint> points, RouteBox[] cards, List<(ChartPoint From, ChartPoint To)> pinned) {
        var frames = chart.Groups.Where(group => group.Width > 0 && group.Height > 0)
            .Select(group => new RouteBox(group.X, group.Y, group.X + group.Width, group.Y + group.Height)).ToArray();
        if (frames.Length == 0) return points;
        var titles = GroupHeaderObstacles(chart, 6).ToArray();
        // The end legs belong to their cards; only the legs between them can move without leaving a port.
        for (var leg = 1; leg + 2 < points.Count; leg++) {
            var from = points[leg]; var to = points[leg + 1]; var vertical = Math.Abs(from.X - to.X) < 0.01;
            if (!OnFrameBorder(from, to, frames)) continue;
            var at = vertical ? from.X : from.Y; var limit = vertical ? chart.Viewport.Width : chart.Viewport.Height;
            List<ChartPoint>? best = null;
            foreach (var distance in new[] { 8d, -8d, 14d, -14d, 20d, -20d }) {
                var place = at + distance; if (place < 4 || place > limit - 4) continue;
                var moved = new List<ChartPoint>(points) {
                    [leg] = vertical ? new ChartPoint(place, from.Y) : new ChartPoint(from.X, place),
                    [leg + 1] = vertical ? new ChartPoint(place, to.Y) : new ChartPoint(to.X, place)
                };
                if (OnFrameBorder(moved[leg], moved[leg + 1], frames) || cards.Any(card => IntersectsRoute(moved, card))
                    || pinned.Any(other => Alongside(moved[leg], moved[leg + 1], other.From, other.To))) continue;
                if (!titles.Any(title => title.Intersects(moved[leg], moved[leg + 1]))) { best = moved; break; }
                best ??= moved;
            }
            if (best != null) points = best;
        }
        return points;
    }

    private static bool OnFrameBorder(ChartPoint from, ChartPoint to, RouteBox[] frames) => frames.Any(frame =>
        Alongside(from, to, new ChartPoint(frame.Left, frame.Top), new ChartPoint(frame.Left, frame.Bottom))
        || Alongside(from, to, new ChartPoint(frame.Right, frame.Top), new ChartPoint(frame.Right, frame.Bottom))
        || Alongside(from, to, new ChartPoint(frame.Left, frame.Top), new ChartPoint(frame.Right, frame.Top))
        || Alongside(from, to, new ChartPoint(frame.Left, frame.Bottom), new ChartPoint(frame.Right, frame.Bottom)));

    /// <summary>Whether two parallel straight legs run together closer than a line can be told apart.</summary>
    private static bool Alongside(ChartPoint a, ChartPoint b, ChartPoint c, ChartPoint d) {
        const double near = 4;
        if (Math.Abs(a.X - b.X) < 0.01 && Math.Abs(c.X - d.X) < 0.01)
            return Math.Abs(a.X - c.X) < near && Math.Min(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y)) - Math.Max(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)) > near;
        return Math.Abs(a.Y - b.Y) < 0.01 && Math.Abs(c.Y - d.Y) < 0.01
            && Math.Abs(a.Y - c.Y) < near && Math.Min(Math.Max(a.X, b.X), Math.Max(c.X, d.X)) - Math.Max(Math.Min(a.X, b.X), Math.Min(c.X, d.X)) > near;
    }
}
