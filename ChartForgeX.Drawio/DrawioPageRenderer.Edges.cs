using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private int _authoredPaths;
    private int _authoredPathCommands;
    private readonly HashSet<string> _roundedConnectors = new(StringComparer.Ordinal);

    private void AddEdge(PlacedEdge source) {
        var cell = source.Cell;
        if (cell.SourceId == null || cell.TargetId == null
            || !_vertices.TryGetValue(cell.SourceId, out var from) || !_vertices.TryGetValue(cell.TargetId, out var to)) {
            Report("UnsupportedFeature", "A connector with a free, hidden or omitted endpoint could not be projected.", cell.Id);
            return;
        }
        var style = Style(cell);
        style.Default("shape", "connector");
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var startMarker = Marker(style, "start", "none", strokeWidth, out var startLayout);
        var endMarker = Marker(style, "end", "classic", strokeWidth, out var endLayout);
        var routing = Routing(style);
        style.Default("align", "center");
        style.Default("verticalAlign", "middle");
        var label = Label(cell, style);
        var textStyle = TextStyle(style, defaultSize: 11);
        var edge = new TopologyEdge {
            Id = cell.Id, SourceNodeId = from.Id, TargetNodeId = to.Id, Routing = routing,
            SourceMarker = startMarker, TargetMarker = endMarker, SourceMarkerStyle = startLayout, TargetMarkerStyle = endLayout,
            Direction = startMarker == TopologyMarkerKind.None
                ? endMarker == TopologyMarkerKind.None ? VisualLinkDirection.None : VisualLinkDirection.Forward
                : endMarker == TopologyMarkerKind.None ? VisualLinkDirection.Backward : VisualLinkDirection.Bidirectional,
            StrokeWidth = strokeWidth, LineStyle = TopologyEdgeLineStyle.Solid,
            Color = style.Color("strokeColor", ChartColor.Black, "strokeOpacity"),
            Opacity = style.Number("opacity", 0, 100) / 100,
            LabelBackgroundColor = style.Color("labelBackgroundColor", ChartColor.Transparent),
            LabelColor = textStyle.Color, LabelContent = label.PlainText.Length == 0 ? null : label, TextStyle = textStyle
        };
        var geometry = cell.Geometry;
        var waypointCount = geometry?.Points.Count ?? 0;
        if (waypointCount > MaximumPageWaypoints - _waypointCount)
            throw RenderLimit("The draw.io page exceeds the connector waypoint rendering limit.", cell.Id);
        _waypointCount += waypointCount;
        var bends = geometry?.Points.Select(point => new ChartPoint(source.Origin.X + point.X, source.Origin.Y + point.Y)).ToArray()
            ?? Array.Empty<ChartPoint>();
        foreach (var point in bends) Include(point.X, point.Y);
        // The raw draw.io stylesheet uses rounded=1 for imported edges.
        var rounded = style.Flag("rounded", true);
        var arcSize = style.Number("arcSize", 0, MaximumResolvedCoordinate);
        var curved = style.Flag("curved");
        if (rounded && arcSize != 0 && !curved && edge.Opacity != 0 && edge.Color?.A > 0
            && (bends.Length > 0 || routing == TopologyEdgeRouting.Orthogonal))
            _roundedConnectors.Add(cell.Id);
        if (curved) Report("RouteApproximated", "A curved connector is rendered as a polyline.", cell.Id);
        style.Default("jettySize", "auto");
        style.Default("orthogonalLoop", "1");
        AddDashPattern(style, edge.DashPattern, strokeWidth);

        var start = Terminal(style, "exit", from, cell.Id);
        var end = Terminal(style, "entry", to, cell.Id);
        var route = new List<ChartPoint>(bends.Length + 2) { start.Point ?? from.Center };
        route.AddRange(bends);
        route.Add(end.Point ?? to.Center);
        if (routing == TopologyEdgeRouting.Orthogonal && bends.Length == 0 && !SameAxis(route[0], route[route.Count - 1]))
            Report("RouteApproximated", "The orthogonal connector route was calculated from the available terminals.", cell.Id);

        var requiresPath = start.Point.HasValue && start.Side == TopologyEdgePort.Auto || end.Point.HasValue && end.Side == TopologyEdgePort.Auto;
        var exactRoute = start.Point.HasValue && end.Point.HasValue
            && (routing == TopologyEdgeRouting.Straight || bends.Length > 0 || SameAxis(route[0], route[route.Count - 1]));
        if (requiresPath && exactRoute && _authoredPaths < TopologyPathDecoration.MaximumPaths
            && route.Count <= TopologyPathDecoration.MaximumCommands && route.Count <= TopologyPathDecoration.MaximumTotalCommands - _authoredPathCommands) {
            edge.PathGeometry = LinearPath(route);
            _authoredPaths++;
            _authoredPathCommands += route.Count;
        } else {
            if (requiresPath) {
                Report("RouteApproximated", "The connector's fractional port could not be represented in the native route.", cell.Id);
                exactRoute = false;
            }
            edge.SourcePort = start.Side;
            edge.TargetPort = end.Side;
            edge.Waypoints.AddRange(bends);
        }

        var labelGeometry = geometry;
        if (_children[cell.Id].Any(child => child.IsVisible)) {
            var labels = _children[cell.Id].Where(child => child.IsVisible).ToArray();
            if (edge.LabelContent == null && labels[0].IsVertex && !string.IsNullOrEmpty(labels[0].Label)) {
                var labelCell = labels[0];
                var labelStyle = Style(labelCell);
                labelStyle.Default("shape", "text");
                edge.LabelContent = Label(labelCell, labelStyle);
                edge.TextStyle = TextStyle(labelStyle, defaultSize: 11);
                edge.LabelColor = edge.TextStyle.Color;
                labelStyle.ReportUnused();
                labelGeometry = labelCell.Geometry;
                if (labels.Length > 1) Report("UnsupportedFeature", "Additional connector label cells were omitted.", cell.Id);
            } else Report("UnsupportedFeature", "Additional connector label cells were omitted.", cell.Id);
        }
        if (edge.LabelContent != null) ApplyLabelGeometry(edge, labelGeometry, exactRoute ? route : null, source);
        style.ReportUnused();
        PreserveSource(edge.Metadata, source.Layer, source.Order);
        _mappedEdges.Add((source, edge, route));
        _chart.Edges.Add(edge);
    }

    private void ReportRoundedConnectors(PreparedTopology topology) {
        if (_roundedConnectors.Count == 0) return;
        foreach (var route in topology.Geometry.Routes) {
            if (_roundedConnectors.Contains(route.Key.Id) && ChangesDirection(route.Value))
                Report("RouteApproximated", "Rounded connector corners are rendered as sharp bends.", route.Key.Id);
        }
    }

    private static bool ChangesDirection(IReadOnlyList<ChartPoint> route) {
        double previousX = 0, previousY = 0;
        for (var index = 1; index < route.Count; index++) {
            var x = route[index].X - route[index - 1].X;
            var y = route[index].Y - route[index - 1].Y;
            if (x == 0 && y == 0) continue;
            var dot = previousX * x + previousY * y;
            var cross = previousX * y - previousY * x;
            // Ignore tiny angular noise from projected points along the same straight run.
            if (dot < 0 || Math.Abs(cross) > dot * 1e-9) return true;
            previousX = x;
            previousY = y;
        }
        return false;
    }

    private static TopologyEdgeRouting Routing(DrawioStyle style) {
        var value = style.Get("edgeStyle");
        if (value is "orthogonalEdgeStyle" or "elbowEdgeStyle") {
            if (value == "elbowEdgeStyle") style.UnsupportedValue("edgeStyle");
            return TopologyEdgeRouting.Orthogonal;
        }
        if (value is not (null or "none")) style.UnsupportedValue("edgeStyle");
        return TopologyEdgeRouting.Straight;
    }

    private static TopologyMarkerKind Marker(DrawioStyle style, string prefix, string fallback, double strokeWidth, out TopologyMarkerStyle? layout) {
        layout = null;
        var shape = style.Get(prefix + "Arrow") ?? fallback;
        var fill = style.Flag(prefix + "Fill", true);
        switch (shape) {
            case "none": return TopologyMarkerKind.None;
            case "block": return fill ? TopologyMarkerKind.Arrow : TopologyMarkerKind.OpenTriangle;
            case "diamond": return fill ? TopologyMarkerKind.Diamond : TopologyMarkerKind.OpenDiamond;
            case "oval" when fill: return TopologyMarkerKind.Circle;
            case "classic" or "classicThin":
                // Draw.io's default marker size is six units, measured along the connector before the stroke is added.
                var size = style.Number(prefix + "Size", 0, 1024) ?? 6;
                layout = NotchedArrowLayout(size, strokeWidth, shape == "classicThin");
                return fill ? TopologyMarkerKind.NotchedArrow : TopologyMarkerKind.OpenNotchedArrow;
            default:
                style.UnsupportedValue(prefix + "Arrow");
                return TopologyMarkerKind.None;
        }
    }

    /// <summary>Sizes the native ten-unit notched arrow to the draw.io classic arrowhead.</summary>
    /// <remarks>The classic head is as long as the marker size plus the stroke width. Its back corners sit half that
    /// length either side of the connector (a third for the thin variant) and the notch reaches a quarter of the way
    /// toward the tip. The tip is pulled back by half the stroke so its rounded outline ends on the terminal.</remarks>
    private static TopologyMarkerStyle NotchedArrowLayout(double size, double strokeWidth, bool thin) => new() {
        Scale = (size + strokeWidth) / 10, Width = thin ? 2d / 3 : 1, Offset = -strokeWidth / 2, StrokeWidth = strokeWidth
    };

    private (TopologyEdgePort Side, ChartPoint? Point) Terminal(DrawioStyle style, string prefix, PlacedVertex vertex, string edgeId) {
        var x = style.Number(prefix + "X", 0, 1);
        var y = style.Number(prefix + "Y", 0, 1);
        bool perimeter = style.Flag(prefix + "Perimeter", true);
        if (vertex.ApproximatesPerimeter && perimeter)
            Report("RouteApproximated", "A draw.io shape with custom geometry uses the cell's rectangular perimeter.", edgeId);
        else if (vertex.HasTurnedAnchors && x.HasValue && y.HasValue)
            Report("RouteApproximated", "An oriented draw.io shape uses the cell's unrotated explicit connector anchor.", edgeId);
        var dx = style.Number(prefix + "Dx", -4096, 4096) ?? 0;
        var dy = style.Number(prefix + "Dy", -4096, 4096) ?? 0;
        if (!x.HasValue || !y.HasValue) {
            if (x.HasValue || y.HasValue || dx != 0 || dy != 0)
                style.UnsupportedValue(prefix + "X/" + prefix + "Y");
            return (TopologyEdgePort.Auto, null);
        }
        var side = (x.Value, y.Value) switch {
            (0, .5) => TopologyEdgePort.Left,
            (1, .5) => TopologyEdgePort.Right,
            (.5, 0) => TopologyEdgePort.Top,
            (.5, 1) => TopologyEdgePort.Bottom,
            _ => TopologyEdgePort.Auto
        };
        if (perimeter && (side == TopologyEdgePort.Auto || dx != 0 || dy != 0)) {
            style.UnsupportedValue(prefix + "Perimeter");
            return (side, null);
        }
        var box = vertex.Bounds;
        return (dx == 0 && dy == 0 ? side : TopologyEdgePort.Auto,
            new ChartPoint(box.X + x.Value * box.Width + dx, box.Y + y.Value * box.Height + dy));
    }

    private void ApplyLabelGeometry(TopologyEdge edge, DrawioGeometry? geometry, IReadOnlyList<ChartPoint>? route, PlacedEdge source) {
        if (geometry == null) return;
        var dx = geometry.Offset?.X ?? 0;
        var dy = geometry.Offset?.Y ?? 0;
        if (geometry.Relative && route != null && geometry.X >= -1 && geometry.X <= 1) {
            var center = PositionAlong(route, (geometry.X + 1) / 2, geometry.Y, dx, dy);
            edge.LabelPosition = new TopologyLabelPosition(center);
            Include(center.X, center.Y);
            return;
        }
        if (geometry.X != 0 || geometry.Y != 0 || dx != 0 || dy != 0) {
            edge.LabelOffsetX = dx;
            edge.LabelOffsetY = dy;
            Report("RouteApproximated", "The connector label uses the native route's placement and retains its local offset.", source.Cell.Id);
        }
    }

    private static ChartPoint PositionAlong(IReadOnlyList<ChartPoint> route, double ratio, double normal, double offsetX, double offsetY) {
        var length = 0d;
        for (var index = 1; index < route.Count; index++) length += Distance(route[index - 1], route[index]);
        var travel = ratio * length;
        for (var index = 1; index < route.Count; index++) {
            var a = route[index - 1];
            var b = route[index];
            var segment = Distance(a, b);
            if (segment == 0) continue;
            if (travel > segment && index != route.Count - 1) { travel -= segment; continue; }
            var directionX = (b.X - a.X) / segment;
            var directionY = (b.Y - a.Y) / segment;
            return new ChartPoint(a.X + travel * directionX + normal * directionY + offsetX,
                a.Y + travel * directionY - normal * directionX + offsetY);
        }
        var end = route[route.Count - 1];
        return new ChartPoint(end.X + offsetX, end.Y + offsetY);
    }

    private static double Distance(ChartPoint a, ChartPoint b) {
        var x = b.X - a.X;
        var y = b.Y - a.Y;
        return Math.Sqrt(x * x + y * y);
    }

    private static bool SameAxis(ChartPoint a, ChartPoint b) => a.X == b.X || a.Y == b.Y;

    private static TopologyPathGeometry LinearPath(IReadOnlyList<ChartPoint> points) {
        var commands = new StringBuilder();
        for (var index = 0; index < points.Count; index++) {
            commands.Append(index == 0 ? "M " : " L ").Append(points[index].X.ToString("R", CultureInfo.InvariantCulture))
                .Append(' ').Append(points[index].Y.ToString("R", CultureInfo.InvariantCulture));
        }
        return new TopologyPathGeometry(commands.ToString());
    }
}
