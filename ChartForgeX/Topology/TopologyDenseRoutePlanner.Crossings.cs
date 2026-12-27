using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyDenseRoutePlanner {
    private const int MaximumReroutes = 64;
    private const double SegmentReach = 3;

    // A boundary corridor can either keep its searched trunk or open inward lanes. Compare the completed native
    // plans, including bounded overlap repair: local lane clearance alone cannot predict the resulting crossings.
    private static void ArrangeLanes(Scene scene, List<Request> requests, List<PlannedRoute> routes,
        List<List<ChartPoint>> fixedRoutes, Dictionary<(TopologyNode Node, TopologyEdgePort Side), int> sideUse, GridBuffers buffers) {
        var boundary = routes.Any(route => route.Points.Any(point => Math.Abs(point.X - scene.Region.Left) < 0.01 ||
            Math.Abs(point.X - scene.Region.Right) < 0.01 || Math.Abs(point.Y - scene.Region.Top) < 0.01 || Math.Abs(point.Y - scene.Region.Bottom) < 0.01));
        var searched = boundary ? routes.Select(route => new List<ChartPoint>(route.Points)).ToList() : null;
        SeparateLanes(scene, routes, fixedRoutes);
        RepairLaneOverlaps(scene, requests, routes, fixedRoutes, sideUse, buffers);
        if (searched != null) {
            var preferred = routes.Select(route => route.Points).ToList();
            var before = PlanQuality(routes, fixedRoutes);
            for (var i = 0; i < routes.Count; i++) routes[i].Points = searched[i];
            SeparateLanes(scene, routes, fixedRoutes, keepBoundaryRuns: true);
            RepairLaneOverlaps(scene, requests, routes, fixedRoutes, sideUse, buffers, keepBoundaryRuns: true);
            var after = PlanQuality(routes, fixedRoutes);
            if (!(after.Shared < before.Shared - 0.01 || Math.Abs(after.Shared - before.Shared) <= 0.01 && after.Cost < before.Cost))
                for (var i = 0; i < routes.Count; i++) routes[i].Points = preferred[i];
        }

        ImproveSeparatedCrossings(scene, requests, routes, fixedRoutes, sideUse, buffers);
    }

    /// <summary>Rechecks the final separated routes against a fresh grid of their actual occupied corridors.</summary>
    private static void ImproveSeparatedCrossings(Scene scene, List<Request> requests, List<PlannedRoute> routes,
        List<List<ChartPoint>> fixedRoutes, Dictionary<(TopologyNode Node, TopologyEdgePort Side), int> sideUse, GridBuffers buffers) {
        if (TotalInteraction(routes, fixedRoutes).Crossings == 0) return;
        var occupied = fixedRoutes.Concat(routes.Select(route => route.Points)).ToList();
        // Repair grids reuse these buffers. The original search grid no longer owns them or describes the moved lanes.
        var grid = Grid.Create(scene, requests, occupied, buffers, preserveRouteCoordinates: true);
        if (grid == null) return;
        foreach (var points in occupied) grid.Record(points, 1);
        ImproveCrossings(scene, grid, routes, fixedRoutes, sideUse);
    }

    private static (double Shared, double Cost) PlanQuality(List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes) {
        var interaction = TotalInteraction(routes, fixedRoutes);
        var cost = routes.Sum(route => RouteLength(route.Points) + Math.Max(0, route.Points.Count - 2) * BendPenalty) +
            interaction.Crossings * CrossingCost + interaction.Shared * SharedRunCost;
        var shared = 0.0;
        foreach (var overlap in ResidualOverlaps(routes, fixedRoutes)) shared += overlap;
        return (shared, cost);
    }

    // A different search can leave a tight corridor whose lane pass cannot separate every route. Repair only that
    // observed residual, keeping the complete before/after geometry so a local reroute cannot worsen another pair.
    // Reassess the worst residual after each accepted change; rejected routes are retried only when that geometry changes.
    private static void RepairLaneOverlaps(Scene scene, List<Request> requests, List<PlannedRoute> routes,
        List<List<ChartPoint>> fixedRoutes, Dictionary<(TopologyNode Node, TopologyEdgePort Side), int> sideUse, GridBuffers buffers, bool keepBoundaryRuns = false) {
        var rejected = new HashSet<PlannedRoute>();
        var maximumAttempts = Math.Min(MaximumReroutes, routes.Count);
        // Both measures describe the current geometry, which only an accepted repair changes.
        double[]? overlaps = null;
        (int Crossings, double Shared)? current = null;
        for (var attempt = 0; attempt < maximumAttempts; attempt++) {
            overlaps ??= ResidualOverlaps(routes, fixedRoutes);
            var selected = routes.Select((item, index) => (Route: item, Index: index)).Where(item => !rejected.Contains(item.Route))
                .Select(item => new { item.Route, Overlap = overlaps[item.Index] })
                .Where(item => item.Overlap >= 6).OrderByDescending(item => item.Overlap).ThenBy(item => item.Route.Request.Order).FirstOrDefault();
            if (selected == null) break;
            var route = selected.Route;
            rejected.Add(route);
            var originals = routes.Select(item => new List<ChartPoint>(item.Points)).ToList();
            var before = current ??= TotalInteraction(routes, fixedRoutes);
            var occupied = fixedRoutes.Concat(routes.Where(item => !ReferenceEquals(item, route)).Select(item => item.Points)).ToList();
            var grid = Grid.Create(scene, requests, occupied, buffers);
            if (grid == null) continue;
            foreach (var points in occupied) grid.Record(points, 1);
            var candidate = Search(grid, route.Request, sideUse, sharedRunCost: 4);
            if (candidate == null || TouchesObstacle(scene, candidate)) continue;
            route.Points = candidate.Points;
            SeparateLanes(scene, routes, fixedRoutes, keepBoundaryRuns);
            var after = TotalInteraction(routes, fixedRoutes);
            // A few explicit crossings are easier to follow than a long overdrawn relationship. Keep that exchange
            // bounded: clear at least 6px of ambiguous corridor and introduce at most four crossings in a repair.
            if (after.Shared + 6 <= before.Shared && after.Crossings <= before.Crossings + 4) {
                rejected.Clear();
                overlaps = null;
                current = after;
                continue;
            }
            for (var i = 0; i < routes.Count; i++) routes[i].Points = originals[i];
        }
    }

    private static double[] ResidualOverlaps(List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes) {
        var boxes = new PlanBoxes(routes, fixedRoutes);
        var overlaps = new double[routes.Count];
        for (var index = 0; index < overlaps.Length; index++) overlaps[index] = ResidualOverlap(index, routes, fixedRoutes, boxes);
        return overlaps;
    }

    /// <summary>The corridor length one route shares with the others in stretches of at least 6px.</summary>
    private static double ResidualOverlap(int index, List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes, PlanBoxes boxes) {
        var route = routes[index];
        var overlap = 0.0;
        for (var other = 0; other < routes.Count; other++) {
            if (ReferenceEquals(routes[other], route) || Apart(boxes.Routes[index], boxes.Routes[other])) continue;
            var length = Overlap(route.Points, routes[other].Points).Shared;
            if (length >= 6) overlap += length;
        }
        for (var other = 0; other < fixedRoutes.Count; other++) {
            if (Apart(boxes.Routes[index], boxes.Fixed[other])) continue;
            var length = Overlap(route.Points, fixedRoutes[other]).Shared;
            if (length >= 6) overlap += length;
        }
        return overlap;
    }

    private static (int Crossings, double Shared) TotalInteraction(List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes) {
        var boxes = new PlanBoxes(routes, fixedRoutes);
        var crossings = 0;
        var shared = 0.0;
        for (var i = 0; i < routes.Count; i++) {
            for (var j = i + 1; j < routes.Count; j++) {
                if (Apart(boxes.Routes[i], boxes.Routes[j])) continue;
                var result = Overlap(routes[i].Points, routes[j].Points);
                crossings += result.Crossings;
                shared += result.Shared;
            }
            for (var j = 0; j < fixedRoutes.Count; j++) {
                if (Apart(boxes.Routes[i], boxes.Fixed[j])) continue;
                var result = Overlap(routes[i].Points, fixedRoutes[j]);
                crossings += result.Crossings;
                shared += result.Shared;
            }
        }
        return (crossings, shared);
    }

    private static PlannedRoute? FindRoute(Scene scene, Grid? grid, Request request,
        Dictionary<(TopologyNode Node, TopologyEdgePort Side), int> sideUse, List<PlannedRoute> planned, List<List<ChartPoint>> fixedRoutes) {
        var direct = Direct(scene, request, sideUse);
        if (grid == null || direct != null && Interaction(direct.Points, planned, fixedRoutes, null).Cost < 0.01) return direct;
        var searched = Search(grid, request, sideUse);
        if (searched == null) return direct;
        return direct != null && RouteCost(direct.Points, planned, fixedRoutes, null) <= RouteCost(searched.Points, planned, fixedRoutes, null) ? direct : searched;
    }

    /// <summary>
    /// Reconsiders crossing routes against the complete plan, with a fixed attempt budget. A replacement must reduce
    /// crossings, retain obstacle clearance and avoid increasing shared corridor length or excessive detours.
    /// </summary>
    private static void ImproveCrossings(Scene scene, Grid? grid, List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes,
        Dictionary<(TopologyNode Node, TopologyEdgePort Side), int> sideUse) {
        if (grid == null) return;
        var attempts = 0;
        // A search depends only on the other routes. Repeating one after none of them changed gives the same candidate,
        // which was either rejected or is the current route, so the attempt counts but the search is skipped.
        var changes = 0;
        var reviewed = new Dictionary<PlannedRoute, int>();
        for (var pass = 0; pass < 2 && attempts < MaximumReroutes; pass++) {
            var changed = false;
            var crowded = routes.Select(route => (Route: route, Quality: Interaction(route.Points, routes, fixedRoutes, route)))
                .Where(item => item.Quality.Crossings > 0).OrderByDescending(item => item.Quality.Crossings).ThenBy(item => item.Route.Request.Order).ToList();
            foreach (var item in crowded) {
                if (attempts++ >= MaximumReroutes) break;
                var route = item.Route;
                if (reviewed.TryGetValue(route, out var seen) && seen == changes) continue;
                var before = Interaction(route.Points, routes, fixedRoutes, route);
                grid.Record(route.Points, -1);
                var candidate = Search(grid, route.Request, sideUse);
                if (candidate != null && !TouchesObstacle(scene, candidate)) {
                    var after = Interaction(candidate.Points, routes, fixedRoutes, route);
                    if (after.Crossings < before.Crossings && after.Shared <= before.Shared + 0.01 &&
                        RouteLength(candidate.Points) <= RouteLength(route.Points) * 1.5 + 96) {
                        route.Points = candidate.Points;
                        changed = true;
                        changes++;
                    }
                }
                grid.Record(route.Points, 1);
                reviewed[route] = changes;
            }
            if (!changed) break;
        }
    }

    private static double RouteCost(List<ChartPoint> points, List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes, PlannedRoute? except) =>
        RouteLength(points) + Math.Max(0, points.Count - 2) * BendPenalty + Interaction(points, routes, fixedRoutes, except).Cost;

    private static double RouteLength(List<ChartPoint> points) {
        var length = 0.0;
        for (var i = 0; i + 1 < points.Count; i++) length += Length(points[i], points[i + 1]);
        return length;
    }

    private static (int Crossings, double Shared, double Cost) Interaction(List<ChartPoint> points,
        List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes, PlannedRoute? except) {
        var crossings = 0;
        var shared = 0.0;
        foreach (var route in routes) {
            if (ReferenceEquals(route, except)) continue;
            var result = Interaction(points, route.Points);
            crossings += result.Crossings;
            shared += result.Shared;
        }
        foreach (var route in fixedRoutes) {
            var result = Interaction(points, route);
            crossings += result.Crossings;
            shared += result.Shared;
        }
        return (crossings, shared, crossings * CrossingCost + shared * SharedRunCost);
    }

    private static (int Crossings, double Shared) Interaction(List<ChartPoint> first, List<ChartPoint> second) =>
        // Routes whose boxes are more than the 2 px sharing tolerance apart can neither cross nor share a corridor, and the
        // pairwise loop would add nothing but zeros; most pairs of a dense plan are like that.
        Apart(RouteBox.Of(first), RouteBox.Of(second)) ? (0, 0.0) : Overlap(first, second);

    private static (int Crossings, double Shared) Overlap(List<ChartPoint> first, List<ChartPoint> second) {
        HashSet<(long X, long Y)>? crossings = null;
        var shared = 0.0;
        for (var i = 0; i + 1 < first.Count; i++) {
            var a = first[i];
            var b = first[i + 1];
            // Segments more than the 2 px sharing tolerance apart neither share a corridor nor cross; the crossing
            // tolerance below reaches only a millionth of a segment's length past its ends.
            var left = Math.Min(a.X, b.X) - SegmentReach;
            var right = Math.Max(a.X, b.X) + SegmentReach;
            var top = Math.Min(a.Y, b.Y) - SegmentReach;
            var bottom = Math.Max(a.Y, b.Y) + SegmentReach;
            for (var j = 0; j + 1 < second.Count; j++) {
                var c = second[j];
                var d = second[j + 1];
                if (Math.Max(c.X, d.X) < left || Math.Min(c.X, d.X) > right || Math.Max(c.Y, d.Y) < top || Math.Min(c.Y, d.Y) > bottom) continue;
                if (Math.Abs(a.Y - b.Y) < 0.01 && Math.Abs(c.Y - d.Y) < 0.01 && Math.Abs(a.Y - c.Y) < 2)
                    shared += AxisOverlap(a.X, b.X, c.X, d.X);
                else if (Math.Abs(a.X - b.X) < 0.01 && Math.Abs(c.X - d.X) < 0.01 && Math.Abs(a.X - c.X) < 2)
                    shared += AxisOverlap(a.Y, b.Y, c.Y, d.Y);
                var denominator = (b.X - a.X) * (d.Y - c.Y) - (b.Y - a.Y) * (d.X - c.X);
                if (Math.Abs(denominator) < 1e-9) continue;
                var t = ((c.X - a.X) * (d.Y - c.Y) - (c.Y - a.Y) * (d.X - c.X)) / denominator;
                var u = ((c.X - a.X) * (b.Y - a.Y) - (c.Y - a.Y) * (b.X - a.X)) / denominator;
                if (t < -1e-6 || t > 1 + 1e-6 || u < -1e-6 || u > 1 + 1e-6) continue;
                var point = new ChartPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                // Route endpoints meeting at a card or authored junction are not proper crossings.
                if (AtEnd(point, first) || AtEnd(point, second)) continue;
                (crossings ??= new HashSet<(long X, long Y)>()).Add(((long)Math.Round(point.X * 100), (long)Math.Round(point.Y * 100)));
            }
        }
        return (crossings?.Count ?? 0, shared);
    }

    private static bool Apart(in RouteBox first, in RouteBox second) {
        if (first.Empty || second.Empty) return true;
        const double Margin = 4;
        return second.Left > first.Right + Margin || second.Right < first.Left - Margin || second.Top > first.Bottom + Margin || second.Bottom < first.Top - Margin;
    }

    /// <summary>The bounds of a route; a route of fewer than two points interacts with nothing.</summary>
    private readonly struct RouteBox {
        private RouteBox(double left, double top, double right, double bottom, bool empty) {
            Left = left; Top = top; Right = right; Bottom = bottom; Empty = empty;
        }

        public double Left { get; }
        public double Top { get; }
        public double Right { get; }
        public double Bottom { get; }
        public bool Empty { get; }

        public static RouteBox Of(List<ChartPoint> points) {
            if (points.Count < 2) return new RouteBox(0, 0, 0, 0, true);
            double left = double.PositiveInfinity, top = double.PositiveInfinity, right = double.NegativeInfinity, bottom = double.NegativeInfinity;
            for (var i = 0; i < points.Count; i++) {
                var point = points[i];
                if (point.X < left) left = point.X;
                if (point.X > right) right = point.X;
                if (point.Y < top) top = point.Y;
                if (point.Y > bottom) bottom = point.Y;
            }
            return new RouteBox(left, top, right, bottom, false);
        }
    }

    /// <summary>The bounds of every route of a plan at one moment, so whole-plan comparisons measure each route once.</summary>
    private sealed class PlanBoxes {
        public PlanBoxes(List<PlannedRoute> routes, List<List<ChartPoint>> fixedRoutes) {
            Routes = new RouteBox[routes.Count];
            for (var i = 0; i < Routes.Length; i++) Routes[i] = RouteBox.Of(routes[i].Points);
            Fixed = new RouteBox[fixedRoutes.Count];
            for (var i = 0; i < Fixed.Length; i++) Fixed[i] = RouteBox.Of(fixedRoutes[i]);
        }

        public RouteBox[] Routes { get; }
        public RouteBox[] Fixed { get; }
    }

    private static bool AtEnd(ChartPoint point, List<ChartPoint> route) =>
        Length(point, route[0]) < 0.01 || Length(point, route[route.Count - 1]) < 0.01;

    private static double AxisOverlap(double a, double b, double c, double d) =>
        Math.Max(0, Math.Min(Math.Max(a, b), Math.Max(c, d)) - Math.Max(Math.Min(a, b), Math.Min(c, d)));
}
