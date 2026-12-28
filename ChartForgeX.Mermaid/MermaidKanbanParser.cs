using System;
using System.Collections.Generic;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidKanbanParser {
    public static void ParseStatements(MermaidKanbanDocument document, string[] lines, int startLine, MermaidParseResult<MermaidDocument> result) {
        MermaidKanbanColumn? activeColumn = null; int? columnIndent = null; var captioned = new List<(string Caption, Action<string> Assign)>();
        var identities = new HashSet<string>(StringComparer.Ordinal); var generated = 0;
        for (var line = Math.Max(1, startLine); line <= lines.Length; line++) {
            MermaidResourceGuard.Checkpoint();
            var raw = lines[line - 1]; var text = MermaidParserUtilities.StripInlineComment(raw.Trim());
            if (MermaidParserUtilities.IsSkippable(text)) continue;
            var indent = MermaidParserUtilities.LeadingWhitespace(raw);
            var span = new MermaidSourceSpan(line, indent + 1, text.Length);
            if (!ReadDeclaration(text, span, result, out var id, out var title, out var suffix)) { Retain(); continue; }
            if (id.Length > 0 && !identities.Add(id)) { Invalid(span, result, "Kanban column and task identities must be unique: '" + id + "'."); Retain(); continue; }
            MermaidResourceGuard.ReserveElements(1, span);
            if (!columnIndent.HasValue || indent == columnIndent.Value) {
                var column = new MermaidKanbanColumn(id.Length == 0 ? "kanban-item" : id, title, span);
                if (!ReadMetadata(text, suffix, column.Metadata, span, result)) { Retain(); continue; }
                Diagnose(title, column.Metadata, span, result);
                column.MetadataSource = suffix < text.Length ? text.Substring(suffix).Trim() : null;
                document.Columns.Add(column); activeColumn = column; columnIndent = indent;
                if (id.Length == 0) captioned.Add((title, value => column.Id = value));
            } else {
                // Columns share the first indentation. Every other depth is a card; Mermaid boards have no nested cards.
                var task = new MermaidKanbanTask(id.Length == 0 ? "kanban-item" : id, title, span);
                if (!ReadMetadata(text, suffix, task.Metadata, span, result)) { Retain(); continue; }
                Diagnose(title, task.Metadata, span, result);
                task.MetadataSource = suffix < text.Length ? text.Substring(suffix).Trim() : null;
                activeColumn!.Tasks.Add(task);
                if (id.Length == 0) captioned.Add((title, value => task.Id = value));
            }
            void Retain() => document.RawStatements.Add(new MermaidRawStatement(text, span));
        }
        // Authored identities anywhere in the source come first. A one-word caption is then the item's identity when it is
        // free, so later tooling can refer to it; other captions stay independent even when their text repeats.
        foreach (var (caption, assign) in captioned) {
            var id = caption;
            if (!MermaidKanbanMetadata.Identity(id) || !identities.Add(id))
                do id = MermaidParserUtilities.StableId("kanban-item", generated++); while (!identities.Add(id));
            assign(id);
        }
        if (document.Columns.Count == 0 && !result.HasErrors) Invalid(document.HeaderSpan, result, "Mermaid kanban diagrams require at least one column.");
    }

    private static bool ReadDeclaration(string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result,
        out string id, out string title, out int suffix) {
        id = title = string.Empty; suffix = text.Length;
        var metadata = text.IndexOf("@{", StringComparison.Ordinal);
        var opening = text.IndexOfAny(new[] { '[', '(' });
        if (opening < 0 || metadata >= 0 && metadata < opening) return ReadCaption(metadata, ref title, ref suffix);
        var open = text[opening] == '[' ? "[" : string.CompareOrdinal(text, opening, "((", 0, 2) == 0 ? "((" : "(";
        var close = open == "[" ? "]" : open == "(" ? ")" : "))";
        id = text.Substring(0, opening).Trim();
        if (id.Length > 0 && !MermaidKanbanMetadata.Identity(id)) return Fail("Kanban identities contain only letters, digits, underscore, hyphen or dot.");
        var quote = '\0'; var closing = -1;
        for (var index = opening + open.Length; index < text.Length; index++) {
            if ((index & 255) == 0) MermaidResourceGuard.Checkpoint();
            if (ReadQuoted(text, ref index, ref quote)) continue;
            if (string.CompareOrdinal(text, index, close, 0, close.Length) == 0) { closing = index; break; }
            if (text[index] == open[0]) return Fail("Quote literal brackets inside Kanban titles.");
        }
        if (closing < 0 || quote != '\0') return Fail("Kanban titles require balanced brackets and quotes.");
        try { title = Scalar(text.Substring(opening + open.Length, closing - opening - open.Length).Trim()); }
        catch (ArgumentException exception) { return Fail(exception.Message); }
        try { MermaidKanbanMetadata.Scalar("label", title); }
        catch (ArgumentException exception) { return Fail(exception.Message); }
        suffix = closing + close.Length; return true;
        bool ReadCaption(int end, ref string caption, ref int captionSuffix) {
            caption = (end < 0 ? text : text.Substring(0, end)).Trim();
            if (caption.Length == 0 || caption.IndexOfAny(new[] { ']', ')', '{', '}' }) >= 0 || caption.IndexOf("::", StringComparison.Ordinal) >= 0)
                return Fail("Kanban declarations require a caption, [Title] or id[Title], with optional inline metadata.");
            try { MermaidKanbanMetadata.Scalar("label", caption); }
            catch (ArgumentException exception) { return Fail(exception.Message); }
            if (end >= 0) captionSuffix = end;
            return true;
        }
        bool Fail(string message) { Invalid(span, result, message); return false; }
    }

    private static void Diagnose(string title, Dictionary<string, string> values, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        var caption = MermaidKanbanMetadata.Get(values, "label") ?? title;
        MermaidInlineCaption.Diagnose(caption, span, result, "Kanban", markdownByDefault: true);
        if (string.IsNullOrWhiteSpace(MermaidInlineCaption.Plain(caption, markdownByDefault: true))) Invalid(span, result, "Kanban display captions must not be empty.");
    }

    private static void Invalid(MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result, string message) =>
        MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, message, MermaidDiagnosticCodes.InvalidStatement);
}
