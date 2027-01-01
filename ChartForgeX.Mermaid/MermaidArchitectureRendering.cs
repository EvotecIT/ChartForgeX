using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Provides ChartForgeX rendering adapters for parsed Mermaid architecture diagrams.
/// </summary>
public static class MermaidArchitectureRendering {
    /// <summary>
    /// Converts a Mermaid architecture document into a renderer-independent ChartForgeX topology chart.
    /// </summary>
    public static TopologyChart ToTopologyChart(this MermaidArchitectureDocument document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidTopologyRenderOptions();
        using var sourceScope = MermaidResourceGuard.BeginIfAbsent(document.CapturedResourceLimits);
        if (document.Alignments.Count > 0) MermaidResourceGuard.ValidateDocument(document);
        var chart = new TopologyChart()
            .Id(string.IsNullOrWhiteSpace(options.Id) ? "mermaid-architecture" : options.Id!.Trim())
            .Title(MermaidHeading.Title(document, options.Title, null))
            .Subtitle(MermaidHeading.Subtitle(options.Subtitle))
            .Viewport(new TopologyViewport(options.Width, options.Height, options.Padding))
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(TopologyLayoutDirection.LeftToRight);

        foreach (var group in document.Groups) {
            chart.Group(group.Id, Caption(group.Title, group.Id).PlainText, n => n.Status(TopologyHealthStatus.Unknown).IconId(MermaidArchitectureIcons.NativeId(group.Icon)).CssClass("cfx-mermaid-architecture-group"));
            var topologyGroup = chart.Groups[chart.Groups.Count - 1];
            topologyGroup.LabelContent = Caption(group.Title, group.Id);
            topologyGroup.ShowLabel = !string.IsNullOrWhiteSpace(group.Title);
            topologyGroup.LayoutPolicy = TopologyGroupLayoutPolicy.Grid;
            topologyGroup.ParentGroupId = group.ParentId;
            topologyGroup.Metadata["mermaid.kind"] = "group";
            if (!string.IsNullOrWhiteSpace(group.Icon)) topologyGroup.Metadata["mermaid.icon"] = group.Icon!;
            if (!string.IsNullOrWhiteSpace(group.ParentId)) topologyGroup.Metadata["mermaid.parent"] = group.ParentId!;
        }

        foreach (var service in document.Services) {
            chart.Node(service.Id, Caption(service.Title, service.Id).PlainText, n => n.Kind(ServiceKind(service.Icon)).Status(TopologyHealthStatus.Unknown).GroupId(service.GroupId).Width(150).Height(72).IconId(MermaidArchitectureIcons.NativeId(service.Icon)).CssClass("cfx-mermaid-architecture-service"));
            var node = chart.Nodes[chart.Nodes.Count - 1];
            node.LabelContent = Caption(service.Title, service.Id);
            node.ShowLabel = !string.IsNullOrWhiteSpace(service.Title);
            // Same card as C4: icon beside a centered, content-fitted caption.
            node.Shape = TopologyNodeShape.Rounded; node.CornerRadius = DiagramTheme.CardCornerRadius; node.FitLabelToContent = true;
            node.Metadata["mermaid.kind"] = "service";
            if (!string.IsNullOrWhiteSpace(service.Icon)) node.Metadata["mermaid.icon"] = service.Icon!;
            if (!string.IsNullOrWhiteSpace(service.GroupId)) node.Metadata["mermaid.group"] = service.GroupId!;
        }

        foreach (var junction in document.Junctions) {
            chart.Node(junction.Id, junction.Id, n => n.Kind(TopologyNodeKind.Gateway).Status(TopologyHealthStatus.Unknown).GroupId(junction.GroupId).Width(12).Height(12).CssClass("cfx-mermaid-architecture-junction"));
            var node = chart.Nodes[chart.Nodes.Count - 1];
            // A junction is only the point where edges meet; its id is not a caption.
            node.Shape = TopologyNodeShape.Circle; node.PreserveDisplayModeSize = true;
            node.ShowLabel = false; node.ShowStatusBadge = false;
            node.Metadata["mermaid.kind"] = "junction";
            if (!string.IsNullOrWhiteSpace(junction.GroupId)) node.Metadata["mermaid.group"] = junction.GroupId!;
        }

        var groupLookup = document.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        var serviceGroups = document.Services.ToDictionary(service => service.Id, service => service.GroupId, StringComparer.Ordinal);
        var junctionGroups = document.Junctions.ToDictionary(junction => junction.Id, junction => junction.GroupId, StringComparer.Ordinal);
        for (var index = 0; index < document.Edges.Count; index++) {
            var item = document.Edges[index];
            var source = ResolveSource(item);
            var target = ResolveTarget(item);
            var sourceId = ResolveEndpointNodeId(source, groupLookup, serviceGroups, junctionGroups);
            var targetId = ResolveEndpointNodeId(target, groupLookup, serviceGroups, junctionGroups);
            var caption = item.Label == null ? null : Caption(item.Label, string.Empty);
            chart.Edge("mermaid-architecture-edge-" + index.ToString(CultureInfo.InvariantCulture), sourceId, targetId, caption?.PlainText, n => n.Kind(TopologyEdgeKind.Connectivity).Status(TopologyHealthStatus.Unknown).Direction(Direction(item.Operator)).Routing(TopologyEdgeRouting.Orthogonal));
            var edge = chart.Edges[chart.Edges.Count - 1];
            edge.LabelContent = caption;
            edge.SourcePort = Port(source.Side); edge.TargetPort = Port(target.Side);
            edge.Metadata["mermaid.operator"] = item.Operator;
            ApplyEndpointMetadata(edge.Metadata, "source", source);
            ApplyEndpointMetadata(edge.Metadata, "target", target);
        }

        for (var index = 0; index < document.Alignments.Count; index++) {
            var source = document.Alignments[index];
            var alignment = new TopologyAlignment("mermaid-architecture-alignment-" + index.ToString(CultureInfo.InvariantCulture), source.Kind, source.Members);
            alignment.Metadata["mermaid.kind"] = "alignment";
            alignment.Metadata["mermaid.line"] = source.Span.Line.ToString(CultureInfo.InvariantCulture);
            alignment.Metadata["mermaid.column"] = source.Span.Column.ToString(CultureInfo.InvariantCulture);
            alignment.Metadata["mermaid.length"] = source.Span.Length.ToString(CultureInfo.InvariantCulture);
            chart.Alignments.Add(alignment);
        }
        // Mermaid places an R-to-L pair side by side and a B-to-T pair one above the other.
        chart.PlacesFacingPorts = true;
        return MermaidPresentation.Apply(chart, document, options.Presentation);
    }

