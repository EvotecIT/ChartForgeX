using System;
using ChartForgeX.Html;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using ChartForgeX.Interactivity;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Renders <see cref="GraphScene"/> instances as self-contained dependency-free HTML graph explorers.
/// </summary>
public sealed partial class HtmlGraphExplorerRenderer {
    private const double Width = 960;
    private const double Height = 560;

    /// <summary>
    /// Renders a complete HTML page containing the graph explorer and its inline assets.
    /// </summary>
    /// <param name="scene">The graph scene to render.</param>
    /// <param name="configure">Optional adapter configuration callback.</param>
    /// <returns>A complete self-contained HTML document.</returns>
    public string RenderPage(GraphScene scene, Action<HtmlGraphExplorerOptions>? configure = null) {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        var options = BuildOptions(configure);
        var title = string.IsNullOrWhiteSpace(options.PageTitle) ? scene.Title : options.PageTitle!;
        var graph = RenderGraph(scene, options);
        var writer = new StringBuilder();
        writer.Append("<!doctype html><html");
        Attribute(writer, "lang", options.Localization.ResolveLanguage(null));
        Attribute(writer, "dir", options.Localization.DirectionAttribute);
        writer.Append("><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><link rel=\"icon\" href=\"data:,\"><title>");
        writer.Append(Text(title));
        writer.Append("</title>");
        if (options.ExternalAssets == null) writer.Append("<style>").Append(HtmlGraphExplorerAssets.StyleFor(options.HostFontHashes)).Append("</style>");
        else writer.Append(ExternalAssetMarkup(markup => HtmlInteractiveAssetFiles.WriteStylesheet(markup, options.ExternalAssets, HtmlInteractiveAssetFiles.GraphExplorerStyle, graphExplorer: true)));
        writer.Append("</head><body class=\"cfx-graph-shell");
        if (options.ThemeMode == ThemeMode.Dark) writer.Append(" cfx-graph-page-dark");
        if (options.FillAvailableHeight) writer.Append(" cfx-graph-shell-embedded");
        writer.Append("\">");
        writer.Append(graph);
        if (options.ExternalAssets == null) AppendScript(writer, options);
        else writer.Append(ExternalAssetMarkup(markup => HtmlInteractiveAssetFiles.WriteScript(markup, options.ExternalAssets, HtmlInteractiveAssetFiles.GraphExplorerScript, Nonce(options))));
        writer.Append("</body></html>");
        return HtmlStrictStyles.Apply(writer.ToString(), Nonce(options));
    }

    /// <summary>
    /// Renders an embeddable graph explorer fragment containing scoped inline assets.
    /// </summary>
    /// <param name="scene">The graph scene to render.</param>
    /// <param name="configure">Optional adapter configuration callback.</param>
    /// <returns>A self-contained HTML fragment.</returns>
    public string RenderFragment(GraphScene scene, Action<HtmlGraphExplorerOptions>? configure = null) {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        var options = BuildOptions(configure);
        var graph = RenderGraph(scene, options);
        var writer = new StringBuilder();
        writer.Append("<style data-cfx-graph-assets=\"true\">");
        writer.Append(HtmlGraphExplorerAssets.StyleFor(options.HostFontHashes));
        writer.Append("</style>");
        writer.Append(graph);
        AppendScript(writer, options);
        return HtmlStrictStyles.Apply(writer.ToString(), Nonce(options));
    }

    private static string? Nonce(HtmlGraphExplorerOptions options) => string.IsNullOrWhiteSpace(options.Nonce) ? null : options.Nonce!.Trim();

    /// <summary>
    /// Gets the scoped graph explorer CSS that hosts can register once.
    /// </summary>
    /// <returns>The raw graph explorer CSS.</returns>
    public static string StyleSheet => HtmlGraphExplorerAssets.Style;

    /// <summary>
    /// Gets the raw dependency-free graph explorer browser runtime.
    /// </summary>
    /// <returns>The raw JavaScript graph explorer runtime.</returns>
    public static string Script => HtmlGraphExplorerAssets.Script;

    // Names the physics worker file on the runtime's script element; without it the runtime starts the worker from a blob.
    internal const string PhysicsWorkerAttribute = "data-cfx-graph-physics-worker-src";

    private static HtmlGraphExplorerOptions BuildOptions(Action<HtmlGraphExplorerOptions>? configure) {
        var options = new HtmlGraphExplorerOptions();
        configure?.Invoke(options);
        return options;
    }

    private static string ResolveDomId(GraphScene scene, string graphId, HtmlGraphExplorerOptions options, IReadOnlyList<GraphSceneCluster> clusters) {
        if (!string.IsNullOrWhiteSpace(options.IdScope)) return SafeId(options.IdScope!);
        return graphId + "-" + StableSceneHash(scene, clusters);
    }

