using System;

namespace ChartForgeX.Topology;

public static partial class TopologyChartExtensions {
    /// <summary>Adds a node that the layout places. Everything but its identity is set in <paramref name="configure"/>.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The node id.</param>
    /// <param name="label">The node label.</param>
    /// <param name="configure">Sets the kind, status, group, icon, size and other details of the node.</param>
    /// <returns>The same chart.</returns>
    /// <example><code>chart.Node("db", "Database", n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy));</code></example>
    public static TopologyChart Node(this TopologyChart chart, string id, string label, Action<TopologyNode>? configure = null) =>
        AppendNode(chart, new TopologyNode { Id = RequiredText(id, nameof(id), "Topology node ids"), Label = RequiredText(label, nameof(label), "Topology node labels") }, configure);

    /// <summary>Adds a node at a fixed position.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The node id.</param>
    /// <param name="label">The node label.</param>
    /// <param name="x">The x-coordinate of the left edge.</param>
    /// <param name="y">The y-coordinate of the top edge.</param>
    /// <param name="configure">Sets the kind, status, group, icon, size and other details of the node.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart Node(this TopologyChart chart, string id, string label, double x, double y, Action<TopologyNode>? configure = null) {
        ValidateFinite(x, nameof(x), "Topology node x-coordinates");
        ValidateFinite(y, nameof(y), "Topology node y-coordinates");
        return AppendNode(chart, new TopologyNode { Id = RequiredText(id, nameof(id), "Topology node ids"), Label = RequiredText(label, nameof(label), "Topology node labels"), X = x, Y = y }, configure);
    }

    /// <summary>Adds a group that the layout places and sizes.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The group id.</param>
    /// <param name="label">The group label.</param>
    /// <param name="configure">Sets the status, subtitle, icon and other details of the group.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart Group(this TopologyChart chart, string id, string label, Action<TopologyGroup>? configure = null) =>
        AppendGroup(chart, new TopologyGroup { Id = RequiredText(id, nameof(id), "Topology group ids"), Label = RequiredText(label, nameof(label), "Topology group labels") }, configure);

    /// <summary>Adds a group with a fixed position and size.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The group id.</param>
    /// <param name="label">The group label.</param>
    /// <param name="x">The x-coordinate of the left edge.</param>
    /// <param name="y">The y-coordinate of the top edge.</param>
    /// <param name="width">The group width.</param>
    /// <param name="height">The group height.</param>
    /// <param name="configure">Sets the status, subtitle, icon and other details of the group.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart Group(this TopologyChart chart, string id, string label, double x, double y, double width, double height, Action<TopologyGroup>? configure = null) {
        ValidateFinite(x, nameof(x), "Topology group x-coordinates");
        ValidateFinite(y, nameof(y), "Topology group y-coordinates");
        ValidateNonNegative(width, nameof(width), "Topology group widths");
        ValidateNonNegative(height, nameof(height), "Topology group heights");
        return AppendGroup(chart, new TopologyGroup {
            Id = RequiredText(id, nameof(id), "Topology group ids"), Label = RequiredText(label, nameof(label), "Topology group labels"),
            X = x, Y = y, Width = width, Height = height, HasPositionOverride = HasCoordinateOverride(x) || HasCoordinateOverride(y)
        }, configure);
    }

    /// <summary>Adds an edge between two nodes or groups.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The edge id.</param>
    /// <param name="sourceNodeId">The source node or group id; node ids take precedence.</param>
    /// <param name="targetNodeId">The target node or group id; node ids take precedence.</param>
    /// <param name="label">The optional edge label.</param>
    /// <param name="configure">Sets the kind, status, direction, routing, extra labels and other details of the edge.</param>
    /// <returns>The same chart.</returns>
    /// <example><code>chart.Edge("web-db", "web", "db", "SQL", e => e.Direction(VisualLinkDirection.Forward));</code></example>
    public static TopologyChart Edge(this TopologyChart chart, string id, string sourceNodeId, string targetNodeId, string? label = null, Action<TopologyEdge>? configure = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var edge = new TopologyEdge {
            Id = RequiredText(id, nameof(id), "Topology edge ids"),
            SourceNodeId = RequiredText(sourceNodeId, nameof(sourceNodeId), "Topology edge source node ids"),
            TargetNodeId = RequiredText(targetNodeId, nameof(targetNodeId), "Topology edge target node ids"),
            Label = label
        };
        configure?.Invoke(edge);
        chart.Edges.Add(edge);
        return chart;
    }

    /// <summary>Adds an unlabelled edge between two nodes or groups.</summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="id">The edge id.</param>
    /// <param name="sourceNodeId">The source node or group id; node ids take precedence.</param>
    /// <param name="targetNodeId">The target node or group id; node ids take precedence.</param>
    /// <param name="configure">Sets the kind, status, direction, routing and other details of the edge.</param>
    /// <returns>The same chart.</returns>
    public static TopologyChart Edge(this TopologyChart chart, string id, string sourceNodeId, string targetNodeId, Action<TopologyEdge> configure) =>
        chart.Edge(id, sourceNodeId, targetNodeId, null, configure ?? throw new ArgumentNullException(nameof(configure)));

    /// <summary>Applies a catalog icon to the node: its id, node kind, symbol and display mode.</summary>
    /// <param name="node">The node.</param>
    /// <param name="iconId">The icon id, with or without its pack prefix.</param>
    /// <param name="catalog">The catalog to search, or null for the built-in icons.</param>
    /// <returns>The same node.</returns>
    /// <exception cref="ArgumentException">The catalog has no such icon.</exception>
    public static TopologyNode Icon(this TopologyNode node, string iconId, TopologyIconCatalog? catalog = null) {
        if (node == null) throw new ArgumentNullException(nameof(node));
        ApplyIcon(node, ResolveIcon(iconId, catalog), updateKind: true);
        return node;
    }

    /// <summary>Draws validated artwork on the node in the given display mode.</summary>
    /// <param name="node">The node.</param>
    /// <param name="artwork">Safe inline SVG or an image reference.</param>
    /// <param name="displayMode">How the artwork replaces or joins the card.</param>
    /// <returns>The same node.</returns>
    public static TopologyNode Artwork(this TopologyNode node, TopologyIconArtwork artwork, TopologyNodeDisplayMode displayMode) {
        if (node == null) throw new ArgumentNullException(nameof(node));
        ValidateArtwork(artwork);
        ValidateEnum(typeof(TopologyNodeDisplayMode), displayMode, nameof(displayMode), "Topology node display modes");
        ApplyArtwork(node, artwork, displayMode);
        return node;
    }

    // The element joins the chart only after the callback succeeds, so a failed callback leaves the chart as it was.
    private static TopologyChart AppendNode(TopologyChart chart, TopologyNode node, Action<TopologyNode>? configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        configure?.Invoke(node);
        node.IconId = OptionalText(node.IconId);
        node.GroupId = OptionalText(node.GroupId);
        chart.Nodes.Add(node);
        return chart;
    }

    private static TopologyChart AppendGroup(TopologyChart chart, TopologyGroup group, Action<TopologyGroup>? configure) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        configure?.Invoke(group);
        group.IconId = OptionalText(group.IconId);
        chart.Groups.Add(group);
        return chart;
    }
}
