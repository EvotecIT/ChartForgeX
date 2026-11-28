using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Translates a vis-network document (the nodes, edges and options JSON that HtmlForgeX 2.x and other vis-network hosts emit,
/// plus their clustering calls) into a <see cref="GraphScene"/>. Every option it reads gets a diagnostic saying whether it
/// was mapped, approximated, not needed or unsupported, so a migration never drops a setting silently.
/// </summary>
public static class VisNetworkMigration {
    /// <summary>
    /// Translates a vis-network document into a graph scene.
    /// </summary>
    /// <param name="id">The scene id.</param>
    /// <param name="title">The scene title.</param>
    /// <param name="input">The vis-network JSON and clustering calls.</param>
    /// <returns>The scene and one diagnostic per distinct option path.</returns>
    /// <exception cref="FormatException">A JSON document is not valid JSON, for example because it holds a JavaScript function.</exception>
    public static VisNetworkMigrationResult Translate(string id, string title, VisNetworkMigrationInput input) {
        if (input == null) throw new ArgumentNullException(nameof(input));
        var report = new VisNetworkMigrationReport();
        var options = ReadObject(input.OptionsJson, "options", report);
        var nodes = ReadArray(input.NodesJson, "nodes", report);
        var edges = ReadArray(input.EdgesJson, "edges", report);
        var graph = VisNetworkGraph.Create();
        var items = VisNetworkMigrationItems.Read(graph, nodes, edges, options, report);
        var scene = graph.ToGraphScene(id, title);
        items.ApplyTo(scene);
        VisNetworkMigrationOptions.Apply(scene, options, report);
        VisNetworkMigrationClustering.Apply(scene, input.Clustering, report);
        scene.Validate();
        return new VisNetworkMigrationResult(scene, report.ToList());
    }

    private static VisJsonObject? ReadObject(string? json, string name, VisNetworkMigrationReport report) {
        if (string.IsNullOrWhiteSpace(json)) return null;
        var value = VisNetworkJson.Parse(json!, name);
        if (value is VisJsonObject result) return result;
        report.Add(name, VisNetworkMigrationOutcome.Unsupported, "Expected a JSON object but found " + VisNetworkJson.Describe(value) + ".");
        return null;
    }

    private static List<object?> ReadArray(string? json, string name, VisNetworkMigrationReport report) {
        if (string.IsNullOrWhiteSpace(json)) return new List<object?>();
        var value = VisNetworkJson.Parse(json!, name);
        if (value is List<object?> result) return result;
        report.Add(name, VisNetworkMigrationOutcome.Unsupported, "Expected a JSON array but found " + VisNetworkJson.Describe(value) + ".");
        return new List<object?>();
    }
}

/// <summary>
/// Holds the vis-network document to translate. The JSON matches what vis-network receives:
/// <c>new vis.Network(container, { nodes, edges }, options)</c>.
/// </summary>
public sealed class VisNetworkMigrationInput {
    /// <summary>Gets or sets the nodes JSON array.</summary>
    public string? NodesJson { get; set; }

    /// <summary>Gets or sets the edges JSON array.</summary>
    public string? EdgesJson { get; set; }

    /// <summary>Gets or sets the options JSON object.</summary>
    public string? OptionsJson { get; set; }

    /// <summary>Gets the clustering calls, in the order the page made them.</summary>
    public List<VisNetworkClusterCommand> Clustering { get; } = new();
}

/// <summary>
/// Describes one vis-network clustering call, such as <c>network.clusterByHubsize(3, options)</c>.
/// JavaScript callbacks can be kept as text so the migration can report them; supply <see cref="Predicate"/> to replace one.
/// </summary>
public sealed class VisNetworkClusterCommand {
    /// <summary>Gets or sets the clustering method.</summary>
    public VisNetworkClusterMethod Method { get; set; }

    /// <summary>Gets or sets the vis node id for <c>clusterByConnection</c> and the cluster id for <c>openCluster</c>.</summary>
    public string? NodeId { get; set; }

    /// <summary>Gets or sets the hub size for <c>clusterByHubsize</c>.</summary>
    public int? HubSize { get; set; }

    /// <summary>Gets or sets the vis group name for group clustering.</summary>
    public string? GroupName { get; set; }

    /// <summary>Gets or sets the <c>clusterNodeProperties</c> JSON object. Its <c>id</c> and <c>label</c> name the cluster.</summary>
    public string? ClusterNodePropertiesJson { get; set; }

    /// <summary>Gets or sets the <c>clusterEdgeProperties</c> JSON object.</summary>
    public string? ClusterEdgePropertiesJson { get; set; }

    /// <summary>Gets or sets the JavaScript <c>joinCondition</c> source, kept only for reporting.</summary>
    public string? JoinCondition { get; set; }

    /// <summary>Gets or sets the JavaScript <c>processProperties</c> source, kept only for reporting.</summary>
    public string? ProcessProperties { get; set; }

    /// <summary>
    /// Gets or sets the .NET replacement for <c>joinCondition</c>. It receives the translated node; vis ids and groups are
    /// in its <c>vis.id</c> and <c>vis.group</c> metadata when they had to be changed into ChartForgeX tokens.
    /// </summary>
    public Func<GraphSceneNode, bool>? Predicate { get; set; }
}

/// <summary>Names the vis-network clustering calls the migration understands.</summary>
public enum VisNetworkClusterMethod {
    /// <summary><c>network.cluster(options)</c> with a join condition.</summary>
    Cluster,

    /// <summary><c>network.clusterByConnection(nodeId, options)</c>.</summary>
    ClusterByConnection,

    /// <summary><c>network.clusterByHubsize(hubsize, options)</c>.</summary>
    ClusterByHubsize,

    /// <summary><c>network.clusterOutliers(options)</c>.</summary>
    ClusterOutliers,

    /// <summary>A <c>network.cluster</c> call whose join condition matches one vis group.</summary>
    ClusterByGroup,

    /// <summary><c>network.openCluster(clusterId)</c>.</summary>
    OpenCluster
}

/// <summary>Says what happened to one vis-network option.</summary>
public enum VisNetworkMigrationOutcome {
    /// <summary>The option has a direct Graph Explorer equivalent.</summary>
    Mapped,

    /// <summary>The option maps to the closest Graph Explorer behaviour, which differs in detail.</summary>
    Approximated,

    /// <summary>Graph Explorer already behaves this way or the host page handles it, so nothing is lost.</summary>
    NotNeeded,

    /// <summary>The option has no equivalent and was dropped.</summary>
    Unsupported
}

/// <summary>Reports what happened to one vis-network option path.</summary>
public sealed class VisNetworkMigrationDiagnostic {
    internal VisNetworkMigrationDiagnostic(string path, VisNetworkMigrationOutcome outcome, string message) {
        Path = path;
        Outcome = outcome;
        Message = message;
    }

    /// <summary>Gets the option path, such as <c>options.physics.solver</c> or <c>nodes[].color.highlight</c>.</summary>
    public string Path { get; }

    /// <summary>Gets what happened to the option.</summary>
    public VisNetworkMigrationOutcome Outcome { get; }

    /// <summary>Gets what the option became, or why it was dropped and what to use instead.</summary>
    public string Message { get; }

    /// <summary>Gets how many nodes, edges or calls used this path.</summary>
    public int Count { get; internal set; } = 1;

    /// <inheritdoc />
    public override string ToString() => Path + ": " + Outcome + " - " + Message + (Count > 1 ? " (" + Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " uses)" : string.Empty);
}

/// <summary>Holds a translated scene and its option diagnostics.</summary>
public sealed class VisNetworkMigrationResult {
    internal VisNetworkMigrationResult(GraphScene scene, IReadOnlyList<VisNetworkMigrationDiagnostic> diagnostics) {
        Scene = scene;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets the translated scene.</summary>
    public GraphScene Scene { get; }

    /// <summary>Gets one diagnostic per distinct option path and outcome, in document order.</summary>
    public IReadOnlyList<VisNetworkMigrationDiagnostic> Diagnostics { get; }

    /// <summary>Gets the options that were dropped.</summary>
    public IEnumerable<VisNetworkMigrationDiagnostic> Unsupported => Diagnostics.Where(diagnostic => diagnostic.Outcome == VisNetworkMigrationOutcome.Unsupported);
}

internal sealed class VisNetworkMigrationReport {
    private readonly List<VisNetworkMigrationDiagnostic> _items = new();
    private readonly Dictionary<string, VisNetworkMigrationDiagnostic> _byKey = new(StringComparer.Ordinal);

    public void Add(string path, VisNetworkMigrationOutcome outcome, string message) {
        var key = path + "\u001f" + outcome + "\u001f" + message;
        if (_byKey.TryGetValue(key, out var existing)) {
            existing.Count++;
            return;
        }

        var diagnostic = new VisNetworkMigrationDiagnostic(path, outcome, message);
        _byKey[key] = diagnostic;
        _items.Add(diagnostic);
    }

    public IReadOnlyList<VisNetworkMigrationDiagnostic> ToList() => _items.ToArray();
}
