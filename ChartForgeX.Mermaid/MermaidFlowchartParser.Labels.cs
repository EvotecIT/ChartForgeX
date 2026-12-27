using System;
using System.Text.RegularExpressions;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidFlowchartParser {
    private static void AddLabelDiagnostics(MermaidFlowchartDocument document, MermaidParseResult<MermaidDocument> result) {
        foreach (var node in document.Nodes) {
            if (node.Text != null) MermaidInlineCaption.Diagnose(node.Text, node.LabelSpan, result, "Flowchart");
            if (node.Text != null) Icons(node.Text, node.LabelSpan);
        }
        foreach (var edge in document.Edges) Check(edge.Label, edge.Span);
        foreach (var group in document.Subgraphs) Check(group.Title, group.Span);

        void Check(string? label, MermaidSourceSpan span) {
            if (label == null) return;
            MermaidInlineCaption.Diagnose(label, span, result, "Flowchart");
            Icons(label, span);
        }

        void Icons(string label, MermaidSourceSpan span) {
            if (MermaidLabelText.HasIconTokens(label)) MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Warning,
                "Flowchart Font Awesome icon is retained in the source without artwork.", MermaidDiagnosticCodes.UnsupportedStatement);
        }
    }
}