    private static string RenderGraph(GraphScene scene, HtmlGraphExplorerOptions options) {
        scene.Validate();
        if (options.TooltipDelayMilliseconds < 0) throw new ArgumentOutOfRangeException(nameof(options), "Graph tooltip delay must not be negative.");
        var effectiveClusters = scene.GetEffectiveClusters();
        var positions = ComputePositions(scene, effectiveClusters);
        var graphId = SafeId(scene.Id);
        var domId = ResolveDomId(scene, graphId, options, effectiveClusters);
        var acceleratedMarkup = ShouldUseAcceleratedMarkup(scene, options);
        var writer = new StringBuilder();
        writer.Append("<section class=\"cfx-graph-explorer");
        if (ConsumesTouchMovement(scene)) writer.Append(" cfx-graph-interactive-touch");
        if (options.FillAvailableHeight) writer.Append(" cfx-graph-fill-available");
        if (options.IncludeHeader) writer.Append(" cfx-graph-has-header");
        writer.Append('"');
        if (options.IncludeHeader) Attribute(writer, "aria-labelledby", domId + "-heading");
        else Attribute(writer, "aria-label", scene.Title);
        Attribute(writer, "lang", options.Localization.Language);
        Attribute(writer, "dir", options.Localization.DirectionAttribute);
        Attribute(writer, "data-cfx-ui", options.Localization.ToGraphJson());
        Attribute(writer, "data-cfx-graph-id", scene.Id);
        Attribute(writer, "data-cfx-graph-title", scene.Title);
        Attribute(writer, "data-cfx-metadata", MetadataJson(scene.Metadata));
        Attribute(writer, "data-cfx-graph-renderer", Backend(options.RenderBackend));
        Attribute(writer, "data-cfx-graph-canvas-fallback", options.AllowCanvasFallback ? "true" : "false");
        Attribute(writer, "data-cfx-graph-physics-worker", options.PhysicsThread == HtmlGraphPhysicsThread.Main ? "false" : "true");
        Attribute(writer, "data-cfx-graph-theme", Theme(options.ThemeMode));
        Attribute(writer, "data-cfx-graph-theme-persist", options.PersistThemePreference ? "true" : "false");
        Attribute(writer, "data-cfx-graph-state-persist", options.PersistInteractionState ? "true" : "false");
        Attribute(writer, "data-cfx-graph-state-key", string.IsNullOrWhiteSpace(options.InteractionStateStorageKey) ? "cfx-graph-state:" + scene.Id : options.InteractionStateStorageKey!.Trim());
        Attribute(writer, "data-cfx-graph-features", scene.Options.Features.ToString());
        WritePhysicsAttributes(writer, scene);
        Attribute(writer, "data-cfx-graph-layout", LayoutMode(scene.Options.Layout.Mode));
        if (scene.Options.Layout.Seed.HasValue) Attribute(writer, "data-cfx-graph-layout-seed", scene.Options.Layout.Seed.Value.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-layout-direction", scene.Options.Layout.Direction.ToString());
        Attribute(writer, "data-cfx-graph-layout-level-separation", Number(scene.Options.Layout.LevelSeparation));
        Attribute(writer, "data-cfx-graph-layout-node-spacing", Number(scene.Options.Layout.NodeSpacing));
        Attribute(writer, "data-cfx-graph-node-count", scene.Nodes.Count.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-edge-count", scene.Edges.Count.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-cluster-count", effectiveClusters.Count.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-cluster-mode", scene.Options.Cluster.Mode.ToString());
        Attribute(writer, "data-cfx-graph-cluster-adaptive", scene.Options.Cluster.Adaptive ? "true" : "false");
        Attribute(writer, "data-cfx-graph-cluster-min-size", scene.Options.Cluster.MinimumClusterSize.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-cluster-target-size", scene.Options.Cluster.TargetClusterSize.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-cluster-collapse-on-load", scene.Options.Cluster.CollapseOnLoad ? "true" : "false");
        Attribute(writer, "data-cfx-graph-manipulation", scene.Options.HasFeature(GraphSceneFeatures.Manipulation) ? "true" : "false");
        Attribute(writer, "data-cfx-graph-manipulation-capabilities", ManipulationCapabilities(scene.Options.Manipulation));
        Attribute(writer, "data-cfx-graph-history-limit", scene.Options.Manipulation.MaximumHistoryEntries.ToString(CultureInfo.InvariantCulture));
        Attribute(writer, "data-cfx-graph-confirm-destructive", scene.Options.Manipulation.ConfirmDestructiveChanges ? "true" : "false");
        Attribute(writer, "data-cfx-graph-accelerated-markup", acceleratedMarkup ? "true" : "false");
        if (options.TooltipDelayMilliseconds > 0) Attribute(writer, "data-cfx-tooltip-delay", options.TooltipDelayMilliseconds.ToString(CultureInfo.InvariantCulture));
        WriteScalabilityAttributes(writer, scene);
        WriteHierarchyAttributes(writer, scene);
        writer.Append('>');
        if (options.IncludeHeader) WriteHeader(writer, scene, options, effectiveClusters, domId);
        WriteAnnouncer(writer);
        WriteNeighborhoodNavigation(writer, scene, options.Localization);
        WriteStage(writer, scene, options, positions, domId, effectiveClusters, acceleratedMarkup);
        writer.Append("<output class=\"cfx-graph-tooltip\" hidden></output>");
        writer.Append("</section>");
        return writer.ToString();
    }

    private static void WriteStage(StringBuilder writer, GraphScene scene, HtmlGraphExplorerOptions options, IReadOnlyDictionary<string, Point> positions, string graphId, IReadOnlyList<GraphSceneCluster> clusters, bool acceleratedMarkup) {
        var clusterMembership = BuildClusterMembership(scene, clusters);
        var clusteringEnabled = scene.Options.HasFeature(GraphSceneFeatures.Clustering);
        var collapseClustersOnLoad = clusteringEnabled && (scene.Options.Cluster.CollapseOnLoad || (scene.Options.HasFeature(GraphSceneFeatures.LevelOfDetail) && scene.Options.LevelOfDetail.CollapseClustersOnLoad));
        var collapsedNodeIds = clusteringEnabled
            ? BuildCollapsedNodeIds(scene, clusters, clusterMembership, collapseClustersOnLoad)
            : new HashSet<string>(StringComparer.Ordinal);
        var collapsedEdgeIds = BuildCollapsedEdgeIds(scene, clusterMembership, collapsedNodeIds);
        var collapsedNodePositions = clusteringEnabled
            ? BuildCollapsedNodeRenderPositions(scene, clusters, positions, clusterMembership, collapseClustersOnLoad)
            : new Dictionary<string, Point>(StringComparer.Ordinal);
        var collapsedNodeRadii = collapsedNodePositions.Count == 0
            ? new Dictionary<string, double>(StringComparer.Ordinal)
            : BuildCollapsedNodeRenderRadii(scene, clusters, positions, clusterMembership, collapseClustersOnLoad);
        var focusableGraphItems = scene.Options.HasFeature(GraphSceneFeatures.Selection);
        if (acceleratedMarkup) WriteGraphDocument(writer, scene, positions, clusterMembership, collapsedNodeIds, collapsedEdgeIds, options.Localization);
        writer.Append("<div class=\"cfx-graph-stage\" data-cfx-role=\"graph-stage\" role=\"region\"");
        Attribute(writer, "aria-label", options.Localization.Format(HtmlChartText.GraphInteractiveName, ("title", scene.Title)));
        Attribute(writer, "aria-describedby", graphId + "-instructions");
        writer.Append("><p class=\"cfx-visually-hidden\"");
        Attribute(writer, "id", graphId + "-instructions");
        writer.Append('>').Append(Text(options.Localization[HtmlChartText.GraphInstructions])).Append("</p>");
        WriteStageControls(writer, scene, options, clusters);
        WriteManipulationPanel(writer, scene, options, graphId);
        writer.Append("<canvas dir=\"ltr\" class=\"cfx-graph-underlay\" data-cfx-role=\"graph-underlay\" width=\"960\" height=\"560\" aria-hidden=\"true\"></canvas><canvas dir=\"ltr\" class=\"cfx-graph-canvas\" data-cfx-role=\"graph-canvas\" width=\"960\" height=\"560\" role=\"img\" aria-hidden=\"true\"");
        Attribute(writer, "aria-label", options.Localization.Format(HtmlChartText.GraphAcceleratedName, ("title", scene.Title)));
        Attribute(writer, "aria-describedby", graphId + "-instructions");
        writer.Append("></canvas><canvas dir=\"ltr\" class=\"cfx-graph-webgl\" data-cfx-role=\"graph-webgl\" width=\"960\" height=\"560\" role=\"img\" aria-hidden=\"true\"");
        Attribute(writer, "aria-label", options.Localization.Format(HtmlChartText.GraphAcceleratedName, ("title", scene.Title)));
        Attribute(writer, "aria-describedby", graphId + "-instructions");
        writer.Append("></canvas><canvas dir=\"ltr\" class=\"cfx-graph-overview\" data-cfx-role=\"graph-overview\" width=\"168\" height=\"98\" aria-hidden=\"true\"></canvas><div class=\"cfx-graph-selection-box\" data-cfx-role=\"graph-selection-box\" hidden></div>");
        WriteLayoutProgress(writer, scene, options);
        writer.Append("<svg direction=\"ltr\" class=\"cfx-graph-svg\" data-cfx-role=\"graph-scene\" width=\"960\" height=\"560\" viewBox=\"0 0 960 560\" role=\"");
        writer.Append(focusableGraphItems ? "group" : "img");
        writer.Append("\" aria-hidden=\"false\"");
        Attribute(writer, "aria-labelledby", graphId + "-title");
        Attribute(writer, "aria-describedby", graphId + "-instructions");
        writer.Append("><title");
        Attribute(writer, "id", graphId + "-title");
        writer.Append('>');
        writer.Append(Text(scene.Title));
        writer.Append("</title>");
        writer.Append("<rect class=\"cfx-graph-bg\" width=\"960\" height=\"560\"></rect>");
        writer.Append("<g data-cfx-role=\"graph-viewport\">");
        if (clusteringEnabled) WriteClusters(writer, scene, clusters, positions, clusterMembership, collapseClustersOnLoad, focusableGraphItems, options.Localization);
        if (!acceleratedMarkup) {
            WriteEdges(writer, scene, positions, clusterMembership, collapsedNodePositions, collapsedNodeRadii, collapsedEdgeIds, focusableGraphItems, options.Localization);
            WriteEdgeLabels(writer, scene, positions, collapsedNodePositions, collapsedNodeRadii, collapsedEdgeIds);
            WriteNodes(writer, scene, positions, clusterMembership, collapsedNodeIds, focusableGraphItems, false);
        }
        writer.Append("</g></svg></div>");
    }

    private static void WriteClusters(StringBuilder writer, GraphScene scene, IReadOnlyList<GraphSceneCluster> clusters, IReadOnlyDictionary<string, Point> positions, IReadOnlyDictionary<string, string> clusterMembership, bool collapseClustersOnLoad, bool focusableGraphItems, HtmlChartLocalization? text = null) {
        foreach (var cluster in clusters) {
            var collapsed = cluster.Collapsed || collapseClustersOnLoad;
            var memberIds = ClusterMemberIds(scene, cluster, clusterMembership);
            var members = memberIds.Where(positions.ContainsKey).Select(id => positions[id]).ToArray();
            var x = members.Length == 0 ? Width / 2 : members.Average(point => point.X);
            var y = members.Length == 0 ? Height / 2 : members.Average(point => point.Y);
            var radius = CollapsedClusterRadius(members.Length);
            var memberLabel = text == null ? (memberIds.Length == 1 ? "1 object" : memberIds.Length + " objects")
                : text.Format(memberIds.Length == 1 ? HtmlChartText.GraphOneObject : HtmlChartText.GraphObjects, "count", memberIds.Length);
            var status = ClusterStatus(cluster);
            writer.Append("<g class=\"cfx-graph-cluster");
            if (!collapsed) writer.Append(" cfx-graph-cluster-expanded");
            writer.Append("\" data-cfx-role=\"graph-cluster\"");
            Attribute(writer, "tabindex", "-1");
            Attribute(writer, "aria-hidden", collapsed ? "false" : "true");
            if (focusableGraphItems) {
                Attribute(writer, "role", "button");
                Attribute(writer, "aria-pressed", "false");
                if (collapsed) Attribute(writer, "aria-label", cluster.Label + ", " + memberLabel + (status == null ? string.Empty : ", " + status));
            }
            Attribute(writer, "data-cluster-id", cluster.Id);
            Attribute(writer, "data-cluster-label", cluster.Label);
            Attribute(writer, "data-cluster-kind", cluster.Kind);
            Attribute(writer, "data-cluster-parent", cluster.ParentClusterId);
            Attribute(writer, "data-cluster-node-ids", string.Join(",", memberIds));
            Attribute(writer, "data-cluster-node-count", memberIds.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Attribute(writer, "data-cluster-collapsed", collapsed ? "true" : "false");
            Attribute(writer, "data-cfx-status", status);
            Attribute(writer, "data-cfx-search", SearchText(cluster.Metadata));
            Attribute(writer, "data-cfx-metadata", MetadataJson(cluster.Metadata));
            Attribute(writer, "transform", "translate(" + Number(x) + " " + Number(y) + ")");
            writer.Append("><circle r=\"");
            writer.Append(Number(radius));
            writer.Append("\"></circle><text class=\"cfx-graph-cluster-label\" y=\"-2\">");
            writer.Append(Text(cluster.Label));
            writer.Append("</text><text class=\"cfx-graph-cluster-count\" y=\"14\">");
            writer.Append(Text(memberLabel));
            writer.Append("</text></g>");
        }
    }

    private static double CollapsedClusterRadius(int memberCount) {
        return Math.Max(34, Math.Min(54, 20 + Math.Sqrt(memberCount) * 7));
    }

    private static string? ClusterStatus(GraphSceneCluster cluster) {
        return cluster.Metadata.TryGetValue("topology.status", out var status) && !string.IsNullOrWhiteSpace(status)
            ? status.ToLowerInvariant()
            : null;
    }

    private static HashSet<string> BuildCollapsedNodeIds(GraphScene scene, IReadOnlyList<GraphSceneCluster> clusters, IReadOnlyDictionary<string, string> clusterMembership, bool collapseClustersOnLoad) {
        var nodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var cluster in clusters.Where(cluster => cluster.Collapsed || collapseClustersOnLoad)) {
            foreach (var nodeId in ClusterMemberIds(scene, cluster, clusterMembership)) {
                nodeIds.Add(nodeId);
            }
        }

        return nodeIds;
    }

    private static HashSet<string> BuildCollapsedEdgeIds(GraphScene scene, IReadOnlyDictionary<string, string> clusterMembership, HashSet<string> collapsedNodeIds) {
        var edgeIds = new HashSet<string>(StringComparer.Ordinal);
        if (collapsedNodeIds.Count == 0) return edgeIds;
        var nodesById = scene.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        foreach (var edge in scene.Edges) {
            if (!collapsedNodeIds.Contains(edge.SourceNodeId) || !collapsedNodeIds.Contains(edge.TargetNodeId)) continue;
            if (!nodesById.TryGetValue(edge.SourceNodeId, out var sourceNode) || !nodesById.TryGetValue(edge.TargetNodeId, out var targetNode)) continue;
            var sourceClusterId = NodeClusterId(sourceNode, clusterMembership);
            var targetClusterId = NodeClusterId(targetNode, clusterMembership);
            if (!string.IsNullOrWhiteSpace(sourceClusterId) && string.Equals(sourceClusterId, targetClusterId, StringComparison.Ordinal)) edgeIds.Add(edge.Id);
        }

        return edgeIds;
    }

    private static Dictionary<string, Point> BuildCollapsedNodeRenderPositions(GraphScene scene, IReadOnlyList<GraphSceneCluster> clusters, IReadOnlyDictionary<string, Point> positions, IReadOnlyDictionary<string, string> clusterMembership, bool collapseClustersOnLoad) {
        var renderPositions = new Dictionary<string, Point>(StringComparer.Ordinal);
        foreach (var cluster in clusters.Where(cluster => cluster.Collapsed || collapseClustersOnLoad)) {
            var memberIds = ClusterMemberIds(scene, cluster, clusterMembership);
            var members = memberIds.Where(positions.ContainsKey).Select(id => positions[id]).ToArray();
            if (members.Length == 0) continue;
            var point = new Point(members.Average(member => member.X), members.Average(member => member.Y));
            foreach (var nodeId in memberIds) renderPositions[nodeId] = point;
        }

        return renderPositions;
    }

    private static Dictionary<string, double> BuildCollapsedNodeRenderRadii(GraphScene scene, IReadOnlyList<GraphSceneCluster> clusters, IReadOnlyDictionary<string, Point> positions, IReadOnlyDictionary<string, string> clusterMembership, bool collapseClustersOnLoad) {
        var renderRadii = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var cluster in clusters.Where(cluster => cluster.Collapsed || collapseClustersOnLoad)) {
            var memberIds = ClusterMemberIds(scene, cluster, clusterMembership);
            var radius = CollapsedClusterRadius(memberIds.Count(positions.ContainsKey));
            foreach (var nodeId in memberIds) renderRadii[nodeId] = radius;
        }

        return renderRadii;
    }

    private static void WriteNodes(StringBuilder writer, GraphScene scene, IReadOnlyDictionary<string, Point> positions, IReadOnlyDictionary<string, string> clusterMembership, HashSet<string> collapsedNodeIds, bool focusableGraphItems, bool acceleratedMarkup, ISet<string>? labeledNodeIds = null) {
        foreach (var node in scene.Nodes) {
            var point = positions[node.Id];
            var size = SafeNodeSize(node);
            writer.Append("<g class=\"cfx-graph-node");
            if (node.Style.Shadow) writer.Append(" cfx-graph-node-shadow");
            if (collapsedNodeIds.Contains(node.Id)) writer.Append(" cfx-graph-cluster-collapsed-member");
            if (node.Hidden) writer.Append(" cfx-graph-hidden");
            writer.Append("\" tabindex=\"");
            writer.Append("-1");
            writer.Append("\" data-cfx-role=\"graph-node\"");
            if (focusableGraphItems) {
                Attribute(writer, "role", "button");
                Attribute(writer, "aria-pressed", "false");
            }
            Attribute(writer, "data-node-id", node.Id);
            Attribute(writer, "data-node-label", node.Label);
            Attribute(writer, "data-node-kind", node.Kind);
            Attribute(writer, "data-node-group", node.GroupId);
            Attribute(writer, "data-node-cluster", NodeClusterId(node, clusterMembership));
            Attribute(writer, "data-node-parent", node.ParentId);
            Attribute(writer, "data-cfx-status", node.Status);
            Attribute(writer, "data-node-size", Number(size));
            Attribute(writer, "data-node-card", IsCardNode(node) ? "true" : "false");
            Attribute(writer, "data-node-fixed", node.Fixed ? "true" : "false");
            Attribute(writer, "data-node-hidden", node.Hidden ? "true" : "false");
            Attribute(writer, "data-node-level", node.Level.HasValue ? node.Level.Value.ToString(CultureInfo.InvariantCulture) : null);
            Attribute(writer, "data-node-shape", NodeShape(node));
            Attribute(writer, "data-node-image-url", node.ImageUrl);
            Attribute(writer, "data-node-image-alt", node.ImageAlt);
            Attribute(writer, "data-node-icon", node.IconText);
            Attribute(writer, "data-node-secondary-label", node.SecondaryLabel);
            Attribute(writer, "data-node-badge", node.BadgeText);
            Attribute(writer, "data-cfx-hover-text", node.Tooltip);
            Attribute(writer, "data-node-background-color", node.Style.BackgroundColor);
            Attribute(writer, "data-node-border-color", node.Style.BorderColor);
            Attribute(writer, "data-node-label-color", node.Style.LabelColor);
            Attribute(writer, "data-node-label-background-color", node.Style.LabelBackgroundColor);
            Attribute(writer, "data-node-shadow", node.Style.Shadow ? "true" : "false");
            if (focusableGraphItems) Attribute(writer, "aria-label", node.Label);
            Attribute(writer, "data-cfx-search", SearchText(node.Metadata));
            Attribute(writer, "data-cfx-metadata", MetadataJson(node.Metadata));
            Attribute(writer, "data-node-x", Number(point.X));
            Attribute(writer, "data-node-y", Number(point.Y));
            Attribute(writer, "transform", "translate(" + Number(point.X) + " " + Number(point.Y) + ")");
            writer.Append('>');
            // Script-free exports have no runtime tooltip, so a shortened card carries its full caption as a title.
            if (labeledNodeIds?.Contains(node.Id) == true && ShortenedCardName(node, size) is { } fullName) writer.Append("<title>").Append(Text(fullName)).Append("</title>");
            if (!acceleratedMarkup) WriteNodeMark(writer, node);
            writer.Append("</g>");
        }

        if (acceleratedMarkup) return;
        writer.Append("<g class=\"cfx-graph-node-details-layer\" data-cfx-role=\"graph-node-details-layer\" pointer-events=\"none\">");
        foreach (var node in scene.Nodes) {
            var point = positions[node.Id];
            var size = SafeNodeSize(node);
            writer.Append("<g class=\"cfx-graph-node-details");
            if (collapsedNodeIds.Contains(node.Id)) writer.Append(" cfx-graph-cluster-collapsed-member");
            if (node.Hidden) writer.Append(" cfx-graph-hidden");
            writer.Append('"');
            Attribute(writer, "data-cfx-role", "graph-node-details");
            Attribute(writer, "data-node-details-for", node.Id);
            Attribute(writer, "data-cfx-status", node.Status);
            Attribute(writer, "transform", "translate(" + Number(point.X) + " " + Number(point.Y) + ")");
            writer.Append('>');
            WriteNodeDetails(writer, node, size, labeledNodeIds == null || labeledNodeIds.Contains(node.Id));
            writer.Append("</g>");
        }
        writer.Append("</g>");
    }

    private static void WriteNodeMark(StringBuilder writer, GraphSceneNode node) {
        var size = SafeNodeSize(node);
        if (EffectiveNodeShape(node) == GraphNodeShape.Box) {
            var halfWidth = BoxHalfWidth(size);
            var halfHeight = BoxHalfHeight(node, size);
            writer.Append("<rect x=\"");
            writer.Append(Number(-halfWidth));
            writer.Append("\" y=\"");
            writer.Append(Number(-halfHeight));
            writer.Append("\" width=\"");
            writer.Append(Number(halfWidth * 2));
            writer.Append("\" height=\"");
            writer.Append(Number(halfHeight * 2));
            writer.Append(IsCardNode(node) ? "\" rx=\"10\"" : "\" rx=\"6\"");
            WriteNodeMarkStyle(writer, node);
            writer.Append("></rect>");
            if (IsCardNode(node) && !string.IsNullOrWhiteSpace(node.ImageUrl)) WriteCardImage(writer, node, size);
        } else if (node.Shape == GraphNodeShape.Square) {
            writer.Append("<rect x=\"");
            writer.Append(Number(-size));
            writer.Append("\" y=\"");
            writer.Append(Number(-size));
            writer.Append("\" width=\"");
            writer.Append(Number(size * 2));
            writer.Append("\" height=\"");
            writer.Append(Number(size * 2));
            writer.Append("\" rx=\"4\"");
            WriteNodeMarkStyle(writer, node);
            writer.Append("></rect>");
        } else if (node.Shape == GraphNodeShape.Database) {
            WriteDatabaseNodeMark(writer, node, size);
        } else if (node.Shape == GraphNodeShape.Ellipse) {
            writer.Append("<ellipse rx=\"");
            writer.Append(Number(size * 1.55));
            writer.Append("\" ry=\"");
            writer.Append(Number(size));
            writer.Append('"');
            WriteNodeMarkStyle(writer, node);
            writer.Append("></ellipse>");
        } else if (node.Shape is GraphNodeShape.Diamond or GraphNodeShape.Triangle or GraphNodeShape.TriangleDown or GraphNodeShape.Star) {
            writer.Append("<polygon points=\"");
            writer.Append(PolygonPoints(node.Shape, size));
            writer.Append('"');
            WriteNodeMarkStyle(writer, node);
            writer.Append("></polygon>");
        } else if (node.Shape == GraphNodeShape.Text) {
            writer.Append("<circle r=\"");
            writer.Append(Number(Math.Max(1, size * 0.18)));
            writer.Append("\" opacity=\"0\"");
            WriteNodeMarkStyle(writer, node);
            writer.Append("></circle>");
        } else if (node.Shape == GraphNodeShape.Image && !string.IsNullOrWhiteSpace(node.ImageUrl)) {
            WriteCircularImageNodeMark(writer, node, size);
        } else if (node.Shape == GraphNodeShape.RectangularImage && !string.IsNullOrWhiteSpace(node.ImageUrl)) {
            WriteRectangularImageNodeMark(writer, node, size);
        } else {
            writer.Append("<circle r=\"");
            writer.Append(Number(size));
            writer.Append('"');
            WriteNodeMarkStyle(writer, node);
            writer.Append("></circle>");
        }

        if (!string.IsNullOrWhiteSpace(node.IconText) && string.IsNullOrWhiteSpace(node.ImageUrl)) {
            writer.Append("<text class=\"cfx-graph-node-icon");
            if (IsCardNode(node)) writer.Append(" cfx-graph-node-card-icon");
            writer.Append("\"");
            if (IsCardNode(node)) Attribute(writer, "x", Number(-BoxHalfWidth(size) + 28));
            Attribute(writer, "y", "4");
            var iconStyle = NodeIconStyle(node);
            if (iconStyle.Length > 0) Attribute(writer, "style", iconStyle);
            writer.Append('>');
            writer.Append(Text(node.IconText!));
            writer.Append("</text>");
        }
    }

    private static string EdgeAccessibleName(GraphSceneEdge edge, GraphSceneNode? sourceNode, GraphSceneNode? targetNode, HtmlChartLocalization? text = null) {
        if (!string.IsNullOrWhiteSpace(edge.Label)) return edge.Label!;
        var source = string.IsNullOrWhiteSpace(sourceNode?.Label) ? edge.SourceNodeId : sourceNode!.Label;
        var target = string.IsNullOrWhiteSpace(targetNode?.Label) ? edge.TargetNodeId : targetNode!.Label;
        return text?.Format(HtmlChartText.GraphEndpoints, ("source", source!), ("target", target!)) ?? source + " to " + target;
    }

    private static string SearchText(IReadOnlyDictionary<string, string> metadata) {
        if (metadata.Count == 0) return string.Empty;
        return string.Join(" ", metadata.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + " " + pair.Value));
    }

