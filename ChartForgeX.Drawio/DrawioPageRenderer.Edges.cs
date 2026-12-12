using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.Typography;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private int _authoredPaths;
    private int _authoredPathCommands;
    private readonly HashSet<string> _roundedConnectors = new(StringComparer.Ordinal);

    private void AddEdge(PlacedEdge source) {
        var cell = source.Cell;
        var geometry = cell.Geometry;
        if (!HasEndpoint(cell.SourceId, geometry?.SourcePoint) || !HasEndpoint(cell.TargetId, geometry?.TargetPoint)) {
            Report("UnsupportedFeature", "A connector with a missing, hidden or omitted endpoint could not be projected.", cell.Id);
            return;
        }
        var from = Endpoint(cell.SourceId, geometry?.SourcePoint, source, "source");
        var to = Endpoint(cell.TargetId, geometry?.TargetPoint, source, "target");
        var style = Style(cell);
        style.Default("shape", "connector");
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var startMarker = Marker(style, "start", "none", strokeWidth, out var startLayout);
        var endMarker = Marker(style, "end", "classic", strokeWidth, out var endLayout);
        var routing = Routing(style);
        var align = style.Get("align") ?? "center";
        var vertical = style.Get("verticalAlign") ?? "middle";
        var leftPadding = style.Number("spacingLeft", 0, 4096) ?? 0;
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
        style.Default("jettySize", "auto");
        style.Default("orthogonalLoop", "1");
        AddDashPattern(style, edge.DashPattern, strokeWidth);

        var start = cell.SourceId != from.Id ? FreePoint(from) : Terminal(style, "exit", from, cell.Id);
        var end = cell.TargetId != to.Id ? FreePoint(to) : Terminal(style, "entry", to, cell.Id);
        var requiresPath = from.OrthogonalPerimeter || to.OrthogonalPerimeter || from.Contour != null || to.Contour != null
            || start.Point.HasValue && start.Side == TopologyEdgePort.Auto
            || end.Point.HasValue && end.Side == TopologyEdgePort.Auto;
        var radius = rounded && !curved ? (arcSize ?? 20) / 2 : 0;
        var smooth = bends.Length > 0 && (curved || radius > 0);
        var explicitRoute = routing == TopologyEdgeRouting.Straight || bends.Length > 0;
        if (explicitRoute && (from != to || bends.Length > 0)) {
            start.Point ??= Attach(from, bends.Length > 0 ? bends[0] : end.Point ?? to.Center);
            end.Point ??= Attach(to, bends.Length > 0 ? bends[bends.Length - 1] : start.Point ?? from.Center);
        }
        if (!explicitRoute && from != to && (start.Point == null || end.Point == null)) {
            var dx = to.Center.X - from.Center.X;
            var dy = to.Center.Y - from.Center.Y;
            var horizontal = Math.Abs(dx) - (from.Bounds.Width + to.Bounds.Width) / 2 >=
                Math.Abs(dy) - (from.Bounds.Height + to.Bounds.Height) / 2;
            if (start.Point == null) start = FacingPort(from, horizontal, dx, dy);
            if (end.Point == null) end = FacingPort(to, horizontal, -dx, -dy);
        }
        if (!explicitRoute && from != to && start.Point is { } a && end.Point is { } b && !SameAxis(a, b)) {
            if ((start.Side == TopologyEdgePort.Right && end.Side == TopologyEdgePort.Left && a.X < b.X) ||
                (start.Side == TopologyEdgePort.Left && end.Side == TopologyEdgePort.Right && a.X > b.X)) {
                var x = (a.X + b.X) / 2;
                bends = new[] { new ChartPoint(x, a.Y), new ChartPoint(x, b.Y) };
            } else if ((start.Side == TopologyEdgePort.Bottom && end.Side == TopologyEdgePort.Top && a.Y < b.Y) ||
                (start.Side == TopologyEdgePort.Top && end.Side == TopologyEdgePort.Bottom && a.Y > b.Y)) {
                var y = (a.Y + b.Y) / 2;
                bends = new[] { new ChartPoint(a.X, y), new ChartPoint(b.X, y) };
            }
            if (bends.Length == 0 && (start.Side == TopologyEdgePort.Auto || end.Side == TopologyEdgePort.Auto)) {
                bool horizontalFirst = start.Side is TopologyEdgePort.Left or TopologyEdgePort.Right ||
                    start.Side == TopologyEdgePort.Auto && end.Side is not (TopologyEdgePort.Left or TopologyEdgePort.Right);
                bends = new[] { horizontalFirst ? new ChartPoint(b.X, a.Y) : new ChartPoint(a.X, b.Y) };
            }
            if (bends.Length > 0) requiresPath = explicitRoute = true;
        }
        var route = new List<ChartPoint>(bends.Length + 2) { start.Point ?? from.Center };
        route.AddRange(bends);
        route.Add(end.Point ?? to.Center);
        if (routing == TopologyEdgeRouting.Orthogonal && bends.Length > 0 && !curved) {
            var axisRoute = OrthogonalLegs(route, start.Side, end.Side);
            if (axisRoute.Count != route.Count) {
                if (start.Side == TopologyEdgePort.Auto || end.Side == TopologyEdgePort.Auto)
                    Report("RouteApproximated", "Missing orthogonal legs were inferred from the waypoint hints.", cell.Id);
                route = axisRoute;
                requiresPath = true;
            }
        }
        var exactRoute = start.Point.HasValue && end.Point.HasValue && (explicitRoute || SameAxis(route[0], route[route.Count - 1]));

        // A mixed or outward-facing pair must retain both endpoint axes.
        if (!explicitRoute && start.Side != TopologyEdgePort.Auto && end.Side != TopologyEdgePort.Auto &&
            start.Point is { } first && end.Point is { } last && !FacingAlongAxis(first, last, start.Side, end.Side)) {
            Report("RouteApproximated", "The orthogonal connector route was calculated from the available terminals.", cell.Id);
            route = PortRoute(first, last, from.Bounds, to.Bounds, start.Side, end.Side);
            requiresPath = exactRoute = true;
        }
        var usePath = requiresPath || _trunks.Contains(cell.Id) || _children[cell.Id].Any(child => child.IsVisible && child.IsVertex) || (smooth && (curved || ChangesDirection(route)));
        if (!usePath || !exactRoute || !TrySetPath(edge, route, curved, radius)) {
            if (requiresPath) {
                Report("RouteApproximated", "The connector's exact endpoints could not be represented in the native route.", cell.Id);
                exactRoute = false;
            }
            if (curved && (bends.Length > 0 || !explicitRoute))
                Report("RouteApproximated", "The curved connector uses the native route.", cell.Id);
            if (radius > 0 && edge.Opacity != 0 && edge.Color?.A > 0 && (bends.Length > 0 || !explicitRoute))
                _roundedConnectors.Add(cell.Id);
            edge.SourcePort = start.Side;
            edge.TargetPort = end.Side;
            edge.Waypoints.AddRange(bends);
            if (usePath) {
                // A fallback can change clipping and bends. Never place child
                // labels along the unpainted line between terminal centers.
                var sourceNode = RoutingNode(from);
                var targetNode = RoutingNode(to);
                route = bends.Length == 0
                    ? TopologyRenderPrimitives.EdgePoints(sourceNode, targetNode, routing, start.Side, end.Side, 0)
                    : TopologyRenderPrimitives.EdgePoints(sourceNode, targetNode, bends, start.Side, end.Side);
                exactRoute = false;
            }
        }

        var labelGeometry = AddConnectorLabels(edge, cell, route, source, exactRoute);
        if (edge.LabelContent != null) {
            ApplyLabelGeometry(edge, labelGeometry, exactRoute ? route : null, source);
            if (align != "center" || vertical != "middle" || leftPadding != 0) {
                var size = edge.TextStyle?.FontSize ?? 11;
                var half = CaptionMetrics(edge.LabelContent, edge.TextStyle, size).Width / 2;
                var dx = (align == "left" ? half : align == "right" ? -half : 0) + leftPadding;
                var dy = vertical == "bottom" ? -size * .7 : vertical == "top" ? size * .7 : 0;
                if (edge.LabelPosition is { } position) {
                    var center = new ChartPoint(position.Point.X + dx, position.Point.Y + dy);
                    edge.LabelPosition = new TopologyLabelPosition(center);
                    Include(center.X, center.Y);
                } else {
                    edge.LabelOffsetX += dx;
                    edge.LabelOffsetY += dy;
                }
                Report("RouteApproximated", "The connector caption alignment uses native text metrics.", cell.Id);
            }
        }
        style.ReportUnused();
        PreserveSource(edge.Metadata, source.Layer, source.Order);
        // Labels use the original control polygon. Check stacking on the painted curve.
        _mappedEdges.Add((source, edge, edge.PathGeometry?.RoutePoints() ?? route));
        _chart.Edges.Add(edge);
    }

    private TextMetrics CaptionMetrics(TextContent content, TextStyleOverride? policy, double size) {
        var font = _chart.Theme.Typography.ToFontSpec();
        var style = content.IsStructured ? TopologyTextPolicy.ResolveStructured(policy, font, size)
            : TopologyTextPolicy.Resolve(policy, font, size, 400);
        return TextLayoutEngine.Measure(content, style);
    }

    private DrawioGeometry? AddConnectorLabels(TopologyEdge edge, DrawioCell cell, List<ChartPoint> route, PlacedEdge source, bool exactRoute) {
        var main = cell.Geometry;
        var labels = _children[cell.Id].Where(child => child.IsVisible).ToArray();
        foreach (var child in labels) {
            if (!child.IsVertex || string.IsNullOrEmpty(child.Label)) {
                Report("UnsupportedFeature", "A non-label connector child was omitted.", child.Id);
                continue;
            }
            var style = Style(child);
            if (style.Peek("shape") == "edgeLabel") style.Get("shape");
            else style.Default("shape", "text");
            style.Get("resizable");
            style.Get("points");
            var label = Label(child, style);
            if (child.Label!.IndexOf('<') < 0) label = ChartForgeX.Typography.TextContent.Plain(label.PlainText);
            var position = child.Geometry;
            var textStyle = TextStyle(style, defaultSize: 11);
            var align = style.Get("align") ?? "center";
            var vertical = style.Get("verticalAlign") ?? "middle";
            var background = style.Color("labelBackgroundColor", ChartColor.Transparent);
            if (labels.Length == 1 && edge.LabelContent == null && align == "center" && vertical == "middle" && position?.Relative != false) {
                edge.LabelContent = label;
                edge.TextStyle = textStyle;
                edge.LabelColor = textStyle.Color;
                if (background.A > 0) edge.LabelBackgroundColor = background;
                main = position;
            } else if (label.PlainText.Length > 0) {
                ChargeRoute(route, child.Id);
                var absolute = position is { Relative: false };
                if (!absolute && !exactRoute)
                    Report("RouteApproximated", "The additional caption uses the fallback connector route.", child.Id);
                var center = absolute
                    ? new ChartPoint(source.Origin.X + position!.X + (position.Offset?.X ?? 0),
                        source.Origin.Y + position.Y + (position.Offset?.Y ?? 0))
                    : PositionAlong(route, Math.Max(0, Math.Min(1, ((position?.X ?? 0) + 1) / 2)),
                        position?.Y ?? 0, position?.Offset?.X ?? 0, position?.Offset?.Y ?? 0);
                var size = textStyle.FontSize ?? 11;
                var metrics = CaptionMetrics(label, textStyle, size);
                var textWidth = 6 + metrics.Width;
                var textHeight = 4 + Math.Max(metrics.Height, metrics.LineHeight * (1 + label.PlainText.Count(c => c == '\n')));
                var width = Math.Max(position?.Width ?? 0, textWidth);
                var height = Math.Max(position?.Height ?? 0, textHeight);
                if (align is not ("left" or "center" or "right") ||
                    align != "center" && (absolute || width > textWidth || label.PlainText.IndexOf('\n') >= 0))
                    style.UnsupportedValue("align");
                if (vertical is not ("top" or "middle" or "bottom") ||
                    vertical != "middle" && (absolute || height > textHeight))
                    style.UnsupportedValue("verticalAlign");
                double x = center.X - (align == "left" ? 0 : align == "right" ? width : width / 2);
                double y = center.Y - (vertical == "top" ? 0 : vertical == "bottom" ? height : height / 2);
                if (absolute) { x = center.X; y = center.Y; }
                Include(x, y);
                Include(x + width, y + height);
                var caption = new TopologyNode {
                    Id = child.Id, X = x, Y = y, Width = width, Height = height, Shape = TopologyNodeShape.TextBlock,
                    ShowStatusBadge = false, ContentPadding = 0, PreserveDisplayModeSize = true, LabelContent = label,
                    TextStyle = textStyle, ShowLabel = true, BackgroundColor = background, BorderColor = ChartColor.Transparent
                };
                if (background.A > 0) {
                    var path = FormattableString.Invariant($"M 0 0 L {width:R} 0 L {width:R} {height:R} L 0 {height:R}");
                    if (!TryAddSurfacePaths(caption, new[] { new TopologyPathDecoration("background", path, background, close: true) }))
                        Report("UnsupportedFeature", "The page path limit prevented painting a caption background.", child.Id);
                }
                caption.Metadata["drawio.captionEdge"] = cell.Id;
                PreserveSource(caption.Metadata, source.Layer, source.Order);
                _captions.Add((source.Order, caption));
            }
            style.ReportUnused();
        }
        return main;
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
            case "oval": return fill ? TopologyMarkerKind.Circle : TopologyMarkerKind.OpenCircle;
            case "open" or "openThin":
            case "classic" or "classicThin":
                // Draw.io's default marker size is six units, measured along the connector before the stroke is added.
                var size = style.Number(prefix + "Size", 0, 1024) ?? 6;
                layout = ArrowLayout(size, strokeWidth, shape is "classicThin" or "openThin");
                if (shape is "open" or "openThin") return TopologyMarkerKind.OpenArrow;
                return fill ? TopologyMarkerKind.NotchedArrow : TopologyMarkerKind.OpenNotchedArrow;
            default:
                style.UnsupportedValue(prefix + "Arrow");
                return TopologyMarkerKind.None;
        }
    }

    /// <summary>Sizes the native ten-unit arrow to a draw.io classic or open arrowhead.</summary>
    /// <remarks>The classic head is as long as the marker size plus the stroke width. Its back corners sit half that
    /// length either side of the connector (a third for the thin variant) and the notch reaches a quarter of the way
    /// toward the tip. The tip is pulled back by half the stroke so its rounded outline ends on the terminal.</remarks>
    private static TopologyMarkerStyle ArrowLayout(double size, double strokeWidth, bool thin) => new() {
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
        if (perimeter && vertex.Contour != null) {
            var anchor = new ChartPoint(vertex.Bounds.X + x.Value * vertex.Bounds.Width + dx,
                vertex.Bounds.Y + y.Value * vertex.Bounds.Height + dy);
            return (dx == 0 && dy == 0 ? side : TopologyEdgePort.Auto, Attach(vertex, anchor));
        }
        var onRectangle = (x is 0 or 1 || y is 0 or 1) && (vertex.IsGroup ||
            vertex.Node is { Shape: TopologyNodeShape.Rectangle, CornerRadius: 0 } && !vertex.ApproximatesPerimeter);
        if (perimeter && (side == TopologyEdgePort.Auto && !onRectangle || dx != 0 || dy != 0)) {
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

}
