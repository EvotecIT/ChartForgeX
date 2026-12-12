using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChartForgeX.Mermaid;

internal static partial class MermaidFlowchartParser {
    private static void ParseClassSuffix(string text, ref int position, List<string> classes, MermaidSourceSpan span,
        MermaidParseResult<MermaidDocument> result) {
        if (MermaidStyleParser.InlineClass(text,ref position,out var name,out var start)) {
            // Unlike a class statement's comma-separated list, an inline suffix is one class name.
            if (name.Length>0) classes.Add(name);
            else MermaidParserUtilities.Add(result, MermaidFlowchartText.AtOffset(text, span, start - 3, 3),
                MermaidDiagnosticSeverity.Error, "Flowchart inline classes require a class name after ':::'.", MermaidDiagnosticCodes.InvalidStatement);
        }
    }

    private static bool TryParseClassDefinition(MermaidFlowchartDocument document, string text, MermaidSourceSpan span,
        MermaidParseResult<MermaidDocument> result) {
        if (!text.StartsWith("classDef ", StringComparison.Ordinal)) return false;
        var body = text.Substring("classDef ".Length).Trim();
        var split = body.IndexOfAny(new[] { ' ', '\t' });
        if (split <= 0) return false;
        var styles = new Dictionary<string, string>();
        ReadStyles(styles, body.Substring(split + 1), span, result, edge: false,declaration:true);
        var names = SplitCsv(body.Substring(0, split));
        MermaidResourceGuard.ReserveElements(checked((long)names.Count * (1L + styles.Count)), span);
        foreach (var name in names) {
            MermaidResourceGuard.Checkpoint();
            var definition = new MermaidStyleDefinition(name, span);
            CopyStyles(definition.Styles, styles);
            document.ClassDefinitions.Add(definition);
        }
        return true;
    }

    private static bool TryParseStyleAssignment(MermaidFlowchartDocument document, Dictionary<string, MermaidFlowchartNode> nodes,
        string text, MermaidSourceSpan span, MermaidParseResult<MermaidDocument> result) {
        if (!text.StartsWith("style ", StringComparison.Ordinal)) return false;
        var body = text.Substring("style ".Length).Trim();
        var split = body.IndexOfAny(new[] { ' ', '\t' });
        if (split <= 0) return false;
        var nodeId = body.Substring(0, split);
        var edge = document.Edges.Find(candidate => candidate.Id == nodeId);
        if (edge != null) {
            CopyStyles(edge.Styles, MermaidStyleParser.ReadNamedEdge(body.Substring(split + 1), span, result, "Flowchart"), span);
            return true;
        }
        var styles = new Dictionary<string, string>();
        ReadStyles(styles, body.Substring(split + 1), span, result, edge: false);
        var target = GetOrAddNode(document, nodes, nodeId, span);
        CopyStyles(target.Styles, styles, span);
        if (styles.ContainsKey("text-align")) target.TextAlignmentSpan = span;
        if (styles.ContainsKey("opacity")) target.SurfaceOpacitySpan = span;
        return true;
    }

