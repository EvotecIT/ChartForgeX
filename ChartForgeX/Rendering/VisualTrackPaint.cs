using System;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

/// <summary>
/// The paint of the unfilled range of a gauge, ring or progress bar: the theme's neutral, or a tint of the text colour when
/// that neutral cannot be told from what lies behind it, as in a theme whose borders match its cards.
/// </summary>
internal readonly struct VisualTrackPaint {
    private const double MinimumContrast = 1.15;
    private const double TintShare = .16, MinimumTintShare = .08;

    private VisualTrackPaint(ChartColor color, SvgPaint paint) { Color = color; Paint = paint; }
    internal ChartColor Color { get; }
    internal SvgPaint Paint { get; }

    internal static VisualTrackPaint Of(Chart chart, VisualRenderContext context, VisualThemeColors colors, ChartColor neutral, double opacity = 1) {
        var backdrop = ChartStateMark.PaintedBackdrop(chart.Options, colors, context.Frame);
        var color = opacity < 1 ? ChartColorMath.WithOpacity(neutral, opacity) : neutral;
        // A lighter track asks for less contrast in proportion; an opacity of zero hides the track on purpose.
        if (opacity <= 0 || ChartColorMath.ContrastRatio(ChartColorMath.CompositeOverOpaque(color, backdrop), backdrop) >= 1 + (MinimumContrast - 1) * opacity) {
            var paint = SvgPaint.Of(neutral, SvgColorRole.Surface);
            return new VisualTrackPaint(color, opacity < 1 ? paint.WithOpacity(color, opacity) : paint);
        }
        var share = Math.Max(MinimumTintShare, TintShare * opacity);
        var tint = ChartColorMath.Blend(backdrop, colors.Foreground, share);
        return new VisualTrackPaint(tint, SvgPaint.Mix(tint, backdrop, SvgColorRole.Surface, colors.Foreground, SvgColorRole.Text, share));
    }
}
