using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private static bool FacingAlongAxis(ChartPoint a, ChartPoint b, TopologyEdgePort exit, TopologyEdgePort entry) =>
        a.Y == b.Y && (a.X < b.X && exit == TopologyEdgePort.Right && entry == TopologyEdgePort.Left ||
                      a.X > b.X && exit == TopologyEdgePort.Left && entry == TopologyEdgePort.Right) ||
        a.X == b.X && (a.Y < b.Y && exit == TopologyEdgePort.Bottom && entry == TopologyEdgePort.Top ||
                      a.Y > b.Y && exit == TopologyEdgePort.Top && entry == TopologyEdgePort.Bottom);

    // When the two ports do not face each other, leave the actual contour in the
    // requested direction before choosing a corridor outside the terminal bodies.
    private static List<ChartPoint> PortRoute(ChartPoint start, ChartPoint end, ChartRect source, ChartRect target,
        TopologyEdgePort exit, TopologyEdgePort entry) {
        const double clearance = 10;
        var a = Outside(start, source, exit);
        var b = Outside(end, target, entry);
        var best = new List<ChartPoint>();
        var score = (int.MaxValue, int.MaxValue, double.PositiveInfinity);
        Consider(new ChartPoint(a.X, b.Y));
        Consider(new ChartPoint(b.X, a.Y));
        ViaX((a.X + b.X) / 2);
        ViaY((a.Y + b.Y) / 2);
        ViaX(Math.Min(source.Left, target.Left) - clearance);
        ViaX(Math.Max(source.Right, target.Right) + clearance);
        ViaY(Math.Min(source.Top, target.Top) - clearance);
        ViaY(Math.Max(source.Bottom, target.Bottom) + clearance);
        return best;

        ChartPoint Outside(ChartPoint tip, ChartRect box, TopologyEdgePort side) => side switch {
            TopologyEdgePort.Left => new ChartPoint(Math.Min(tip.X, box.Left) - clearance, tip.Y),
            TopologyEdgePort.Right => new ChartPoint(Math.Max(tip.X, box.Right) + clearance, tip.Y),
            TopologyEdgePort.Top => new ChartPoint(tip.X, Math.Min(tip.Y, box.Top) - clearance),
            _ => new ChartPoint(tip.X, Math.Max(tip.Y, box.Bottom) + clearance)
        };

        void ViaX(double x) => Consider(new ChartPoint(x, a.Y), new ChartPoint(x, b.Y));
        void ViaY(double y) => Consider(new ChartPoint(a.X, y), new ChartPoint(b.X, y));

        void Consider(params ChartPoint[] corners) {
            var points = new List<ChartPoint> { start, a };
            int reversals = 0, crossings = 0;
            var length = 0d;
            foreach (var corner in corners) Append(corner);
            Append(b);
            Append(end, terminal: true);
            var cost = (reversals, crossings, length);
            if (cost.CompareTo(score) < 0) { score = cost; best = points; }

            void Append(ChartPoint point, bool terminal = false) {
                var last = points[points.Count - 1];
                var distance = Distance(last, point);
                if (distance == 0) return;
                length += distance;
                if (!terminal && (Intersects(last, point, source) || Intersects(last, point, target))) crossings++;
                var previous = points[points.Count - 2];
                if (SameAxis(previous, point)) {
                    if ((last.X - previous.X) * (point.X - last.X) + (last.Y - previous.Y) * (point.Y - last.Y) > 0)
                        points.RemoveAt(points.Count - 1);
                    else reversals++;
                }
                points.Add(point);
            }
        }
    }
}