    private static string MetadataJson(IReadOnlyDictionary<string, string> metadata) {
        if (metadata.Count == 0) return string.Empty;
        var writer = new StringBuilder();
        writer.Append('{');
        var first = true;
        foreach (var pair in metadata.OrderBy(pair => pair.Key, StringComparer.Ordinal)) {
            if (!first) writer.Append(',');
            first = false;
            writer.Append(JsonString(pair.Key));
            writer.Append(':');
            writer.Append(JsonString(pair.Value));
        }

        writer.Append('}');
        return writer.ToString();
    }

    private static string ManipulationCapabilities(GraphManipulationOptions options) {
        var values = new List<string>();
        if (options.CanAddNodes) values.Add("addNodes");
        if (options.CanEditNodes) values.Add("editNodes");
        if (options.CanDeleteNodes) values.Add("deleteNodes");
        if (options.CanAddEdges) values.Add("addEdges");
        if (options.CanEditEdges) values.Add("editEdges");
        if (options.CanDeleteEdges) values.Add("deleteEdges");
        if (options.CanDragGroups) values.Add("dragGroups");
        if (options.CanPersistPositions) values.Add("persistPositions");
        return string.Join(",", values);
    }

    private static string JsonString(string value) => HtmlJsonString.Encode(value);

    private static string EdgePath(GraphSceneEdge edge, Point source, Point target, GraphSceneNode? targetNode) {
        return EdgePath(edge, source, target, null, targetNode, null, null);
    }

