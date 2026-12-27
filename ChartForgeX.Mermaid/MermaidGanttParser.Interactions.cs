using System.Text.RegularExpressions;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidGanttParser {
    private static readonly Regex Click = new(@"^click\s+[^\s,]+(?:\s*,\s*[^\s,]+)*(?=\s+(?:href|call)\b)(?:\s+href\s+""[^""]*""|\s+call\s+[^\s(]+\s*\([^)]*\)){1,2}$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, System.TimeSpan.FromSeconds(1));

    // Task links and callbacks have no place in a static schedule; the bars and dates stay complete without them.
    private static void ParseClick(MermaidGanttDocument document, string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (Click.IsMatch(text)) MermaidParserUtilities.RetainUnsupported(document, text, span, result, "Gantt click interaction");
        else MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error,
            "Gantt click statements use 'click <taskId> href \"<url>\"' or 'click <taskId> call <function>()'.", MermaidDiagnosticCodes.InvalidStatement);
    }
}
