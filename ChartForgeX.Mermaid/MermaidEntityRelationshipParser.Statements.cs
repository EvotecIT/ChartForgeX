using System;
using System.Collections.Generic;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidEntityRelationshipParser {
    // Line breaks mean nothing inside an entity's braces, so a line may open or close a table anywhere, hold several attributes
    // or only a part of one.
    private static IEnumerable<(string Text, MermaidSourceSpan Span)> Statements(string[] lines, int startLine) {
        var inBlock = false; var words = new List<Word>();
        for (var line = Math.Max(1, startLine); line <= lines.Length; line++) {
            MermaidResourceGuard.Checkpoint();
            var raw = lines[line - 1];
            var text = MermaidParserUtilities.StripInlineComment(raw.Trim());
            if (MermaidParserUtilities.IsSkippable(text)) continue;
            var column = MermaidParserUtilities.LeadingWhitespace(raw) + 1;
            for (var start = 0; start < text.Length;) {
                if (inBlock) {
                    start = ReadWords(text, start, line, column, words);
                    if (start == text.Length) break;
                    foreach (var attribute in Attributes(words)) yield return attribute;
                    words.Clear(); inBlock = false;
                    yield return ("}", new MermaidSourceSpan(line, column + start, 1));
                    start++;
                } else {
                    var opening = BlockOpening(text, MaskLiterals(text), start); inBlock = opening >= 0;
                    var stop = inBlock ? opening + 1 : text.Length; var part = text.Substring(start, stop - start).TrimEnd();
                    yield return (part, new MermaidSourceSpan(line, column + start, part.Length));
                    start = stop;
                }
                while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
            }
        }
        foreach (var attribute in Attributes(words)) yield return attribute;
    }

    // The braces of a crow's foot belong to the relationship, which takes the rest of its line.
    private static int BlockOpening(string text, string masked, int start) {
        var brace = masked.IndexOf('{', start);
        if (brace < 0) return -1;
        var connector = SymbolConnector.Match(masked, start);
        return connector.Success && connector.Index < brace || TryReadConnector(text.Substring(start, brace - start), out _, out _, out _) ? -1 : brace;
    }

    private readonly struct Word {
        internal Word(string text, int line, int column) { Text = text; Line = line; Column = column; }
        internal string Text { get; }
        internal int Line { get; }
        internal int Column { get; }
        internal bool Quoted => Text[0] == '"';
    }

    /// <summary>Reads words and quoted comments up to the closing brace, or up to the end of the line without one.</summary>
    /// <remarks>A comment ends at the next quote, as in Mermaid: a backslash is an ordinary character there.</remarks>
    private static int ReadWords(string text, int index, int line, int column, List<Word> words) {
        while (index < text.Length && text[index] != '}') {
            if (char.IsWhiteSpace(text[index])) { index++; continue; }
            var from = index;
            if (text[index] == '"') { var close = text.IndexOf('"', index + 1); index = close < 0 ? text.Length : close + 1; }
            else while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] is not ('"' or '}')) index++;
            words.Add(new Word(text.Substring(from, index - from), line, column + from));
        }
        return index;
    }

    /// <summary>Splits a table into attributes. Each has a type and a name, then its keys and its quoted comment.</summary>
    private static IEnumerable<(string Text, MermaidSourceSpan Span)> Attributes(List<Word> words) {
        for (var next = 0; next < words.Count;) {
            var first = next;
            if (!words[next].Quoted && next + 1 < words.Count && !words[next + 1].Quoted) {
                next += 2;
                while (next < words.Count && !words[next].Quoted && IsKeyList(words[next].Text)) next++;
                if (next < words.Count && words[next].Quoted) next++;
            } else {
                // Anything that does not read as type and name stays one attribute, as its line was written.
                while (next < words.Count && words[next].Line == words[first].Line) next++;
            }
            var text = words[first].Text; var length = text.Length;
            for (var index = first + 1; index < next; index++) {
                text += " " + words[index].Text;
                if (words[index].Line == words[first].Line) length = words[index].Column + words[index].Text.Length - words[first].Column;
            }
            yield return (text, new MermaidSourceSpan(words[first].Line, words[first].Column, length));
        }
    }

    private static bool IsKeyList(string word) {
        foreach (var key in word.Split(',')) if (key.Length > 0 && key.ToUpperInvariant() is not ("PK" or "FK" or "UK")) return false;
        return true;
    }
}