    private static string EdgePath(GraphSceneEdge edge, Point source, Point target, GraphSceneNode? sourceNode, GraphSceneNode? targetNode, double? targetBoundaryInset, double? sourceBoundaryInset) {
        if (string.Equals(edge.SourceNodeId, edge.TargetNodeId, StringComparison.Ordinal)) return SelfLoopPath(target, targetNode);
        if (edge.RoutePoints.Count > 1 && !targetBoundaryInset.HasValue && !sourceBoundaryInset.HasValue) return PolylinePath(PolylineRenderPoints(edge, source, target, sourceNode, targetNode, targetBoundaryInset, sourceBoundaryInset));
        var control = EdgeControl(edge, source, target);
        var renderSource = SourceBoundaryPoint(edge, source, target, control, sourceNode, sourceBoundaryInset);
        var renderTarget = TargetBoundaryPoint(edge, source, target, control, targetNode, targetBoundaryInset);
        return control.HasValue
            ? "M " + Number(renderSource.X) + " " + Number(renderSource.Y) + " Q " + Number(control.Value.X) + " " + Number(control.Value.Y) + " " + Number(renderTarget.X) + " " + Number(renderTarget.Y)
            : "M " + Number(renderSource.X) + " " + Number(renderSource.Y) + " L " + Number(renderTarget.X) + " " + Number(renderTarget.Y);
    }

