using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyEdgeRouter {
    /// <summary>Corridor token reported for routes found by the dense route planner's grid search.</summary>
    internal const string PlannedCorridor = "maze";

    public static TopologyRoutePlan Route(TopologyChart chart, TopologyEdge edge, TopologyNode source, TopologyNode target,
        double? routeLaneOverride = null, TopologyEdge? routeIdentity = null, double routingUnits = 1, ChartRect? routingViewport = null) =>
        RouteCore(chart, edge, source, target, routeLaneOverride, routeIdentity, true, null, routingUnits, routingViewport);

    private static TopologyRoutePlan RouteCore(TopologyChart chart, TopologyEdge edge, TopologyNode source, TopologyNode target,
        double? routeLaneOverride, TopologyEdge? routeIdentity, bool allowDensePlan, IReadOnlyList<ChartRect>? additionalCaptionObstacles, double routingUnits = 1, ChartRect? routingViewport = null) {
        TopologyModelGuards.PositiveFinite(routingUnits, nameof(routingUnits));
        routeIdentity ??= edge;
        var routeLane = routeLaneOverride ?? edge.RouteLane;
        var includeLabels = chart.RenderOptions?.IncludeEdgeLabels != false;
        if (edge.Waypoints.Count > 0) {
            var points = BasicEdgePoints(source, target, edge);
            return BuildPlan("ManualWaypoints", "manual-waypoints", points, RouteObstacles(chart, source.Id, target.Id, routeIdentity, additionalCaptionObstacles: additionalCaptionObstacles, routingUnits: routingUnits), RouteSegments(chart, routeIdentity, allowDensePlan), edge, 1, chart.TextMeasurement, includeLabels, chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1);
        }

        if (edge.Routing != TopologyEdgeRouting.ObstacleAvoidingOrthogonal) {
            var points = EdgePoints(source, target, edge.Routing, edge.SourcePort, edge.TargetPort, routeLane);
            if (chart.LayoutMode != TopologyLayoutMode.ForceDirected && edge.Routing == TopologyEdgeRouting.Orthogonal &&
                RouteObstacleHits(points, RouteObstacles(chart, source.Id, target.Id, routeIdentity, includeCaptions: true, additionalCaptionObstacles: additionalCaptionObstacles, routingUnits: routingUnits)) > 0) {
                var obstacleAware = TopologyLayoutEngine.Clone(edge);
                obstacleAware.Routing = TopologyEdgeRouting.ObstacleAvoidingOrthogonal;
                return RouteCore(chart, obstacleAware, source, target, routeLane, routeIdentity, allowDensePlan, additionalCaptionObstacles, routingUnits, routingViewport);
            }
            return BuildPlan(edge.Routing.ToString(), "default", points, RouteObstacles(chart, source.Id, target.Id, routeIdentity, additionalCaptionObstacles: additionalCaptionObstacles, routingUnits: routingUnits), RouteSegments(chart, routeIdentity, allowDensePlan), edge, 1, chart.TextMeasurement, includeLabels, chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1);
        }

        // Readable dense layouts route all obstacle-avoiding edges together; the corridor candidates below remain the
        // fallback for an edge the planner cannot connect inside the content area.
        if (allowDensePlan && TopologyDenseRoutePlanner.Route(chart, edge) is { } planned) {
            return BuildPlan("ObstacleAvoidingOrthogonal", PlannedCorridor, planned, RouteObstacles(chart, source.Id, target.Id, routeIdentity, includeCaptions: true, includeLabels: false, additionalCaptionObstacles: additionalCaptionObstacles, routingUnits: routingUnits),
                RouteSegments(chart, routeIdentity, allowDensePlan), edge, 1, chart.TextMeasurement, includeLabels, chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1);
        }

        var sourcePoint = BoundaryPoint(source, CenterX(target), CenterY(target), edge.SourcePort, routingUnits);
        var targetPoint = BoundaryPoint(target, CenterX(source), CenterY(source), edge.TargetPort, routingUnits);
        var readable = TopologyLayoutEngine.UsesReadableDenseLayout(chart);
        var sourceCaption = CaptionBox(chart, source);
        var targetCaption = CaptionBox(chart, target);
        var obstacles = RouteObstacles(chart, source.Id, target.Id, routeIdentity, includeCaptions: true, additionalCaptionObstacles: additionalCaptionObstacles, routingUnits: routingUnits);
        var existingSegments = RouteSegments(chart, routeIdentity, allowDensePlan, sharedTerminalsFanOut: true);
        var portedEdge = TopologyLayoutEngine.Clone(edge);
        if (portedEdge.SourcePort == TopologyEdgePort.Auto) portedEdge.SourcePort = BoundarySide(source, sourcePoint, routingUnits);
        if (portedEdge.TargetPort == TopologyEdgePort.Auto) portedEdge.TargetPort = BoundarySide(target, targetPoint, routingUnits);
        // A ray through an inflated corner can stop beyond both sides of a small node. Orthogonal
        // fallback legs need a point on one side, with clearance only along that side's normal.
        if (edge.SourcePort == TopologyEdgePort.Auto) sourcePoint = BoundaryPoint(source, CenterX(target), CenterY(target), portedEdge.SourcePort, routingUnits);
        if (edge.TargetPort == TopologyEdgePort.Auto) targetPoint = BoundaryPoint(target, CenterX(source), CenterY(source), portedEdge.TargetPort, routingUnits);
        var candidates = new List<RouteCandidate> {
            new("orthogonal-default", ObstacleOrthogonalDefaultPoints(source, target, edge.SourcePort, edge.TargetPort, routeLane, routingUnits))
        };
        var aligned = AlignedEndpointRoute(source, target, edge, routingUnits);
        if (aligned != null) candidates.Add(new RouteCandidate("aligned-direct", aligned));

        foreach (var corridor in RouteXCandidates(chart, source, target, obstacles, routeLane, routingUnits, routingViewport)) {
            candidates.Add(new RouteCandidate(corridor.Name, new List<ChartPoint> {
                sourcePoint,
                new(corridor.Value, sourcePoint.Y),
                new(corridor.Value, targetPoint.Y),
                targetPoint
            }));
            var ported = VerticalPortAwareRoute(sourcePoint, targetPoint, corridor.Value, portedEdge, routingUnits: routingUnits);
            if (ported != null) candidates.Add(new RouteCandidate(corridor.Name + "-ported", ported));
        }

        foreach (var corridor in RouteYCandidates(chart, source, target, obstacles, routeLane, routingUnits, routingViewport)) {
            candidates.Add(new RouteCandidate(corridor.Name, new List<ChartPoint> {
                sourcePoint,
                new(sourcePoint.X, corridor.Value),
                new(targetPoint.X, corridor.Value),
                targetPoint
            }));
            var ported = HorizontalPortAwareRoute(sourcePoint, targetPoint, corridor.Value, portedEdge, sourceCaption, targetCaption, routingUnits: routingUnits);
            if (ported != null) candidates.Add(new RouteCandidate(corridor.Name + "-ported", ported));
        }

        // Ports the layout inferred are a preference, not an authored side, so single-bend routes may replace them.
        var unported = TopologyLayoutEngine.Clone(edge);
        if ((edge.LayoutInference & TopologyEdgeLayoutInference.SourcePort) != 0) unported.SourcePort = TopologyEdgePort.Auto;
        if ((edge.LayoutInference & TopologyEdgeLayoutInference.TargetPort) != 0) unported.TargetPort = TopologyEdgePort.Auto;
        candidates.AddRange(SingleBendCandidates(chart, source, target, unported, routingUnits));

        return candidates
            .GroupBy(candidate => RouteKey(candidate.Points), StringComparer.Ordinal)
            .Select(group => group.OrderBy(candidate => candidate.Corridor, StringComparer.Ordinal).First())
            .Select(candidate => BuildPlan("ObstacleAvoidingOrthogonal", candidate.Corridor, candidate.Points, obstacles, existingSegments, edge, candidates.Count, chart.TextMeasurement, includeLabels, chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1))
            // Best-effort obstacle clearance must not prefer a route that runs beside either endpoint.
            .OrderBy(plan => EndpointAttachmentFailures(plan.Points, source, target))
            .ThenBy(plan => RouteScore(plan, IsSingleBend(plan.Diagnostics.Corridor) ? unported : portedEdge, readable, sourceCaption, targetCaption, routingUnits))
            .ThenBy(plan => RouteLength(plan.Points))
            .ThenBy(plan => RouteKey(plan.Points), StringComparer.Ordinal)
            .First();
    }

    private const string SingleBendCorridor = "single-bend-";

    private static bool IsSingleBend(string corridor) => corridor.StartsWith(SingleBendCorridor, StringComparison.Ordinal);

    // Diagonal neighbours read best as one corner: leave the facing top or bottom and enter the facing side, or the
    // reverse. The corridor candidates all leave through the side the centre ray hits, which adds a second bend and
    // can share that side with another edge's terminal. Only unported edges get these candidates; scoring still
    // rejects any that cross a node, a caption or a label.
    private static IEnumerable<RouteCandidate> SingleBendCandidates(TopologyChart chart, TopologyNode source, TopologyNode target, TopologyEdge edge, double routingUnits) {
        if (edge.SourcePort != TopologyEdgePort.Auto || edge.TargetPort != TopologyEdgePort.Auto ||
            !string.IsNullOrWhiteSpace(edge.SourcePortId) || !string.IsNullOrWhiteSpace(edge.TargetPortId)) yield break;
        var below = target.Y > source.Y + source.Height; var above = target.Y + target.Height < source.Y;
        var right = target.X > source.X + source.Width; var left = target.X + target.Width < source.X;
        if (!(below || above) || !(right || left)) yield break;
        var sourceVertical = below ? TopologyEdgePort.Bottom : TopologyEdgePort.Top;
        var sourceHorizontal = right ? TopologyEdgePort.Right : TopologyEdgePort.Left;
        var targetVertical = below ? TopologyEdgePort.Top : TopologyEdgePort.Bottom;
        var targetHorizontal = right ? TopologyEdgePort.Left : TopologyEdgePort.Right;
        // A caption under an actor or tile owns that node's bottom side, so a leg may not leave or enter through it.
        var sourceBottomFree = !CaptionBelow(source); var targetBottomFree = !CaptionBelow(target);
        var start = BoundaryPoint(source, CenterX(target), CenterY(target), sourceVertical, routingUnits);
        var end = BoundaryPoint(target, CenterX(source), CenterY(source), targetHorizontal, routingUnits);
        if ((below ? end.Y > start.Y : end.Y < start.Y) && (right ? start.X < end.X : start.X > end.X) && (above || sourceBottomFree) && Clear(new(start.X, end.Y)))
            yield return new RouteCandidate(SingleBendCorridor + "vertical", new List<ChartPoint> { start, new(start.X, end.Y), end });
        start = BoundaryPoint(source, CenterX(target), CenterY(target), sourceHorizontal, routingUnits);
        end = BoundaryPoint(target, CenterX(source), CenterY(source), targetVertical, routingUnits);
        if ((right ? end.X > start.X : end.X < start.X) && (below ? start.Y < end.Y : start.Y > end.Y) && (below || targetBottomFree) && Clear(new(end.X, start.Y)))
            yield return new RouteCandidate(SingleBendCorridor + "horizontal", new List<ChartPoint> { start, new(end.X, start.Y), end });

        // Obstacle scoring accepts a leg that grazes a card's border; a single-bend route must keep a lane's clearance
        // from every other card, or it reads as part of that card's outline.
        bool Clear(ChartPoint corner) {
            var clearance = EdgePortClearance * routingUnits;
            foreach (var node in chart.Nodes) {
                if (ReferenceEquals(node, source) || ReferenceEquals(node, target) || node.Id == source.Id || node.Id == target.Id
                    || IsRouteTransparent(node, chart.RenderOptions ?? new TopologyRenderOptions())) continue;
                var box = NodeRouteBox(chart, node).Expand(clearance);
                if (SegmentEnters(start, corner, box) || SegmentEnters(corner, end, box)) return false;
            }
            return true;
        }

        bool CaptionBelow(TopologyNode node) => TopologyNodeShapeGeometry.IsActor(node) || CaptionBox(chart, node).Height > .5;
    }

    private const double EdgePortClearance = 10;

    private static bool SegmentEnters(ChartPoint a, ChartPoint b, RouteBox box) =>
        Math.Max(a.X, b.X) > box.Left && Math.Min(a.X, b.X) < box.Right && Math.Max(a.Y, b.Y) > box.Top && Math.Min(a.Y, b.Y) < box.Bottom;

    private static TopologyEdgePort BoundarySide(TopologyNode node, ChartPoint point, double routingUnits = 1) {
        var horizontal = Math.Abs(point.X - CenterX(node)) / (node.Width / 2 + 7 * routingUnits);
        var vertical = Math.Abs(point.Y - CenterY(node)) / (node.Height / 2 + 7 * routingUnits);
        return horizontal >= vertical ? point.X < CenterX(node) ? TopologyEdgePort.Left : TopologyEdgePort.Right
            : point.Y < CenterY(node) ? TopologyEdgePort.Top : TopologyEdgePort.Bottom;
    }

    private static int EndpointAttachmentFailures(IReadOnlyList<ChartPoint> points, TopologyNode source, TopologyNode target) =>
        EndpointAttachmentFailure(points, true, new ChartRect(source.X, source.Y, source.Width, source.Height)) +
        EndpointAttachmentFailure(points, false, new ChartRect(target.X, target.Y, target.Width, target.Height));

    // An endpoint on the border also "reaches" its card from inside. The terminal leg must arrive from the
    // outer side of the half it lands in and must not slide along the border it ends on; otherwise its marker
    // is drawn inside the card and hidden by the card's fill.
    private static int EndpointAttachmentFailure(IReadOnlyList<ChartPoint> points, bool fromStart, ChartRect node) {
        if (!TopologyLayoutDiagnostics.RouteEndPointsAtNode(points, fromStart, node)) return 1;
        var endIndex = fromStart ? 0 : points.Count - 1;
        var step = fromStart ? 1 : -1;
        var index = endIndex + step;
        while (index + step >= 0 && index + step < points.Count && Distance(points[index], points[endIndex]) < 0.01) index += step;
        var end = points[endIndex];
        var previous = points[index];
        var vertical = Math.Abs(end.X - previous.X) < 0.01;
        var horizontal = Math.Abs(end.Y - previous.Y) < 0.01;
        var centerX = node.Left + node.Width / 2;
        var centerY = node.Top + node.Height / 2;
        if (vertical && !horizontal) {
            if (end.X <= node.Left + 1 || end.X >= node.Right - 1) return 1;
            if (previous.Y < end.Y ? end.Y > centerY : end.Y < centerY) return 1;
        } else if (horizontal && !vertical) {
            if (end.Y <= node.Top + 1 || end.Y >= node.Bottom - 1) return 1;
            if (previous.X < end.X ? end.X > centerX : end.X < centerX) return 1;
        }

        return 0;
    }

    public static TopologyRouteDiagnostics Diagnose(TopologyChart chart, TopologyEdge edge, IReadOnlyDictionary<string, TopologyNode> nodes, RouteScene? scene = null) {
        if (!nodes.ContainsKey(edge.SourceNodeId) || !nodes.ContainsKey(edge.TargetNodeId)) return new TopologyRouteDiagnostics(edge.Routing.ToString(), "missing-node", 0, 0, 0, 0, 0, 0, "missing-node");
        // Only obstacle routing chooses a corridor and candidate count. Other routes have a
        // fixed profile, so do not calculate diagnostics that the rendered route replaces below.
        TopologyRouteDiagnostics? plannedDiagnostics = edge.PathGeometry == null && edge.Waypoints.Count == 0 && edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal
            ? Route(chart, edge, nodes[edge.SourceNodeId], nodes[edge.TargetNodeId], EdgeRouteLane(chart, edge)).Diagnostics
            : null;
        var strategy = edge.PathGeometry != null ? "AuthoredPath" : plannedDiagnostics?.Strategy ?? (edge.Waypoints.Count > 0 ? "ManualWaypoints" : edge.Routing.ToString());
        var points = EdgePoints(chart, edge, nodes);
        var renderedPoints = RenderedEdgeSamplePoints(chart, edge, nodes, points);
        var includeCaptions = edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal && edge.Waypoints.Count == 0;
        var obstacles = scene == null ? RouteObstacles(chart, edge.SourceNodeId, edge.TargetNodeId, edge, includeCaptions) : scene.Obstacles(edge, includeCaptions);
        var obstacleHits = RouteObstacleHits(renderedPoints, obstacles);
        var routeOverlap = scene == null ? RouteOverlapScore(renderedPoints, RouteSegments(chart, edge)) : scene.Overlap(renderedPoints, edge);
        var labelHits = LabelObstacleHits(renderedPoints, edge, obstacles, chart.TextMeasurement, chart.RenderOptions?.IncludeEdgeLabels != false, chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1);
        return new TopologyRouteDiagnostics(
            strategy,
            edge.PathGeometry != null ? "authored-path" : plannedDiagnostics?.Corridor ?? (edge.Waypoints.Count > 0 ? "manual-waypoints" : "default"),
            Math.Max(0, renderedPoints.Count - 1),
            obstacles.Count,
            obstacleHits,
            labelHits,
            routeOverlap,
            plannedDiagnostics?.CandidateCount ?? 1,
            FallbackReason(strategy, obstacleHits, labelHits, routeOverlap));
    }

    private static TopologyRoutePlan BuildPlan(string strategy, string corridor, List<ChartPoint> points, List<RouteBox> obstacles, RouteSegmentSet existingSegments, TopologyEdge edge, int candidateCount, TextMeasurementContext? measurement, bool includeLabels, double labelScale) {
        var obstacleHits = RouteObstacleHits(points, obstacles);
        var routeOverlap = RouteOverlapScore(points, existingSegments);
        var labelHits = LabelObstacleHits(points, edge, obstacles, measurement, includeLabels, labelScale);
        return new TopologyRoutePlan(points, new TopologyRouteDiagnostics(strategy, corridor, Math.Max(0, points.Count - 1), obstacles.Count, obstacleHits, labelHits, routeOverlap, candidateCount, FallbackReason(strategy, obstacleHits, labelHits, routeOverlap)));
    }

    private static double RouteScore(TopologyRoutePlan plan, TopologyEdge edge, bool readable, RouteBox sourceCaption, RouteBox targetCaption, double routingUnits = 1) {
        if (routingUnits != 1) return CaptionEndpointHits(plan.Points, sourceCaption, targetCaption) * 150000
            + plan.Diagnostics.ObstacleHits * 100000 + plan.Diagnostics.LabelObstacleHits * 30000
            + PortExitPenalty(plan.Points, edge, readable, sourceCaption.Height > .5 * routingUnits, targetCaption.Height > .5 * routingUnits)
            + plan.Diagnostics.RouteOverlapScore / routingUnits * 220 + Math.Max(0, plan.Points.Count - 2) * 80 + RouteLength(plan.Points) / routingUnits;
        return CaptionEndpointHits(plan.Points, sourceCaption, targetCaption) * 150000 +
            plan.Diagnostics.ObstacleHits * 100000 +
            plan.Diagnostics.LabelObstacleHits * 30000 +
            PortExitPenalty(plan.Points, edge, readable, sourceCaption.Height > 0.5, targetCaption.Height > 0.5) +
            plan.Diagnostics.RouteOverlapScore * 220 +
            Math.Max(0, plan.Points.Count - 2) * 80 +
            RouteLength(plan.Points);
    }

    private static double PortExitPenalty(IReadOnlyList<ChartPoint> points, TopologyEdge edge, bool readable, bool sourceHasCaption, bool targetHasCaption) {
        var sourcePort = readable && (edge.LayoutInference & TopologyEdgeLayoutInference.SourcePort) != 0 ||
                         edge.SourcePort == TopologyEdgePort.Bottom && sourceHasCaption
            ? TopologyEdgePort.Auto : edge.SourcePort;
        var targetPort = readable && (edge.LayoutInference & TopologyEdgeLayoutInference.TargetPort) != 0 ||
                         edge.TargetPort == TopologyEdgePort.Bottom && targetHasCaption
            ? TopologyEdgePort.Auto : edge.TargetPort;
        var penalty = PortSegmentPenalty(sourcePort, points, 0, 1, true);
        penalty += PortSegmentPenalty(targetPort, points, points.Count - 1, points.Count - 2, false);
        return penalty;
    }

    private static RouteBox CaptionBox(TopologyChart chart, TopologyNode node) {
        var box = NodeRouteBox(chart, node);
        return new RouteBox(box.Left, node.Y + node.Height, box.Right, box.Bottom);
    }

    private static int CaptionEndpointHits(IReadOnlyList<ChartPoint> points, RouteBox sourceCaption, RouteBox targetCaption) {
        if (points.Count < 2) return 0;
        var sourceHit = false;
        var targetHit = false;
        for (var i = 0; i + 1 < points.Count; i++) {
            if (sourceCaption.Height > 0.5 && sourceCaption.Intersects(points[i], points[i + 1])) sourceHit = true;
            if (targetCaption.Height > 0.5 && targetCaption.Intersects(points[i], points[i + 1])) targetHit = true;
        }
        return (sourceHit ? 1 : 0) + (targetHit ? 1 : 0);
    }

    private static double PortSegmentPenalty(TopologyEdgePort port, IReadOnlyList<ChartPoint> points, int edgeIndex, int adjacentIndex, bool leaving) {
        if (port == TopologyEdgePort.Auto || points.Count < 2) return 0;
        var edge = points[edgeIndex];
        var adjacent = points[adjacentIndex];
        var dx = leaving ? adjacent.X - edge.X : edge.X - adjacent.X;
        var dy = leaving ? adjacent.Y - edge.Y : edge.Y - adjacent.Y;
        var compatible = leaving
            ? port switch {
                TopologyEdgePort.Left => dx < -0.0001 && Math.Abs(dy) < 0.0001,
                TopologyEdgePort.Right => dx > 0.0001 && Math.Abs(dy) < 0.0001,
                TopologyEdgePort.Top => dy < -0.0001 && Math.Abs(dx) < 0.0001,
                TopologyEdgePort.Bottom => dy > 0.0001 && Math.Abs(dx) < 0.0001,
                _ => true
            }
            : port switch {
                TopologyEdgePort.Left => dx > 0.0001 && Math.Abs(dy) < 0.0001,
                TopologyEdgePort.Right => dx < -0.0001 && Math.Abs(dy) < 0.0001,
                TopologyEdgePort.Top => dy > 0.0001 && Math.Abs(dx) < 0.0001,
                TopologyEdgePort.Bottom => dy < -0.0001 && Math.Abs(dx) < 0.0001,
                _ => true
            };
        return compatible ? 0 : 100000;
    }

    private static string FallbackReason(string strategy, int obstacleHits, int labelHits, double routeOverlap) {
        if (string.Equals(strategy, "ManualWaypoints", StringComparison.Ordinal)) return "manual-waypoints";
        if (!string.Equals(strategy, "ObstacleAvoidingOrthogonal", StringComparison.Ordinal)) return "not-obstacle-aware";
        if (obstacleHits <= 0 && labelHits <= 0 && routeOverlap <= 0.0001) return "none";
        if (obstacleHits > 0) return "best-effort-obstacle";
        if (labelHits > 0) return "best-effort-label";
        return "best-effort-overlap";
    }

    private static List<ChartPoint>? AlignedEndpointRoute(TopologyNode source, TopologyNode target, TopologyEdge edge, double routingUnits = 1) {
        if (edge.SourcePort != TopologyEdgePort.Auto || edge.TargetPort != TopologyEdgePort.Auto) return null;
        var tolerance = 12 * routingUnits;
        var sourceCenterX = CenterX(source);
        var sourceCenterY = CenterY(source);
        var targetCenterX = CenterX(target);
        var targetCenterY = CenterY(target);
        if (Math.Abs(sourceCenterX - targetCenterX) <= tolerance && Math.Abs(sourceCenterY - targetCenterY) > Math.Max(source.Height, target.Height)) {
            var minX = Math.Max(source.X + 10 * routingUnits, target.X + 10 * routingUnits);
            var maxX = Math.Min(source.X + source.Width - 10 * routingUnits, target.X + target.Width - 10 * routingUnits);
            if (minX > maxX) return null;
            var sharedX = Clamp((sourceCenterX + targetCenterX) / 2, minX, maxX);
            if (targetCenterY >= sourceCenterY) return new List<ChartPoint> { new(sharedX, source.Y + source.Height + 7 * routingUnits), new(sharedX, target.Y - 7 * routingUnits) };
            return new List<ChartPoint> { new(sharedX, source.Y - 7 * routingUnits), new(sharedX, target.Y + target.Height + 7 * routingUnits) };
        }

        if (Math.Abs(sourceCenterY - targetCenterY) <= tolerance && Math.Abs(sourceCenterX - targetCenterX) > Math.Max(source.Width, target.Width)) {
            var minY = Math.Max(source.Y + 10 * routingUnits, target.Y + 10 * routingUnits);
            var maxY = Math.Min(source.Y + source.Height - 10 * routingUnits, target.Y + target.Height - 10 * routingUnits);
            if (minY > maxY) return null;
            var sharedY = Clamp((sourceCenterY + targetCenterY) / 2, minY, maxY);
            if (targetCenterX >= sourceCenterX) return new List<ChartPoint> { new(source.X + source.Width + 7 * routingUnits, sharedY), new(target.X - 7 * routingUnits, sharedY) };
            return new List<ChartPoint> { new(source.X - 7 * routingUnits, sharedY), new(target.X + target.Width + 7 * routingUnits, sharedY) };
        }

        return null;
    }

    // Obstacle-avoiding routes also keep clear of tile captions; fixed and manual routes are scored against the cards only.
    // Planned routes are not scored against other edges' labels: those are placed on their routes afterwards.
    private static List<RouteBox> RouteObstacles(TopologyChart chart, string sourceNodeId, string targetNodeId, TopologyEdge routedEdge, bool includeCaptions = false, bool includeLabels = true, IReadOnlyList<ChartRect>? additionalCaptionObstacles = null, double routingUnits = 1) {
        var nodePadding = 10 * routingUnits;
        var obstacles = NodeObstacles(chart, includeCaptions, nodePadding)
            .Where(node => !string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal) && !string.Equals(node.Id, targetNodeId, StringComparison.Ordinal))
            .Select(node => node.Box).ToList();

        if (additionalCaptionObstacles != null) foreach (var caption in additionalCaptionObstacles)
            obstacles.Add(new RouteBox(caption.Left, caption.Top, caption.Right, caption.Bottom).Expand(nodePadding));

        obstacles.AddRange(GroupHeaderObstacles(chart, nodePadding));
        // A route keeps out of a region that holds neither of its ends, rather than cutting through its shell.
        // An end drawn over a region it does not belong to (authored geometry) still has to reach inside it.
        if (chart.Groups.Count > 0) obstacles.AddRange(ForeignRegions(chart, sourceNodeId, targetNodeId));

        if (!includeLabels) return obstacles;
        foreach (var label in EstimatedLabelBoxes(chart, routedEdge)) obstacles.Add(label.Box.Expand(4 * routingUnits));
        return obstacles;
    }

    private static IEnumerable<(string Id, RouteBox Box)> NodeObstacles(TopologyChart chart, bool includeCaptions, double padding) {
        var options = chart.RenderOptions ?? new TopologyRenderOptions();
        return chart.Nodes.Where(node => !IsRouteTransparent(node, options))
            .Select(node => (node.Id, (includeCaptions ? NodeRouteBox(chart, node) : new RouteBox(node.X, node.Y, node.X + node.Width, node.Y + node.Height)).Expand(padding)));
    }

    private static IEnumerable<RouteBox> GroupHeaderObstacles(TopologyChart chart, double padding) {
        foreach (var group in chart.Groups) {
            foreach (var header in TopologyGroupHeader.LayoutParts(chart, group, chart.RenderOptions ?? new TopologyRenderOptions()))
                if (header.Width > 0 && header.Height > 0) yield return new RouteBox(header.Left, header.Top, header.Right, header.Bottom).Expand(padding);
        }
    }

    private static IEnumerable<RouteBox> ForeignRegions(TopologyChart chart, string sourceNodeId, string targetNodeId) {
        var ends = chart.Nodes.Where(node => node.Id == sourceNodeId || node.Id == targetNodeId).ToArray();
        var sourceGroups = GroupChain(chart, sourceNodeId);
        var targetGroups = GroupChain(chart, targetNodeId);
        foreach (var group in chart.Groups) {
            if (group.Width <= 0 || group.Height <= 0 || sourceGroups.Contains(group.Id) || targetGroups.Contains(group.Id)
                || ends.Any(node => node.X < group.X + group.Width && node.X + node.Width > group.X && node.Y < group.Y + group.Height && node.Y + node.Height > group.Y)) continue;
            yield return new RouteBox(group.X, group.Y, group.X + group.Width, group.Y + group.Height);
        }
    }

    /// <summary>The group an endpoint belongs to and every group around it; a group endpoint starts with itself.</summary>
    private static List<string> GroupChain(TopologyChart chart, string endpointId) {
        var chain = new List<string>();
        var current = chart.Nodes.FirstOrDefault(node => node.Id == endpointId) is { } node ? node.GroupId : endpointId;
        for (var depth = 0; current != null && depth <= chart.Groups.Count; depth++) {
            chain.Add(current);
            current = chart.Groups.FirstOrDefault(group => group.Id == current)?.ParentGroupId;
        }
        return chain;
    }

    internal static bool SpreadingIntroducesObstacle(TopologyChart chart, TopologyEdge edge, TopologyNode source,
        TopologyNode target, IReadOnlyList<ChartPoint> original, IReadOnlyList<ChartPoint> spread) {
        // A route may already touch an obstacle's search padding without touching the actual card.
        // Still reject an endpoint move that crosses the card itself.
        foreach (var node in chart.Nodes) {
            if (node.Id == source.Id || node.Id == target.Id || IsRouteTransparent(node, chart.RenderOptions ?? new TopologyRenderOptions())) continue;
            var card = NodeRouteBox(chart, node);
            if (!IntersectsRoute(original, card) && IntersectsRoute(spread, card)) return true;
        }
        var obstacles = RouteObstacles(chart, source.Id, target.Id, edge, includeCaptions: true);
        var sourceCaption = CaptionBox(chart, source);
        var targetCaption = CaptionBox(chart, target);
        if (sourceCaption.Height > 0.5) obstacles.Add(sourceCaption);
        if (targetCaption.Height > 0.5) obstacles.Add(targetCaption);
        return obstacles.Any(box => !IntersectsRoute(original, box) && IntersectsRoute(spread, box));
    }

    /// <summary>Reroutes automatic orthogonal edges whose plain path would run behind a card and seem to end there.</summary>
    internal static void AvoidUnrelatedNodes(TopologyChart chart) {
        var options = chart.RenderOptions ?? new TopologyRenderOptions();
        var nodes = chart.Nodes.GroupBy(node => node.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var cards = chart.Nodes.Where(node => !IsRouteTransparent(node, options)).Select(node => (node.Id, Box: NodeRouteBox(chart, node))).ToArray();
        foreach (var edge in chart.Edges) {
            if (edge.Routing != TopologyEdgeRouting.Orthogonal || edge.Waypoints.Count > 0 || edge.PathGeometry != null
                || !nodes.TryGetValue(edge.SourceNodeId, out var source) || !nodes.TryGetValue(edge.TargetNodeId, out var target)) continue;
            var points = BasicEdgePoints(source, target, edge);
            if (!cards.Any(card => card.Id != source.Id && card.Id != target.Id && IntersectsRoute(points, card.Box))) continue;
            // The painted route includes the clearance steps that follow the corridor search.
            edge.Routing = TopologyEdgeRouting.ObstacleAvoidingOrthogonal;
            points = NormalizePoints(EdgePoints(chart, edge, nodes));
            if (points.Count < 3 || cards.Any(card => card.Id != source.Id && card.Id != target.Id && IntersectsRoute(points, card.Box))) continue;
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

    private static bool IntersectsRoute(IReadOnlyList<ChartPoint> points, RouteBox box) {
        for (var i = 0; i + 1 < points.Count; i++)
            if (box.Intersects(points[i], points[i + 1])) return true;
        return false;
    }

    // Tile captions are drawn below the card, so routes treat them as part of it.
    private static RouteBox NodeRouteBox(TopologyChart chart, TopologyNode node) {
        var bounds = TopologyNodeFootprint.RouteBounds(chart, node);
        return new RouteBox(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    /// <summary>Hidden nodes draw nothing and artwork nodes are backdrops, so routes may pass over either.</summary>
    internal static bool IsRouteTransparent(TopologyNode node, TopologyRenderOptions options) =>
        IsRouteBackdropArtwork(node) || EffectiveNodeDisplayMode(node, options) == TopologyNodeDisplayMode.Hidden;

    private static bool IsRouteBackdropArtwork(TopologyNode node) {
        return !TopologyExternalCaption.HasPolicy(node)
            && (node.DisplayMode == TopologyNodeDisplayMode.Artwork || (!node.DisplayMode.HasValue && HasRenderableNodeArtwork(node)));
    }

    private static IEnumerable<(TopologyEdge Edge, RouteBox Box)> EstimatedLabelBoxes(TopologyChart chart, TopologyEdge? routedEdge) {
        if (chart.RenderOptions?.IncludeEdgeLabels == false) yield break;
        var nodes = TopologyGroupEndpoints.ResolveShared(chart);
        foreach (var edge in chart.Edges) {
            if (ReferenceEquals(edge, routedEdge)) continue;
            if (!nodes.ContainsKey(edge.SourceNodeId) || !nodes.ContainsKey(edge.TargetNodeId)) continue;
            var label = edge.Label ?? string.Empty;
            var secondary = edge.SecondaryLabel ?? string.Empty;
            var tertiary = edge.TertiaryLabel ?? string.Empty;
            if (string.IsNullOrWhiteSpace(label) && string.IsNullOrWhiteSpace(secondary) && string.IsNullOrWhiteSpace(tertiary)) continue;

            IReadOnlyList<ChartPoint> points = edge.Routing == TopologyEdgeRouting.Curved
                ? RenderedEdgeSamplePoints(chart, edge, nodes, EdgePoints(chart, edge, nodes))
                : ReadOnlyEdgePoints(nodes[edge.SourceNodeId], nodes[edge.TargetNodeId], edge);
            var center = EdgeLabelPoint(points);
            var lineCount = (string.IsNullOrWhiteSpace(label) ? 0 : 1) + (string.IsNullOrWhiteSpace(secondary) ? 0 : 1) + (string.IsNullOrWhiteSpace(tertiary) ? 0 : 1);
            var scale = chart.RenderOptions?.ResolvedEdgeLabelScale ?? 1;
            var width = EdgeLabelTextWidth(label, secondary, tertiary, chart.TextMeasurement, scale);
            var height = (lineCount <= 1 ? 22 : lineCount == 2 ? 38 : 52) * scale;
            yield return (edge, RouteBox.FromCenter(center.X, center.Y, width, height));
        }
    }

    // Terminal legs that meet the routed edge at a shared card are fanned apart after routing, so they do not
    // make a straight approach look crowded when the corridor search compares candidates.
    private static RouteSegmentSet RouteSegments(TopologyChart chart, TopologyEdge routedEdge, bool allowDensePlan = true, bool sharedTerminalsFanOut = false) {
        var nodes = TopologyGroupEndpoints.ResolveShared(chart);
        var segments = new RouteSegmentSet.Builder(chart.Edges.Count);
        var plan = allowDensePlan ? TopologyDenseRoutePlanner.Plan(chart) : null;
        foreach (var edge in chart.Edges) {
            if (ReferenceEquals(edge, routedEdge)) continue;
            if (!nodes.ContainsKey(edge.SourceNodeId) || !nodes.ContainsKey(edge.TargetNodeId)) continue;
            var points = ComparedRoute(chart, edge, nodes, plan);
            // Edges between the same two cards are parallel routes, not a fan, and still have to stay apart.
            var fans = sharedTerminalsFanOut && !(SharesEndpoint(routedEdge, edge.SourceNodeId) && SharesEndpoint(routedEdge, edge.TargetNodeId));
            var skipFirst = fans && SharesEndpoint(routedEdge, edge.SourceNodeId);
            var skipLast = fans && SharesEndpoint(routedEdge, edge.TargetNodeId);
            segments.Add(points, skipFirst, skipLast);
        }

        return segments.Build();

        static bool SharesEndpoint(TopologyEdge routed, string nodeId) =>
            string.Equals(routed.SourceNodeId, nodeId, StringComparison.Ordinal) || string.Equals(routed.TargetNodeId, nodeId, StringComparison.Ordinal);
    }

    // Every edge is scored against every other edge, so a planned route is read in place instead of copied.
    private static IReadOnlyList<ChartPoint> ReadOnlyEdgePoints(TopologyNode source, TopologyNode target, TopologyEdge edge) =>
        edge.HasRouteEnds ? edge.Waypoints : BasicEdgePoints(source, target, edge);

    /// <summary>The route another edge is scored against: its curve, its place in the dense plan, or its own profile.</summary>
    private static IReadOnlyList<ChartPoint> ComparedRoute(TopologyChart chart, TopologyEdge edge, IReadOnlyDictionary<string, TopologyNode> nodes,
        IReadOnlyDictionary<TopologyEdge, List<ChartPoint>?>? plan) {
        return edge.Routing == TopologyEdgeRouting.Curved
            ? RenderedEdgeSamplePoints(chart, edge, nodes, EdgePoints(chart, edge, nodes))
            : plan != null && plan.TryGetValue(edge, out var plannedPoints) && plannedPoints != null ? plannedPoints : ReadOnlyEdgePoints(nodes[edge.SourceNodeId], nodes[edge.TargetNodeId], edge);
    }

    private static List<ChartPoint> BasicEdgePoints(TopologyNode source, TopologyNode target, TopologyEdge edge) {
        if (edge.HasRouteEnds) return new List<ChartPoint>(edge.Waypoints);
        if (edge.Waypoints.Count > 0) return EdgePoints(source, target, edge.Waypoints, edge.SourcePort, edge.TargetPort);
        var routing = edge.Routing == TopologyEdgeRouting.ObstacleAvoidingOrthogonal ? TopologyEdgeRouting.Orthogonal : edge.Routing;
        return EdgePoints(source, target, routing, edge.SourcePort, edge.TargetPort, edge.RouteLane);
    }

    private static int RouteObstacleHits(IReadOnlyList<ChartPoint> points, List<RouteBox> obstacles) {
        var hits = 0;
        for (var i = 0; i < points.Count - 1; i++) {
            var start = points[i]; var end = points[i + 1];
            double left = Math.Min(start.X, end.X), right = Math.Max(start.X, end.X), top = Math.Min(start.Y, end.Y), bottom = Math.Max(start.Y, end.Y);
            for (var index = 0; index < obstacles.Count; index++) {
                var obstacle = obstacles[index];
                // Nearly every box of a large diagram is nowhere near one leg of a route.
                if (right < obstacle.Left || left > obstacle.Right || bottom < obstacle.Top || top > obstacle.Bottom) continue;
                if (obstacle.Intersects(start, end)) hits++;
            }
        }

        return hits;
    }

    private static int LabelObstacleHits(IReadOnlyList<ChartPoint> points, TopologyEdge edge, IReadOnlyList<RouteBox> obstacles, TextMeasurementContext? measurement, bool includeLabels, double scale) {
        if (!includeLabels) return 0;
        if (string.IsNullOrWhiteSpace(edge.Label) && string.IsNullOrWhiteSpace(edge.SecondaryLabel) && string.IsNullOrWhiteSpace(edge.TertiaryLabel)) return 0;
        var center = EdgeLabelPoint(points);
        var lineCount = (string.IsNullOrWhiteSpace(edge.Label) ? 0 : 1) + (string.IsNullOrWhiteSpace(edge.SecondaryLabel) ? 0 : 1) + (string.IsNullOrWhiteSpace(edge.TertiaryLabel) ? 0 : 1);
        var label = RouteBox.FromCenter(center.X, center.Y, EdgeLabelTextWidth(edge.Label, edge.SecondaryLabel, edge.TertiaryLabel, measurement, scale), (lineCount <= 1 ? 22 : lineCount == 2 ? 38 : 52) * scale);
        return obstacles.Count(obstacle => label.OverlapArea(obstacle) > 0);
    }

    private static double RouteOverlapScore(IReadOnlyList<ChartPoint> points, RouteSegmentSet existingSegments) {
        var score = 0.0;
        for (var i = 0; i < points.Count - 1; i++) score = existingSegments.AddOverlap(score, new RouteSegment(points[i], points[i + 1]));

        return score;
    }

    private static double RouteLength(IReadOnlyList<ChartPoint> points) {
        var length = 0.0;
        for (var i = 0; i < points.Count - 1; i++) length += Distance(points[i], points[i + 1]);
        return length;
    }

    private static string RouteKey(IReadOnlyList<ChartPoint> points) => string.Join(";", points.Select(point => F(point.X) + "," + F(point.Y)));

    private static ChartPoint BoundaryPoint(TopologyNode node, double towardX, double towardY, TopologyEdgePort port, double routingUnits = 1) {
        if (node.Shape.HasValue) {
            // Explicit note routing units already include the captured projection. The original-contour
            // owner projects its gap once; ordinary graph calls retain the exact incumbent unit-one path.
            return TopologyNodeShapeGeometry.BoundaryPoint(node, towardX, towardY, port, RoutingContourGap(node, routingUnits));
        }
        var centerX = CenterX(node);
        var centerY = CenterY(node);
        var edgeEndpointGap = 7 * routingUnits;
        if (port != TopologyEdgePort.Auto) {
            return port switch {
                TopologyEdgePort.Top => new ChartPoint(centerX, node.Y - edgeEndpointGap),
                TopologyEdgePort.Right => new ChartPoint(node.X + node.Width + edgeEndpointGap, centerY),
                TopologyEdgePort.Bottom => new ChartPoint(centerX, node.Y + node.Height + edgeEndpointGap),
                TopologyEdgePort.Left => new ChartPoint(node.X - edgeEndpointGap, centerY),
                _ => new ChartPoint(centerX, centerY)
            };
        }

        var dx = towardX - centerX;
        var dy = towardY - centerY;
        if (Math.Abs(dx) < 0.000001 && Math.Abs(dy) < 0.000001) return new ChartPoint(centerX, centerY);

        var scaleX = Math.Abs(dx) < 0.000001 ? double.PositiveInfinity : (node.Width / 2 + edgeEndpointGap) / Math.Abs(dx);
        var scaleY = Math.Abs(dy) < 0.000001 ? double.PositiveInfinity : (node.Height / 2 + edgeEndpointGap) / Math.Abs(dy);
        var scale = Math.Min(scaleX, scaleY);
        return new ChartPoint(centerX + dx * scale, centerY + dy * scale);
    }

    private static double Clamp(double value, double min, double max) => Math.Min(max, Math.Max(min, value));

    private static double Distance(ChartPoint a, ChartPoint b) {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private readonly struct RouteCandidate {
        public RouteCandidate(string corridor, List<ChartPoint> points) {
            Corridor = corridor;
            Points = points;
        }

        public string Corridor { get; }

        public List<ChartPoint> Points { get; }
    }

    private readonly struct RouteCorridor {
        public RouteCorridor(string name, double value) {
            Name = name;
            Value = value;
        }

        public string Name { get; }

        public double Value { get; }
    }

    internal readonly struct RouteBox {
        public RouteBox(double left, double top, double right, double bottom) {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        public double Left { get; }

        public double Top { get; }

        public double Right { get; }

        public double Bottom { get; }

        public double Width => Right - Left;

        public double Height => Bottom - Top;

        public static RouteBox FromCenter(double centerX, double centerY, double width, double height) =>
            new(centerX - width / 2, centerY - height / 2, centerX + width / 2, centerY + height / 2);

        public RouteBox Expand(double padding) => new(Left - padding, Top - padding, Right + padding, Bottom + padding);

        public double OverlapArea(RouteBox other) {
            var width = Math.Max(0, Math.Min(Right, other.Right) - Math.Max(Left, other.Left));
            var height = Math.Max(0, Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top));
            return width * height;
        }

        public bool Intersects(ChartPoint start, ChartPoint end) {
            if (Math.Abs(start.Y - end.Y) < 0.0001) {
                var left = Math.Min(start.X, end.X);
                var right = Math.Max(start.X, end.X);
                return start.Y >= Top && start.Y <= Bottom && right >= Left && left <= Right;
            }

            if (Math.Abs(start.X - end.X) < 0.0001) {
                var top = Math.Min(start.Y, end.Y);
                var bottom = Math.Max(start.Y, end.Y);
                return start.X >= Left && start.X <= Right && bottom >= Top && top <= Bottom;
            }

            return SegmentIntersectsBounds(start, end);
        }

        private bool SegmentIntersectsBounds(ChartPoint start, ChartPoint end) {
            if (PointInside(start) || PointInside(end)) return true;
            return SegmentsIntersect(start, end, new ChartPoint(Left, Top), new ChartPoint(Right, Top)) ||
                SegmentsIntersect(start, end, new ChartPoint(Right, Top), new ChartPoint(Right, Bottom)) ||
                SegmentsIntersect(start, end, new ChartPoint(Right, Bottom), new ChartPoint(Left, Bottom)) ||
                SegmentsIntersect(start, end, new ChartPoint(Left, Bottom), new ChartPoint(Left, Top));
        }

        private bool PointInside(ChartPoint point) => point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

        private static bool SegmentsIntersect(ChartPoint a, ChartPoint b, ChartPoint c, ChartPoint d) {
            var denominator = (b.X - a.X) * (d.Y - c.Y) - (b.Y - a.Y) * (d.X - c.X);
            if (Math.Abs(denominator) < 0.000001) return false;
            var ua = ((d.X - c.X) * (a.Y - c.Y) - (d.Y - c.Y) * (a.X - c.X)) / denominator;
            var ub = ((b.X - a.X) * (a.Y - c.Y) - (b.Y - a.Y) * (a.X - c.X)) / denominator;
            return ua >= 0 && ua <= 1 && ub >= 0 && ub <= 1;
        }
    }

    private readonly struct RouteSegment {
        public RouteSegment(ChartPoint start, ChartPoint end) {
            Start = start;
            End = end;
        }

        public ChartPoint Start { get; }

        public ChartPoint End { get; }

        public double OverlapScore(RouteSegment other) {
            if (Math.Abs(Start.Y - End.Y) < 0.0001 && Math.Abs(other.Start.Y - other.End.Y) < 0.0001 && Math.Abs(Start.Y - other.Start.Y) < 3) {
                return AxisOverlap(Start.X, End.X, other.Start.X, other.End.X);
            }

            if (Math.Abs(Start.X - End.X) < 0.0001 && Math.Abs(other.Start.X - other.End.X) < 0.0001 && Math.Abs(Start.X - other.Start.X) < 3) {
                return AxisOverlap(Start.Y, End.Y, other.Start.Y, other.End.Y);
            }

            return 0;
        }

        private static double AxisOverlap(double firstStart, double firstEnd, double secondStart, double secondEnd) {
            var firstMin = Math.Min(firstStart, firstEnd);
            var firstMax = Math.Max(firstStart, firstEnd);
            var secondMin = Math.Min(secondStart, secondEnd);
            var secondMax = Math.Max(secondStart, secondEnd);
            return Math.Max(0, Math.Min(firstMax, secondMax) - Math.Max(firstMin, secondMin));
        }
    }
}

internal readonly struct TopologyRoutePlan {
    public TopologyRoutePlan(List<ChartPoint> points, TopologyRouteDiagnostics diagnostics) {
        Points = points;
        Diagnostics = diagnostics;
    }

    public List<ChartPoint> Points { get; }

    public TopologyRouteDiagnostics Diagnostics { get; }
}

internal readonly struct TopologyRouteDiagnostics {
    public TopologyRouteDiagnostics(string strategy, string corridor, int segmentCount, int obstacleCount, int obstacleHits, int labelObstacleHits, double routeOverlapScore, int candidateCount, string fallbackReason) {
        Strategy = strategy;
        Corridor = corridor;
        SegmentCount = segmentCount;
        ObstacleCount = obstacleCount;
        ObstacleHits = obstacleHits;
        LabelObstacleHits = labelObstacleHits;
        RouteOverlapScore = routeOverlapScore;
        CandidateCount = candidateCount;
        FallbackReason = fallbackReason;
    }

    public string Strategy { get; }

    public string Corridor { get; }

    public int SegmentCount { get; }

    public int ObstacleCount { get; }

    public int ObstacleHits { get; }

    public int LabelObstacleHits { get; }

    public double RouteOverlapScore { get; }

    public int CandidateCount { get; }

    public string FallbackReason { get; }
}
