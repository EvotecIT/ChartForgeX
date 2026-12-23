using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyLayoutEngine {
    // Free space from the end of an edge's straight stub to the caption beside it.
    private const double EndpointCaptionGap = 8;

    /// <summary>Aligned ranks place a fully automatic layered chart; anything the caller positioned or a fixed output frame keeps
    /// the wrapped layout, which places nodes around authored geometry and packs ranks into the frame.</summary>
    private static bool UsesAlignedRanks(TopologyChart chart, TopologyRenderOptions? options) =>
        chart.RankPlacement == TopologyRankPlacement.Aligned && chart.LayoutMode == TopologyLayoutMode.Layered
        && chart.Alignments.Count == 0 && chart.SiblingGrouping == null && chart.HierarchyPreparation == null
        && options?.FitContentToViewport != true && options?.IncludeGroups != false && options?.LayeredOptimizeRanksByCrossings != true
        && chart.Edges.All(edge => edge.Waypoints.Count == 0 && edge.PathGeometry == null && edge.Chips.Count == 0);

    /// <summary>Places one region's items in aligned ranks and plans the edges that join or leave them. Returns the extent used,
    /// or null when the graph is better served by the wrapped layout.</summary>
    private static ChartRect? AlignRanks(TopologyChart chart, TopologyChart local, string? region, AlignedRegionRoutes routes,
        IReadOnlyList<(TopologyEdge Local, TopologyEdge Source)> edges, IReadOnlyDictionary<string, TopologyNode> directNodes, TopologyRenderOptions options) {
        if (local.Nodes.Count == 0) return null;
        var horizontal = local.LayoutDirection is TopologyLayoutDirection.LeftToRight or TopologyLayoutDirection.RightToLeft;
        var reversed = local.LayoutDirection is TopologyLayoutDirection.RightToLeft or TopologyLayoutDirection.BottomToTop;
        var graph = new AlignedRankGraph(new AlignedRankSpacing(Math.Max(TopologyLayoutNormalizer.NodeGap, options.LayeredNodeSpacing ?? (horizontal ? 24 : 32)),
            options.LayeredRankSpacing ?? 44));
        var placed = new Dictionary<string, AlignedRankNode>(StringComparer.Ordinal);
        foreach (var item in local.Nodes) {
            var cross = horizontal ? item.Height : item.Width; var main = horizontal ? item.Width : item.Height;
            placed[item.Id] = graph.AddNode(cross, main, PortRoom(directNodes.TryGetValue(item.Id, out var node) ? node : null, cross));
        }
        var planned = new List<(AlignedRankEdge Route, TopologyEdge Edge, bool Backward)>();
        foreach (var (edge, source) in edges) {
            var backward = AlignedRegionRoutes.RanksBackward(source);
            var first = backward ? edge.TargetNodeId : edge.SourceNodeId; var second = backward ? edge.SourceNodeId : edge.TargetNodeId;
            var route = graph.AddEdge(placed[first], placed[second], edge.MinimumRankSpan);
            ReserveLabel(route, source);
            route.SourcePort = routes.PortOffset(source, first, !backward, horizontal);
            route.TargetPort = routes.PortOffset(source, second, backward, horizontal);
            route.SourceClearance = CaptionClearance(source, first, !backward);
            route.TargetClearance = CaptionClearance(source, second, backward);
            route.SourceCaption = CaptionCross(source, first, !backward); route.TargetCaption = CaptionCross(source, second, backward);
            if (routes.IsPlanned(source)) planned.Add((route, source, backward));
        }
        foreach (var (edge, item, fromSource, after, ends) in routes.Leaving(region)) {
            var border = graph.AddBorder(after);
            var route = after ? graph.AddEdge(placed[item], border, 1) : graph.AddEdge(border, placed[item], 1);
            var offset = routes.PortOffset(edge, item, fromSource, horizontal); var clearance = CaptionClearance(edge, item, fromSource);
            if (after) { route.SourcePort = offset; route.SourceClearance = clearance; } else { route.TargetPort = offset; route.TargetClearance = clearance; }
            route.SourceCaption = CaptionCross(edge, after ? item : "", fromSource); route.TargetCaption = CaptionCross(edge, after ? "" : item, fromSource);
            if (ends) {
                ReserveLabel(route, edge);
                var other = CaptionClearance(edge, "group:" + region, !fromSource);
                if (after) route.TargetClearance = other; else route.SourceClearance = other;
            }
            planned.Add((route, edge, fromSource != after));
        }
        var notes = new AlignedNotes(chart, graph, placed, horizontal, reversed);
        if (!graph.Layout()) return null;

        var bounds = graph.Bounds;
        ChartPoint At(ChartPoint point) {
            var main = reversed ? bounds.Top + bounds.Bottom - point.Y : point.Y;
            return horizontal ? new ChartPoint(main, point.X) : new ChartPoint(point.X, main);
        }
        var columns = new Dictionary<int, int>();
        foreach (var item in local.Nodes.OrderBy(item => placed[item.Id].Cross)) {
            var node = placed[item.Id]; var center = At(new ChartPoint(node.Cross, node.Main));
            item.X = center.X - item.Width / 2; item.Y = center.Y - item.Height / 2;
            columns.TryGetValue(node.Rank, out var column); columns[node.Rank] = column + 1;
            foreach (var key in new[] { "layer", "layout.layer", "layout.layerIndex" }) item.Metadata[key] = node.Layer.ToString(CultureInfo.InvariantCulture);
            item.Metadata["layout.row"] = (horizontal ? column : 0).ToString(CultureInfo.InvariantCulture);
            item.Metadata["layout.column"] = (horizontal ? 0 : column).ToString(CultureInfo.InvariantCulture);
        }
        foreach (var (route, edge, backward) in planned) {
            var points = route.Points.Select(At);
            routes.Add(region, edge, backward ? points.Reverse() : points, route.LabelCenter is { } labelCenter ? At(labelCenter) : null);
        }
        notes.Place(region, routes, At);
        var origin = At(new ChartPoint(bounds.Left, reversed ? bounds.Bottom : bounds.Top));
        return new ChartRect(origin.X, origin.Y, horizontal ? bounds.Height : bounds.Width, horizontal ? bounds.Width : bounds.Height);

        void ReserveLabel(AlignedRankEdge route, TopologyEdge edge) {
            if (!options.IncludeEdgeLabels || EdgeLabelBadge(chart, edge, options) is not { } label) return;
            route.LabelCross = horizontal ? label.Height : label.Width; route.LabelMain = horizontal ? label.Width : label.Height;
        }

        double CaptionClearance(TopologyEdge edge, string item, bool atSource) =>
            Caption(edge, item, atSource) is { } metrics ? (horizontal ? metrics.Width : metrics.Height) + EndpointCaptionGap : 0;

        double CaptionCross(TopologyEdge edge, string item, bool atSource) =>
            Caption(edge, item, atSource) is { } metrics ? (horizontal ? metrics.Height : metrics.Width) + EndpointCaptionGap : 0;

        (double FontSize, double Width, double Height)? Caption(TopologyEdge edge, string item, bool atSource) {
            var caption = atSource ? edge.SourceLabel : edge.TargetLabel;
            return !options.IncludeEndpointLabels || string.IsNullOrWhiteSpace(caption)
                || !AlignedRegionRoutes.EndsAt(item, atSource ? edge.SourceNodeId : edge.TargetNodeId) ? null : EndpointLabelMetrics(options, caption!, 1);
        }
    }

    // Straight sides take edges along most of their length; the point or curve of other shapes only near the middle.
    private static double PortRoom(TopologyNode? node, double cross) {
        var half = cross / 2;
        // An actor is a thin figure over its caption.
        if (node != null && TopologyNodeShapeGeometry.IsActor(node)) return half * .15;
        return node?.Shape is null or TopologyNodeShape.Rectangle or TopologyNodeShape.Rounded ? Math.Max(0, half - 10) : half * .4;
    }
}
