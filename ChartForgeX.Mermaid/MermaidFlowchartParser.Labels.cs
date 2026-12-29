namespace ChartForgeX.Mermaid;

internal static partial class MermaidFlowchartParser {
    private static void AddLabelDiagnostics(MermaidFlowchartDocument document, MermaidParseResult<MermaidDocument> result) {
        var html = document.Kind != MermaidDiagramKind.UseCase;
        var family = html ? "Flowchart" : "UseCase";
        foreach (var node in document.Nodes) {
            if (node.Text != null) MermaidInlineCaption.Diagnose(node.Text, node.LabelSpan, result, family, html: html);
        }
        foreach (var edge in document.Edges) Check(edge.Label, edge.Span);
        foreach (var group in document.Subgraphs) Check(group.Title, group.Span, document.Kind != MermaidDiagramKind.Flowchart);

        void Check(string? label, MermaidSourceSpan span, bool markdownByDefault = false) {
            if (label == null) return;
            MermaidInlineCaption.Diagnose(label, span, result, family, markdownByDefault, html);
        }
    }
}
