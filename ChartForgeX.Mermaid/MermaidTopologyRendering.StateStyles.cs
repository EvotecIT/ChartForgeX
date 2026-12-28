using ChartForgeX.Topology;

namespace ChartForgeX.Mermaid;

public static partial class MermaidTopologyRendering {
    /// <summary>Uses the shared safe paint cascade without styling synthetic regions or attached-note surfaces.</summary>
    private static void ApplyStateStyles(TopologyChart chart, MermaidStateDocument document) {
        var definitions = MermaidStyleParser.Definitions(document.ClassDefinitions);
        foreach (var state in document.States) {
            var group = chart.Groups.Find(candidate => candidate.Id == state.Id);
            if (group != null) {
                var styles = MermaidStyleParser.Resolve(definitions, state.Classes, state.Styles, state.Span, includeDefault: false);
                MermaidNativeStyles.Group(group, state.Classes, styles);
            } else {
                var node = chart.Nodes.Find(candidate => candidate.Id == state.Id);
                if (node != null) ApplyNodeStyle(node, state.Classes,
                    MermaidStyleParser.Resolve(definitions, state.Classes, state.Styles, state.Span, includeDefault: !IsPseudoState(state)));
            }
        }
    }
}
