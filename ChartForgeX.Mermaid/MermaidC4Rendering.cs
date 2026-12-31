using System;
using System.Globalization;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Provides ChartForgeX rendering adapters for parsed Mermaid C4 diagrams.
/// </summary>
public static partial class MermaidC4Rendering {
    /// <summary>
    /// Converts a Mermaid C4 document into a renderer-independent ChartForgeX topology chart.
    /// </summary>
    public static TopologyChart ToTopologyChart(this MermaidC4Document document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidTopologyRenderOptions();
        var chart = new TopologyChart()
            .Id(string.IsNullOrWhiteSpace(options.Id) ? "mermaid-c4" : options.Id!.Trim())
            .Title(MermaidHeading.Title(document, options.Title, document.Title))
            .Subtitle(MermaidHeading.Subtitle(options.Subtitle))
            .Viewport(new TopologyViewport(options.Width, options.Height, options.Padding))
            .LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(MermaidTopologyRendering.DiagramDirection(document.Direction, MermaidTopologyRendering.PreferredDirection(options)));

        if (document.MaximumShapesPerRow.HasValue || document.MaximumBoundariesPerRow.HasValue) {
            chart.LayoutMode = TopologyLayoutMode.GroupGrid;
            chart.GridLayout = new TopologyGridLayout(document.MaximumShapesPerRow ?? 4, document.MaximumBoundariesPerRow ?? 2);
        }
        foreach (var boundary in document.Boundaries) {
            chart.Group(boundary.Id, MermaidLabelText.Breaks(boundary.Label, boundary.Id), n => n.Status(TopologyHealthStatus.Unknown).Subtitle(BoundarySubtitle(boundary)).Symbol(BoundarySymbol(boundary)).IconId("mermaid:c4-boundary").CssClass("cfx-mermaid-c4-boundary"));
            var group = chart.Groups[chart.Groups.Count - 1];
            group.ParentGroupId = boundary.ParentId;
            group.Href = boundary.Link;
            group.Metadata["mermaid.kind"] = boundary.Kind;
            if (boundary.Shape != null) group.Metadata["mermaid.shape"] = boundary.Shape;
            if (boundary.Sprite != null) group.Metadata["mermaid.sprite"] = boundary.Sprite;
            if (boundary.Tags != null) group.Metadata["mermaid.tags"] = boundary.Tags;
            if (boundary.LegendText != null) group.Metadata["mermaid.legendText"] = boundary.LegendText;
            if (boundary.LegendSprite != null) group.Metadata["mermaid.legendSprite"] = boundary.LegendSprite;
            if (!string.IsNullOrWhiteSpace(boundary.Type)) group.Metadata["mermaid.type"] = boundary.Type!;
            if (!string.IsNullOrWhiteSpace(boundary.ParentId)) group.Metadata["mermaid.parent"] = boundary.ParentId!;
        }

        foreach (var element in document.Elements) {
            chart.Node(element.Alias, MermaidLabelText.Breaks(element.Label, element.Alias), n => n.Kind(NodeKind(element)).Status(TopologyHealthStatus.Unknown).GroupId(element.BoundaryId).Subtitle(ElementSubtitle(element)).Width(NodeWidth(element)).Height(76).Symbol(NodeSymbol(element)).IconId(IconId(element)).CssClass("cfx-mermaid-c4-element"));
            var node = chart.Nodes[chart.Nodes.Count - 1];
            node.FitLabelToContent = true;
            var fontSize = options.Presentation?.FontSize ?? document.Configuration.FontSize
                ?? options.Presentation?.Theme?.Typography.DataLabelSize ?? chart.Theme.Typography.DataLabelSize;
            node.MaximumTextWidth = DiagramTheme.CardTextMaxWidth *Math.Max(1, fontSize / chart.Theme.Typography.DataLabelSize);
            node.MaximumLabelCharacters = node.Label.Length;
            node.Href = element.Link;
            node.Shape = MermaidC4Shapes.Resolve(element.Shape, element.Sprite, element.Tags);
            if (node.Shape is null or TopologyNodeShape.Rectangle or TopologyNodeShape.Rounded) node.CornerRadius = DiagramTheme.CardCornerRadius;
            if (element.Shape != null) node.Metadata["mermaid.shape"] = element.Shape;
            if (element.LegendText != null) node.Metadata["mermaid.legendText"] = element.LegendText;
            if (element.LegendSprite != null) node.Metadata["mermaid.legendSprite"] = element.LegendSprite;
            node.Metadata["mermaid.kind"] = element.Kind;
            if (!string.IsNullOrWhiteSpace(element.Description)) node.Metadata["mermaid.description"] = element.Description!;
            if (!string.IsNullOrWhiteSpace(element.Technology)) node.Metadata["mermaid.technology"] = element.Technology!;
            if (!string.IsNullOrWhiteSpace(element.Sprite)) node.Metadata["mermaid.sprite"] = element.Sprite!;
            if (!string.IsNullOrWhiteSpace(element.Tags)) node.Metadata["mermaid.tags"] = element.Tags!;
            if (!string.IsNullOrWhiteSpace(element.Link)) node.Metadata["mermaid.link"] = element.Link!;
            if (!string.IsNullOrWhiteSpace(element.BoundaryId)) node.Metadata["mermaid.boundary"] = element.BoundaryId!;
        }

        for (var index = 0; index < document.Relationships.Count; index++) {
            var relationship = document.Relationships[index];
            chart.Edge("mermaid-c4-edge-" + index.ToString(CultureInfo.InvariantCulture), relationship.SourceAlias, relationship.TargetAlias, RelationshipLabel(document, relationship, index), n => n.Kind(TopologyEdgeKind.DataFlow).Status(TopologyHealthStatus.Unknown).Direction(Direction(relationship)).Routing(TopologyEdgeRouting.Orthogonal).SecondaryLabel(relationship.Technology).Href(relationship.Link).CssClass("cfx-mermaid-c4-rel"));
            var edge = chart.Edges[chart.Edges.Count - 1];
            edge.Metadata["mermaid.kind"] = relationship.Kind;
            if (!string.IsNullOrWhiteSpace(relationship.Tags)) edge.Metadata["mermaid.tags"] = relationship.Tags!;
            if (relationship.AuthoredIndex != null) edge.Metadata["mermaid.authoredIndex"] = relationship.AuthoredIndex;
            ApplyPortHints(edge, relationship.Kind);
        }
        if (document.Direction == null) OrientBoundaries(chart, document, MermaidTopologyRendering.PreferredDirection(options));
        // Rel_U/D/L/R say where the target sits, so the layout places it on that side when it can.
        chart.PlacesFacingPorts = true;

        var sourceSettings = document.Configuration.C4;
        if (sourceSettings?.HasSettings == true) {
            chart = MermaidPresentation.Apply(chart, document, options.Presentation);
            sourceSettings.Apply(chart, document, options.Presentation);
        }
        ApplyC4Styles(chart, document);
        ApplyC4Legend(chart, document);
        return sourceSettings?.HasSettings == true ? chart : MermaidPresentation.Apply(chart, document, options.Presentation);
    }