    private static Point EdgeLabelPoint(GraphSceneEdge edge, Point source, Point target, GraphSceneNode? sourceNode, GraphSceneNode? targetNode, ChartForgeX.Rendering.LabelSpatialIndex obstacles, double? targetBoundaryInset = null, double? sourceBoundaryInset = null) {
        if (string.Equals(edge.SourceNodeId, edge.TargetNodeId, StringComparison.Ordinal)) return SelfLoopLabelPoint(target, targetNode);
        if (edge.RoutePoints.Count > 1 && !targetBoundaryInset.HasValue && !sourceBoundaryInset.HasValue) {
            var route = PolylineRenderPoints(edge, source, target, sourceNode, targetNode, targetBoundaryInset, sourceBoundaryInset);
            var routedPoint = PolylineMidpoint(route, -7);
            return AvoidEdgeLabelNodeCollisions(routedPoint, edge.Label, source, target, obstacles, route);
        }
        var control = EdgeControl(edge, source, target);
        var renderSource = SourceBoundaryPoint(edge, source, target, control, sourceNode, sourceBoundaryInset);
        var renderTarget = TargetBoundaryPoint(edge, source, target, control, targetNode, targetBoundaryInset);
        var point = control.HasValue
            ? new Point((renderSource.X + 2 * control.Value.X + renderTarget.X) / 4, (renderSource.Y + 2 * control.Value.Y + renderTarget.Y) / 4 - 7)
            : new Point((renderSource.X + renderTarget.X) / 2, (renderSource.Y + renderTarget.Y) / 2 - 7);
        return AvoidEdgeLabelNodeCollisions(point, edge.Label, renderSource, renderTarget, obstacles, control: control);
    }

