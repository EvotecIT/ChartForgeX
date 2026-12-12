using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private static ChartPath ProcessContour(DrawioStyle style, double width, Func<ChartPoint, ChartPoint> project, out ChartPath detail) {
        var fixedSize = style.Flag("fixedSize");
        var size = style.Number("size", 0, fixedSize ? MaximumResolvedCoordinate : 1) ?? .1;
        var inset = Math.Floor(Math.Min(width, fixedSize ? size : size * width) + .5) / width;
        var lines = new SymbolPath(project);
        lines.Move(inset, 0);
        lines.Line(inset, 1);
        lines.Move(1 - inset, 0);
        lines.Line(1 - inset, 1);
        detail = lines.Build();
        var body = new SymbolPath(project);
        body.Move(0, 0);
        body.Line(1, 0);
        body.Line(1, 1);
        body.Line(0, 1);
        return body.Build();
    }

    private static ChartPath CloudContour(Func<ChartPoint, ChartPoint> project) {
        var body = new SymbolPath(project);
        body.Move(.25, .25);
        body.Curve(.05, .25, 0, .5, .16, .55);
        body.Curve(0, .66, .18, .9, .31, .8);
        body.Curve(.4, 1, .7, 1, .8, .8);
        body.Curve(1, .8, 1, .6, .875, .5);
        body.Curve(1, .3, .8, .1, .625, .2);
        body.Curve(.5, .05, .3, .05, .25, .25);
        return body.Build();
    }

    private static ChartPath CylinderContour(string shape, DrawioStyle style, double height,
        Func<ChartPoint, ChartPoint> project, out ChartPath? detail) {
        var classic = shape == "cylinder";
        var cap = classic ? Math.Min(40, Math.Floor(height / 5 + .5)) / height
            : Math.Min(.5, (style.Number("size", 0, MaximumResolvedCoordinate) ?? 15) / height);
        var lid = classic || style.Flag("lid", true);
        var body = new SymbolPath(project);
        var rim = new SymbolPath(project);
        body.Move(0, lid ? cap : 0);
        rim.Move(0, cap);
        if (classic) {
            body.Curve(0, -cap / 3, 1, -cap / 3, 1, cap);
            body.Line(1, 1 - cap);
            body.Curve(1, 1 + cap / 3, 0, 1 + cap / 3, 0, 1 - cap);
            rim.Curve(0, 2 * cap, 1, 2 * cap, 1, cap);
        } else if (cap > 0) {
            // Each half ellipse uses two quarter arcs in normalized cell coordinates.
            HalfEllipse(body, lid ? cap : 0, lid ? -cap : cap);
            body.Line(1, 1 - cap);
            HalfEllipse(body, 1 - cap, cap, reverse: true);
            HalfEllipse(rim, cap, cap);
        } else {
            body.Line(1, 0);
            body.Line(1, 1);
            body.Line(0, 1);
        }
        detail = lid && cap > 0 ? rim.Build() : null;
        return body.Build();

        static void HalfEllipse(SymbolPath path, double y, double dy, bool reverse = false) {
            const double k = 0.5522847498307936;
            var start = reverse ? 1 : 0;
            var end = 1 - start;
            var dx = (end - start) * k / 2;
            path.Curve(start, y + dy * k, .5 - dx, y + dy, .5, y + dy);
            path.Curve(.5 + dx, y + dy, end, y + dy * k, end, y);
        }
    }

    private sealed class SymbolPath {
        private readonly Func<ChartPoint, ChartPoint> _project;
        private readonly List<ChartPathCommand> _commands = new();

        internal SymbolPath(Func<ChartPoint, ChartPoint> project) => _project = project;
        internal void Move(double x, double y) {
            var p = _project(new ChartPoint(x, y));
            _commands.Add(ChartPathCommand.MoveTo(p.X, p.Y));
        }
        internal void Line(double x, double y) {
            var p = _project(new ChartPoint(x, y));
            _commands.Add(ChartPathCommand.LineTo(p.X, p.Y));
        }
        internal void Curve(double x1, double y1, double x2, double y2, double x, double y) {
            var a = _project(new ChartPoint(x1, y1));
            var b = _project(new ChartPoint(x2, y2));
            var p = _project(new ChartPoint(x, y));
            _commands.Add(ChartPathCommand.CubicTo(a.X, a.Y, b.X, b.Y, p.X, p.Y));
        }
        internal ChartPath Build() => new(_commands);
    }
}
