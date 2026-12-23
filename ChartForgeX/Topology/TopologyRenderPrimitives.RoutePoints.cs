using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyRenderPrimitives {
    private static bool Holds(TopologyNode node, ChartPoint point) =>
        point.X > node.X && point.X < node.X + node.Width && point.Y > node.Y && point.Y < node.Y + node.Height;

    private static List<ChartPoint> CalculateEdgePoints(TopologyChart chart, TopologyEdge edge, IReadOnlyDictionary<string, TopologyNode> nodes) {
        if (edge.PathGeometry != null) return edge.PathGeometry.RoutePoints();
        var source = nodes[edge.SourceNodeId];
        var target = nodes[edge.TargetNodeId];
        // A route planned with its ends already keeps its place on each side; only the shape's contour is left to meet.
        if (edge.HasRouteEnds) {
            var planned = new List<ChartPoint>(edge.Waypoints);
            var start = planned[0]; var end = planned[planned.Count - 1];
            AttachEndpointsToSurfaces(edge, source, target, planned);
            // An edge to something inside a group starts on that group's border and runs inwards, where a contour would be looked for outside.
            if (Holds(source, edge.Waypoints[1])) planned[0] = start;
            if (Holds(target, edge.Waypoints[edge.Waypoints.Count - 2])) planned[planned.Count - 1] = end;
            // An actor stands on its caption, so a route from below ends under the caption instead of running through it.
            if (edge.SourcePort == TopologyEdgePort.Bottom && TopologyNodeShapeGeometry.IsActor(source)) planned[0] = start;
            if (edge.TargetPort == TopologyEdgePort.Bottom && TopologyNodeShapeGeometry.IsActor(target)) planned[planned.Count - 1] = end;
            return planned;
        }
        var offset = EdgeRouteOffset(chart, edge);
        var routeLane = EdgeRouteLane(chart, edge, offset);
        var points = edge.Waypoints.Count == 0
            ? (edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal
                || chart.Alignments.Count > 0 && edge.Routing == TopologyEdgeRouting.Orthogonal)
                ? TopologyEdgeRouter.Route(chart, edge, source, target, routeLane).Points
                : EdgePoints(source, target, edge.Routing, edge.SourcePort, edge.TargetPort, routeLane)
            : EdgePoints(source, target, edge.Waypoints, edge.SourcePort, edge.TargetPort);
        points = ApplySafeEndpointSpreading(chart, edge, nodes, source, target, points);
        if (Math.Abs(offset) < 0.0001 || UsesOrthogonalRoute(edge)) {
            points = ApplyActorEndpointRouting(chart, edge, source, target, points);
            if (edge.Waypoints.Count == 0 && (edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal
                || chart.Alignments.Count > 0 && edge.Routing == TopologyEdgeRouting.Orthogonal))
                points = TopologyEdgeRouter.RefineBodyClearance(chart, edge, source, target, points, routeLane);
            return Attached(AvoidOtherActorCaptions(chart, edge, source, target, points, routeLane, nodes));
        }

        var vectorSource = string.Compare(edge.SourceNodeId, edge.TargetNodeId, StringComparison.Ordinal) <= 0 ? source : target;
        var vectorTarget = ReferenceEquals(vectorSource, source) ? target : source;
        var dx = CenterX(vectorTarget) - CenterX(vectorSource);
        var dy = CenterY(vectorTarget) - CenterY(vectorSource);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 0.0001) return Attached(points);

        var ox = -dy / length * offset;
        var oy = dx / length * offset;
        return Attached(AvoidOtherActorCaptions(chart, edge, source, target,
            ApplyActorEndpointRouting(chart, edge, source, target, OffsetParallelRoutePreservingNamedEndpoints(points, edge, ox, oy)), routeLane, nodes));

        List<ChartPoint> Attached(List<ChartPoint> route) {
            if (TopologyDenseRoutePlanner.IsPlanned(chart, edge)) TopologyDenseRoutePlanner.AttachPaintTerminals(route);
            else AttachEndpointsToSurfaces(edge, source, target, route);
            return route;
        }
    }
}
