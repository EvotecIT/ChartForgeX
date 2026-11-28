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
        for (var index = 0; index < commands.Count; index++) {
            var command = commands[index];
            var scope = new VisNetworkMigrationScope(report, "clustering[" + index.ToString(CultureInfo.InvariantCulture) + "]");
            var properties = ReadNodeProperties(command, scope);
            if (command.Method == VisNetworkClusterMethod.OpenCluster) {
                Open(rules, command, scope);
                continue;
            }

            if (!string.IsNullOrWhiteSpace(command.ClusterEdgePropertiesJson)) scope.Unsupported("clusterEdgeProperties", "Edges into a collapsed cluster are bundled and drawn with the theme.");
            if (!string.IsNullOrWhiteSpace(command.ProcessProperties)) scope.Unsupported("processProperties", "processProperties can't run; set the label through clusterNodeProperties or the rule's Label, and read member counts from cluster metadata.");
            var filter = Filter(command, scope);
            var rule = Rule(command, index, filter, nodesByVisId, properties, scope);
            if (rule == null) continue;
            rule.Collapsed = true;
            if (properties.Label != null) rule.Label = properties.Label;
            rules.Add(rule);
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
                } else scope.Mapped("hubsize", "GraphClusterRule.Hubs(" + hubSize.ToString(CultureInfo.InvariantCulture) + "); cluster ids are hub-<node id>.");
                return GraphClusterRule.Hubs(hubSize, filter);
            case VisNetworkClusterMethod.ClusterOutliers:
                scope.Mapped("method", "GraphClusterRule.Outliers(); cluster ids are outliers-<neighbour id>.");
                return GraphClusterRule.Outliers(filter);
            case VisNetworkClusterMethod.ClusterByConnection:
                if (command.NodeId == null || !nodesByVisId.TryGetValue(command.NodeId, out var start)) {
                    scope.Unsupported("nodeId", "The node isn't in the document; the call was skipped.");
                    return null;
                }

                scope.Mapped("nodeId", "GraphClusterRule.Connections; the cluster id is connection-" + start.Id + ".");
                return GraphClusterRule.Connections(start.Id, filter);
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

    private static void Open(List<GraphClusterRule> rules, VisNetworkClusterCommand command, VisNetworkMigrationScope scope) {
        var id = command.NodeId;
        var rule = id == null ? null : rules.LastOrDefault(candidate => string.Equals(candidate.Id, id, StringComparison.Ordinal));
        if (rule != null) {
            rule.Collapsed = false;
            scope.Mapped("openCluster", "The cluster starts expanded.");
            return;
        }

        scope.Unsupported("openCluster", "vis-network generates cluster ids at run time, so the call can't be matched. Rule clusters have stable ids; expand one with ChartForgeXGraphExplorer.cluster(target, id, false).");
    }

    private static ClusterProperties ReadNodeProperties(VisNetworkClusterCommand command, VisNetworkMigrationScope scope) {
        var result = new ClusterProperties();
        if (string.IsNullOrWhiteSpace(command.ClusterNodePropertiesJson)) return result;
        if (VisNetworkJson.Parse(command.ClusterNodePropertiesJson!, "clusterNodeProperties") is not VisJsonObject properties) {
            scope.Unsupported("clusterNodeProperties", "Expected a JSON object.");
            return result;
        }

        var child = scope.Child("clusterNodeProperties");
        foreach (var entry in properties.Entries) {
            if (entry.Key == "id" && VisJsonValue.Id(entry.Value) is { } id) {
                result.Id = Token(id);
                child.Mapped("id", "Cluster id " + result.Id + ".");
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
        public string? Id { get; set; }

        public string? Label { get; set; }
    }
}
