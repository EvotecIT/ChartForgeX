using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>Center parameters shared by map and stencil paths using SVG endpoint arcs.</summary>
internal readonly struct ChartEllipticalArc {
    private readonly double _centerX, _centerY, _cosRotation, _sinRotation;

    private ChartEllipticalArc(double centerX, double centerY, double cosRotation, double sinRotation,
        double radiusX, double radiusY, double startAngle, double sweepAngle) {
        _centerX = centerX;
        _centerY = centerY;
        _cosRotation = cosRotation;
        _sinRotation = sinRotation;
        RadiusX = radiusX;
        RadiusY = radiusY;
        StartAngle = startAngle;
        SweepAngle = sweepAngle;
    }

    internal double RadiusX { get; }
    internal double RadiusY { get; }
    internal double StartAngle { get; }
    internal double SweepAngle { get; }

    /// <summary>Converts a nondegenerate endpoint arc to center form, enlarging the radii if needed to span the chord.</summary>
    internal static bool TryCreate(ChartPoint start, ChartPoint end, double radiusX, double radiusY,
        double rotation, bool largeArc, bool sweep, out ChartEllipticalArc arc) {
        var phi = rotation * Math.PI / 180.0;
        var cosPhi = Math.Cos(phi);
        var sinPhi = Math.Sin(phi);
        var dx = (start.X - end.X) / 2.0;
        var dy = (start.Y - end.Y) / 2.0;
        var x1Prime = cosPhi * dx + sinPhi * dy;
        var y1Prime = -sinPhi * dx + cosPhi * dy;
        var rx2 = radiusX * radiusX;
        var ry2 = radiusY * radiusY;
        var x1p2 = x1Prime * x1Prime;
        var y1p2 = y1Prime * y1Prime;
        var radiiScale = x1p2 / rx2 + y1p2 / ry2;
        if (radiiScale > 1) {
            var scale = Math.Sqrt(radiiScale);
            radiusX *= scale;
            radiusY *= scale;
            rx2 = radiusX * radiusX;
            ry2 = radiusY * radiusY;
        }

        var denominator = rx2 * y1p2 + ry2 * x1p2;
        if (denominator <= 0) {
            arc = default;
            return false;
        }

        var sign = largeArc == sweep ? -1.0 : 1.0;
        var factor = sign * Math.Sqrt(Math.Max(0, (rx2 * ry2 - denominator) / denominator));
        var cxPrime = factor * radiusX * y1Prime / radiusY;
        var cyPrime = -factor * radiusY * x1Prime / radiusX;
        var centerX = cosPhi * cxPrime - sinPhi * cyPrime + (start.X + end.X) / 2.0;
        var centerY = sinPhi * cxPrime + cosPhi * cyPrime + (start.Y + end.Y) / 2.0;
        var ux = (x1Prime - cxPrime) / radiusX;
        var uy = (y1Prime - cyPrime) / radiusY;
        var vx = (-x1Prime - cxPrime) / radiusX;
        var vy = (-y1Prime - cyPrime) / radiusY;
        var startAngle = Angle(1, 0, ux, uy);
        var delta = Angle(ux, uy, vx, vy);
        if (!sweep && delta > 0) delta -= Math.PI * 2;
        if (sweep && delta < 0) delta += Math.PI * 2;

        arc = new ChartEllipticalArc(centerX, centerY, cosPhi, sinPhi, radiusX, radiusY, startAngle, delta);
        return true;
    }

    internal ChartPoint PointAt(double angle) => new(
        _centerX + _cosRotation * RadiusX * Math.Cos(angle) - _sinRotation * RadiusY * Math.Sin(angle),
        _centerY + _sinRotation * RadiusX * Math.Cos(angle) + _cosRotation * RadiusY * Math.Sin(angle));

    /// <summary>Gets the derivative at an angle to construct tangent controls for a cubic approximation.</summary>
    internal ChartPoint TangentAt(double angle) => new(
        -_cosRotation * RadiusX * Math.Sin(angle) - _sinRotation * RadiusY * Math.Cos(angle),
        -_sinRotation * RadiusX * Math.Sin(angle) + _cosRotation * RadiusY * Math.Cos(angle));

    private static double Angle(double ux, double uy, double vx, double vy) {
        var length = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
        if (length <= 0) return 0;
        var value = Math.Max(-1, Math.Min(1, (ux * vx + uy * vy) / length));
        var angle = Math.Acos(value);
        return ux * vy - uy * vx < 0 ? -angle : angle;
    }
}
