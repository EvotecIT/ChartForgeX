using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Turns vis-network clustering calls into <see cref="GraphClusterRule"/> entries. vis-network clusters as the page runs;
/// the rules run while the scene is built, in the same order, so cluster ids and members are fixed in the document.
/// </summary>
internal static class VisNetworkMigrationClustering {
    internal static void Apply(GraphScene scene, IReadOnlyList<VisNetworkClusterCommand> commands, VisNetworkMigrationReport report) {
        if (commands.Count == 0) return;
        var nodesByVisId = new Dictionary<string, GraphSceneNode>(StringComparer.Ordinal);
        foreach (var node in scene.Nodes) nodesByVisId[node.Metadata.TryGetValue("vis.id", out var visId) ? visId : node.Id] = node;
        var rules = scene.Options.Cluster.Rules;
        var sourceClusterIds = new Dictionary<string, GraphClusterRule>(StringComparer.Ordinal);
        var clusterIds = new Dictionary<string, GraphClusterRule>(StringComparer.Ordinal);
        var opened = new List<KeyValuePair<int, VisNetworkMigrationScope>>();
        for (var index = 0; index < commands.Count; index++) {
            var command = commands[index];
            var scope = new VisNetworkMigrationScope(report, "clustering[" + index.ToString(CultureInfo.InvariantCulture) + "]");
            if (command.Method == VisNetworkClusterMethod.OpenCluster) {
                if (Open(sourceClusterIds, clusterIds, rules, command.NodeId, scope)) opened.Add(new KeyValuePair<int, VisNetworkMigrationScope>(rules.Count, scope));
                continue;
            }

            var properties = ReadNodeProperties(command, scope);

            if (!string.IsNullOrWhiteSpace(command.ClusterEdgePropertiesJson)) scope.Unsupported("clusterEdgeProperties", "Edges into a collapsed cluster are bundled and drawn with the theme.");
            if (!string.IsNullOrWhiteSpace(command.ProcessProperties)) scope.Unsupported("processProperties", "processProperties can't run; set the label through clusterNodeProperties or the rule's Label, and read member counts from cluster metadata.");
            var filter = Filter(command, scope);
            var rule = Rule(command, index, filter, nodesByVisId, properties, scope);
            if (rule == null) continue;
            rule.Collapsed = true;
            if (properties.Label != null) rule.Label = properties.Label;
            rules.Add(rule);
            if (rule.RuleKind == GraphClusterRuleKind.Predicate || rule.RuleKind == GraphClusterRuleKind.Connections) {
                var clusterId = PreferredId(rule);
                if (!clusterIds.ContainsKey(clusterId)) clusterIds.Add(clusterId, rule);
                if (properties.SourceId != null) sourceClusterIds[properties.SourceId] = rule;
            }
        }

        foreach (var entry in opened) {
            if (entry.Key < rules.Count) entry.Value.Unsupported("openCluster", "The cluster starts expanded. Later rules cannot reclaim its members.");
        }

        scene.Options.Enable(GraphSceneFeatures.Clustering);
    }

    private static GraphClusterRule? Rule(VisNetworkClusterCommand command, int index, Func<GraphSceneNode, bool>? filter, IReadOnlyDictionary<string, GraphSceneNode> nodesByVisId, ClusterProperties properties, VisNetworkMigrationScope scope) {
        switch (command.Method) {
            case VisNetworkClusterMethod.ClusterByHubsize:
                var hubSize = command.HubSize ?? 0;
                if (hubSize < 2) {
                    scope.Approximated("hubsize", "No hub size of at least 2 was given; nodes with 3 or more connections become hubs.");
                    hubSize = 3;
                } else scope.Approximated("hubsize", "GraphClusterRule.Hubs(" + hubSize.ToString(CultureInfo.InvariantCulture) + ") counts distinct neighbours; cluster ids are hub-<node id>.");
                return GraphClusterRule.Hubs(hubSize, filter);
            case VisNetworkClusterMethod.ClusterOutliers:
                scope.Approximated("method", "GraphClusterRule.Outliers() counts distinct neighbours, so parallel edges count once; cluster ids are outliers-<neighbour id>.");
                return GraphClusterRule.Outliers(filter);
            case VisNetworkClusterMethod.ClusterByConnection:
                if (command.NodeId == null || !nodesByVisId.TryGetValue(command.NodeId, out var start)) {
                    scope.Unsupported("nodeId", "The node isn't in the document; the call was skipped.");
                    return null;
                }

                var connection = GraphClusterRule.Connections(start.Id, filter);
                connection.ConnectionClusterId = properties.Id;
                scope.Mapped("nodeId", "GraphClusterRule.Connections; the cluster id is " + (properties.Id ?? "connection-" + start.Id) + ".");
                return connection;
            case VisNetworkClusterMethod.ClusterByGroup:
                if (string.IsNullOrWhiteSpace(command.GroupName)) {
                    scope.Unsupported("groupName", "A group name is required; the call was skipped.");
                    return null;
                }

                var group = command.GroupName!;
                var groupId = properties.Id ?? "group-" + Token(group);
                scope.Mapped("groupName", "GraphClusterRule.Where over the vis group; the cluster id is " + groupId + ".");
                return GraphClusterRule.Where(groupId, group, node => node.Metadata.TryGetValue("vis.group", out var visGroup) && string.Equals(visGroup, group, StringComparison.Ordinal) && (filter == null || filter(node)));
            default:
                if (filter == null) {
                    scope.Unsupported("joinCondition", "A JavaScript joinCondition can't run; set Predicate to the .NET equivalent. The call was skipped.");
                    return null;
                }

                return GraphClusterRule.Where(properties.Id ?? "cluster-" + (index + 1).ToString(CultureInfo.InvariantCulture), properties.Label ?? "Cluster", filter);
        }
    }