    /// <summary>
    /// Wraps a Mermaid C4 document in a visual artifact envelope backed by a ChartForgeX topology chart.
    /// </summary>
    public static VisualArtifact ToVisualArtifact(this MermaidC4Document document, MermaidTopologyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        var topology = document.ToTopologyChart(options);
        var artifact = topology.ToVisualArtifact(VisualArtifactSourceLanguage.Mermaid);
        artifact.Kind = VisualArtifactKind.Mermaid;
        artifact.ExportFormats = VisualArtifactExportFormat.Svg | VisualArtifactExportFormat.Png | VisualArtifactExportFormat.Html | VisualArtifactExportFormat.Json;
        artifact.Metadata["mermaid.kind"] = document.Kind.ToString();
        artifact.Metadata["mermaid.header"] = document.Header;
        artifact.Metadata["mermaid.c4Type"] = document.DiagramType;
        artifact.Metadata["mermaid.boundaries"] = document.Boundaries.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.elements"] = document.Elements.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.relationships"] = document.Relationships.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.retained"] = document.RetainedStatements.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["render.model"] = nameof(TopologyChart);
        return MermaidPresentation.Apply(artifact, document);
    }

    /// <summary>Renders a Mermaid C4 document to static SVG.</summary>
    public static string ToSvg(this MermaidC4Document document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToSvg();

    /// <summary>Renders a Mermaid C4 document to static PNG.</summary>
    public static byte[] ToPng(this MermaidC4Document document, MermaidTopologyRenderOptions? options = null) => document.ToVisualArtifact(options).ToPng();



    private static string? BoundarySubtitle(MermaidC4Boundary boundary) {
        var type = !string.IsNullOrWhiteSpace(boundary.Type) ? boundary.Type : Has(boundary.Kind, "enterprise") ? "ENTERPRISE"
            : Has(boundary.Kind, "system") ? "SYSTEM" : Has(boundary.Kind, "container") ? "CONTAINER" : null;
        if (type == null) return string.IsNullOrWhiteSpace(boundary.Description) ? null : MermaidLabelText.Breaks(boundary.Description!);
        return string.IsNullOrWhiteSpace(boundary.Description) ? "[" + type + "]" : "[" + type + "] " + MermaidLabelText.Breaks(boundary.Description!);
    }

    private static string? ElementSubtitle(MermaidC4Element element) {
        var type = Has(element.Kind, "person") ? "Person" : Has(element.Kind, "container") ? "Container"
            : Has(element.Kind, "component") ? "Component" : "Software System";
        var stereotype = "[" + type + (string.IsNullOrWhiteSpace(element.Technology) ? string.Empty : ": " + element.Technology) + "]";
        return string.IsNullOrWhiteSpace(element.Description) ? stereotype : stereotype + "\n" + MermaidLabelText.Breaks(element.Description!);
    }

    private static TopologyNodeKind NodeKind(MermaidC4Element element) {
        var kind = element.Kind;
        if (Has(kind, "person")) return TopologyNodeKind.Person;
        if (Has(kind, "queue")) return TopologyNodeKind.Queue;
        if (Has(kind, "db")) return TopologyNodeKind.Database;
        if (Has(kind, "container")) return TopologyNodeKind.Service;
        if (Has(kind, "component")) return TopologyNodeKind.Application;
        if (Has(kind, "external")) return TopologyNodeKind.Cloud;
        return TopologyNodeKind.Application;
    }

    private static string NodeSymbol(MermaidC4Element element) {
        if (Has(element.Kind, "person")) return "P";
        if (Has(element.Kind, "container")) return "C";
        if (Has(element.Kind, "component")) return "M";
        return "S";
    }

    private static string BoundarySymbol(MermaidC4Boundary boundary) {
        if (Has(boundary.Kind, "enterprise")) return "E";
        if (Has(boundary.Kind, "container")) return "C";
        if (Has(boundary.Kind, "node")) return "N";
        return "B";
    }

    private static string IconId(MermaidC4Element element) {
        if (Has(element.Kind, "person")) return "mermaid:c4-person";
        if (Has(element.Kind, "queue")) return "mermaid:c4-queue";
        if (Has(element.Kind, "db")) return "mermaid:c4-database";
        if (Has(element.Kind, "component")) return "mermaid:c4-component";
        if (Has(element.Kind, "container")) return "mermaid:c4-container";
        return "mermaid:c4-system";
    }

    private static double NodeWidth(MermaidC4Element element) => Has(element.Kind, "person") ? 148 : 174;

    private static VisualLinkDirection Direction(MermaidC4Relationship relationship) {
        if (relationship.Kind == "birel") return VisualLinkDirection.Bidirectional;
        if (relationship.Kind == "relback") return VisualLinkDirection.Backward;
        return VisualLinkDirection.Forward;
    }


    private static void ApplyPortHints(TopologyEdge edge, string kind) {
        if (kind == "relu" || kind == "relup") { edge.SourcePort = TopologyEdgePort.Top; edge.TargetPort = TopologyEdgePort.Bottom; }
        if (kind == "reld" || kind == "reldown") { edge.SourcePort = TopologyEdgePort.Bottom; edge.TargetPort = TopologyEdgePort.Top; }
        if (kind == "rell" || kind == "relleft") { edge.SourcePort = TopologyEdgePort.Left; edge.TargetPort = TopologyEdgePort.Right; }
        if (kind == "relr" || kind == "relright") { edge.SourcePort = TopologyEdgePort.Right; edge.TargetPort = TopologyEdgePort.Left; }
    }

    private static bool Has(string value, string token) => value.IndexOf(token, StringComparison.Ordinal) >= 0;
}
