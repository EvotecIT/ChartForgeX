using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Materializes <see cref="GraphClusterOptions.Rules"/> into ordinary cluster definitions, so the renderers, exports and
/// browser runtime treat them exactly like declared clusters.
/// </summary>
internal static class GraphSceneClusterRules {
    internal static void Apply(GraphScene scene, ICollection<GraphSceneCluster> clusters, ISet<string> clusterIds, ISet<string> clusteredNodeIds, Func<string, ISet<string>, string> uniqueId) {
        var rules = scene.Options.Cluster.Rules;
        if (rules.Count == 0) return;
        var minimumSize = scene.Options.Cluster.MinimumClusterSize;
        var collapseOnLoad = scene.Options.Cluster.CollapseOnLoad;
        var nodes = new Dictionary<string, GraphSceneNode>(StringComparer.Ordinal);
        foreach (var node in scene.Nodes) nodes[node.Id] = node;
        Dictionary<string, HashSet<string>>? adjacency = null;

        foreach (var rule in rules) {
            if (rule.RuleKind != GraphClusterRuleKind.Predicate && adjacency == null) adjacency = BuildAdjacency(scene, nodes);
            var produced = rule.RuleKind switch {
                GraphClusterRuleKind.Predicate => PredicateGroups(scene, rule, clusteredNodeIds),
                GraphClusterRuleKind.Hubs => HubGroups(rule, nodes, adjacency!, clusteredNodeIds, minimumSize),
                GraphClusterRuleKind.Outliers => OutlierGroups(rule, nodes, adjacency!, clusteredNodeIds),
                _ => ConnectionGroups(rule, nodes, adjacency!, clusteredNodeIds)
            };
            foreach (var group in produced) {
                var members = group.Members.Where(id => !clusteredNodeIds.Contains(id)).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
                if (members.Length < minimumSize) continue;
                var id = uniqueId(group.Id, clusterIds);
                var cluster = new GraphSceneCluster {
                    Id = id,
                    Label = group.Label,
                    Kind = rule.Kind ?? DefaultKind(rule.RuleKind),
                    Collapsed = collapseOnLoad || (rule.Collapsed && rule.InitiallyExpandedClusterIds?.Contains(id) != true)
                };
                cluster.NodeIds.AddRange(members);
                cluster.Metadata["cluster.source"] = "rule-" + rule.RuleKind.ToString().ToLowerInvariant();
                cluster.Metadata["cluster.rule"] = rule.Id;
                cluster.Metadata["cluster.nodeCount"] = members.Length.ToString(CultureInfo.InvariantCulture);
                if (group.AnchorNodeId != null) cluster.Metadata["cluster.anchorNodeId"] = group.AnchorNodeId;
                clusters.Add(cluster);
                foreach (var member in members) clusteredNodeIds.Add(member);
            }
        }
    }

    private static IEnumerable<RuleGroup> PredicateGroups(GraphScene scene, GraphClusterRule rule, ISet<string> clusteredNodeIds) {
        var members = scene.Nodes.Where(node => !clusteredNodeIds.Contains(node.Id) && rule.Predicate!(node)).Select(node => node.Id).ToArray();
        yield return new RuleGroup(rule.Id, rule.Label ?? rule.Id, null, members);
    }

