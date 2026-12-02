using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using ChartForgeX.Typography;

namespace ChartForgeX.Drawio;

/// <summary>Lowers the safe draw.io inline-label subset to the shared native text model.</summary>
internal static class DrawioLabelText {
    internal static TextContent Read(string? value, bool html, Action reportLoss) {
        var text = value ?? string.Empty;
        if (!html) return TextContent.Plain(Normalize(text));
        var runs = new List<TextContentRun>();
        var buffer = new StringBuilder();
        var bold = 0;
        var italic = 0;
        var unsupported = false;
        var pendingBlockBreak = false;

        for (int position = 0; position < text.Length;) {
            var opening = text.IndexOf('<', position);
            if (opening < 0) opening = text.Length;
            AppendText(text.Substring(position, opening - position));
            if (opening == text.Length) break;
            var closing = FindTagEnd(text, opening + 1);
            if (closing < 0) {
                AppendText(text.Substring(opening), decodeEntities: false);
                unsupported = true;
                break;
            }
            var tag = text.Substring(opening + 1, closing - opening - 1).Trim();
            var closes = tag.StartsWith("/", StringComparison.Ordinal);
            if (closes) tag = tag.Substring(1);
            if (tag.EndsWith("/", StringComparison.Ordinal)) tag = tag.Substring(0, tag.Length - 1).TrimEnd();
            position = closing + 1;
            switch (tag.ToLowerInvariant()) {
                case "br":
                    FlushBlockBreak();
                    NewLine(always: true);
                    break;
                case "div":
                case "p":
                    pendingBlockBreak = true;
                    break;
                case "b":
                case "strong": Flush(); bold = Depth(bold, closes); break;
                case "i":
                case "em": Flush(); italic = Depth(italic, closes); break;
                case "span": break;
                default: unsupported = true; break;
            }
        }
        Flush();
        if (unsupported || bold != 0 || italic != 0) reportLoss();
        return TextContent.FromRuns(runs);

        int Depth(int count, bool closes) {
            if (closes && count == 0) unsupported = true;
            return closes ? Math.Max(0, count - 1) : count + 1;
        }

        void AppendText(string literal, bool decodeEntities = true) {
            // Indentation between blocks is insignificant. A non-breaking space, including an
            // entity that has not been decoded yet, can be the authored content of a blank row.
            if (literal.Length == 0 || (pendingBlockBreak && string.IsNullOrWhiteSpace(literal) &&
                literal.IndexOf('\u00a0') < 0)) return;
            FlushBlockBreak();
            buffer.Append(Normalize(decodeEntities ? WebUtility.HtmlDecode(literal) : literal));
        }

        // A block boundary separates visible rows but does not add a trailing empty row.
        void FlushBlockBreak() {
            if (!pendingBlockBreak) return;
            pendingBlockBreak = false;
            NewLine(always: false);
        }

        void NewLine(bool always) {
            var previous = buffer.Length > 0 ? buffer[buffer.Length - 1]
                : runs.Count == 0 ? '\n' : runs[runs.Count - 1].Text[runs[runs.Count - 1].Text.Length - 1];
            if (always || previous != '\n') buffer.Append('\n');
        }

        void Flush() {
            if (buffer.Length == 0) return;
            var emphasis = (bold > 0 ? TextInlineEmphasis.Bold : TextInlineEmphasis.Normal)
                | (italic > 0 ? TextInlineEmphasis.Italic : TextInlineEmphasis.Normal);
            runs.Add(new TextContentRun(buffer.ToString(), emphasis));
            buffer.Clear();
        }
    }

    private static int FindTagEnd(string value, int start) {
        char quote = '\0';
        for (var index = start; index < value.Length; index++) {
            var character = value[index];
            if (quote != '\0') {
                if (character == quote) quote = '\0';
            } else if (character is '\'' or '"') quote = character;
            else if (character == '>') return index;
            else if (character == '<') return -1;
        }
        return -1;
    }

    private static string Normalize(string value) {
        var text = value.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00a0', ' ');
        // HTML numeric entities can decode to otherwise invalid XML text characters. Native SVG
        // text keeps Unicode scalars and line breaks while excluding controls that cannot be painted.
        StringBuilder? cleaned = null;
        for (var index = 0; index < text.Length; index++) {
            var character = text[index];
            if (Invalid(character))
                cleaned ??= new StringBuilder(text.Substring(0, index));
            else cleaned?.Append(character);
        }
        return cleaned?.ToString() ?? text;

        static bool Invalid(char character) =>
            character is '\ufffe' or '\uffff' || character < ' ' && character is not ('\t' or '\n');
    }
}