    private static Point? EdgeControl(GraphSceneEdge edge, Point source, Point target) {
        var curvature = IsFinite(edge.Curvature) ? edge.Curvature : 0;
        if ((edge.Shape is GraphEdgeShape.Line or GraphEdgeShape.Polyline) && Math.Abs(curvature) < 0.001) return null;
        var dx = target.X - source.X;
        var dy = target.Y - source.Y;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var offset = Math.Abs(curvature) < 0.001 ? 34 : curvature;
        return new Point((source.X + target.X) / 2 - dy / length * offset, (source.Y + target.Y) / 2 + dx / length * offset);
    }

    private static Point SourceBoundaryPoint(GraphSceneEdge edge, Point source, Point target, Point? control, GraphSceneNode? sourceNode, double? sourceBoundaryInset) {
        var to = control ?? target;
        var dx = to.X - source.X;
        var dy = to.Y - source.Y;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var inset = sourceBoundaryInset ?? (HasSourceArrow(edge) ? TargetBoundaryInset(sourceNode, dx / length, dy / length) : 0);
        if (inset <= 0) return source;
        return new Point(source.X + dx / length * inset, source.Y + dy / length * inset);
    }

    private static Point DirectedTargetPoint(GraphSceneEdge edge, Point source, Point target, Point? control, GraphSceneNode? targetNode) {
        return TargetBoundaryPoint(edge, source, target, control, targetNode, null);
    }