    private static bool TryParseLinkStyle(MermaidFlowchartDocument document, string text, MermaidSourceSpan span,
        MermaidParseResult<MermaidDocument> result) {
        if (!text.StartsWith("linkStyle ", StringComparison.Ordinal)) return false;
        var body = text.Substring("linkStyle ".Length).Trim();
        var split = body.IndexOfAny(new[] { ' ', '\t' });
        if (split <= 0) return false;
        var style = new MermaidFlowchartLinkStyle(body.Substring(0, split), span);
        if (style.Selector != "default") {
            foreach (var selector in style.Selector.Split(',')) {
                if (!int.TryParse(selector, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= document.Edges.Count) {
                    MermaidParserUtilities.Add(result, span, MermaidDiagnosticSeverity.Error,
                        "Flowchart linkStyle must select an existing zero-based edge index or 'default'.", MermaidDiagnosticCodes.InvalidStatement);
                    return true;
                }
            }
        }
        var declarations = body.Substring(split + 1);
        if (MermaidFlowchartCurves.Applies(document.Kind)) declarations = ReadLinkInterpolation(style, declarations, text, span, result);
        if (!string.IsNullOrWhiteSpace(declarations)) ReadStyles(style.Styles, declarations, span, result, edge: true);
        document.LinkStyles.Add(style);
        return true;
    }

    private static void ApplyClassDefinitions(MermaidFlowchartDocument document,MermaidParseResult<MermaidDocument> result) {
        var definitions = MermaidStyleParser.Definitions(document.ClassDefinitions);
        foreach (var node in document.Nodes) {
            var classes = new List<string>(node.Classes.Count + 1) { "node" };
            classes.AddRange(node.Classes);
            var resolved = MermaidStyleParser.Resolve(definitions, classes, node.Styles, node.Span);
            node.Styles.Clear();
            CopyStyles(node.Styles, resolved);
            DiagnoseAlignment(node, node.Styles, result);
            MermaidTopologySurfaceElements.Diagnose(node, node.Styles, MermaidTopologySurfaceElements.Supports(document, node), "Flowchart", result);
        }
        foreach(var group in document.Subgraphs) {
            var resolved=MermaidStyleParser.Resolve(definitions,group.Classes,group.Styles,group.Span,includeDefault:false);
            group.Styles.Clear();CopyStyles(group.Styles,resolved);
            DiagnoseAlignment(group, group.Styles, result);
            MermaidTopologySurfaceElements.Diagnose(group, group.Styles, MermaidTopologySurfaceElements.SupportsGroups(document), "Flowchart", result);
        }
        ApplyLinkStyles(document, definitions, result);
    }

    private static void ApplyLinkStyles(MermaidFlowchartDocument document, Dictionary<string, Dictionary<string, string>> definitions,
        MermaidParseResult<MermaidDocument> result) {
        MermaidFlowchartLinkStyle? defaults = null;
        var selected = new Dictionary<int, MermaidFlowchartLinkStyle>();
        foreach (var style in document.LinkStyles) {
            if (style.Selector == "default") { defaults = style; continue; }
            foreach (var selector in SplitCsv(style.Selector)) {
                // Numeric selectors are validated against the edges present at their declaration.
                var index = int.Parse(selector, NumberStyles.None, CultureInfo.InvariantCulture);
                selected[index] = style;
            }
        }
        for (var index = 0; index < document.Edges.Count; index++) {
            var edge = document.Edges[index];
            selected.TryGetValue(index, out var explicitStyle);
            MermaidStyleParser.ResolveEdge(definitions, edge.Classes, edge.Styles, edge.Span, defaults, explicitStyle);
            // linkStyle reports unsupported declarations at their source. Only
            // inherited class values still need a target-specific warning here.
            if (explicitStyle?.Styles.ContainsKey("text-align") != true && defaults?.Styles.ContainsKey("text-align") != true)
                DiagnoseAlignment(edge, edge.Styles, result);
        }
    }

    private static void ReadStyles(Dictionary<string, string> styles, string text, MermaidSourceSpan span,
        MermaidParseResult<MermaidDocument> result, bool edge,bool declaration=false) => MermaidStyleParser.Read(styles, text, span, result, "Flowchart", edge,
            nativeProperty: (property, value) => {
                if (property == "text-align") return !edge && value is ("left" or "center" or "right");
                return edge || declaration ? MermaidNativeStyles.SupportsEdge(property, value)
                    : MermaidTopologySurfaceElements.DeferredSurface(property, value);
            });

    internal static bool SupportsAlignment(MermaidFlowchartNode node) =>
        node.Shape is MermaidFlowchartNodeShape.Default or MermaidFlowchartNodeShape.Rectangle
            or MermaidFlowchartNodeShape.Rounded or MermaidFlowchartNodeShape.TextBlock
        && !node.Properties.ContainsKey("icon") && !node.Properties.ContainsKey("img");

    private static void DiagnoseAlignment(MermaidAstNode target, Dictionary<string, string> styles,
        MermaidParseResult<MermaidDocument> result) {
        if (!styles.TryGetValue("text-align", out var value) || value is not ("left" or "center" or "right")) return;
        if (target is MermaidFlowchartNode node && SupportsAlignment(node)) return;
        MermaidParserUtilities.Add(result, target.TextAlignmentSpan ?? target.Span, MermaidDiagnosticSeverity.Warning,
            "Flowchart text-align is supported on rectangular, rounded and text nodes.", MermaidDiagnosticCodes.UnsupportedStatement);
    }

    private static void CopyStyles(Dictionary<string, string> target, Dictionary<string, string> source, MermaidSourceSpan? span = null) => MermaidStyleParser.Copy(target, source, span);
}