    /// <summary>
    /// Wraps a Mermaid architecture document in a visual artifact envelope backed by a ChartForgeX topology chart.
    /// </summary>
    public static VisualArtifact ToVisualArtifact(this MermaidArchitectureDocument document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        var topology = document.ToTopologyChart(options);
        VisualArtifact artifact;
        try { artifact = topology.ToVisualArtifact(VisualArtifactSourceLanguage.Mermaid); }
        catch (TopologyAlignmentLimitException exception) {
            throw new MermaidResourceLimitException(exception.LimitName, exception.Limit, exception.Actual, AlignmentSpan(document, exception.AlignmentId));
        }
        artifact.Kind = VisualArtifactKind.Mermaid;
        artifact.ExportFormats = VisualArtifactExportFormat.Svg | VisualArtifactExportFormat.Png | VisualArtifactExportFormat.Html | VisualArtifactExportFormat.Json;
        artifact.Metadata["mermaid.kind"] = document.Kind.ToString();
        artifact.Metadata["mermaid.header"] = document.Header;
        artifact.Metadata["mermaid.groups"] = document.Groups.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.services"] = document.Services.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.junctions"] = document.Junctions.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.edges"] = document.Edges.Count.ToString(CultureInfo.InvariantCulture);
        if (document.Alignments.Count > 0) artifact.Metadata["mermaid.alignments"] = document.Alignments.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["render.model"] = nameof(TopologyChart);
        return MermaidPresentation.Apply(artifact, document);
    }

    /// <summary>Renders a Mermaid architecture document to static SVG.</summary>
    public static string ToSvg(this MermaidArchitectureDocument document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToSvg();

    /// <summary>Renders a Mermaid architecture document to static PNG.</summary>
    public static byte[] ToPng(this MermaidArchitectureDocument document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToPng();

    internal static MermaidSourceSpan AlignmentSpan(MermaidArchitectureDocument document, string? id) {
        for (var index = 0; index < document.Alignments.Count; index++)
            if (id == "mermaid-architecture-alignment-" + index.ToString(CultureInfo.InvariantCulture)) return document.Alignments[index].Span;
        return document.Alignments.Count == 0 ? document.HeaderSpan : document.Alignments[0].Span;
    }

    // Architecture reads Markdown and line breaks; HTML emphasis tags stay literal, as in Mermaid.
    private static TextContent Caption(string? title, string id) =>
        MermaidInlineCaption.Content(MermaidInlineCaption.OrIdentity(title, id, markdownByDefault: true, html: false), markdownByDefault: true, html: false);

    private static MermaidArchitectureEndpoint ResolveSource(MermaidArchitectureEdge edge) => edge.Operator.StartsWith("<", StringComparison.Ordinal) && !edge.Operator.EndsWith(">", StringComparison.Ordinal) ? edge.Right : edge.Left;

    private static MermaidArchitectureEndpoint ResolveTarget(MermaidArchitectureEdge edge) => edge.Operator.StartsWith("<", StringComparison.Ordinal) && !edge.Operator.EndsWith(">", StringComparison.Ordinal) ? edge.Left : edge.Right;

    private static VisualLinkDirection Direction(string op) {
        if (op == "<-->") return VisualLinkDirection.Bidirectional;
        if (op == "--") return VisualLinkDirection.None;
        return VisualLinkDirection.Forward;
    }

    private static void ApplyEndpointMetadata(System.Collections.Generic.IDictionary<string, string> metadata, string prefix, MermaidArchitectureEndpoint endpoint) {
        if (!string.IsNullOrWhiteSpace(endpoint.Side)) metadata["mermaid." + prefix + ".side"] = endpoint.Side!;
        if (endpoint.GroupBoundary) {
            metadata["mermaid." + prefix + ".groupBoundary"] = "true";
            metadata["mermaid." + prefix + ".id"] = endpoint.Id;
        }
    }

    // A modifier belongs to the service/junction's immediate containing group. An ungrouped
    // endpoint remains a real node, matching the source DB's accepted boundary cases.
    private static string ResolveEndpointNodeId(MermaidArchitectureEndpoint endpoint, IReadOnlyDictionary<string, MermaidArchitectureGroup> groups,
        IReadOnlyDictionary<string, string?> serviceGroups, IReadOnlyDictionary<string, string?> junctionGroups) {
        if (!endpoint.GroupBoundary) return endpoint.Id;
        if (!serviceGroups.TryGetValue(endpoint.Id, out var groupId) && !junctionGroups.TryGetValue(endpoint.Id, out groupId)) return endpoint.Id;
        return !string.IsNullOrWhiteSpace(groupId) && groups.ContainsKey(groupId!) ? groupId! : endpoint.Id;
    }

    private static TopologyEdgePort Port(string? side) => side switch {
        "L" => TopologyEdgePort.Left, "R" => TopologyEdgePort.Right,
        "T" => TopologyEdgePort.Top, "B" => TopologyEdgePort.Bottom,
        _ => TopologyEdgePort.Auto
    };

    private static TopologyNodeKind ServiceKind(string? icon) => icon switch {
        "database" => TopologyNodeKind.Database,
        "server" => TopologyNodeKind.Server,
        "cloud" => TopologyNodeKind.Cloud,
        "disk" => TopologyNodeKind.Storage,
        "internet" => TopologyNodeKind.Network,
        _ => TopologyNodeKind.Service
    };
}
