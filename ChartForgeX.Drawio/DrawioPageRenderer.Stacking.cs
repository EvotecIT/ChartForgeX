using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private const int MaximumStackingChecks = 200000;

    private void ReportStacking() {
        var visible = _vertices.Values.Where(vertex => vertex.HasVisibleInk).Concat(_captions
            .Where(item => item.Node.Opacity != 0 && (item.Node.SurfacePaths.Count > 0 ||
                item.Node.TextStyle?.Color?.A != 0 && !string.IsNullOrWhiteSpace(item.Node.Label)))
            .Select(item => {
                var node = item.Node;
                var bounds = new ChartRect(node.X, node.Y, node.Width, node.Height);
                return new PlacedVertex(node.Id, bounds, item.Order, 0, false) { InkBounds = bounds };
            })).OrderBy(vertex => vertex.Order).ToArray();
        var nodes = visible.Where(vertex => !vertex.IsGroup).ToArray();
        var groups = visible.Where(vertex => vertex.IsGroup).ToArray();
        var checks = 0;
        foreach (var connector in _mappedEdges) {
            if (connector.Edge.Opacity == 0) continue;
            foreach (var node in nodes) {
                if (node.Order >= connector.Source.Order) break;
                if (!WithinBudget()) return;
                if (node.Id == connector.Edge.SourceNodeId || node.Id == connector.Edge.TargetNodeId) continue;
                if (!RouteIntersects(connector.Route, node.StackingBounds)) {
                    if (checks > MaximumStackingChecks) return;
                    continue;
                }
                Report("StackingApproximated", "A connector authored above a shape may be painted behind it by the native topology drawing order.", connector.Source.Cell.Id);
                break;
            }
            foreach (var group in groups) {
                if (!WithinBudget()) return;
                if (group.Order <= connector.Source.Order) continue;
                if (!RouteIntersects(connector.Route, group.StackingBounds)) {
                    if (checks > MaximumStackingChecks) return;
                    continue;
                }
                Report("StackingApproximated", "A connector authored behind a container may be painted above it by the native topology drawing order.", connector.Source.Cell.Id);
                break;
            }
        }
        foreach (var group in groups) {
            foreach (var earlier in visible) {
                if (earlier.Order >= group.Order) break;
                if (!WithinBudget()) return;
                if (earlier.IsGroup && earlier.Depth <= group.Depth) continue;
                if (!Overlaps(earlier.StackingBounds, group.StackingBounds)) continue;
                Report("StackingApproximated", "A container may paint behind an earlier shape or nested container in the native topology drawing order.", group.Id);
                break;
            }
        }

        bool RouteIntersects(IReadOnlyList<ChartPoint> route, ChartRect bounds) {
            for (var index = 1; index < route.Count; index++) {
                if (!WithinBudget()) return false;
                if (Intersects(route[index - 1], route[index], bounds)) return true;
            }
            return false;
        }

        bool WithinBudget() {
            if (++checks <= MaximumStackingChecks) return true;
            Report("StackingUnverified", "The page is too complex to verify cross-kind stacking within the import work limit.");
            return false;
        }
    }

    private static bool Overlaps(ChartRect a, ChartRect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    private static bool Intersects(ChartPoint start, ChartPoint end, ChartRect bounds) {
        var enter = 0d;
        var leave = 1d;
        return ClipAxis(start.X, end.X, bounds.Left, bounds.Right, ref enter, ref leave)
            && ClipAxis(start.Y, end.Y, bounds.Top, bounds.Bottom, ref enter, ref leave);
    }

    private static bool ClipAxis(double start, double end, double lower, double upper, ref double enter, ref double leave) {
        if (start == end) return start >= lower && start <= upper;
        var first = (lower - start) / (end - start);
        var second = (upper - start) / (end - start);
        enter = Math.Max(enter, Math.Min(first, second));
        leave = Math.Min(leave, Math.Max(first, second));
        return enter <= leave;
    }
}