    private static IEnumerable<RuleGroup> HubGroups(GraphClusterRule rule, IReadOnlyDictionary<string, GraphSceneNode> nodes, IReadOnlyDictionary<string, HashSet<string>> adjacency, ISet<string> clusteredNodeIds, int minimumSize) {
        // Degrees count every distinct neighbour, clustered or not, so earlier rules never change who counts as a hub.
        var hubs = adjacency.Where(pair => pair.Value.Count >= rule.MinimumConnections)
            .OrderByDescending(pair => pair.Value.Count).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key).ToArray();
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hub in hubs) {
            if (clusteredNodeIds.Contains(hub) || taken.Contains(hub)) continue;
            var members = new List<string> { hub };
            members.AddRange(Neighbours(rule, hub, nodes, adjacency, clusteredNodeIds).Where(id => !taken.Contains(id)));
            if (members.Count < minimumSize) continue;
            foreach (var member in members) taken.Add(member);
            yield return new RuleGroup(rule.Id + "-" + hub, rule.Label ?? nodes[hub].Label, hub, members);
        }
    }

    private static IEnumerable<RuleGroup> OutlierGroups(GraphClusterRule rule, IReadOnlyDictionary<string, GraphSceneNode> nodes, IReadOnlyDictionary<string, HashSet<string>> adjacency, ISet<string> clusteredNodeIds) {
        var leavesByAnchor = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var pair in adjacency) {
            if (pair.Value.Count != 1 || clusteredNodeIds.Contains(pair.Key)) continue;
            if (rule.Predicate != null && !rule.Predicate(nodes[pair.Key])) continue;
            var anchor = pair.Value.First();
            if (!leavesByAnchor.TryGetValue(anchor, out var leaves)) leavesByAnchor[anchor] = leaves = new List<string>();
            leaves.Add(pair.Key);
        }

        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in leavesByAnchor) {
            var members = pair.Value.Where(id => !taken.Contains(id)).ToList();
            if (members.Count == 0) continue;
            if (!taken.Contains(pair.Key)) members.Add(pair.Key);
            foreach (var member in members) taken.Add(member);
            yield return new RuleGroup(rule.Id + "-" + pair.Key, rule.Label ?? nodes[pair.Key].Label, pair.Key, members);
        }
    }

    private static IEnumerable<RuleGroup> ConnectionGroups(GraphClusterRule rule, IReadOnlyDictionary<string, GraphSceneNode> nodes, IReadOnlyDictionary<string, HashSet<string>> adjacency, ISet<string> clusteredNodeIds) {
        var start = rule.NodeId!;
        if (!nodes.ContainsKey(start) || clusteredNodeIds.Contains(start)) yield break;
        var members = new List<string> { start };
        members.AddRange(Neighbours(rule, start, nodes, adjacency, clusteredNodeIds));
        yield return new RuleGroup(rule.ConnectionClusterId ?? (rule.Id + "-" + start), rule.Label ?? nodes[start].Label, start, members);
    }

    private static IEnumerable<string> Neighbours(GraphClusterRule rule, string nodeId, IReadOnlyDictionary<string, GraphSceneNode> nodes, IReadOnlyDictionary<string, HashSet<string>> adjacency, ISet<string> clusteredNodeIds) =>
        adjacency[nodeId].Where(id => !clusteredNodeIds.Contains(id) && (rule.Predicate == null || rule.Predicate(nodes[id]))).OrderBy(id => id, StringComparer.Ordinal);

    private static Dictionary<string, HashSet<string>> BuildAdjacency(GraphScene scene, IReadOnlyDictionary<string, GraphSceneNode> nodes) {
        var adjacency = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var id in nodes.Keys) adjacency[id] = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in scene.Edges) {
            if (string.Equals(edge.SourceNodeId, edge.TargetNodeId, StringComparison.Ordinal)) continue;
            if (!adjacency.TryGetValue(edge.SourceNodeId, out var source) || !adjacency.TryGetValue(edge.TargetNodeId, out var target)) continue;
            source.Add(edge.TargetNodeId);
            target.Add(edge.SourceNodeId);
        }

        return adjacency;
    }

    private static string DefaultKind(GraphClusterRuleKind kind) => kind switch {
        GraphClusterRuleKind.Hubs => "hub",
        GraphClusterRuleKind.Outliers => "outlier",
        GraphClusterRuleKind.Connections => "connection",
        _ => "group"
    };

    private sealed class RuleGroup {
        public RuleGroup(string id, string label, string? anchorNodeId, IReadOnlyList<string> members) {
            Id = id;
            Label = label;
            AnchorNodeId = anchorNodeId;
            Members = members;
        }

        public string Id { get; }

        public string Label { get; }

        public string? AnchorNodeId { get; }

        public IReadOnlyList<string> Members { get; }
    }
}
