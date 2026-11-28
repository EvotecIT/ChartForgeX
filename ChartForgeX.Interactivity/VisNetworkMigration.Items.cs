using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Reads vis-network nodes, edges and groups. vis-network merges global <c>options.nodes</c>/<c>options.edges</c>, then the
/// group, then the item; applying them in that order onto one target gives the same result. Global and group objects are
/// reported once under their own path, items once per distinct path with a use count.
/// </summary>
internal sealed class VisNetworkMigrationItems {
    private readonly List<VisNetworkMigrationNodeExtras> _nodes = new();
    private readonly List<VisNetworkMigrationEdgeExtras> _edges = new();

    internal static VisNetworkMigrationItems Read(VisNetworkGraph graph, IReadOnlyList<object?> nodes, IReadOnlyList<object?> edges, VisJsonObject? options, VisNetworkMigrationReport report) {
        var items = new VisNetworkMigrationItems();
        var globalNodes = Child(options, "nodes", "options.nodes", report);
        var globalEdges = Child(options, "edges", "options.edges", report);
        var groups = ReadGroups(options, report);
        if (globalNodes != null) VisNetworkMigrationNodes.Apply(globalNodes, new VisNetworkNode(), new VisNetworkMigrationNodeExtras(), report, "options.nodes", global: true);
        if (globalEdges != null) VisNetworkMigrationEdges.Apply(globalEdges, new VisNetworkEdge(), new VisNetworkMigrationEdgeExtras(), report, "options.edges", global: true);

        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in nodes) {
            if (value is not VisJsonObject item) {
                report.Add("nodes[]", VisNetworkMigrationOutcome.Unsupported, "Each node must be a JSON object; the entry was skipped.");
                continue;
            }

            var node = new VisNetworkNode();
            var extras = new VisNetworkMigrationNodeExtras();
            if (globalNodes != null) VisNetworkMigrationNodes.Apply(globalNodes, node, extras, null, "options.nodes", global: true);
            var groupName = item.TryGet("group", out var group) ? VisJsonValue.Id(group) ?? node.Group : node.Group;
            if (groupName != null && groups.TryGetValue(groupName, out var groupOptions)) VisNetworkMigrationNodes.Apply(groupOptions, node, extras, null, "options.groups", global: true, nodeOverrides: item);
            VisNetworkMigrationNodes.Apply(item, node, extras, report, "nodes[]", global: false);
            if (string.IsNullOrWhiteSpace(node.Id)) {
                report.Add("nodes[].id", VisNetworkMigrationOutcome.Unsupported, "A node without an id can't be referenced; it was skipped.");
                continue;
            }

            if (!nodeIds.Add(node.Id)) {
                report.Add("nodes[].id", VisNetworkMigrationOutcome.Unsupported, "Duplicate node id; vis-network rejects it, so the later node was skipped.");
                continue;
            }

            graph.Nodes.Add(node);
            items._nodes.Add(extras);
        }

        foreach (var value in edges) {
            if (value is not VisJsonObject item) {
                report.Add("edges[]", VisNetworkMigrationOutcome.Unsupported, "Each edge must be a JSON object; the entry was skipped.");
                continue;
            }

            var edge = new VisNetworkEdge();
            var extras = new VisNetworkMigrationEdgeExtras();
            if (globalEdges != null) VisNetworkMigrationEdges.Apply(globalEdges, edge, extras, null, "options.edges", global: true);
            VisNetworkMigrationEdges.Apply(item, edge, extras, report, "edges[]", global: false);
            if (!nodeIds.Contains(edge.From) || !nodeIds.Contains(edge.To)) {
                report.Add("edges[].from", VisNetworkMigrationOutcome.Unsupported, "The edge references a node that isn't in the document; it was skipped.");
                continue;
            }

            graph.Edges.Add(edge);
            items._edges.Add(extras);
        }

        return items;
    }

    internal void ApplyTo(GraphScene scene) {
        // vis-network groups only style nodes. Keep the group id for filtering and ByGroup clustering, but don't collapse it.
        scene.Clusters.RemoveAll(cluster => string.Equals(cluster.Kind, "group", StringComparison.Ordinal) && cluster.Metadata.ContainsKey("vis.group"));
        for (var index = 0; index < scene.Nodes.Count; index++) {
            var node = scene.Nodes[index];
            node.ClusterId = null;
            _nodes[index].ApplyTo(node);
        }

        for (var index = 0; index < scene.Edges.Count; index++) _edges[index].ApplyTo(scene.Edges[index]);
    }

    private static Dictionary<string, VisJsonObject> ReadGroups(VisJsonObject? options, VisNetworkMigrationReport report) {
        var result = new Dictionary<string, VisJsonObject>(StringComparer.Ordinal);
        var groups = Child(options, "groups", "options.groups", report);
        if (groups == null) return result;
        foreach (var entry in groups.Entries) {
            if (entry.Key == "useDefaultGroups") {
                var scope = new VisNetworkMigrationScope(report, "options.groups");
                if (entry.Value is false) scope.Approximated(entry.Key, "Groups without styling use the Graph Explorer theme palette.");
                else if (entry.Value is true) scope.NotNeeded(entry.Key, "Groups without styling use the Graph Explorer theme palette.");
                else scope.Invalid(entry.Key, entry.Value, "a boolean");
                continue;
            }

            if (entry.Value is not VisJsonObject group) {
                report.Add("options.groups." + entry.Key, VisNetworkMigrationOutcome.Unsupported, "A group must be a JSON object of node options.");
                continue;
            }

            result[entry.Key] = group;
            report.Add("options.groups." + entry.Key, VisNetworkMigrationOutcome.Mapped, "Group options style member nodes, which keep the group as GroupId. Groups don't collapse; use a ClusterByGroup command or GraphClusterMode.ByGroup for that.");
            VisNetworkMigrationNodes.Apply(group, new VisNetworkNode(), new VisNetworkMigrationNodeExtras(), report, "options.groups." + entry.Key, global: true);
        }

        return result;
    }

    internal static VisJsonObject? Child(VisJsonObject? parent, string name, string path, VisNetworkMigrationReport report) {
        if (parent == null || !parent.TryGet(name, out var value)) return null;
        if (value is VisJsonObject child) return child;
        report.Add(path, VisNetworkMigrationOutcome.Unsupported, "Expected a JSON object but found " + VisNetworkJson.Describe(value) + ".");
        return null;
    }
}

