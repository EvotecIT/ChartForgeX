using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

/// <summary>
/// Collects the routes planned region by region. An edge that leaves its region is planned in parts: one inside each region it
/// leaves or enters, up to that region's border, and one in the region that holds both ends. The parts meet at the borders.
/// </summary>
internal sealed class AlignedRegionRoutes {
    private const string Root = "";

    private readonly TopologyChart _chart;
    private readonly IReadOnlyDictionary<string, TopologyNode> _nodes;
    private readonly IReadOnlyDictionary<string, TopologyGroup> _groups;
    private readonly Func<string, string?, string?> _itemIn;
    private readonly Dictionary<TopologyEdge, Crossing> _crossings = new();
    private readonly Dictionary<string, HashSet<TopologyEdge>> _reversed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<TopologyEdge, Part>> _parts = new(StringComparer.Ordinal);

    private readonly Dictionary<string, List<TopologyAnnotation>> _notes = new(StringComparer.Ordinal);

    /// <param name="chart">The prepared chart.</param>
    /// <param name="nodes">Its nodes by id.</param>
    /// <param name="groups">Its groups by id.</param>
    /// <param name="itemIn">Resolves the item that stands for an endpoint in a region: its node, or the group around it.</param>
    internal AlignedRegionRoutes(TopologyChart chart, IReadOnlyDictionary<string, TopologyNode> nodes, IReadOnlyDictionary<string, TopologyGroup> groups,
        Func<string, string?, string?> itemIn) {
        _chart = chart; _nodes = nodes; _groups = groups; _itemIn = itemIn;
        foreach (var edge in chart.Edges) if (FindCrossing(edge) is { } crossing) _crossings[edge] = crossing;
    }

    /// <summary>Gets the edges that start or end in the region and leave it, with the item they start from or end at there and
    /// whether the region's own border is their other end.</summary>
    internal IEnumerable<(TopologyEdge Edge, string Item, bool FromSource, bool After, bool Ends)> Leaving(string? region) {
        if (region == null) yield break;
        foreach (var edge in _chart.Edges) {
            if (!_crossings.TryGetValue(edge, out var crossing) || !crossing.IsPlanned) continue;
            var fromSource = crossing.SourceRegions.Contains(region);
            if (!fromSource && !crossing.TargetRegions.Contains(region)) continue;
            yield return (edge, _itemIn(fromSource ? edge.SourceNodeId : edge.TargetNodeId, region)!, fromSource, fromSource == crossing.SourceIsLow, crossing.Container == region);
        }
    }

    /// <summary>Tells whether an edge joining two items of a region is planned here; the router draws the others.</summary>
    internal bool IsPlanned(TopologyEdge edge) => _crossings.TryGetValue(edge, out var crossing) ? crossing.IsPlanned : AcceptsPlannedRoute(edge);

    /// <summary>Tells whether the end of an edge is the endpoint itself in this region, not a group around it.</summary>
    internal static bool EndsAt(string item, string endpoint) => item == "node:" + endpoint || item == "group:" + endpoint;

