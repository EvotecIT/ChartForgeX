using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal sealed partial class VisualTopologyCompiler {
    private SvgPaint BackgroundPaint(ChartColor result, double opacity = 1) => SourcePaint(_svgTheme.Background, result, SvgColorRole.Surface, opacity, _colors.Background);
    private SvgPaint CardPaint(ChartColor result, double opacity = 1) => SourcePaint(_svgTheme.Card, result, SvgColorRole.Surface, opacity, _colors.Surface);
    private SvgPaint BorderPaint(ChartColor result, double opacity = 1, SvgColorRole role = SvgColorRole.Surface) => SourcePaint(_svgTheme.Border, result, role, opacity, _colors.Border);
    private SvgPaint ForegroundPaint(ChartColor result, double opacity = 1) => SourcePaint(_svgTheme.Foreground, result, SvgColorRole.Text, opacity, _colors.Foreground);
    private SvgPaint MutedPaint(ChartColor result, double opacity = 1) => SourcePaint(_svgTheme.MutedForeground, result, SvgColorRole.Text, opacity, _colors.MutedForeground);
    private SvgPaint StatusPaint(TopologyHealthStatus status, ChartColor result, double opacity = 1) => SourcePaint(_svgTheme.StatusColor(status), result, SvgColorRole.Status, opacity, Status(status));

    private VisualFramePaints FramePaints() => new VisualFramePaints {
        Background = BackgroundPaint(_colors.Background), Surface = CardPaint(_colors.Surface),
        ElevatedSurface = SourcePaint(_svgTheme.Surface, _colors.ElevatedSurface, SvgColorRole.Surface, fallback: _colors.ElevatedSurface),
        Border = BorderPaint(_colors.Border), Foreground = ForegroundPaint(_colors.Foreground), MutedForeground = MutedPaint(_colors.MutedForeground)
    };

    private static SvgColorRole AccentRole(ChartColor? authored) => authored == null ? SvgColorRole.Status : SvgColorRole.Any;
    private SvgPaint SourcePaint(ChartColor? source, ChartColor result, SvgColorRole role, double opacity = 1, ChartColor? fallback = null) =>
        SourcePaint(source.ToText(), result, role, opacity, fallback);
    private static SvgColorRole AccentRole(string? authored) => string.IsNullOrWhiteSpace(authored) ? SvgColorRole.Status : SvgColorRole.Any;

    private double HighlightFactor(bool active) => active || !_highlight.IsActive ? 1 : _highlight.DimmedOpacity;

    // An authored colour carries no theme role. It can equal a theme colour by chance, which must not make it follow the page.
    private SvgPaint SourcePaint(string? source, ChartColor result, SvgColorRole role, double opacity = 1, ChartColor? fallback = null) =>
        SvgPaint.TryCssVariable(source, fallback ?? result, out _, out var paint) ? (opacity == 1 ? paint : paint.WithOpacity(result, opacity))
            : ColorPaint(result, role);

    private SvgPaint ColorPaint(ChartColor color, SvgColorRole role) =>
        role == SvgColorRole.Any && _options.AuthoredColorsStayLiteral ? SvgPaint.Literal(color) : SvgPaint.Of(color, role);

    private SvgPaint NodeAccentPaint(TopologyNode node, ChartColor accent, bool active, double opacity = 1) {
        var authored = NodeAccentSource(node);
        return NodeUsesPalette(node) && string.IsNullOrWhiteSpace(authored)
            ? PalettePaint(node.PaletteIndex.GetValueOrDefault(), accent, HighlightFactor(active) * opacity)
            : SourcePaint(authored ?? _svgTheme.StatusColor(node.Status), accent, AccentRole(authored), HighlightFactor(active) * opacity, Status(node.Status));
    }

    private SvgPaint GroupAccentPaint(TopologyGroup group, ChartColor accent, bool active, double opacity = 1) =>
        SourcePaint((group.Color ?? ResolveGroupIcon(group, _options)?.Color).ToText() ?? _svgTheme.StatusColor(group.Status), accent, AccentRole(group.Color ?? ResolveGroupIcon(group, _options)?.Color), HighlightFactor(active) * opacity, Status(group.Status));

    private SvgPaint GroupFillPaint(TopologyGroup group, ChartColor fill, bool active, bool neutral) =>
        group.BackgroundColor != null
            ? SourcePaint(group.BackgroundColor, fill, SvgColorRole.Any, HighlightFactor(active), _colors.Surface)
            : neutral ? CardPaint(fill, HighlightFactor(active)) : GroupAccentPaint(group, fill, active, .06);

    private SvgPaint GroupBorderPaint(TopologyGroup group, ChartColor stroke, bool active, double defaultOpacity = .5) =>
        group.BorderColor != null
            ? SourcePaint(group.BorderColor, stroke, SvgColorRole.Any, HighlightFactor(active), _colors.Border)
            : GroupAccentPaint(group, stroke, active, defaultOpacity);

    private SvgPaint GroupLabelPaint(TopologyGroup group, ChartColor color, bool active, bool secondary = false) =>
        SourcePaint(group.LabelColor, color, SvgColorRole.Any, HighlightFactor(active), secondary ? _colors.MutedForeground : _colors.Foreground);

    private ChartColor NodeSubtitleColor(TopologyNode node, bool active, bool onBody = false) =>
        Highlight(node.SubtitleTextStyle?.Color ?? BodyInk(onBody ? node : null, node.LabelColor, _colors.MutedForeground), active);

    private SvgPaint NodeSubtitlePaint(TopologyNode node, bool active, bool onBody = false) =>
        node.SubtitleTextStyle?.Color is ChartColor color
            ? SourcePaint(color.ToHexRgba(), NodeSubtitleColor(node, active, onBody), SvgColorRole.Any, HighlightFactor(active), _colors.MutedForeground)
            : BodyInkPaint(onBody ? node : null, node.LabelColor, NodeSubtitleColor(node, active, onBody), active, secondary: true)
                ?? MutedPaint(NodeSubtitleColor(node, active, onBody), HighlightFactor(active));

    private SvgPaint EdgeLabelSurfacePaint(TopologyEdge edge, ChartColor color, double opacity, bool cardFallback) =>
        edge.LabelBackgroundColor != null
            ? SourcePaint(edge.LabelBackgroundColor, color, SvgColorRole.Any, opacity, _colors.Surface)
            : cardFallback ? CardPaint(color, opacity) : BackgroundPaint(color, opacity);

    private SvgPaint EdgeTextPaint(TopologyEdge edge, ChartColor color, bool secondary = false) =>
        edge.LabelColor != null
            ? SourcePaint(edge.LabelColor, color, SvgColorRole.Any, EdgeLabelOpacity(edge), secondary ? _colors.MutedForeground : _colors.Foreground)
            : secondary ? MutedPaint(color, EdgeLabelOpacity(edge)) : ForegroundPaint(color, EdgeLabelOpacity(edge));

    private SvgPaint NodeFillPaint(TopologyNode node, ChartColor fill, ChartColor accent, SvgColorRole role, bool active) {
        var result = Highlight(fill, active);
        if (node.BackgroundColor != null) return SourcePaint(node.BackgroundColor, result, SvgColorRole.Any, HighlightFactor(active), _colors.Surface);
        if (EffectiveNodeSurfaceStyle(_options) == TopologyNodeSurfaceStyle.Card) return CardPaint(result, HighlightFactor(active));
        var source = NodeAccentPaint(node, accent, true);
        var background = BackgroundPaint(_colors.Background);
        var tint = NodeUsesPalette(node) || source.HasCssVariable || background.HasCssVariable
            ? SvgPaint.Mix(fill, background, source, IsMonitoringDashboardStyle(_options) ? .065 : .10)
            : SvgPaint.Mix(fill, _colors.Background, SvgColorRole.Surface, accent, role, IsMonitoringDashboardStyle(_options) ? .065 : .10);
        return HighlightFactor(active) == 1 ? tint : tint.WithOpacity(result, HighlightFactor(active));
    }
}