internal sealed class VisNetworkMigrationNodeExtras {
    public string? Tooltip { get; set; }

    public bool Hidden { get; set; }

    public bool FixedX { get; set; }

    public bool FixedY { get; set; }

    public void ApplyTo(GraphSceneNode node) {
        node.Tooltip = Tooltip;
        node.Hidden = Hidden;
        node.Fixed = FixedX || FixedY;
    }
}

internal sealed class VisNetworkMigrationEdgeExtras {
    public string? Tooltip { get; set; }

    public GraphEdgeShape? Shape { get; set; }

    public bool SmoothEnabled { get; set; } = true;

    public double? HoverWidthOffset { get; set; }

    public double? SelectionWidthOffset { get; set; }

    public void ApplyTo(GraphSceneEdge edge) {
        edge.Tooltip = Tooltip;
        if (HoverWidthOffset.HasValue || SelectionWidthOffset.HasValue) {
            var width = edge.Style.Width ?? 1;
            edge.Style.HoverWidth = InteractionWidth(width, HoverWidthOffset);
            edge.Style.SelectionWidth = InteractionWidth(width, SelectionWidthOffset);
            if (edge.Style.Value == null) edge.Style.Width = width;
        }
        if (!SmoothEnabled) edge.Shape = GraphEdgeShape.Line;
        else if (Shape.HasValue) edge.Shape = Shape.Value;
        if (!SmoothEnabled) edge.Metadata["vis.smooth"] = nameof(VisNetworkSmoothType.Disabled);
        else if (Shape == GraphEdgeShape.ContinuousCurve) edge.Metadata["vis.smooth"] = nameof(VisNetworkSmoothType.Continuous);
        if (edge.Shape == GraphEdgeShape.DynamicCurve && string.Equals(edge.SourceNodeId, edge.TargetNodeId, StringComparison.Ordinal)) edge.Shape = GraphEdgeShape.SelfReference;
    }

    private static double? InteractionWidth(double width, double? offset) {
        if (!offset.HasValue) return null;
        var adjusted = width + offset.Value;
        return double.IsInfinity(adjusted) ? double.MaxValue : Math.Max(0.3, adjusted);
    }
}

internal readonly struct VisNetworkMigrationScope {
    private readonly VisNetworkMigrationReport? _report;
    private readonly string _path;

    public VisNetworkMigrationScope(VisNetworkMigrationReport? report, string path) {
        _report = report;
        _path = path;
    }

    public VisNetworkMigrationScope Child(string name) => new(_report, _path + "." + name);

    public void Mapped(string name, string message) => Add(name, VisNetworkMigrationOutcome.Mapped, message);

    public void Approximated(string name, string message) => Add(name, VisNetworkMigrationOutcome.Approximated, message);

    public void NotNeeded(string name, string message) => Add(name, VisNetworkMigrationOutcome.NotNeeded, message);

    public void Unsupported(string name, string message) => Add(name, VisNetworkMigrationOutcome.Unsupported, message);

    public void Invalid(string name, object? value, string expected) => Add(name, VisNetworkMigrationOutcome.Unsupported, "Expected " + expected + " but found " + VisNetworkJson.Describe(value) + "; the value was ignored.");

    public void Unknown(string name, string owner) => Add(name, VisNetworkMigrationOutcome.Unsupported, "Not a vis-network " + owner + " option that Graph Explorer recognises; it was ignored.");

    private void Add(string name, VisNetworkMigrationOutcome outcome, string message) => _report?.Add(_path + "." + name, outcome, message);
}

internal static class VisNetworkMigrationText {
    internal const string ThemeStates = "Selected and hover colours come from the theme and its forced-colors treatment.";
    internal const string ThemeTypography = "Font family and size come from the theme typography.";
    internal const string NoCanvasHooks = "Custom canvas drawing callbacks can't run in the strict-CSP runtime.";

    internal static string? FontColor(string font) => VisJsonValue.Color(font.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Skip(2).FirstOrDefault());

    internal static IEnumerable<string> Words(string text) => text.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(word => word.Trim());
}
