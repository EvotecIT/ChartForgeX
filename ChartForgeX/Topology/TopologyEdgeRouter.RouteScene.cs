using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyEdgeRouter {
    /// <summary>
    /// What every route of one finished layout is measured against. The boxes and routes are the same for every edge, so a
    /// render that reports on all of them captures them once instead of rebuilding them per edge.
    /// </summary>
    internal sealed class RouteScene {
        private const double OverlapReach = 3;
        private readonly TopologyChart _chart;
        private readonly Dictionary<bool, (string Id, RouteBox Box)[]> _nodes = new();
        private readonly RouteBox[] _headers;
        private readonly (TopologyEdge Edge, RouteBox Box)[] _labels;
        private readonly (TopologyEdge Edge, IReadOnlyList<ChartPoint> Points, RouteBox Bounds)[] _routes;

        internal RouteScene(TopologyChart chart) {
            _chart = chart;
            _headers = GroupHeaderObstacles(chart, 10).ToArray();
            _labels = EstimatedLabelBoxes(chart, null).Select(label => (label.Edge, label.Box.Expand(4))).ToArray();
            var nodes = TopologyGroupEndpoints.ResolveShared(chart);
            var plan = TopologyDenseRoutePlanner.Plan(chart);
            _routes = chart.Edges.Where(edge => nodes.ContainsKey(edge.SourceNodeId) && nodes.ContainsKey(edge.TargetNodeId))
                .Select(edge => {
                    var points = ComparedRoute(chart, edge, nodes, plan);
                    return (edge, points, Bounds(points).Expand(OverlapReach));
                }).ToArray();
        }

        internal List<RouteBox> Obstacles(TopologyEdge edge, bool includeCaptions) {
            if (!_nodes.TryGetValue(includeCaptions, out var nodes)) _nodes[includeCaptions] = nodes = NodeObstacles(_chart, includeCaptions, 10).ToArray();
            var obstacles = new List<RouteBox>(nodes.Length + _headers.Length + _labels.Length);
            foreach (var node in nodes) {
                if (!string.Equals(node.Id, edge.SourceNodeId, StringComparison.Ordinal) && !string.Equals(node.Id, edge.TargetNodeId, StringComparison.Ordinal)) obstacles.Add(node.Box);
            }
            obstacles.AddRange(_headers);
            if (_chart.Groups.Count > 0) obstacles.AddRange(ForeignRegions(_chart, edge.SourceNodeId, edge.TargetNodeId));
            foreach (var label in _labels) if (!ReferenceEquals(label.Edge, edge)) obstacles.Add(label.Box);
            return obstacles;
        }

        internal double Overlap(IReadOnlyList<ChartPoint> points, TopologyEdge edge) {
            var bounds = Bounds(points);
            var near = _routes.Where(route => !ReferenceEquals(route.Edge, edge) && bounds.Left <= route.Bounds.Right && bounds.Right >= route.Bounds.Left
                && bounds.Top <= route.Bounds.Bottom && bounds.Bottom >= route.Bounds.Top).ToArray();
            var segments = new RouteSegmentSet.Builder(near.Length);
            foreach (var route in near) segments.Add(route.Points, false, false);
            return RouteOverlapScore(points, segments.Build());
        }

        private static RouteBox Bounds(IReadOnlyList<ChartPoint> points) {
            if (points.Count == 0) return new RouteBox(0, 0, 0, 0);
            double left = points[0].X, top = points[0].Y, right = left, bottom = top;
            for (var i = 1; i < points.Count; i++) {
                left = Math.Min(left, points[i].X); right = Math.Max(right, points[i].X);
                top = Math.Min(top, points[i].Y); bottom = Math.Max(bottom, points[i].Y);
            }
            return new RouteBox(left, top, right, bottom);
        }
    }
}