    /// <summary>Gets how far from the middle of a group's border the planned part inside it comes out.</summary>
    internal double? PortOffset(TopologyEdge edge, string item, bool source, bool horizontal) {
        const string prefix = "group:";
        if (!item.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var region = item.Substring(prefix.Length);
        if (!_parts.TryGetValue(region, out var parts) || !parts.TryGetValue(edge, out var part)) return null;
        var group = _groups[region]; var border = part.Points[source ? part.Points.Count - 1 : 0];
        return horizontal ? border.Y - group.Y - group.Height / 2 : border.X - group.X - group.Width / 2;
    }

    internal void Add(string? region, TopologyEdge edge, IEnumerable<ChartPoint> points, ChartPoint? labelCenter) {
        if (!_parts.TryGetValue(region ?? Root, out var parts)) _parts[region ?? Root] = parts = new Dictionary<TopologyEdge, Part>();
        parts[edge] = new Part(points.ToList(), labelCenter);
    }

    /// <summary>Keeps a note placed in a region, which moves with it.</summary>
    internal void AddNote(string? region, TopologyAnnotation note, ChartPoint origin, IEnumerable<ChartPoint> leader) {
        note.Placement = new TopologyNotePlacement(origin, leader);
        if (!_notes.TryGetValue(region ?? Root, out var notes)) _notes[region ?? Root] = notes = new List<TopologyAnnotation>();
        notes.Add(note);
    }

    internal void Shift(string? region, double dx, double dy) {
        if (_notes.TryGetValue(region ?? Root, out var notes))
            foreach (var note in notes) note.Placement = note.Placement!.Transform(point => new ChartPoint(point.X + dx, point.Y + dy));
        if (!_parts.TryGetValue(region ?? Root, out var parts)) return;
        foreach (var part in parts.Values) part.Shift(dx, dy);
    }

    /// <summary>Joins the parts of every fully planned edge into its waypoints.</summary>
    internal void Apply() {
        foreach (var edge in _chart.Edges) {
            var points = new List<ChartPoint>(); ChartPoint? labelCenter = null; var complete = true;
            void Join(string? region) {
                if (!_parts.TryGetValue(region ?? Root, out var parts) || !parts.TryGetValue(edge, out var part)) { complete = false; return; }
                foreach (var point in part.Points) AlignedRankGraph.AddPoint(points, point.X, point.Y);
                labelCenter = part.LabelCenter ?? labelCenter;
            }
            if (_crossings.TryGetValue(edge, out var crossing)) {
                if (!crossing.IsPlanned) continue;
                foreach (var region in crossing.SourceRegions) Join(region);
                if (crossing.Container == null) Join(crossing.Common);
                foreach (var region in crossing.TargetRegions.AsEnumerable().Reverse()) Join(region);
            } else Join(RegionOf(edge.SourceNodeId));
            if (!complete || points.Count < 2) continue;
            if (crossing?.Container is { } container) ReachBorder(points, _groups[container], edge.SourceNodeId == container);
            edge.Waypoints.Clear(); edge.Waypoints.AddRange(points);
            edge.RouteLabelCenter = labelCenter;
            edge.SourcePort = Facing(points[0], points[1]);
            edge.TargetPort = Facing(points[points.Count - 1], points[points.Count - 2]);
            edge.LayoutInference |= TopologyEdgeLayoutInference.SourcePort | TopologyEdgeLayoutInference.TargetPort | TopologyEdgeLayoutInference.RouteEnds;
            edge.Metadata["layout.route"] = "aligned-ranks";
        }
    }

    // The region's padding lies between its placed content and the border the edge ends on.
    private void ReachBorder(List<ChartPoint> points, TopologyGroup group, bool atStart) {
        var end = points[atStart ? 0 : points.Count - 1]; var next = points[atStart ? 1 : points.Count - 2];
        var border = Direction(group.Id) is TopologyLayoutDirection.LeftToRight or TopologyLayoutDirection.RightToLeft
            ? new ChartPoint(end.X < next.X ? group.X : group.X + group.Width, end.Y)
            : new ChartPoint(end.X, end.Y < next.Y ? group.Y : group.Y + group.Height);
        points[atStart ? 0 : points.Count - 1] = border;
    }

    private Crossing? FindCrossing(TopologyEdge edge) {
        if (!Exists(edge.SourceNodeId) || !Exists(edge.TargetNodeId)) return null;
        var source = RegionsAround(edge.SourceNodeId); var target = RegionsAround(edge.TargetNodeId);
        var common = source.First(target.Contains);
        var fromSource = source.TakeWhile(region => region != common).Select(region => region!).ToList();
        var toTarget = target.TakeWhile(region => region != common).Select(region => region!).ToList();
        if (fromSource.Count == 0 && toTarget.Count == 0) return null;
        // An edge between a group and something inside it runs from the group's border inwards.
        var container = target.Contains(edge.SourceNodeId) ? edge.SourceNodeId : source.Contains(edge.TargetNodeId) ? edge.TargetNodeId : null;
        if (container != null) {
            var inward = Direction(container); var inner = container == edge.SourceNodeId ? toTarget : fromSource;
            var sourceIsLow = inward switch {
                // The bottom border is free of the group's caption.
                TopologyLayoutDirection.BottomToTop => container == edge.SourceNodeId,
                TopologyLayoutDirection.TopToBottom => container != edge.SourceNodeId,
                _ => !RanksBackward(edge)
            };
            return new Crossing(common, fromSource, toTarget, AcceptsPlannedRoute(edge)
                && inner.All(region => Direction(region) == inward && !HoldsCompartments(region) && !IsCompartment(region)), sourceIsLow, container);
        }
        var flow = Direction(common);
        // Regions that run the other way, or whose parts are stacked as compartments, have no border on the edge's way.
        var planned = AcceptsPlannedRoute(edge) && _itemIn(edge.SourceNodeId, common) != _itemIn(edge.TargetNodeId, common) && !HoldsCompartments(common)
            && fromSource.Concat(toTarget).All(region => Direction(region) == flow && !HoldsCompartments(region) && !IsCompartment(region));
        var reversed = planned && Reversed(common).Contains(edge);
        return new Crossing(common, fromSource, toTarget, planned, RanksBackward(edge) == reversed);
    }

    private bool Exists(string id) => _nodes.ContainsKey(id) || _groups.ContainsKey(id);

    private string? RegionOf(string id) => _nodes.TryGetValue(id, out var node) ? node.GroupId : _groups[id].ParentGroupId;

    // The regions around an endpoint from the inside out, ending with the chart itself.
    private List<string?> RegionsAround(string id) {
        var regions = new List<string?>();
        for (var region = RegionOf(id); ; region = _groups[region].ParentGroupId) {
            regions.Add(region);
            if (region == null) return regions;
        }
    }

    private TopologyLayoutDirection Direction(string? region) =>
        region == null ? _chart.LayoutDirection : TopologyGroupHierarchy.ResolveDirection(_groups[region], id => _groups[id], _chart.LayoutDirection);

    private bool IsCompartment(string region) => _groups[region].Presentation == TopologyGroupPresentation.Compartment;

    private bool HoldsCompartments(string? region) =>
        _chart.Groups.Any(group => group.ParentGroupId == region && group.Presentation == TopologyGroupPresentation.Compartment);

    // Whether an edge runs against the flow is settled by the shape of the graph alone, so it is known before anything is placed.
    private HashSet<TopologyEdge> Reversed(string? region) {
        if (_reversed.TryGetValue(region ?? Root, out var known)) return known;
        var graph = new AlignedRankGraph(default);
        var items = new Dictionary<string, AlignedRankNode>(StringComparer.Ordinal);
        foreach (var node in _chart.Nodes) if (node.GroupId == region) items["node:" + node.Id] = graph.AddNode(0, 0, 0);
        foreach (var group in _chart.Groups) if (group.ParentGroupId == region) items["group:" + group.Id] = graph.AddNode(0, 0, 0);
        var edges = new List<(AlignedRankEdge Route, TopologyEdge Edge)>();
        foreach (var edge in _chart.Edges) {
            var source = _itemIn(edge.SourceNodeId, region); var target = _itemIn(edge.TargetNodeId, region);
            if (source == null || target == null || source == target) continue;
            edges.Add((RanksBackward(edge) ? graph.AddEdge(items[target], items[source], 1) : graph.AddEdge(items[source], items[target], 1), edge));
        }
        graph.BreakCycles();
        return _reversed[region ?? Root] = new HashSet<TopologyEdge>(edges.Where(item => item.Route.IsReversed).Select(item => item.Edge));
    }

    /// <summary>Tells whether the target of an edge comes before its source in the flow.</summary>
    internal static bool RanksBackward(TopologyEdge edge) => edge.Direction == VisualLinkDirection.Backward && !edge.RanksAsWritten;

    // Named and authored ports, and captions drawn outside their node's box, are met by the router.
    private bool AcceptsPlannedRoute(TopologyEdge edge) {
        if (edge.SourcePort != TopologyEdgePort.Auto || edge.TargetPort != TopologyEdgePort.Auto
            || !string.IsNullOrWhiteSpace(edge.SourcePortId) || !string.IsNullOrWhiteSpace(edge.TargetPortId)) return false;
        return Meets(edge.SourceNodeId) && Meets(edge.TargetNodeId);
        bool Meets(string id) => !_nodes.TryGetValue(id, out var node) || !TopologyExternalCaption.HasPolicy(node);
    }

    private static TopologyEdgePort Facing(ChartPoint end, ChartPoint next) =>
        Math.Abs(next.X - end.X) > Math.Abs(next.Y - end.Y) ? next.X > end.X ? TopologyEdgePort.Right : TopologyEdgePort.Left
            : next.Y > end.Y ? TopologyEdgePort.Bottom : TopologyEdgePort.Top;

    /// <summary>The regions an edge passes between its two ends.</summary>
    private sealed class Crossing {
        internal Crossing(string? common, List<string> sourceRegions, List<string> targetRegions, bool isPlanned, bool sourceIsLow, string? container = null) {
            Container = container; Common = common; SourceRegions = sourceRegions; TargetRegions = targetRegions; IsPlanned = isPlanned; SourceIsLow = sourceIsLow;
        }

        /// <summary>Gets the end of the edge that is a group around its other end.</summary>
        internal string? Container { get; }
        internal string? Common { get; }
        /// <summary>Gets the regions left on the way from the source, from the inside out.</summary>
        internal List<string> SourceRegions { get; }
        /// <summary>Gets the regions entered on the way to the target, from the inside out.</summary>
        internal List<string> TargetRegions { get; }
        internal bool IsPlanned { get; }
        internal bool SourceIsLow { get; }
    }

    private sealed class Part {
        internal Part(List<ChartPoint> points, ChartPoint? labelCenter) { Points = points; LabelCenter = labelCenter; }

        internal List<ChartPoint> Points { get; }
        internal ChartPoint? LabelCenter { get; private set; }

        internal void Shift(double dx, double dy) {
            for (var i = 0; i < Points.Count; i++) Points[i] = new ChartPoint(Points[i].X + dx, Points[i].Y + dy);
            if (LabelCenter is { } center) LabelCenter = new ChartPoint(center.X + dx, center.Y + dy);
        }
    }
}
