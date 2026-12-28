using System;
using System.Collections.Generic;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidEntityRelationshipParser {
    // Line breaks mean nothing inside an entity's braces, so a line may open or close a table anywhere and hold several attributes.
    private static IEnumerable<(string Text, MermaidSourceSpan Span)> Statements(string[] lines, int startLine) {
        var inBlock = false;
        for (var line = Math.Max(1, startLine); line <= lines.Length; line++) {
            MermaidResourceGuard.Checkpoint();
            var raw = lines[line - 1];
            var text = MermaidParserUtilities.StripInlineComment(raw.Trim());
            if (MermaidParserUtilities.IsSkippable(text)) continue;
            var column = MermaidParserUtilities.LeadingWhitespace(raw) + 1;
            var masked = MaskLiterals(text);
            for (var start = 0; start < text.Length;) {
                var end = inBlock ? masked.IndexOf('}', start) : BlockOpening(text, masked, start);
                if (inBlock && end > start) {
                    foreach (var (from, length) in AttributeRanges(text, start, end)) yield return Slice(from, from + length);
                    start = end;
                }
                if (inBlock && end < 0) {
                    foreach (var (from, length) in AttributeRanges(text, start, text.Length)) yield return Slice(from, from + length);
                    break;
                }
                var stop = end < 0 ? text.Length : end + 1;
                yield return Slice(start, stop);
                if (end >= 0) inBlock = !inBlock;
                start = stop;
                while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
            }

            (string, MermaidSourceSpan) Slice(int from, int to) {
                var part = text.Substring(from, to - from); var trimmed = part.TrimStart();
                return (trimmed.TrimEnd(), new MermaidSourceSpan(line, column + from + part.Length - trimmed.Length, trimmed.TrimEnd().Length));
            }
        }
    }

    // The braces of a crow's foot belong to the relationship, which takes the rest of its line.
    private static int BlockOpening(string text, string masked, int start) {
        var brace = masked.IndexOf('{', start);
        if (brace < 0) return -1;
        var connector = SymbolConnector.Match(masked, start);
        return connector.Success && connector.Index < brace || TryReadConnector(text.Substring(start, brace - start), out _, out _, out _) ? -1 : brace;
    }

    /// <summary>Splits a run of attributes. Each has a type and a name, then its keys and its quoted comment.</summary>
    private static List<(int From, int Length)> AttributeRanges(string text, int start, int end) {
        var words = new List<(int From, int To, bool Quoted)>();
        for (var index = start; index < end;) {
            if (char.IsWhiteSpace(text[index])) { index++; continue; }
            var from = index; var quoted = text[index] == '"';
            if (quoted) { index = text.IndexOf('"', index + 1, end - index - 1) + 1; if (index == 0) index = end; }
            else while (index < end && !char.IsWhiteSpace(text[index]) && text[index] != '"') index++;
            words.Add((from, index, quoted));
        }
        var ranges = new List<(int From, int Length)>();
        for (var next = 0; next < words.Count;) {
            var first = next;
            // Anything that does not read as type and name stays one attribute, as it was written.
            if (words[next].Quoted || next + 1 >= words.Count || words[next + 1].Quoted) return Whole();
            next += 2;
            while (next < words.Count && !words[next].Quoted && IsKeyList(text.Substring(words[next].From, words[next].To - words[next].From))) next++;
            if (next < words.Count && words[next].Quoted) next++;
            ranges.Add((words[first].From, words[next - 1].To - words[first].From));
        }
        return ranges;

        List<(int From, int Length)> Whole() => new() { (words[0].From, words[words.Count - 1].To - words[0].From) };
    }

    private static bool IsKeyList(string word) {
        foreach (var key in word.Split(',')) if (key.Length > 0 && key.ToUpperInvariant() is not ("PK" or "FK" or "UK")) return false;
        return true;
    }
}
