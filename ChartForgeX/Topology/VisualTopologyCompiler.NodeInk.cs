using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Topology;

internal sealed partial class VisualTopologyCompiler {
    /// <summary>Gets the surface under the text inside a node whose fill the source chose, or null when the theme owns the fill.</summary>
    private GroupCaptionSurface? AuthoredBody(TopologyNode? node) {
        if (node?.BackgroundColor == null) return null;
        var fill = Color(node.BackgroundColor, _colors.Surface).WithOpacity(Color(node.BackgroundColor, _colors.Surface).A / 255d * (node.SurfaceOpacity ?? 1));
        return GroupCaptionBaseSurface().Over(fill, SourcePaint(node.BackgroundColor, fill, SvgColorRole.Any, node.SurfaceOpacity ?? 1, _colors.Surface), true);
    }

    /// <summary>Resolves the ink of text inside a node: the colour stated for it, or else the theme's where it reads on the node's fill.</summary>
    private ChartColor BodyInk(TopologyNode? node, ChartColor? stated, ChartColor theme) =>
        stated is { } color ? Color(color, theme) : AuthoredBody(node) is { } body ? GroupCaptionInk(body, theme) : theme;

    private SvgPaint? BodyInkPaint(TopologyNode? node, ChartColor? stated, ChartColor ink, bool active, bool secondary = false) {
        if (stated != null) return SourcePaint(stated, ink, SvgColorRole.Any, HighlightFactor(active), secondary ? _colors.MutedForeground : _colors.Foreground);
        return AuthoredBody(node) is { } body ? GroupCaptionPaint(body, ink, active, secondary) : null;
    }
}
