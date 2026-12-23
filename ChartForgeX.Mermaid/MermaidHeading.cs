using System;

namespace ChartForgeX.Mermaid;

/// <summary>Resolves the heading a Mermaid family shows above its native render, and the name an untitled one is announced by.</summary>
internal static class MermaidHeading {
    /// <summary>
    /// Uses the caller's title, then the family's own title statement, then the frontmatter <c>title</c>
    /// that Mermaid accepts for every family. Like Mermaid, an untitled source has no heading and the result is empty;
    /// <see cref="Name"/> still names it.
    /// </summary>
    internal static string Title(MermaidDocument document, string? optionTitle, string? sourceTitle) {
        if (!string.IsNullOrWhiteSpace(optionTitle)) return optionTitle!;
        if (!string.IsNullOrWhiteSpace(sourceTitle)) return sourceTitle!;
        var frontMatterTitle = FrontMatterTitle(document.FrontMatter);
        return string.IsNullOrWhiteSpace(frontMatterTitle) ? string.Empty : frontMatterTitle!;
    }

    /// <summary>Uses the source's own accessible title, or the family name for as long as there is no heading to announce either.</summary>
    internal static void Name(ChartForgeX.Accessibility.VisualAccessibility accessibility, MermaidDocument document, Func<string?> heading) {
        accessibility.Name = document.Accessibility.Name;
        if (accessibility.Name != null) return;
        var family = FamilyName(document);
        accessibility.DefaultName(() => string.IsNullOrWhiteSpace(heading()) ? family : null);
    }

    private static string FamilyName(MermaidDocument document) => document switch {
        MermaidMindMapDocument { Nodes.Count: > 0 } mindMap => MermaidLabelText.DisplayCaption(mindMap.Nodes[0].Text),
        MermaidTreeViewDocument { Roots.Count: 1 } tree => tree.Roots[0].Label,
        _ => document.Kind switch {
            MermaidDiagramKind.Flowchart => "Mermaid flowchart",
            MermaidDiagramKind.Sequence => "Mermaid sequence",
            MermaidDiagramKind.Class => "Mermaid class diagram",
            MermaidDiagramKind.State => "Mermaid state diagram",
            MermaidDiagramKind.EntityRelationship => "Mermaid ER diagram",
            MermaidDiagramKind.Gantt => "Mermaid Gantt",
            MermaidDiagramKind.Pie => "Mermaid pie",
            MermaidDiagramKind.Journey => "Mermaid journey",
            MermaidDiagramKind.GitGraph => "Mermaid git graph",
            MermaidDiagramKind.MindMap => "Mermaid mindmap",
            MermaidDiagramKind.Timeline => "Mermaid timeline",
            MermaidDiagramKind.Requirement => "Mermaid requirement diagram",
            MermaidDiagramKind.Quadrant => "Mermaid quadrant",
            MermaidDiagramKind.Sankey => "Mermaid Sankey",
            MermaidDiagramKind.XYChart => "Mermaid XY chart",
            MermaidDiagramKind.Block => "Mermaid block",
            MermaidDiagramKind.Packet => "Mermaid packet",
            MermaidDiagramKind.Architecture => "Mermaid architecture",
            MermaidDiagramKind.Kanban => "Mermaid kanban",
            MermaidDiagramKind.Radar => "Mermaid radar",
            MermaidDiagramKind.Treemap => "Mermaid treemap",
            MermaidDiagramKind.C4 => "Mermaid C4 diagram",
            MermaidDiagramKind.Venn => "Mermaid Venn",
            MermaidDiagramKind.Ishikawa => "Mermaid Ishikawa",
            MermaidDiagramKind.Wardley => "Mermaid Wardley",
            MermaidDiagramKind.EventModeling => "Mermaid Event Modeling",
            MermaidDiagramKind.TreeView => "Mermaid tree view",
            MermaidDiagramKind.ZenUml => "ZenUML sequence",
            MermaidDiagramKind.Swimlane => "Mermaid swimlane",
            MermaidDiagramKind.UseCase => "Mermaid use case",
            MermaidDiagramKind.Cynefin => "Cynefin",
            MermaidDiagramKind.Agentflow => "Agent workflow",
            MermaidDiagramKind.Railroad => "Railroad grammar",
            _ => "Mermaid diagram"
        }
    };

    /// <summary>
    /// Mermaid draws no subtitle, so only a caller-supplied subtitle is shown. The header keyword line
    /// remains available as <c>mermaid.header</c> artifact metadata.
    /// </summary>
    internal static string Subtitle(string? optionSubtitle) => string.IsNullOrWhiteSpace(optionSubtitle) ? string.Empty : optionSubtitle!;

    /// <summary>Reads the top-level <c>title</c> scalar; nested keys such as configuration values are ignored.</summary>
    internal static string? FrontMatterTitle(string? frontMatter) => MermaidParser.ReadFrontMatterTitle(frontMatter);
}