    private static Point TargetBoundaryPoint(GraphSceneEdge edge, Point source, Point target, Point? control, GraphSceneNode? targetNode, double? targetBoundaryInset) {
        if (!HasTargetArrow(edge) && !targetBoundaryInset.HasValue) return target;
        var from = control ?? source;
        var dx = target.X - from.X;
        var dy = target.Y - from.Y;
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var inset = targetBoundaryInset ?? TargetBoundaryInset(targetNode, dx / length, dy / length);
        return new Point(target.X - dx / length * inset, target.Y - dy / length * inset);
    }

    private static bool HasSourceArrow(GraphSceneEdge edge) => edge.SourceArrow;

    private static bool HasTargetArrow(GraphSceneEdge edge) => edge.TargetArrow || edge.Directed;

    private static string SelfLoopPath(Point center, GraphSceneNode? node) {
        var right = TargetBoundaryInset(node, 1, 0) + 5;
        var left = TargetBoundaryInset(node, -1, 0) + 5;
        var top = TargetBoundaryInset(node, 0, -1) + 42;
        return "M " + Number(center.X + right) + " " + Number(center.Y)
            + " C " + Number(center.X + right + 44) + " " + Number(center.Y - top)
            + " " + Number(center.X - left - 44) + " " + Number(center.Y - top)
            + " " + Number(center.X - left) + " " + Number(center.Y);
    }

