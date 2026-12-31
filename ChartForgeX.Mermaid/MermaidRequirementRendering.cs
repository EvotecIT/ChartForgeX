using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Provides ChartForgeX rendering adapters for parsed Mermaid requirement diagrams.
/// </summary>
public static class MermaidRequirementRendering {
    /// <summary>
    /// Converts a Mermaid requirement document into a renderer-independent ChartForgeX topology chart.
    /// </summary>
    public static TopologyChart ToTopologyChart(this MermaidRequirementDocument document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidTopologyRenderOptions();
        var direction = ToLayoutDirection(document.Direction);
        var chart = new TopologyChart()
            .Id(string.IsNullOrWhiteSpace(options.Id) ? "mermaid-requirement" : options.Id!.Trim())
            .Title(MermaidHeading.Title(document, options.Title, null))
            .Subtitle(MermaidHeading.Subtitle(options.Subtitle))
            .Viewport(new TopologyViewport(options.Width, options.Height, options.Padding))
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction);

        var definitions = MermaidStyleParser.Definitions(document.ClassDefinitions);
        foreach (var requirement in document.Requirements) {
            chart.Node(requirement.Name, RequirementLabel(requirement), n => n.Kind(TopologyNodeKind.Certificate).Status(RiskStatus(requirement.Risk)).Subtitle(RequirementSubtitle(requirement)).Width(170).Height(82).Symbol("R").CssClass(CssClass("cfx-mermaid-requirement", requirement.Classes)));
            var node = chart.Nodes[chart.Nodes.Count - 1];
            var nameContent = MermaidInlineCaption.Content(requirement.Name, markdownByDefault: true);
            if (nameContent.IsStructured) node.LabelContent = nameContent;
            node.Metadata["mermaid.kind"] = "requirement";
            node.Metadata["mermaid.requirementType"] = requirement.RequirementType;
            if (!string.IsNullOrWhiteSpace(requirement.RequirementId)) node.Metadata["mermaid.requirementId"] = requirement.RequirementId!;
            if (!string.IsNullOrWhiteSpace(requirement.Risk)) node.Metadata["mermaid.risk"] = requirement.Risk!;
            if (!string.IsNullOrWhiteSpace(requirement.VerifyMethod)) node.Metadata["mermaid.verifyMethod"] = requirement.VerifyMethod!;
            AddRequirementDetails(node, requirement);
            node.FitLabelToContent = true;
            MermaidTopologyRendering.ApplyNodeStyle(node, requirement.Classes, MermaidStyleParser.Resolve(definitions, requirement.Classes, requirement.Styles, requirement.Span));
        }

        foreach (var element in document.Elements) {
            chart.Node(element.Name, element.Name, n => n.Kind(TopologyNodeKind.Application).Status(TopologyHealthStatus.Unknown).Subtitle(ElementSubtitle(element)).Width(160).Height(72).Symbol("E").CssClass(CssClass("cfx-mermaid-requirement-element", element.Classes)));
            var node = chart.Nodes[chart.Nodes.Count - 1];
            var nameContent = MermaidInlineCaption.Content(element.Name, markdownByDefault: true);
            if (nameContent.IsStructured) node.LabelContent = nameContent;
            node.Metadata["mermaid.kind"] = "element";
            if (!string.IsNullOrWhiteSpace(element.ElementType)) node.Metadata["mermaid.elementType"] = element.ElementType!;
            if (!string.IsNullOrWhiteSpace(element.DocumentReference)) node.Metadata["mermaid.docref"] = element.DocumentReference!;
            node.FitLabelToContent = true;
            if (element.ElementType != null) node.Details.Add(new TopologyNodeDetail { Label = "Type", Value = element.ElementType });
            if (element.DocumentReference != null) node.Details.Add(new TopologyNodeDetail { Label = "Doc Ref", Value = element.DocumentReference });
            MermaidTopologyRendering.ApplyNodeStyle(node, element.Classes, MermaidStyleParser.Resolve(definitions, element.Classes, element.Styles, element.Span));
        }

        for (var index = 0; index < document.Relationships.Count; index++) {
            var relationship = document.Relationships[index];
            chart.Edge("mermaid-requirement-edge-" + index.ToString(CultureInfo.InvariantCulture), relationship.SourceName, relationship.TargetName, "«" + relationship.RelationshipType + "»", n => n.Kind(ToEdgeKind(relationship.RelationshipType)).Status(TopologyHealthStatus.Unknown).Direction(VisualLinkDirection.Forward).Routing(TopologyEdgeRouting.Orthogonal));
            if (string.Equals(relationship.RelationshipType, "contains", StringComparison.OrdinalIgnoreCase)) {
                chart.Edges[chart.Edges.Count - 1].Direction = VisualLinkDirection.None;
                chart.Edges[chart.Edges.Count - 1].SourceMarker = TopologyMarkerKind.Containment;
            }
            // Requirement notation: containment is solid, every traced relationship is dashed.
            chart.Edges[chart.Edges.Count - 1].LineStyle = string.Equals(relationship.RelationshipType, "contains", StringComparison.OrdinalIgnoreCase)
                ? TopologyEdgeLineStyle.Solid : TopologyEdgeLineStyle.Dashed;
            chart.Edges[chart.Edges.Count - 1].Metadata["mermaid.relationship"] = relationship.RelationshipType;
        }

