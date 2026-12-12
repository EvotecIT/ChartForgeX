using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private readonly Dictionary<string, IReadOnlyList<ChartPoint>> _routes = new(StringComparer.Ordinal);
    private readonly List<(int Order, TopologyNode Node)> _captions = new();
    private readonly HashSet<string> _trunks = new(StringComparer.Ordinal);
    private int _routeVisits;

    private void AddEdges() {
        var pending = _edges.ToDictionary(item => item.Cell.Id, StringComparer.Ordinal);
        foreach (var item in _edges) {
            if (item.Cell.SourceId is { } source && pending.ContainsKey(source)) _trunks.Add(source);
            if (item.Cell.TargetId is { } target && pending.ContainsKey(target)) _trunks.Add(target);
        }
        var visited = new HashSet<string>(StringComparer.Ordinal);
        // Postorder without recursion. Cycles have no resolved endpoint and use the missing-end diagnostic.
        var stack = new Stack<(PlacedEdge Edge, bool Ready)>();
        foreach (var edge in _edges) {
            stack.Push((edge, false));
            while (stack.Count > 0) {
                var (item, ready) = stack.Pop();
                if (ready) {
                    var count = _mappedEdges.Count;
                    AddEdge(item);
                    if (count == _mappedEdges.Count || !_trunks.Contains(item.Cell.Id)) continue;
                    var mapped = _mappedEdges[count];
                    // Native fallback routing can change terminal clipping or the entire
                    // route. Never attach a branch to an unpainted control polygon.
                    if (mapped.Edge.PathGeometry != null) _routes.Add(item.Cell.Id, mapped.Route);
                    else Report("RouteApproximated", "Branch attachment requires a resolved parent path.", item.Cell.Id);
                    continue;
                }
                if (!visited.Add(item.Cell.Id)) continue;
                stack.Push((item, true));
                foreach (var id in new[] { item.Cell.TargetId, item.Cell.SourceId })
                    if (id != null && pending.TryGetValue(id, out var parent)) stack.Push((parent, false));
            }
        }
        // Dependency order must not change paint order.
        _mappedEdges.Sort((a, b) => a.Source.Order.CompareTo(b.Source.Order));
        if (_captions.Count > 0) {
            var ordered = _chart.Nodes.Select(node => (Order: NodeOrder(node), Node: node))
                .Concat(_captions).OrderBy(item => item.Order).ToArray();
            _chart.Nodes.Clear();
            foreach (var item in ordered) _chart.Nodes.Add(item.Node);
        }
        _chart.Edges.Clear();
        foreach (var mapped in _mappedEdges) _chart.Edges.Add(mapped.Edge);
    }

    private int NodeOrder(TopologyNode node) {
        var id = node.Metadata.TryGetValue("drawio.headerOf", out var parent) ? parent : node.Id;
        return _vertices.TryGetValue(id, out var vertex) ? vertex.Order : int.MaxValue;
    }

    private void ChargeRoute(IReadOnlyList<ChartPoint> route, string id) {
        if (route.Count > 4000000 - _routeVisits)
            throw RenderLimit("Connector attachment and label geometry exceeds the page work limit.", id);
        _routeVisits += route.Count;
    }

    private ChartPoint Junction(string id, PlacedEdge source, string end) {
        var route = _routes[id];
        ChargeRoute(route, id);
        var geometry = source.Cell.Geometry;
        var start = end == "source";
        var opposite = start ? source.Cell.TargetId : source.Cell.SourceId;
        ChartPoint? toward = null;
        DrawioPoint? local = start ? geometry?.TargetPoint : geometry?.SourcePoint;
        if (geometry != null && geometry.Points.Count > 0)
            local = geometry.Points[start ? 0 : geometry.Points.Count - 1];
        else if (opposite != null && _vertices.TryGetValue(opposite, out var vertex))
            toward = vertex.Center;
        else if (opposite != null && _routes.TryGetValue(opposite, out var other)) {
            ChargeRoute(other, opposite);
            toward = PositionAlong(other, .5, 0, 0, 0);
        }
        if (!toward.HasValue && local.HasValue)
            toward = new ChartPoint(source.Origin.X + local.Value.X, source.Origin.Y + local.Value.Y);
        if (toward is not { } target) return PositionAlong(route, .5, 0, 0, 0);
        var best = route[0];
        var distance = Distance(best, target);
        for (int i = 1; i < route.Count; i++) {
            var a = route[i - 1];
            double dx = route[i].X - a.X, dy = route[i].Y - a.Y;
            if (dx == 0 && dy == 0) continue;
            var ratio = ((target.X - a.X) * dx + (target.Y - a.Y) * dy) / (dx * dx + dy * dy);
            var candidate = Toward(a, route[i], Math.Max(0, Math.Min(1, ratio)));
            var d = Distance(candidate, target);
            if (d < distance) { distance = d; best = candidate; }
        }
        return best;
    }
}
