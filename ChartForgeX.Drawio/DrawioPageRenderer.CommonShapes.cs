using System;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private const string FlowchartDocument = "mxgraph.flowchart.document2";

    private static bool IsCommonPathShape(string? shape) => shape is "triangle" or "hexagon" or "parallelogram" or "document" or FlowchartDocument or "line"
        or "umlDestroy" or "cloud" or "cylinder" or "cylinder3" or "process" or "process2";

    private static void ApplySwimlaneStyle(TopologyGroup group, DrawioStyle style) {
        var thickness = style.Number("startSize", 0, MaximumResolvedCoordinate) ?? 23;
        var onLeft = !style.Flag("horizontal", true);
        var fillOpacity = (style.Number("fillOpacity", 0, 100) ?? 100) / 100;
        var fill = style.Color("fillColor", ChartColor.White);
        var body = style.Color("swimlaneFillColor", ChartColor.Transparent);
        group.BackgroundColor = body.WithOpacity(body.A / 255d * fillOpacity);
        var whiteSpace = style.Get("whiteSpace");
        if (whiteSpace is not (null or "wrap" or "nowrap")) style.UnsupportedValue("whiteSpace");
        group.HeaderBand = new TopologyGroupHeaderBand(thickness, onLeft, fill.WithOpacity(fill.A / 255d * fillOpacity),
            style.Flag("swimlaneLine", true), whiteSpace == "wrap", style.Number("spacing", 0, 256) ?? 2);
        style.Default("direction", "east");
        style.Default("perimeter", "rectanglePerimeter");
        style.Default("align", "center");
        style.Default("verticalAlign", "middle");
        style.Default("swimlaneHead", "1");
        style.Default("swimlaneBody", "1");
        // These declarations control editor operations, while the imported child geometry is already authored.
        style.Get("container");
        style.Get("collapsible");
        style.Get("childLayout");
        style.Get("recursiveResize");
    }

    private bool PaintCommonPathShape(TopologyNode node, string shape, DrawioStyle style, ChartColor fill, ChartColor stroke, double strokeWidth) {
        var direction = style.Get("direction") ?? "east";
        if (direction is not ("east" or "south" or "west" or "north")) {
            style.UnsupportedValue("direction");
            direction = "east";
        }
        ChartPoint Project(ChartPoint point) => OrientPoint(point, direction, node.Width, node.Height);
        var logicalWidth = direction is "north" or "south" ? node.Height : node.Width;
        var logicalHeight = direction is "north" or "south" ? node.Width : node.Height;
        ChartPath? detail = null;
        var path = shape switch {
            "umlDestroy" => DestroyContour(Project),
            "cloud" => CloudContour(Project),
            "process" or "process2" => ProcessContour(style, logicalWidth, Project, out detail),
            "cylinder" or "cylinder3" => CylinderContour(shape, style, logicalHeight, Project, out detail),
            "line" => ChartPathBuilder.FromPoints(new[] { Project(new ChartPoint(0, .5)), Project(new ChartPoint(1, .5)) }),
            "document" => DocumentContour(style, Project),
            FlowchartDocument => DocumentContour(style, Project, logicalWidth, logicalHeight),
            _ => ChartPathBuilder.FromPoints(PolygonContour(shape, style, logicalWidth).Select(Project).ToArray())
        };
        if (node.DashPattern.Any(length => length > 4096)) {
            style.UnsupportedValue("dashPattern");
            node.DashPattern.Clear();
        }
        var closed = shape is not ("line" or "umlDestroy");
        TopologyPathDecoration Part(string id, ChartPath contour, bool close) =>
            new(id, Geometry(contour),
                close ? fill : null, stroke, strokeWidth, close, node.DashPattern.Count == 0 ? null : node.DashPattern);
        var body = Part("body", path, closed);
        var parts = detail == null ? new[] { body } : new[] { body, Part("detail", detail, false) };
        if (TryAddSurfacePaths(node, parts)) return true;
        Report("UnsupportedFeature", "The page exceeds its native shape geometry budget. The cell uses a rectangle.", node.Id);
        return false;
    }

    private static ChartPoint OrientPoint(ChartPoint point, string direction, double width, double height) {
        var oriented = direction switch {
            "south" => new ChartPoint(1 - point.Y, point.X),
            "west" => new ChartPoint(1 - point.X, 1 - point.Y),
            "north" => new ChartPoint(point.Y, 1 - point.X),
            _ => point
        };
        return new ChartPoint(oriented.X * width, oriented.Y * height);
    }

    private static ChartPoint[] PolygonContour(string shape, DrawioStyle style, double logicalWidth) {
        var inset = shape == "triangle" ? 0 : PolygonInset(shape, style, logicalWidth);
        return shape switch {
            "triangle" => new[] { new ChartPoint(0, 0), new ChartPoint(1, .5), new ChartPoint(0, 1) },
            "hexagon" => new[] { new ChartPoint(inset, 0), new ChartPoint(1 - inset, 0), new ChartPoint(1, .5),
                new ChartPoint(1 - inset, 1), new ChartPoint(inset, 1), new ChartPoint(0, .5) },
            _ => new[] { new ChartPoint(0, 1), new ChartPoint(inset, 0), new ChartPoint(1, 0), new ChartPoint(1 - inset, 1) }
        };
    }

    private static ChartPath DocumentContour(DrawioStyle style, Func<ChartPoint, ChartPoint> project, double width = 0, double height = 0) {
        const double waveControl = 1.4;
        var depth = style.Number("size", 0, 1) ?? (width > 0 ? .5 : .3);
        style.Default("boundedLbl", "0");
        var y = 1 - depth / 2;
        var right = project(new ChartPoint(1, y));
        var middle = project(new ChartPoint(.5, y));
        var left = project(new ChartPoint(0, y));
        var highControl = project(new ChartPoint(.75, 1 - depth * waveControl));
        var lowControl = project(new ChartPoint(.25, 1 + depth * (waveControl - 1)));
        if (width > 0 && height > 0) {
            // The palette document has two fixed-radius top corners.
            var radius = Math.Min(5, Math.Min(width, height) / 2);
            var rx = radius / width;
            var ry = radius / height;
            const double tangent = 1 - .5522847498307936;
            var first = project(new ChartPoint(rx, 0));
            var last = project(new ChartPoint(1 - rx, 0));
            var shoulder = project(new ChartPoint(0, ry));
            ChartPathCommand Corner(double ax, double ay, double bx, double by, double x, double y) {
                var a = project(new ChartPoint(ax, ay));
                var b = project(new ChartPoint(bx, by));
                var end = project(new ChartPoint(x, y));
                return ChartPathCommand.CubicTo(a.X, a.Y, b.X, b.Y, end.X, end.Y);
            }
            return new ChartPath(new[] { ChartPathCommand.MoveTo(first.X, first.Y), ChartPathCommand.LineTo(last.X, last.Y),
                Corner(1 - rx * tangent, 0, 1, ry * tangent, 1, ry), ChartPathCommand.LineTo(right.X, right.Y),
                Quadratic(right, highControl, middle), Quadratic(middle, lowControl, left),
                ChartPathCommand.LineTo(shoulder.X, shoulder.Y), Corner(0, ry * tangent, rx * tangent, 0, rx, 0) });
        }
        var start = project(new ChartPoint(0, 0));
        var topRight = project(new ChartPoint(1, 0));
        return new ChartPath(new[] { ChartPathCommand.MoveTo(start.X, start.Y), ChartPathCommand.LineTo(topRight.X, topRight.Y),
            ChartPathCommand.LineTo(right.X, right.Y), Quadratic(right, highControl, middle), Quadratic(middle, lowControl, left) });
    }

    private static ChartPathCommand Quadratic(ChartPoint from, ChartPoint control, ChartPoint to) {
        const double share = 2d / 3;
        return ChartPathCommand.CubicTo(from.X + (control.X - from.X) * share, from.Y + (control.Y - from.Y) * share,
            to.X + (control.X - to.X) * share, to.Y + (control.Y - to.Y) * share, to.X, to.Y);
    }

    private static double PolygonInset(string shape, DrawioStyle style, double width) {
        if (style.Flag("fixedSize")) {
            var size = style.Number("size", 0, 4096) ?? 20;
            return Math.Min(shape == "hexagon" ? .5 : 1, size / width);
        }
        return style.Number("size", 0, 1) ?? (shape == "hexagon" ? .25 : .2);
    }
}
