using System;
using ChartForgeX.Topology;

namespace ChartForgeX.Mermaid;

/// <summary>Reads one link token and maps its endpoint semantics independently of caption text.</summary>
internal static class MermaidFlowchartOperators {
    public static int ReadEnd(string text, int start) {
        var end = start;
        if (end < text.Length && text[end] == '~') {
            while (end < text.Length && text[end] == '~') end++;
            return end - start >= 3 ? end : start;
        }
        if (end < text.Length && (text[end] == '<' || text[end] == 'o' || text[end] == 'x')) end++;
        var body = end;
        while (end < text.Length && (text[end] == '-' || text[end] == '.' || text[end] == '=')) end++;
        if (end == body) return start;
        // A single endpoint belongs to the link; a following o/x starts the target id.
        if (end < text.Length && (text[end] == '>' || text[end] == 'o' || text[end] == 'x')) end++;
        return end;
    }

    /// <summary>Reads the open half of a labelled link without consuming a complete link token.</summary>
    public static int ReadLabelPrefixEnd(string text, int start) {
        var body = start;
        if (body < text.Length && (text[body] == '<' || text[body] == 'o' || text[body] == 'x')) body++;
        if (body + 1 >= text.Length) return start;
        var first = text[body]; var second = text[body + 1];
        if (!((first == '-' && (second == '-' || second == '.')) || (first == '=' && second == '='))) return start;
        var end = body + 2;
        if (end < text.Length && (text[end] == '-' || text[end] == '.' || text[end] == '='
            || text[end] == '>' || text[end] == 'o' || text[end] == 'x')) return start;
        return end;
    }

    /// <summary>Reads the closing half in the same normal, thick or dotted link family.</summary>
    public static int ReadLabelSuffixEnd(string text, int start, char family) {
        var end = start;
        if (end < text.Length && (text[end] == '<' || text[end] == 'o' || text[end] == 'x')) end++;
        var body = end;
        if (family == '.') {
            if (end < text.Length && text[end] == '-') end++;
            var dots = end;
            while (end < text.Length && text[end] == '.') end++;
            if (end == dots || end >= text.Length || text[end] != '-') return start;
            end++;
        } else {
            while (end < text.Length && text[end] == family) end++;
            if (end - body < 2) return start;
        }
        if (end < text.Length && (text[end] == '>' || text[end] == 'o' || text[end] == 'x')) return end + 1;
        return family == '.' || end - body >= 3 ? end : start;
    }

    /// <summary>Finds one inline caption and its matching suffix without interpreting caption punctuation as node syntax.</summary>
    public static bool TryReadInlineLabel(string text, int start, out int labelStart, out int labelEnd, out int edgeEnd) {
        labelStart = ReadLabelPrefixEnd(text, start);
        labelEnd = edgeEnd = start;
        if (labelStart == start) return false;
        var family = text[labelStart - 1];
        var firstText = labelStart;
        while (firstText < text.Length && char.IsWhiteSpace(text[firstText])) firstText++;
        char quote = '\0';
        for (var index = firstText; index < text.Length; index++) {
            if (MermaidFlowchartText.ReadQuotedCharacter(text, ref index, ref quote)) continue;
            var end = ReadLabelSuffixEnd(text, index, family);
            if (end == index) {
                // A run of dots without its terminating dash cannot contain a later
                // valid dotted suffix. Skip it once instead of rescanning its tail.
                if (family == '.' && text[index] == '.')
                    while (index + 1 < text.Length && text[index + 1] == '.') index++;
                continue;
            }
            if (index == firstText) continue;
            labelEnd = index;
            edgeEnd = end;
            return true;
        }
        return false;
    }

    public static VisualLinkDirection Direction(string edgeOperator) {
        var source = Marker(edgeOperator, true) != TopologyMarkerKind.None;
        var target = Marker(edgeOperator, false) != TopologyMarkerKind.None;
        return source && target ? VisualLinkDirection.Bidirectional : source ? VisualLinkDirection.Backward
            : target ? VisualLinkDirection.Forward : VisualLinkDirection.None;
    }

    /// <summary>Maps extra link strokes to native rank spacing, excluding inline caption punctuation.</summary>
    public static int MinimumRankSpan(string edgeOperator) {
        var token = edgeOperator.Trim();
        if (TryReadInlineLabel(token, 0, out _, out var labelEnd, out var edgeEnd) && edgeEnd == token.Length)
            token = token.Substring(labelEnd);
        else if (ReadEnd(token, 0) != token.Length) return 1;

        var dots = 0;
        foreach (var character in token) if (character == '.') dots++;
        if (dots > 0) return dots;
        var pairedMarkers = token.Length > 1 && ((token[0] == '<' && token[token.Length - 1] == '>')
            || ((token[0] == 'o' || token[0] == 'x') && token[0] == token[token.Length - 1]));
        return Math.Max(1, token.Length - 2 - (pairedMarkers ? 1 : 0));
    }

    public static TopologyMarkerKind Marker(string edgeOperator, bool source) {
        if (edgeOperator.Length == 0) return TopologyMarkerKind.None;
        var marker = edgeOperator[source ? 0 : edgeOperator.Length - 1];
        if (source && TryReadInlineLabel(edgeOperator, 0, out _, out var suffix, out _)
            && (edgeOperator[suffix] == '<' || edgeOperator[suffix] == 'o' || edgeOperator[suffix] == 'x'))
            marker = edgeOperator[suffix];
        if (source) {
            var target = edgeOperator[edgeOperator.Length - 1];
            // Circle/cross sources are meaningful only in matching double-ended links.
            if ((marker == 'o' || marker == 'x') && marker != target) return TopologyMarkerKind.None;
            if (marker == '<' && (target == 'o' || target == 'x')) return TopologyMarkerKind.None;
        }
        if (marker == (source ? '<' : '>')) return TopologyMarkerKind.Arrow;
        return marker == 'o' ? TopologyMarkerKind.Circle : marker == 'x' ? TopologyMarkerKind.Cross : TopologyMarkerKind.None;
    }
}