        return MermaidPresentation.Apply(chart, document, options.Presentation);
    }

    /// <summary>
    /// Wraps a Mermaid requirement document in a visual artifact envelope backed by a ChartForgeX topology chart.
    /// </summary>
    public static VisualArtifact ToVisualArtifact(this MermaidRequirementDocument document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        var topology = document.ToTopologyChart(options);
        var artifact = topology.ToVisualArtifact(VisualArtifactSourceLanguage.Mermaid);
        artifact.Kind = VisualArtifactKind.Mermaid;
        artifact.ExportFormats = VisualArtifactExportFormat.Svg | VisualArtifactExportFormat.Png | VisualArtifactExportFormat.Html | VisualArtifactExportFormat.Json;
        artifact.Metadata["mermaid.kind"] = document.Kind.ToString();
        artifact.Metadata["mermaid.header"] = document.Header;
        artifact.Metadata["mermaid.requirements"] = document.Requirements.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.elements"] = document.Elements.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.relationships"] = document.Relationships.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["render.model"] = nameof(TopologyChart);
        return MermaidPresentation.Apply(artifact, document);
    }

    /// <summary>Renders a Mermaid requirement document to static SVG.</summary>
    public static string ToSvg(this MermaidRequirementDocument document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToSvg();

    /// <summary>Renders a Mermaid requirement document to static PNG.</summary>
    public static byte[] ToPng(this MermaidRequirementDocument document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToPng();

    private static string RequirementLabel(MermaidRequirementNode requirement) => requirement.Name;

    private static string? RequirementSubtitle(MermaidRequirementNode requirement) => "«" + Words(requirement.RequirementType) + "»";

    private static void AddRequirementDetails(TopologyNode node, MermaidRequirementNode requirement) {
        if (requirement.RequirementId != null) node.Details.Add(new TopologyNodeDetail { Label = "ID", Value = requirement.RequirementId });
        if (requirement.Text != null) node.Details.Add(new TopologyNodeDetail { Label = "Text", ValueContent = MermaidInlineCaption.Content(requirement.Text, markdownByDefault: true) });
        if (requirement.Risk != null) node.Details.Add(new TopologyNodeDetail { Label = "Risk", Value = Words(requirement.Risk) });
        if (requirement.VerifyMethod != null) node.Details.Add(new TopologyNodeDetail { Label = "Verification", Value = Words(requirement.VerifyMethod) });
    }

    // Source keywords such as functionalRequirement are identifiers; the card shows their names.
    private static string Words(string keyword) {
        var words = System.Text.RegularExpressions.Regex.Replace(keyword, "(?<=[a-z])(?=[A-Z])", " ");
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words.Substring(1);
    }

    private static string? ElementSubtitle(MermaidRequirementElement element) => "«Element»";

    private static TopologyLayoutDirection ToLayoutDirection(string? direction) {
        if (string.Equals(direction, "LR", StringComparison.OrdinalIgnoreCase)) return TopologyLayoutDirection.LeftToRight;
        if (string.Equals(direction, "RL", StringComparison.OrdinalIgnoreCase)) return TopologyLayoutDirection.RightToLeft;
        if (string.Equals(direction, "BT", StringComparison.OrdinalIgnoreCase)) return TopologyLayoutDirection.BottomToTop;
        return TopologyLayoutDirection.TopToBottom;
    }

    private static TopologyHealthStatus RiskStatus(string? risk) {
        if (string.Equals(risk, "High", StringComparison.OrdinalIgnoreCase)) return TopologyHealthStatus.Critical;
        if (string.Equals(risk, "Medium", StringComparison.OrdinalIgnoreCase)) return TopologyHealthStatus.Warning;
        if (string.Equals(risk, "Low", StringComparison.OrdinalIgnoreCase)) return TopologyHealthStatus.Healthy;
        return TopologyHealthStatus.Unknown;
    }

    private static TopologyEdgeKind ToEdgeKind(string relationshipType) {
        if (string.Equals(relationshipType, "contains", StringComparison.OrdinalIgnoreCase)) return TopologyEdgeKind.Ownership;
        if (string.Equals(relationshipType, "satisfies", StringComparison.OrdinalIgnoreCase) || string.Equals(relationshipType, "verifies", StringComparison.OrdinalIgnoreCase)) return TopologyEdgeKind.Mapping;
        if (string.Equals(relationshipType, "copies", StringComparison.OrdinalIgnoreCase) || string.Equals(relationshipType, "derives", StringComparison.OrdinalIgnoreCase)) return TopologyEdgeKind.Dependency;
        return TopologyEdgeKind.Link;
    }

    private static string CssClass(string baseClass, IReadOnlyList<string> classes) => classes.Count == 0 ? baseClass : baseClass + " " + string.Join(" ", classes);
}
