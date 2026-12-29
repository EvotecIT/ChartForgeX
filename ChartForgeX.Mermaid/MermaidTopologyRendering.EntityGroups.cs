using ChartForgeX.Topology;

namespace ChartForgeX.Mermaid;

public static partial class MermaidTopologyRendering {
    private static void ApplyEntityGroups(TopologyChart chart, MermaidEntityRelationshipDocument document) {
        var fallback = DiagramDirection(document.Direction);
        foreach (var item in document.Groups) {
            var caption = MermaidInlineCaption.OrIdentity(item.Label, item.Id, markdownByDefault: true);
            chart.AddAutoGroup(item.Id, MermaidLabelText.EntityCaption(caption));
            var group = chart.Groups[chart.Groups.Count - 1];
            group.LabelContent = MermaidInlineCaption.Content(caption, markdownByDefault: true);
            group.ParentGroupId = item.ParentId;
            group.Metadata["mermaid.source.label"] = item.Label;
            group.LayoutDirection = item.Direction == null ? null : DiagramDirection(item.Direction, fallback);
        }
        foreach (var item in document.Entities) {
            var node = chart.Nodes.Find(candidate => candidate.Id == item.Id);
            if (node != null) node.GroupId = item.GroupId;
        }
    }
}
