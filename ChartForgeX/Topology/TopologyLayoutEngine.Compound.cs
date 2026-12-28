using System;
using System.Collections.Generic;
using System.Linq;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyLayoutEngine {
    private const double SameRankConnectorSpacing = 50;

    /// <summary>Uses the native rank layout recursively, treating child regions as measured layout items.</summary>
    private static bool TryApplyCompoundLayered(TopologyChart chart, TopologyRenderOptions? options, bool inferRoutes = true, bool compact = false) {
        var groupIds = new HashSet<string>(chart.Groups.Select(group => group.Id), StringComparer.Ordinal);
        var aligned = UsesAlignedRanks(chart, options);
        if (!aligned && !chart.Groups.Any(group => group.ParentGroupId != null || group.LayoutDirection.HasValue)
            && !chart.Edges.Any(edge => groupIds.Contains(edge.SourceNodeId) || groupIds.Contains(edge.TargetNodeId))
            && !(chart.Alignments.Count > 0 && chart.Groups.Count > 0)) return false;
        // Explicitly positioned diagrams keep their authored geometry. Compound automatic
        // layout applies only while the entire layout tree is automatic.
        if (chart.Nodes.Any(node => node.HasPositionOverride || !IsUnset(node.X) || !IsUnset(node.Y))
            || chart.Groups.Any(group => group.HasPositionOverride || group.X != 0 || group.Y != 0)) return false;
        var hierarchy = TopologyGroupHierarchy.Validate(chart.Groups.Select(group => (group.Id, group.ParentGroupId)));
        if (!hierarchy.IsValid) throw new TopologyValidationException(hierarchy);
        var groups = chart.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var swimlane = chart.LayoutMode == TopologyLayoutMode.Swimlane;
        var swimlaneConstraint = swimlane ? SwimlaneRankConstraint(chart, options) : null;
        var localOptions = (options ?? new TopologyRenderOptions()).CloneForRendering();
        localOptions.FitContentToViewport = !compact;
        localOptions.IncludeLegend = false;
        if (swimlane) {
            localOptions.LayeredNodeSpacing ??= 24;
            localOptions.LayeredRankSpacing ??= 96;
        }
        // Routes planned inside a region move with it while the regions around it are placed.
        var plannedRoutes = aligned ? new AlignedRegionRoutes(chart, nodes, groups, ImmediateItem) : null;
        LayoutContainer(null);
        plannedRoutes?.Apply();
        // Inferred paths from a local contracted graph are intentionally never copied:
        // real endpoints are routed against the fully expanded final geometry.
        if (inferRoutes) InferCompoundRoutes(chart, groups);
        return true;

        void LayoutContainer(string? parentId) {
            var inheritedDirection = parentId == null ? chart.LayoutDirection
                : TopologyGroupHierarchy.ResolveDirection(groups[parentId], id => groups[id], chart.LayoutDirection);
            var orderedResponsibilities = false;
            var children = swimlane && parentId == null ? SwimlaneRootGroups(chart, options, out orderedResponsibilities).ToArray()
                : chart.Groups.Where(group => group.ParentGroupId == parentId).ToArray();
            foreach (var child in children) {
                LayoutContainer(child.Id);
            }
            var directNodes = chart.Nodes.Where(node => node.GroupId == parentId).ToArray();
            if (parentId != null && children.Any(group => group.Presentation == TopologyGroupPresentation.Compartment)) {
                PlaceCompartments(chart, groups[parentId], children, directNodes.Length, inheritedDirection, localOptions, ShiftGroup);
                return;
            }
            var local = new TopologyChart {
                LayoutMode = TopologyLayoutMode.Layered, LayoutDirection = inheritedDirection,
                Viewport = new TopologyViewport { Width = chart.Viewport.Width, Height = chart.Viewport.Height, Padding = 24 },
                TextMeasurement = chart.TextMeasurement, RenderOptions = localOptions
            };
            var directByKey = directNodes.ToDictionary(node => "node:" + node.Id, StringComparer.Ordinal);
            var childrenByKey = children.ToDictionary(group => "group:" + group.Id, StringComparer.Ordinal);
            foreach (var entry in directByKey) local.Nodes.Add(Item(entry.Key, entry.Value.Label, LayeredNodeWidth(chart, entry.Value), LayeredNodeHeight(chart, entry.Value)));
            foreach (var entry in childrenByKey) local.Nodes.Add(Item(entry.Key, entry.Value.Label, entry.Value.Width, entry.Value.Height));
            if (swimlane) {
                foreach (var item in local.Nodes) {
                    var rank = directByKey.TryGetValue(item.Id, out var sourceNode) ? GetLayer(sourceNode)
                        : chart.Nodes.Where(node => BelongsTo(node.GroupId, childrenByKey[item.Id].Id)).Select(GetLayer).DefaultIfEmpty(0).Min();
                    item.Metadata["layer"] = rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            var rankConstraints = new HashSet<TopologyEdge>();
            var localEdges = new List<(TopologyEdge Local, TopologyEdge Source)>();
            foreach (var edge in chart.Edges) {
                var source = ImmediateItem(edge.SourceNodeId, parentId);
                var target = ImmediateItem(edge.TargetNodeId, parentId);
                if (source == null || target == null || source == target && !(aligned && edge.SourceNodeId == edge.TargetNodeId)) continue;
                var localEdge = Clone(edge);
                localEdge.SourceNodeId = source; localEdge.TargetNodeId = target;
                localEdge.Waypoints.Clear(); localEdge.SourcePort = TopologyEdgePort.Auto; localEdge.TargetPort = TopologyEdgePort.Auto;
                local.Edges.Add(localEdge); localEdges.Add((localEdge, edge));
                if (swimlaneConstraint == null || swimlaneConstraint(edge)) rankConstraints.Add(localEdge);
            }
            if (plannedRoutes != null && AlignRanks(chart, local, parentId, plannedRoutes, localEdges, directByKey, localOptions) is { } extent) {
                PlaceContainer(parentId, directByKey, childrenByKey, local, extent);
                return;
            }
            var optimizeRanks = options?.LayeredOptimizeRanksByCrossings == true;
            ApplyEdgeRankHints(local, force: true, rankConstraint: swimlaneConstraint == null ? null : rankConstraints.Contains,
                preserveAuthoredRanks: swimlane || optimizeRanks, optimizeCrossings: optimizeRanks);
            var bands = orderedResponsibilities ? new LayeredResponsibilityBands(local, localOptions) : null;
            // Only the root spreads across the viewport. A group's local pass packs its items, so the
            // measured shell hugs its children instead of inheriting the viewport's empty cells.
            localOptions.FitContentToViewport = parentId == null && !compact;
            // Packed items in one rank sit a node gap apart; an edge between two of them needs room
            // for its own line and arrowhead (and its return edge) instead of the bare gap.
            var authoredSpacing = localOptions.LayeredNodeSpacing;
            if (parentId != null && local.Edges.Any(edge => GetLayer(local.Nodes.First(item => item.Id == edge.SourceNodeId))
                    == GetLayer(local.Nodes.First(item => item.Id == edge.TargetNodeId))))
                localOptions.LayeredNodeSpacing = Math.Max(authoredSpacing ?? 0, SameRankConnectorSpacing);
            ApplyLayered(local, localOptions, inferRoutes && bands == null, ranksPrepared: swimlane || optimizeRanks, responsibilityBands: bands,
                regionItems: compact ? null : new HashSet<string>(childrenByKey.Keys, StringComparer.Ordinal));
            localOptions.LayeredNodeSpacing = authoredSpacing;
            if (parentId != null && bands == null) AlignLoneRanksWithPredecessors(local);
            var left = local.Nodes.Select(node => node.X).DefaultIfEmpty(0).Min();
            var top = local.Nodes.Select(node => node.Y).DefaultIfEmpty(0).Min();
            PlaceContainer(parentId, directByKey, childrenByKey, local, new ChartForgeX.Primitives.ChartRect(left, top,
                local.Nodes.Select(node => node.X + node.Width - left).DefaultIfEmpty(142).Max(), local.Nodes.Select(node => node.Y + node.Height - top).DefaultIfEmpty(48).Max()));
        }

        void PlaceContainer(string? parentId, Dictionary<string, TopologyNode> directByKey, Dictionary<string, TopologyGroup> childrenByKey, TopologyChart local,
            ChartForgeX.Primitives.ChartRect extent) {
            var minX = extent.X; var minY = extent.Y; var width = extent.Width; var height = extent.Height;
            var insetX = 24d;
            var insetY = 24d;
            if (parentId != null) {
                var parent = groups[parentId];
                var compartment = parent.Presentation == TopologyGroupPresentation.Compartment;
                var labelWidth = compartment || !parent.ShowLabel ? 0 : EstimateTextWidth(parent.Label, 12, true, chart.TextMeasurement) + 48;
                // An authored size without a position is the smallest shell.
                var minimumWidth = parent.Width; var minimumHeight = parent.Height;
                parent.Width = Math.Max(Math.Max(Math.Max(190, width + 48), labelWidth), minimumWidth);
                parent.Height = Math.Max(Math.Max(80, height + 48), minimumHeight);
                if (!compartment && TopologyGroupHeader.IsDrawn(localOptions)) {
                    insetY = TopologyGroupHeader.ReservedBounds(chart, parent, localOptions).Bottom - parent.Y + 12;
                    parent.Height = Math.Max(Math.Max(80, height + insetY + 24), minimumHeight);
                }
                // A shell wider than its content, because of its title or least width, keeps the content in the middle.
                if (aligned || minimumWidth > 0) insetX = (parent.Width - width) / 2;
                if (minimumHeight > 0) insetY += Math.Max(0, parent.Height - height - insetY - 24) / 2;
                parent.X = 0; parent.Y = 0;
            } else {
                insetX = chart.Viewport.Padding;
                insetY = chart.Viewport.Padding + (string.IsNullOrWhiteSpace(chart.Title) ? 0 : 72);
            }
            foreach (var item in local.Nodes) {
                var x = item.X - minX + insetX;
                var y = item.Y - minY + insetY;
                if (directByKey.TryGetValue(item.Id, out var node)) {
                    node.X = x + (item.Width - node.Width) / 2; node.Y = y + TopologyNodeFootprint.TopInset(chart, node);
                    foreach (var metadata in item.Metadata) node.Metadata[metadata.Key] = metadata.Value;
                } else ShiftGroup(childrenByKey[item.Id], x, y);
            }
            plannedRoutes?.Shift(parentId, insetX - minX, insetY - minY);
        }

        TopologyNode Item(string id, string label, double width, double height) => new() {
            Id = id, Label = label, Width = width, Height = height, PreserveDisplayModeSize = true,
            Shape = TopologyNodeShape.Rectangle, ShowStatusBadge = false
        };

        string? ImmediateItem(string endpoint, string? parentId) {
            var groupId = nodes.TryGetValue(endpoint, out var node) ? node.GroupId
                : groups.TryGetValue(endpoint, out var group) ? group.ParentGroupId : null;
            if (!nodes.ContainsKey(endpoint) && !groups.ContainsKey(endpoint)) return null;
            var itemId = (nodes.ContainsKey(endpoint) ? "node:" : "group:") + endpoint;
            while (groupId != parentId) {
                if (groupId == null || !groups.TryGetValue(groupId, out var parentGroup)) return null;
                itemId = "group:" + groupId; groupId = parentGroup.ParentGroupId;
            }
            return itemId;
        }

        void ShiftGroup(TopologyGroup group, double x, double y) {
            var dx = x - group.X; var dy = y - group.Y;
            group.X = x; group.Y = y;
            plannedRoutes?.Shift(group.Id, dx, dy);
            foreach (var node in chart.Nodes.Where(node => BelongsTo(node.GroupId, group.Id))) { node.X += dx; node.Y += dy; }
            foreach (var descendant in chart.Groups.Where(other => other.Id != group.Id && BelongsTo(other.ParentGroupId, group.Id))) {
                descendant.X += dx; descendant.Y += dy;
                plannedRoutes?.Shift(descendant.Id, dx, dy);
            }
        }

        bool BelongsTo(string? groupId, string ancestorId) {
            while (groupId != null && groups.TryGetValue(groupId, out var group)) {
                if (groupId == ancestorId) return true;
                groupId = group.ParentGroupId;
            }
            return false;
        }
    }

    /// <summary>
    /// A packed rank holding one item lines it up with the items that feed it instead of the middle of the rank
    /// block, so a sibling whose edges leave the region keeps a clear lane past it on the outer side.
    /// </summary>
    private static void AlignLoneRanksWithPredecessors(TopologyChart local) {
        var horizontal = local.LayoutDirection is TopologyLayoutDirection.LeftToRight or TopologyLayoutDirection.RightToLeft;
        var byId = local.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        foreach (var rank in local.Nodes.GroupBy(GetLayer).OrderBy(group => group.Key).Where(group => group.Count() == 1)) {
            var item = rank.Single();
            var feeders = local.Edges.Where(edge => edge.TargetNodeId == item.Id && byId.TryGetValue(edge.SourceNodeId, out var source)
                    && GetLayer(source) < rank.Key).Select(edge => byId[edge.SourceNodeId]).Distinct().ToArray();
            if (feeders.Length == 0) continue;
            var center = feeders.Average(node => horizontal ? CenterY(node) : CenterX(node));
            if (horizontal) item.Y = center - item.Height / 2; else item.X = center - item.Width / 2;
        }
    }

    /// <summary>Associates group ports and selects the canonical obstacle route for inferred automatic connections.</summary>
    private static void InferCompoundRoutes(TopologyChart chart, IReadOnlyDictionary<string, TopologyGroup> groups,
        bool preserveRouting = false, bool avoidOrthogonalObstacles = false) {
        var endpoints = TopologyGroupEndpoints.Resolve(chart);
        foreach (var edge in chart.Edges.Where(edge => edge.Waypoints.Count == 0)) {
            // Authored waypoints bypass inference. The bounded-grid policy promotes only
            // ordinary orthogonal routes, keeping explicit straight/curved choices and ports.
            if (!preserveRouting || avoidOrthogonalObstacles && edge.Routing == TopologyEdgeRouting.Orthogonal)
                edge.Routing = TopologyEdgeRouting.ObstacleAvoidingOrthogonal;
            if (!endpoints.TryGetValue(edge.SourceNodeId, out var source) || !endpoints.TryGetValue(edge.TargetNodeId, out var target)) continue;
            if (groups.ContainsKey(source.Id) && edge.SourcePort == TopologyEdgePort.Auto)
                edge.SourcePort = GroupPort(source, target);
            if (groups.ContainsKey(target.Id) && edge.TargetPort == TopologyEdgePort.Auto)
                edge.TargetPort = GroupPort(target, source);
        }
        TopologyEdgePort GroupPort(TopologyNode group, TopologyNode other) {
            var dx = CenterX(other) - CenterX(group);
            var dy = CenterY(other) - CenterY(group);
            if (Math.Abs(dx) >= Math.Abs(dy)) return dx < 0 ? TopologyEdgePort.Left : TopologyEdgePort.Right;
            if (dy > 0) return TopologyEdgePort.Bottom;
            // An item directly above enters through the top border beside the title, which sits inside
            // the shell. Otherwise a side entry reaches the shell below the reserved header.
            var overlaps = other.X < group.X + group.Width && other.X + other.Width > group.X;
            return overlaps ? TopologyEdgePort.Top : dx < 0 ? TopologyEdgePort.Left : TopologyEdgePort.Right;
        }

    }

}