    private static Func<GraphSceneNode, bool>? Filter(VisNetworkClusterCommand command, VisNetworkMigrationScope scope) {
        if (command.Predicate != null) {
            scope.Mapped("joinCondition", "Predicate runs in .NET while the scene is built.");
            return command.Predicate;
        }

        if (!string.IsNullOrWhiteSpace(command.JoinCondition) && command.Method != VisNetworkClusterMethod.Cluster) {
            scope.Unsupported("joinCondition", "A JavaScript joinCondition can't run; every candidate joins. Set Predicate to filter in .NET.");
        }

        return null;
    }

    private static string PreferredId(GraphClusterRule rule) =>
        rule.ConnectionClusterId ?? (rule.NodeId == null ? rule.Id : rule.Id + "-" + rule.NodeId);

    private static bool Open(IReadOnlyDictionary<string, GraphClusterRule> sourceClusterIds, IReadOnlyDictionary<string, GraphClusterRule> clusterIds,
        IEnumerable<GraphClusterRule> rules, string? id, VisNetworkMigrationScope scope) {
        if (id != null && (sourceClusterIds.TryGetValue(id, out var rule) || clusterIds.TryGetValue(id, out rule))) {
            rule.Collapsed = false;
            scope.Mapped("openCluster", "The cluster starts expanded.");
            return true;
        }

        if (id != null && ExpandAllocatedId(rules, id)) {
            scope.Approximated("openCluster", "A preceding single-cluster rule starts expanded if it produces the requested id.");
            return true;
        }

        scope.Unsupported("openCluster", "No preceding single-cluster rule matched this id. Expand a generated cluster with ChartForgeXGraphExplorer.cluster(target, id, false).");
        return false;
    }

    // Rule membership decides which IDs are taken. Defer suffixed IDs to allocation without evaluating host predicates here.
    private static bool ExpandAllocatedId(IEnumerable<GraphClusterRule> rules, string id) {
        var separator = id.LastIndexOf('-');
        if (separator <= 0 || !int.TryParse(id.Substring(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var suffix) || suffix < 2)
            return false;
        var preferred = id.Substring(0, separator);
        var matched = false;
        foreach (var rule in rules) {
            if (rule.RuleKind is not (GraphClusterRuleKind.Predicate or GraphClusterRuleKind.Connections) || !string.Equals(PreferredId(rule), preferred, StringComparison.Ordinal)) continue;
            (rule.InitiallyExpandedClusterIds ??= new HashSet<string>(StringComparer.Ordinal)).Add(id);
            matched = true;
        }
        return matched;
    }

    private static ClusterProperties ReadNodeProperties(VisNetworkClusterCommand command, VisNetworkMigrationScope scope) {
        var result = new ClusterProperties();
        if (VisNetworkJson.IsEmpty(command.ClusterNodePropertiesJson)) return result;
        if (VisNetworkJson.Parse(command.ClusterNodePropertiesJson!, "clusterNodeProperties") is not VisJsonObject properties) {
            scope.Unsupported("clusterNodeProperties", "Expected a JSON object.");
            return result;
        }

        var child = scope.Child("clusterNodeProperties");
        foreach (var entry in properties.Entries) {
            if (entry.Key == "id" && VisJsonValue.Id(entry.Value) is { } id) {
                if (command.Method is VisNetworkClusterMethod.ClusterByHubsize or VisNetworkClusterMethod.ClusterOutliers) {
                    child.Unsupported("id", "This call can produce multiple clusters, each with its own generated id.");
                } else {
                    result.SourceId = id;
                    result.Id = Token(id);
                    child.Mapped("id", "Requested cluster id " + result.Id + "; a suffix is added if the id is already used.");
                }
            } else if (entry.Key == "label" && entry.Value is string label && label.Trim().Length > 0) {
                result.Label = label;
                child.Mapped("label", "Cluster label.");
            } else child.Unsupported(entry.Key, "Collapsed clusters draw as theme summaries with a member count.");
        }

        return result;
    }

    private static string Token(string value) {
        var characters = value.Trim().Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '-').ToArray();
        var token = new string(characters).Trim('-', '_', '.');
        return token.Length == 0 ? "cluster" : token;
    }

    private sealed class ClusterProperties {
        public string? SourceId { get; set; }

        public string? Id { get; set; }

        public string? Label { get; set; }
    }
}
