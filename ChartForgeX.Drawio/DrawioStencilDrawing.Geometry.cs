using System;
using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioStencilDrawing {
    private StencilPath? ReadGeometry(XElement element) {
        if (element.Name == "path") return ReadPath(element);
        var rounded = element.Name == "roundrect";
        CheckLeaf(element, rounded ? new[] { "x", "y", "w", "h", "arcsize" } : new[] { "x", "y", "w", "h" });
        var x = Number(element, "x", -MaximumCoordinate, MaximumCoordinate, 0);
        var y = Number(element, "y", -MaximumCoordinate, MaximumCoordinate, 0);
        var w = Number(element, "w", 0, MaximumCoordinate, 0) * _scaleX;
        var h = Number(element, "h", 0, MaximumCoordinate, 0) * _scaleY;
        if (w == 0 || h == 0) return null;
        var topLeft = Project(x, y);
        EnsureInsidePathLimit(topLeft);
        EnsureInsidePathLimit(new ChartPoint(topLeft.X + w, topLeft.Y + h));
        if (element.Name == "ellipse")
            return new StencilPath(ChartPathBuilder.Ellipse(topLeft.X + w / 2, topLeft.Y + h / 2, w / 2, h / 2));
        var rounding = rounded ? Number(element, "arcsize", 0, 100, 15) : 0;
        if (rounded && rounding == 0) rounding = 15;
        var bounds = new ChartRect(topLeft.X, topLeft.Y, w, h);
        return new StencilPath(ChartPathBuilder.RoundedRectangle(bounds, Math.Min(w, h) * rounding / 100));
    }

    private StencilPath? ReadPath(XElement element) {
        CheckAttributes(element);
        var path = new StencilPath();
        foreach (var instruction in element.Elements()) {
            if (instruction.Name == "move") {
                CheckLeaf(instruction, "x", "y");
                path.Move(Point(instruction));
            } else if (instruction.Name == "line") {
                CheckLeaf(instruction, "x", "y");
                path.Line(Point(instruction));
            } else if (instruction.Name == "quad") {
                CheckLeaf(instruction, "x1", "y1", "x2", "y2");
                var control = Point(instruction, "x1", "y1");
                var end = Point(instruction, "x2", "y2");
                path.Cubic(TwoThirds(path.Current, control), TwoThirds(end, control), end);
            } else if (instruction.Name == "curve") {
                CheckLeaf(instruction, "x1", "y1", "x2", "y2", "x3", "y3");
                path.Cubic(Point(instruction, "x1", "y1"), Point(instruction, "x2", "y2"), Point(instruction, "x3", "y3"));
            } else if (instruction.Name == "arc") {
                ReadArc(path, instruction);
            } else if (instruction.Name == "close") {
                CheckLeaf(instruction);
                path.Close();
            } else {
                UnsupportedElement(instruction);
                return null;
            }
        }
        path.EnsureComplete();
        return path;
    }

    private void ReadArc(StencilPath path, XElement instruction) {
        CheckLeaf(instruction, "rx", "ry", "x-axis-rotation", "large-arc-flag", "sweep-flag", "x", "y");
        // The draw.io canvas scales the radii separately before applying the axis rotation.
        var radiusX = Math.Abs(Number(instruction, "rx", -MaximumCoordinate, MaximumCoordinate, 0) * _scaleX);
        var radiusY = Math.Abs(Number(instruction, "ry", -MaximumCoordinate, MaximumCoordinate, 0) * _scaleY);
        var rotation = Number(instruction, "x-axis-rotation", -MaximumCoordinate, MaximumCoordinate, 0);
        path.Arc(Point(instruction), radiusX, radiusY, rotation,
            ArcFlag(instruction, "large-arc-flag"), ArcFlag(instruction, "sweep-flag"));
    }

    private static bool ArcFlag(XElement element, string attribute) {
        var value = Number(element, attribute, 0, 1, 0);
        if (value is 0 or 1) return value == 1;
        throw new FormatException("The stencil was omitted because its '" + attribute + "' arc flag must be 0 or 1.");
    }

    private static ChartPoint TwoThirds(ChartPoint end, ChartPoint control) =>
        new(end.X + (control.X - end.X) * (2d / 3), end.Y + (control.Y - end.Y) * (2d / 3));

    private ChartPoint Point(XElement element, string x = "x", string y = "y") =>
        Project(Number(element, x, -MaximumCoordinate, MaximumCoordinate),
            Number(element, y, -MaximumCoordinate, MaximumCoordinate));

    private ChartPoint Project(double x, double y) => new(_offsetX + x * _scaleX, _offsetY + y * _scaleY);

    private static void EnsureInsidePathLimit(ChartPoint point) {
        if (!(Math.Abs(point.X) <= MaximumCoordinate && Math.Abs(point.Y) <= MaximumCoordinate))
            throw new FormatException("The stencil was omitted because its projected coordinates exceed the path limits.");
    }

    private sealed class StencilPath {
        private ChartPoint _start;
        private int _closed;
        private bool _canExtend, _hasSegment;

        internal StencilPath() {
            Data = new SvgPathData();
        }

        internal StencilPath(ChartPath closedShape) {
            Data = new SvgPathData(TopologyPathGeometry.FromNativePath(closedShape).Commands);
            Subpaths = _closed = 1;
            _hasSegment = true;
        }

        internal SvgPathData Data { get; }
        internal ChartPoint Current { get; private set; }
        internal int CommandCount => Data.Commands.Count;
        internal int Subpaths { get; private set; }
        internal bool AllClosed => _closed == Subpaths;
        internal bool HasMixedClosure => _closed > 0 && !AllClosed;

        internal void Move(ChartPoint start) {
            if (_canExtend && !_hasSegment) throw InvalidPath();
            Append('M', start);
            Current = _start = start;
            Subpaths++;
            _canExtend = true;
            _hasSegment = false;
        }

        internal void Line(ChartPoint end) {
            if (!_canExtend) throw InvalidPath();
            Append('L', end);
            Current = end;
            _hasSegment = true;
        }

        internal void Cubic(ChartPoint first, ChartPoint second, ChartPoint end) {
            if (!_canExtend) throw InvalidPath();
            Append('C', first, second, end);
            Current = end;
            _hasSegment = true;
        }

        internal void Arc(ChartPoint end, double radiusX, double radiusY, double rotation, bool largeArc, bool sweep) {
            if (!_canExtend) throw InvalidPath();
            if (Current.X == end.X && Current.Y == end.Y) return;
            if (radiusX == 0 || radiusY == 0) {
                // draw.io represents its straight-line fallback as a cubic with controls at the endpoints.
                Cubic(Current, end, end);
                return;
            }
            if (!ChartEllipticalArc.TryCreate(Current, end, radiusX, radiusY, rotation, largeArc, sweep, out var arc)
                || !(Math.Abs(arc.SweepAngle) <= 2 * Math.PI)) {
                throw new FormatException("The stencil was omitted because its arc exceeds the supported geometry range.");
            }
            if (arc.SweepAngle == 0) {
                Line(end);
                return;
            }

            var segments = (int)Math.Ceiling(Math.Abs(arc.SweepAngle) / (Math.PI / 2));
            var angleStep = arc.SweepAngle / segments;
            var tangentScale = (4d / 3) * Math.Tan(angleStep / 4);
            for (var index = 0; index < segments; index++) {
                var startAngle = arc.StartAngle + index * angleStep;
                var endAngle = arc.StartAngle + (index + 1) * angleStep;
                var startTangent = arc.TangentAt(startAngle);
                var endTangent = arc.TangentAt(endAngle);
                var target = index + 1 == segments ? end : arc.PointAt(endAngle);
                Cubic(
                    new ChartPoint(Current.X + tangentScale * startTangent.X, Current.Y + tangentScale * startTangent.Y),
                    new ChartPoint(target.X - tangentScale * endTangent.X, target.Y - tangentScale * endTangent.Y),
                    target);
            }
        }

        internal void Close() {
            if (!_canExtend || !_hasSegment) throw InvalidPath();
            if (Current.X != _start.X || Current.Y != _start.Y) Line(_start);
            _canExtend = false;
            _closed++;
        }

        internal void EnsureComplete() {
            if (Subpaths == 0 || !_hasSegment) throw InvalidPath();
        }

        private void Append(char operation, params ChartPoint[] points) {
            if (CommandCount == MaximumCommands) throw new FormatException("The stencil was omitted because a path exceeds the command limit.");
            var coordinates = new double[points.Length * 2];
            for (var index = 0; index < points.Length; index++) {
                var point = points[index];
                EnsureInsidePathLimit(point);
                coordinates[2 * index] = point.X;
                coordinates[2 * index + 1] = point.Y;
            }
            Data.Add(new SvgPathCommand(operation, coordinates));
        }

        private static FormatException InvalidPath() => new("The stencil was omitted because its path has an incomplete subpath.");
    }
}