    private static Point SelfLoopLabelPoint(Point center, GraphSceneNode? node) {
        var top = TargetBoundaryInset(node, 0, -1) + 42;
        return new Point(center.X, center.Y - top - 7);
    }

    private static double TargetBoundaryInset(GraphSceneNode? node, double unitX, double unitY) {
        if (node?.Hidden == true) return 0;
        var size = node == null ? 8 : SafeNodeSize(node);
        var shape = EffectiveNodeShape(node);
        if (TryNodeBoundaryExtents(node, shape, size, out var halfWidth, out var halfHeight)) {
            if (Math.Abs(unitX) < 0.001 && Math.Abs(unitY) < 0.001) return Math.Max(6, Math.Max(halfWidth, halfHeight) + 7);
            var xInset = Math.Abs(unitX) < 0.001 ? double.PositiveInfinity : halfWidth / Math.Abs(unitX);
            var yInset = Math.Abs(unitY) < 0.001 ? double.PositiveInfinity : halfHeight / Math.Abs(unitY);
            return Math.Max(6, Math.Min(xInset, yInset) + 7);
        }

        return Math.Max(6, size + (shape == GraphNodeShape.Image ? 11 : 7));
    }

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static bool CanRunRuntimePhysics(GraphScene scene) {
        return scene.Options.HasFeature(GraphSceneFeatures.RuntimePhysics)
            && scene.Options.Physics.Solver != GraphPhysicsSolver.None
            && scene.Options.Physics.Solver != GraphPhysicsSolver.StaticPrepared;
    }

    private static bool ShouldRenderViewportControls(GraphScene scene, HtmlGraphExplorerOptions options) {
        if (!options.IncludeViewportControls || !scene.Options.HasFeature(GraphSceneFeatures.Viewport)) return false;
        return !scene.Metadata.TryGetValue("vis.interaction.navigationButtons", out var value) || !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ConsumesTouchMovement(GraphScene scene) {
        return scene.Options.HasFeature(GraphSceneFeatures.Viewport) || scene.Options.HasFeature(GraphSceneFeatures.DragNodes);
    }

    private static double SafeNodeSize(GraphSceneNode node) => Math.Max(node.Shape == GraphNodeShape.Card ? CardNodeMinimumSize : 4, node.Size);

    private static void AppendScript(StringBuilder writer, HtmlGraphExplorerOptions options) {
        writer.Append("<script");
        if (Nonce(options) is { } nonce) Attribute(writer, "nonce", nonce);
        writer.Append('>');
        writer.Append(WrappedInteractionScript());
        writer.Append("</script>");
    }

    internal static string WrappedInteractionScript() => "(() => {\n" + Script + "})();";

    private static string ExternalAssetMarkup(Action<ChartForgeX.Html.HtmlMarkupWriter> write) {
        var markup = new ChartForgeX.Html.HtmlMarkupWriter();
        write(markup);
        return markup.Build();
    }

    private static string SafeId(string value) {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value) builder.Append(char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.' ? ch : '-');
        return builder.Length == 0 ? "graph" : builder.ToString();
    }

    private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(max, value));

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Text(string value) => WebUtility.HtmlEncode(value);

    private static void Attribute(StringBuilder writer, string name, string? value) {
        if (string.IsNullOrWhiteSpace(value)) return;
        writer.Append(' ');
        writer.Append(name);
        writer.Append("=\"");
        writer.Append(WebUtility.HtmlEncode(value));
        writer.Append('"');
    }

    private readonly struct Point {
        internal Point(double x, double y) {
            X = x;
            Y = y;
        }

        internal double X { get; }

        internal double Y { get; }
    }
}
