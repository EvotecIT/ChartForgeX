using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private HashSet<string>? _occupiedIds;
    private int _generatedIndex;
    private int _pathPoints;

    private string NextId(string role) {
        _occupiedIds ??= new HashSet<string>(_page.Cells.Select(cell => cell.Id), StringComparer.Ordinal) { _page.Id };
        string id;
        do {
            id = "drawio-" + role + "-" + (++_generatedIndex).ToString(CultureInfo.InvariantCulture);
        } while (!_occupiedIds.Add(id));
        return id;
    }

    // Stored terminal points are only authoritative for disconnected ends.
    // Never resurrect a hidden layer via a stale sourcePoint or targetPoint.
    private bool HasEndpoint(string? id, DrawioPoint? point) =>
        id == null ? point.HasValue : _vertices.ContainsKey(id) || _routes.ContainsKey(id);

    private PlacedVertex Endpoint(string? id, DrawioPoint? point, PlacedEdge source, string end) {
        if (id != null && _vertices.TryGetValue(id, out var vertex)) return vertex;
        var parent = id;
        var tip = id != null ? Junction(id, source, end)
            : new ChartPoint(source.Origin.X + point!.Value.X, source.Origin.Y + point.Value.Y);
        double x = tip.X, y = tip.Y;
        if (Math.Abs(x) > MaximumResolvedCoordinate || Math.Abs(y) > MaximumResolvedCoordinate)
            throw RenderLimit("The free endpoint lies outside the supported coordinate range.", source.Cell.Id);
        Include(x, y);

        // Topology edges always refer to two shapes. Give free ends independent
        // transparent anchors so coincident tips don't become connected on replay.
        id = NextId("anchor");
        var node = new TopologyNode {
            Id = id, X = x - .5, Y = y - .5, Width = 1, Height = 1, PreserveDisplayModeSize = true,
            Shape = TopologyNodeShape.Rectangle, ShowLabel = false, ShowStatusBadge = false,
            BorderColor = ChartColor.Transparent, BackgroundColor = ChartColor.Transparent, Opacity = 0
        };
        if (parent == null) node.Metadata["drawio.freeEndpoint"] = end;
        else node.Metadata["drawio.junctionEdge"] = parent;
        node.Metadata["drawio.edgeId"] = source.Cell.Id;
        _chart.Nodes.Add(node);
        return new PlacedVertex(id, new ChartRect(node.X, node.Y, 1, 1), source.Order, 0, false);
    }

    private static (TopologyEdgePort Side, ChartPoint? Point) FreePoint(PlacedVertex vertex) =>
        (TopologyEdgePort.Auto, vertex.Center);

    private (TopologyEdgePort Side, ChartPoint? Point) FacingPort(PlacedVertex vertex, bool horizontal, double dx, double dy) {
        var box = vertex.Bounds;
        var side = horizontal ? (dx >= 0 ? TopologyEdgePort.Right : TopologyEdgePort.Left)
            : (dy >= 0 ? TopologyEdgePort.Bottom : TopologyEdgePort.Top);
        var toward = horizontal ? new ChartPoint(dx >= 0 ? box.Right : box.Left, vertex.Center.Y)
            : new ChartPoint(vertex.Center.X, dy >= 0 ? box.Bottom : box.Top);
        return (side, Attach(vertex, toward));
    }

    private ChartPoint Attach(PlacedVertex vertex, ChartPoint toward) {
        var box = vertex.Bounds;
        if (vertex.Contour is { } contour) {
            ChargeRoute(contour, vertex.Id);
            var origin = new ChartPoint(box.Width / 2, box.Height / 2);
            var local = new ChartPoint(toward.X - box.X, toward.Y - box.Y);
            var hit = TopologyNodeShapeGeometry.ClosedContourPoint(contour, origin, local);
            if ((hit.X - origin.X) * (local.X - origin.X) + (hit.Y - origin.Y) * (local.Y - origin.Y) > 0)
                return new ChartPoint(box.X + hit.X, box.Y + hit.Y);
            Report("RouteApproximated", "The attachment ray missed the custom contour. The cell perimeter was used.", vertex.Id);
        }
        if (vertex.OrthogonalPerimeter) {
            if (toward.Y >= box.Top && toward.Y <= box.Bottom)
                return new ChartPoint(toward.X < vertex.Center.X ? box.Left : box.Right, toward.Y);
            if (toward.X >= box.Left && toward.X <= box.Right)
                return new ChartPoint(toward.X, toward.Y < vertex.Center.Y ? box.Top : box.Bottom);
        }
        return TopologyNodeShapeGeometry.BoundaryPoint(RoutingNode(vertex), toward.X, toward.Y, TopologyEdgePort.Auto, 0);
    }

    private static TopologyNode RoutingNode(PlacedVertex vertex) => vertex.Node ?? new TopologyNode {
        Id = vertex.Id, X = vertex.Bounds.X, Y = vertex.Bounds.Y, Width = vertex.Bounds.Width,
        Height = vertex.Bounds.Height, Shape = TopologyNodeShape.Rectangle
    };

    private static List<ChartPoint> OrthogonalLegs(List<ChartPoint> route, TopologyEdgePort exit, TopologyEdgePort entry) {
        var result = new List<ChartPoint> { route[0] };
        var horizontal = exit is not (TopologyEdgePort.Top or TopologyEdgePort.Bottom);
        for (int i = 1; i < route.Count; i++) {
            var a = route[i - 1];
            var b = route[i];
            if (!SameAxis(a, b)) {
                if (i == route.Count - 1 && entry != TopologyEdgePort.Auto)
                    horizontal = entry is TopologyEdgePort.Top or TopologyEdgePort.Bottom;
                result.Add(horizontal ? new ChartPoint(b.X, a.Y) : new ChartPoint(a.X, b.Y));
            }
            if (Distance(a, b) > 0) horizontal = result[result.Count - 1].X == b.X;
            result.Add(b);
        }
        return result;
    }

    private bool TrySetPath(TopologyEdge edge, List<ChartPoint> route, bool curved, double radius) {
        if (_authoredPaths >= TopologyPathDecoration.MaximumPaths) return false;
        var points = new List<ChartPoint> { route[0] };
        for (var i = 1; i < route.Count; i++)
            if (Distance(points[points.Count - 1], route[i]) > 0) points.Add(route[i]);
        if (points.Count < 2) return false;
        var current = points[0];
        var commands = new List<ChartPathCommand> { ChartPathCommand.MoveTo(current.X, current.Y) };
        for (var i = 1; i < points.Count - 1; i++) {
            var control = points[i];
            var next = points[i + 1];
            if (curved) {
                var stop = i == points.Count - 2 ? next : Toward(control, next, .5);
                commands.Add(Quadratic(current, control, stop));
                current = stop;
            } else if (radius > 0) {
                var before = Toward(control, current, Math.Min(.5, radius / Distance(control, current)));
                var after = Toward(control, next, Math.Min(.5, radius / Distance(control, next)));
                commands.Add(ChartPathCommand.LineTo(before.X, before.Y));
                commands.Add(Quadratic(before, control, after));
                current = after;
            } else commands.Add(ChartPathCommand.LineTo(control.X, control.Y));
        }
        var last = points[points.Count - 1];
        if (!curved || points.Count == 2) commands.Add(ChartPathCommand.LineTo(last.X, last.Y));
        if (commands.Count > TopologyPathDecoration.MaximumCommands ||
            commands.Count > TopologyPathDecoration.MaximumTotalCommands - _authoredPathCommands) return false;
        var path = TopologyPathGeometry.FromNativePath(new ChartPath(commands));
        int count;
        try { count = path.RoutePoints().Count; }
        catch (ArgumentException) { return false; }
        if (count > 65_536 - _pathPoints) return false;
        _pathPoints += count;
        _authoredPathCommands += commands.Count;
        _authoredPaths++;
        edge.PathGeometry = path;
        return true;
    }

    private static ChartPoint Toward(ChartPoint a, ChartPoint b, double fraction) =>
        new(a.X + fraction * (b.X - a.X), a.Y + fraction * (b.Y - a.Y));
}
