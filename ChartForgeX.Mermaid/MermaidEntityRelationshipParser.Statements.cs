using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidEntityRelationshipParser {
    private enum TablePart { None, Open, Attribute, Close }

    private readonly struct Statement {
        internal Statement(string text, MermaidSourceSpan span, TablePart part = TablePart.None, MermaidEntityAttribute? attribute = null) { Text = text; Span = span; Part = part; Attribute = attribute; }
        internal TablePart Part { get; }
        internal string Text { get; }
        internal MermaidSourceSpan Span { get; }
        internal MermaidEntityAttribute? Attribute { get; }
    }

    // Outside an entity's braces a statement ends with its line. Inside them line breaks mean nothing.
    private static IEnumerable<Statement> Statements(string[] lines, int startLine, MermaidParseResult<MermaidDocument> result) {
        for (var line = Math.Max(1, startLine); line <= lines.Length; line++) {
            MermaidResourceGuard.Checkpoint();
            for (var start = 0; ;) {
                var source = lines[line - 1].Trim(); var column = MermaidParserUtilities.LeadingWhitespace(lines[line - 1]) + 1;
                while (start < source.Length && char.IsWhiteSpace(source[start])) start++;
                var text = MermaidParserUtilities.StripInlineComment(source.Substring(start));
                if (MermaidParserUtilities.IsSkippable(text)) break;
                var opening = BlockOpening(text, MaskLiterals(text));
                var part = opening < 0 ? text : text.Substring(0, opening + 1);
                yield return new Statement(part, new MermaidSourceSpan(line, column + start, part.Length), opening < 0 ? TablePart.None : TablePart.Open);
                if (opening < 0) break;
                var table = new AttributeReader(lines, line, start + opening + 1, result); var closed = table.Read();
                foreach (var attribute in Attributes(table.Words, result)) yield return new Statement(string.Empty, attribute.Span, TablePart.Attribute, attribute);
                if (!closed) yield break;
                line = table.Line; start = table.Index + 1;
                yield return new Statement("}", new MermaidSourceSpan(line, table.Column, 1), TablePart.Close);
            }
        }
    }

    // The braces of a crow's foot belong to the relationship, which takes the rest of its line.
    private static int BlockOpening(string text, string masked) {
        var brace = masked.IndexOf('{');
        if (brace < 0) return -1;
        var connector = SymbolConnector.Match(masked);
        return connector.Success && connector.Index < brace || TryReadConnector(text.Substring(0, brace), out _, out _, out _) ? -1 : brace;
    }

    private enum WordKind { Plain, Name, Comment }

    private readonly struct Word {
        internal Word(WordKind kind, string text, int line, int column, int length) { Kind = kind; Text = text; Line = line; Column = column; Length = length; }
        internal WordKind Kind { get; }
        internal string Text { get; }
        internal int Line { get; }
        internal int Column { get; }
        internal int Length { get; }
    }

    /// <summary>Reads the words and quoted comments of one attribute table, up to its closing brace.</summary>
    /// <remarks>A comment ends at the next quote, on any line, as in Mermaid: a backslash or a brace is an ordinary character there.</remarks>
    private sealed class AttributeReader {
        private static readonly Regex Generic = new("\\G[^\\s\"}~]*~[^~\"}]*~[^\\s\"}]*", RegexOptions.CultureInvariant);
        private readonly string[] _lines;
        private readonly MermaidParseResult<MermaidDocument> _result;
        private (int Words, int Line, int Index)? _wrapped;

        internal AttributeReader(string[] lines, int line, int index, MermaidParseResult<MermaidDocument> result) { _lines = lines; Line = line; Index = index; _result = result; }
        internal List<Word> Words { get; } = new();
        internal int Line { get; private set; }
        internal int Index { get; private set; }
        internal int Column => MermaidParserUtilities.LeadingWhitespace(_lines[Line - 1]) + 1 + Index;

        internal bool Read() {
            for (; Line <= _lines.Length; Line++, Index = 0) {
                MermaidResourceGuard.Checkpoint();
                if (Index == 0 && MermaidParserUtilities.IsSkippable(_lines[Line - 1].Trim())) continue;
                while (Index < _lines[Line - 1].Trim().Length) {
                    var text = _lines[Line - 1].Trim();
                    if (char.IsWhiteSpace(text[Index])) { Index++; continue; }
                    if (text[Index] == '}') return true;
                    if (string.CompareOrdinal(text, Index, "%%", 0, 2) == 0) break;
                    if (text[Index] == '"') ReadComment(text);
                    else ReadWord(text);
                }
            }
            return false;
        }

        private void ReadWord(string text) {
            var close = text[Index] == '`' ? text.IndexOf('`', Index + 1) : -1;
            if (close > Index + 1) { Add(WordKind.Name, text.Substring(Index + 1, close - Index - 1), close + 1 - Index); return; }
            var generic = Generic.Match(text, Index); var end = Index + (generic.Success ? generic.Length : 0);
            while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('"' or '}')
                && string.CompareOrdinal(text, end, "%%", 0, 2) != 0) end++;
            Add(WordKind.Plain, text.Substring(Index, end - Index), end - Index);
        }

        private void ReadComment(string text) {
            var close = text.IndexOf('"', Index + 1);
            if (close >= 0) { Add(WordKind.Comment, text.Substring(Index + 1, close - Index - 1), close + 1 - Index); return; }
            var parts = new List<string> { text.Substring(Index + 1).TrimEnd() };
            for (var line = Line + 1; line <= _lines.Length; line++) {
                MermaidResourceGuard.Checkpoint();
                var next = _lines[line - 1].Trim();
                if (MermaidParserUtilities.IsSkippable(next)) continue;
                close = next.IndexOf('"');
                parts.Add(close < 0 ? next : next.Substring(0, close).TrimEnd());
                if (close < 0) continue;
                _wrapped ??= (Words.Count, Line, Index);
                Add(WordKind.Comment, string.Join("\n", parts.FindAll(part => part.Length > 0)), text.Length - Index);
                Line = line; Index = close + 1;
                return;
            }
            // An odd quote may belong to an earlier comment that ran on to the opening quote of the next one. End that comment
            // with its line, so that the rest of the diagram is still read.
            if (_wrapped is { } first) {
                Words.RemoveRange(first.Words, Words.Count - first.Words); Line = first.Line; Index = first.Index; text = _lines[Line - 1].Trim(); _wrapped = null;
            }
            MermaidParserUtilities.Add(_result, new MermaidSourceSpan(Line, Column, text.Length - Index), MermaidDiagnosticSeverity.Error,
                "ER attribute comments need a closing quote; this one, or one after it, has none.", MermaidDiagnosticCodes.InvalidStatement);
            var end = text.Length > Index + 1 && text[text.Length - 1] == '}' ? text.Length - 1 : text.Length;
            Add(WordKind.Comment, text.Substring(Index + 1, end - Index - 1).TrimEnd(), end - Index);
        }

        private void Add(WordKind kind, string text, int length) { Words.Add(new Word(kind, text, Line, Column, length)); Index += length; }
    }

    /// <summary>Splits a table into attributes. Each has a type and a name, then its keys and its quoted comment.</summary>
    private static IEnumerable<MermaidEntityAttribute> Attributes(List<Word> words, MermaidParseResult<MermaidDocument> result) {
        var valid = true;
        for (var next = 0; next < words.Count;) {
            var first = next; string type = words[next].Text, name = string.Empty; string? key = null, comment = null;
            var complete = words[next].Kind != WordKind.Comment && next + 1 < words.Count && words[next + 1].Kind != WordKind.Comment;
            if (words[next].Kind == WordKind.Comment) { type = string.Empty; comment = words[next].Text; }
            next++;
            if (complete) {
                name = words[next++].Text;
                while (next < words.Count && words[next].Kind == WordKind.Plain && IsKeyList(words[next].Text)) key = (key == null ? "" : key + " ") + words[next++].Text;
            }
            if (comment == null && next < words.Count && words[next].Kind == WordKind.Comment) comment = words[next++].Text;
            var length = words[first].Length; string? problem = complete ? null : "ER attributes need a type and a name, then an optional comment.";
            for (var index = first; index < next; index++) {
                if (words[index].Line == words[first].Line) length = words[index].Column + words[index].Length - words[first].Column;
                if (words[index].Kind != WordKind.Plain) continue;
                if (words[index].Text.IndexOf('\\') >= 0) problem = "ER attributes can't contain a backslash outside their comment, and a comment ends at its next quote.";
                else if (words[index].Text.IndexOf('{') >= 0) problem = "ER attributes can't contain '{'; the entity's closing '}' may be missing.";
            }
            var span = new MermaidSourceSpan(words[first].Line, words[first].Column, length);
            // The first problem usually shifts everything after it, so one error is enough for a table.
            if (problem != null && valid) MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, problem, MermaidDiagnosticCodes.InvalidStatement);
            valid &= problem == null;
            yield return new MermaidEntityAttribute(type, name, key, comment, span);
        }
    }

    private static bool IsKeyList(string word) {
        foreach (var key in word.Split(',')) if (key.Length > 0 && key.ToUpperInvariant() is not ("PK" or "FK" or "UK")) return false;
        return true;
    }
}
