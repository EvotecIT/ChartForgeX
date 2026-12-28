using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidArchitectureParser {
    private static readonly string[] EdgeOperators = { "<-->", "-->", "<--", "--" };
    private static readonly Regex EdgeLabel = new("-\\[(?<label>\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^'\\\\]|\\\\.)*'|[^\\[\\]]+)\\]-", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static void ParseStatements(MermaidArchitectureDocument document, string[] lines, int startLine, MermaidParseResult<MermaidDocument> result) {
        var groups = new Dictionary<string, MermaidArchitectureGroup>(StringComparer.Ordinal);
        var services = new Dictionary<string, MermaidArchitectureService>(StringComparer.Ordinal);
        var junctions = new Dictionary<string, MermaidArchitectureJunction>(StringComparer.Ordinal);
        for (var line = Math.Max(1, startLine); line <= lines.Length; line++) {
            MermaidResourceGuard.Checkpoint();
            var raw = lines[line - 1];
            var trimmed = MermaidParserUtilities.StripInlineComment(raw.Trim());
            if (MermaidParserUtilities.IsSkippable(trimmed)) continue;
            var span = new MermaidSourceSpan(line, MermaidParserUtilities.LeadingWhitespace(raw) + 1, trimmed.Length);
            document.Statements.Add(new MermaidRawStatement(trimmed, span));

            if (StartsWithKeyword(trimmed, "group")) {
                ParseGroup(document, groups, services, junctions, trimmed, span, result);
                continue;
            }

            if (StartsWithKeyword(trimmed, "service")) {
                ParseService(document, services, junctions, groups, trimmed, span, result);
                continue;
            }

            if (StartsWithKeyword(trimmed, "junction")) {
                ParseJunction(document, services, junctions, groups, trimmed, span, result);
                continue;
            }

            if (StartsWithKeyword(trimmed, "align")) {
                ParseAlignment(document, trimmed, span, result);
                continue;
            }

            if (TryParseEdge(trimmed, span, out var edge)) {
                ValidateEndpoint(edge.Left, services, junctions, span, result);
                ValidateEndpoint(edge.Right, services, junctions, span, result);
                ValidateBoundary(edge, services, junctions, span, result);
                document.Edges.Add(edge);
                continue;
            }

            if (trimmed.IndexOf("-[", StringComparison.Ordinal) > 0) {
                MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture edge captions use the form 'a:R -[caption]- L:b'.", MermaidDiagnosticCodes.InvalidStatement);
                continue;
            }

            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Warning, "Unrecognized architecture diagram statement was retained but not rendered exactly: " + trimmed);
        }

        ValidateAlignments(document, services, junctions, result);
        if (document.Services.Count == 0 && document.Groups.Count == 0 && document.Junctions.Count == 0) MermaidParserUtilities.Add(result, document.HeaderSpan, MermaidDiagnosticSeverity.Error, "Mermaid architecture diagrams require at least one group, service, or junction.");
    }

    private static void ParseGroup(MermaidArchitectureDocument document, Dictionary<string, MermaidArchitectureGroup> groups, Dictionary<string, MermaidArchitectureService> services, Dictionary<string, MermaidArchitectureJunction> junctions, string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (!TryParseComponent(text.Substring(5).Trim(), out var id, out var icon, out var title, out var parentId)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture groups must use 'group id' with an optional '(icon)', optional '[Title]' and optional 'in parent'.");
            return;
        }

        var group = new MermaidArchitectureGroup(id, title, span) { Icon = icon, ParentId = parentId };
        if (groups.ContainsKey(id) || services.ContainsKey(id) || junctions.ContainsKey(id)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture group id '" + id + "' is already defined.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(parentId) && !groups.ContainsKey(parentId!)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture group parent '" + parentId + "' must be declared before the child group.");
        }

        groups.Add(id, group);
        document.Groups.Add(group);
        DiagnoseIcon(icon, span, result);
    }

    private static void ParseService(MermaidArchitectureDocument document, Dictionary<string, MermaidArchitectureService> services, Dictionary<string, MermaidArchitectureJunction> junctions, Dictionary<string, MermaidArchitectureGroup> groups, string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (!TryParseComponent(text.Substring(7).Trim(), out var id, out var icon, out var title, out var parentId)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture services must use 'service id' with an optional '(icon)', optional '[Title]' and optional 'in group'.");
            return;
        }

        var service = new MermaidArchitectureService(id, title, span) { Icon = icon, GroupId = parentId };
        if (services.ContainsKey(id) || junctions.ContainsKey(id) || groups.ContainsKey(id)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture service id '" + id + "' is already defined.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(parentId) && !groups.ContainsKey(parentId!)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture service group '" + parentId + "' must be declared before the service.");
        }

        services.Add(id, service);
        document.Services.Add(service);
        DiagnoseIcon(icon, span, result);
    }

    private static void ParseJunction(MermaidArchitectureDocument document, Dictionary<string, MermaidArchitectureService> services, Dictionary<string, MermaidArchitectureJunction> junctions, Dictionary<string, MermaidArchitectureGroup> groups, string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        var body = text.Substring(8).Trim();
        var parentId = ReadParent(ref body);
        var id = Clean(body);
        if (id.Length == 0) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture junctions require an id.");
            return;
        }

        if (junctions.ContainsKey(id) || services.ContainsKey(id) || groups.ContainsKey(id)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture junction id '" + id + "' is already defined.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(parentId) && !groups.ContainsKey(parentId!)) {
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture junction group '" + parentId + "' must be declared before the junction.");
        }

        var junction = new MermaidArchitectureJunction(id, span) { GroupId = parentId };
        junctions.Add(id, junction);
        document.Junctions.Add(junction);
    }

    private static bool TryParseComponent(string body, out string id, out string? icon, out string title, out string? parentId) {
        icon = null; title = string.Empty; parentId = null;
        var index = 0;
        while (index < body.Length && !char.IsWhiteSpace(body[index]) && body[index] != '(' && body[index] != '[') index++;
        id = Clean(body.Substring(0, index));
        if (id.Length == 0) return false;
        SkipSpace();
        if (index < body.Length && body[index] == '(') {
            var end = body.IndexOf(')', index + 1);
            if (end < 0) return false;
            // Parenthesized names are distinct from the separate, still unsupported quoted icon-text form.
            icon = body.Substring(index + 1, end - index - 1).Trim();
            if (icon.Length == 0 || icon.IndexOf('"') >= 0 || icon.IndexOf('\'') >= 0) return false;
            index = end + 1; SkipSpace();
        }
        if (index < body.Length && body[index] == '[') {
            var end = CaptionEnd(body, index + 1);
            if (end <= index + 1) return false;
            title = Caption(body.Substring(index + 1, end - index - 1));
            index = end + 1; SkipSpace();
        }
        if (index < body.Length) {
            if (!body.Substring(index).StartsWith("in ", StringComparison.OrdinalIgnoreCase)) return false;
            parentId = Clean(body.Substring(index + 3));
            if (string.IsNullOrWhiteSpace(parentId) || parentId!.IndexOfAny(new[] { ' ', '\t', '[', ']', '(', ')' }) >= 0) return false;
        }
        return true;

        void SkipSpace() { while (index < body.Length && char.IsWhiteSpace(body[index])) index++; }
    }

    private static int CaptionEnd(string text, int start) {
        while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
        if (start == text.Length) return -1;
        var quote = text[start];
        if (quote != '"' && quote != '\'' && quote != '`') return text.IndexOf(']', start);
        for (var index = start + 1; index < text.Length; index++) {
            if (text[index] == '\\') { index++; continue; }
            if (text[index] != quote) continue;
            index++;
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
            return index < text.Length && text[index] == ']' ? index : -1;
        }
        return -1;
    }

    private static string Caption(string value) {
        value = value.Trim();
        if (value.Length >= 2 && ((value[0] == '"' && value[value.Length - 1] == '"') || (value[0] == '\'' && value[value.Length - 1] == '\'')))
            return value.Substring(1, value.Length - 2).Replace("\\\"", "\"").Replace("\\'", "'").Trim();
        return MermaidParserUtilities.Unquote(value);
    }

    private static string? ReadParent(ref string body) {
        var marker = " in ";
        var index = body.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return null;
        var parent = Clean(body.Substring(index + marker.Length));
        body = body.Substring(0, index).Trim();
        return parent.Length == 0 ? null : parent;
    }

    private static bool TryParseEdge(string text, MermaidSourceSpan span, out MermaidArchitectureEdge edge) {
        edge = null!; string? label = null;
        if (EdgeLabel.Match(text) is { Success: true } caption) {
            label = caption.Groups["label"].Value.Trim();
            label = label.Length > 1 && label[0] == '\'' && label[label.Length - 1] == '\'' ? label.Substring(1, label.Length - 2) : Clean(label);
            text = text.Substring(0, caption.Index) + "--" + text.Substring(caption.Index + caption.Length);
        }
        foreach (var op in EdgeOperators) {
            var index = text.IndexOf(op, StringComparison.Ordinal);
            if (index <= 0) continue;
            var leftText = text.Substring(0, index).Trim();
            var rightText = text.Substring(index + op.Length).Trim();
            if (!TryParseEndpoint(leftText, rightSide: false, out var left) || !TryParseEndpoint(rightText, rightSide: true, out var right)) return false;
            edge = new MermaidArchitectureEdge(left, right, op, span) { Label = string.IsNullOrWhiteSpace(label) ? null : label };
            return true;
        }

        return false;
    }

    private static bool TryParseEndpoint(string text, bool rightSide, out MermaidArchitectureEndpoint endpoint) {
        endpoint = null!;
        var side = default(string);
        var body = text.Trim();
        if (rightSide) {
            var colon = body.IndexOf(':');
            if (colon > 0) {
                side = Clean(body.Substring(0, colon));
                body = body.Substring(colon + 1).Trim();
            }
        } else {
            var colon = body.LastIndexOf(':');
            if (colon > 0) {
                side = Clean(body.Substring(colon + 1));
                body = body.Substring(0, colon).Trim();
            }
        }

        var groupBoundary = body.EndsWith("{group}", StringComparison.OrdinalIgnoreCase);
        if (groupBoundary) body = body.Substring(0, body.Length - 7).Trim();
        var id = Clean(body);
        if (id.Length == 0) return false;
        endpoint = new MermaidArchitectureEndpoint(id) { Side = side, GroupBoundary = groupBoundary };
        return true;
    }

    private static void ValidateEndpoint(MermaidArchitectureEndpoint endpoint, Dictionary<string, MermaidArchitectureService> services, Dictionary<string, MermaidArchitectureJunction> junctions, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (endpoint.Side != "L" && endpoint.Side != "R" && endpoint.Side != "T" && endpoint.Side != "B")
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture edge endpoints need a side: L, R, T or B, as in 'a:R -- L:b'.");
        if (services.ContainsKey(endpoint.Id) || junctions.ContainsKey(endpoint.Id)) return;
        MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture edge endpoint '" + endpoint.Id + "' must refer to a previously declared service or junction.");
    }

    private static void ValidateBoundary(MermaidArchitectureEdge edge, Dictionary<string, MermaidArchitectureService> services,
        Dictionary<string, MermaidArchitectureJunction> junctions, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (!edge.Left.GroupBoundary && !edge.Right.GroupBoundary) return;
        var left = GroupId(edge.Left.Id); var right = GroupId(edge.Right.Id);
        if (left != null && right != null && left == right)
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error, "Architecture group-boundary edge must leave its containing group.");

        string? GroupId(string id) => services.TryGetValue(id, out var service) ? service.GroupId
            : junctions.TryGetValue(id, out var junction) ? junction.GroupId : null;
    }

    private static void DiagnoseIcon(string? icon, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (icon != null && MermaidArchitectureIcons.NativeId(icon) == null)
            MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Warning,
                "Architecture icon is retained without native artwork: " + icon, MermaidDiagnosticCodes.UnsupportedStatement);
    }

    private static bool StartsWithKeyword(string text, string keyword) {
        if (!text.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)) return false;
        return text.Length == keyword.Length || char.IsWhiteSpace(text[keyword.Length]);
    }

    private static string Clean(string value) => MermaidParserUtilities.Unquote(value.Trim());
}
