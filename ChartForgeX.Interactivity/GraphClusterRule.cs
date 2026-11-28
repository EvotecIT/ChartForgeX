using System;
using System.Collections.Generic;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Describes one structural or host-defined clustering step. Rules run in list order when the scene is rendered,
/// after declared clusters, and each rule only takes nodes that no earlier cluster already holds.
/// </summary>
public sealed class GraphClusterRule {
    private string? _label;
    private string? _kind;

    private GraphClusterRule(GraphClusterRuleKind ruleKind, string id, int minimumConnections, Func<GraphSceneNode, bool>? predicate) {
        RuleKind = ruleKind;
        Id = ChartInteractionText.RequiredToken(id, nameof(id), "Graph cluster rule ids");
        MinimumConnections = minimumConnections;
        Predicate = predicate;
    }

    // A migrated connection call can supply the final ID for its single cluster.
    internal string? ConnectionClusterId { get; set; }

    internal HashSet<string>? InitiallyExpandedClusterIds { get; set; }

    /// <summary>Gets what the rule groups.</summary>
    public GraphClusterRuleKind RuleKind { get; }

    /// <summary>
    /// Gets the rule id. Predicate rules use it as the cluster id; hub, outlier and connection rules use it as the
    /// prefix of ids such as <c>hub-dc01</c>, so the same graph always produces the same cluster ids.
    /// </summary>
    public string Id { get; }

    /// <summary>Gets the connection count a node needs to become a hub. Only used by <see cref="GraphClusterRuleKind.Hubs"/>.</summary>
    public int MinimumConnections { get; }

    /// <summary>Gets the node id a connection rule starts from. Only used by <see cref="GraphClusterRuleKind.Connections"/>.</summary>
    public string? NodeId { get; private set; }

    /// <summary>
    /// Gets the node test. Predicate rules use it for membership; the structural rules use it, when set, to decide which
    /// neighbours may join (the hub, anchor or start node itself always joins).
    /// </summary>
    public Func<GraphSceneNode, bool>? Predicate { get; }

    /// <summary>Gets or sets the cluster label. Predicate rules default to the rule id; structural rules default to the hub, anchor or start node label.</summary>
    public string? Label { get => _label; set => _label = ChartInteractionText.OptionalText(value, nameof(value), "Graph cluster rule labels"); }

    /// <summary>Gets or sets the cluster kind written to the produced clusters. Defaults to hub, outlier, connection or group.</summary>
    public string? Kind { get => _kind; set => _kind = ChartInteractionText.OptionalText(value, nameof(value), "Graph cluster rule kinds"); }

    /// <summary>Gets or sets whether the produced clusters start collapsed.</summary>
    public bool Collapsed { get; set; }

    /// <summary>
    /// Creates a rule that groups every not yet clustered node the predicate accepts into one cluster.
    /// The predicate runs in .NET while the page is built, so the result is part of the static document.
    /// </summary>
    /// <param name="id">The stable cluster id.</param>
    /// <param name="label">The cluster label.</param>
    /// <param name="predicate">The membership test.</param>
    public static GraphClusterRule Where(string id, string label, Func<GraphSceneNode, bool> predicate) {
        if (predicate == null) throw new ArgumentNullException(nameof(predicate));
        return new GraphClusterRule(GraphClusterRuleKind.Predicate, id, 0, predicate) { Label = label };
    }

    /// <summary>
    /// Creates a rule that clusters each node with at least <paramref name="minimumConnections"/> distinct neighbours
    /// together with those neighbours. Hubs are taken from the most connected down, ties by id.
    /// </summary>
    /// <param name="minimumConnections">The connection count that makes a node a hub. Must be at least two.</param>
    /// <param name="neighbourFilter">Optional test a neighbour must pass to join its hub.</param>
    /// <param name="idPrefix">The cluster id prefix.</param>
    public static GraphClusterRule Hubs(int minimumConnections = 3, Func<GraphSceneNode, bool>? neighbourFilter = null, string idPrefix = "hub") {
        if (minimumConnections < 2) throw new ArgumentOutOfRangeException(nameof(minimumConnections), "Hub clustering needs at least two connections.");
        return new GraphClusterRule(GraphClusterRuleKind.Hubs, idPrefix, minimumConnections, neighbourFilter);
    }

    /// <summary>
    /// Creates a rule that clusters leaf nodes (exactly one distinct neighbour) with that neighbour, one cluster per neighbour.
    /// </summary>
    /// <param name="leafFilter">Optional test a leaf must pass to join.</param>
    /// <param name="idPrefix">The cluster id prefix.</param>
    public static GraphClusterRule Outliers(Func<GraphSceneNode, bool>? leafFilter = null, string idPrefix = "outliers") =>
        new(GraphClusterRuleKind.Outliers, idPrefix, 0, leafFilter);

    /// <summary>
    /// Creates a rule that clusters one node with its not yet clustered neighbours.
    /// </summary>
    /// <param name="nodeId">The node to start from.</param>
    /// <param name="neighbourFilter">Optional test a neighbour must pass to join.</param>
    /// <param name="idPrefix">The cluster id prefix.</param>
    public static GraphClusterRule Connections(string nodeId, Func<GraphSceneNode, bool>? neighbourFilter = null, string idPrefix = "connection") =>
        new(GraphClusterRuleKind.Connections, idPrefix, 0, neighbourFilter) { NodeId = ChartInteractionText.RequiredToken(nodeId, nameof(nodeId), "Graph cluster rule node ids") };
}

/// <summary>
/// Names what a <see cref="GraphClusterRule"/> groups.
/// </summary>
public enum GraphClusterRuleKind {
    /// <summary>Nodes accepted by a host predicate.</summary>
    Predicate,

    /// <summary>Highly connected nodes with their neighbours.</summary>
    Hubs,

    /// <summary>Leaf nodes with their single neighbour.</summary>
    Outliers,

    /// <summary>One node with its neighbours.</summary>
    Connections
}
