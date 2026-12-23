using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Topology;

internal sealed partial class VisualTopologyCompiler {
    // The frame's background is the standalone fallback for transparent output. An opaque
    // authored ancestor completely removes dependence on that fallback beneath descendants.
    private GroupCaptionSurface GroupCaptionBaseSurface() {
        var surface = new GroupCaptionSurface(_colors.Background, new[] { BackgroundPaint(_colors.Background) }, false);
        if (_context.Frame.ShowCard) surface = surface.Over(_colors.ElevatedSurface,
            SourcePaint(_svgTheme.Surface, _colors.ElevatedSurface, SvgColorRole.Surface, fallback: _colors.ElevatedSurface), false);
        if (_options.CanvasSurfaceStyle != TopologyCanvasSurfaceStyle.Plain)
            surface = surface.Over(_colors.Surface, CardPaint(_colors.Surface), false);
        return surface;
    }

    private static ChartColor GroupCaptionInk(GroupCaptionSurface surface, ChartColor preferred) =>
        !surface.Authored || ChartColorMath.ContrastRatio(preferred, surface.Color) >= 4.5
            ? preferred : ChartColorMath.AccessibleTextOnBackground(surface.Color);

    private SvgPaint? GroupCaptionPaint(GroupCaptionSurface surface, ChartColor ink, bool active, bool secondary) {
        if (!surface.Authored) return secondary ? MutedPaint(ink, HighlightFactor(active)) : (SvgPaint?)null;
        var preferred = secondary ? MutedPaint(Highlight(_colors.MutedForeground, active), HighlightFactor(active))
            : ForegroundPaint(Highlight(_colors.Foreground, active), HighlightFactor(active));
        return SvgPaint.ContrastOver(ink, preferred, surface.Paints);
    }

    private readonly Dictionary<string, GroupCaptionSurface> _groupSurfaces = new(StringComparer.Ordinal);

    // A derived paint holds a bounded amount of another one; a longer expression keeps its exact native colour.
    private static SvgPaint Nestable(SvgPaint paint, ChartColor color) => paint.Value?.Length > 768 ? SvgPaint.Literal(color) : paint;

    private sealed class GroupCaptionSurface {
        internal GroupCaptionSurface(ChartColor color, IReadOnlyList<SvgPaint> paints, bool authored, SvgPaint? flat = null) {
            Color = ChartColorMath.CompositeOverOpaque(color, ChartColor.FromRgb(255, 255, 255));
            Paints = paints; Authored = authored; Flat = flat ?? paints[paints.Count - 1];
        }
        internal ChartColor Color { get; }
        internal IReadOnlyList<SvgPaint> Paints { get; }
        internal bool Authored { get; }
        /// <summary>Gets one opaque paint of everything the surface shows, for a plate that hides a line crossing it.</summary>
        internal SvgPaint Flat { get; }
        internal GroupCaptionSurface Over(ChartColor color, SvgPaint paint, bool authored, SvgPaint? solid = null, string? variable = null, double opacity = 1) {
            // Keep ancestors even under an opaque fallback: a bound variable may change alpha.
            // A sentinel overflow count makes the shared paint owner use its exact literal fallback.
            var paints = new List<SvgPaint>(Paints);
            if (paints.Count <= 32) paints.Add(paint);
            var shown = ChartColorMath.CompositeOverOpaque(color, Color);
            var flat = color.A == 255 ? paint
                : color.A == 0 ? OverSeeThrough(variable, opacity)
                : SvgPaint.Mix(shown, Nestable(Flat, Color), Nestable(solid ?? SvgPaint.Literal(color.WithAlpha(255)), color.WithAlpha(255)), color.A / 255d);
            return new GroupCaptionSurface(shown, paints, Authored || authored, flat);
        }

        // A see-through fill shows the parent, unless it is the fallback of a variable the host fills in.
        private SvgPaint OverSeeThrough(string? variable, double opacity) =>
            variable == null || !SvgPaint.TryCssVariable("var(" + variable + ", " + Color.ToHex() + ")", Color, out _, out var plate) ? Flat
                : opacity >= 1 ? plate : SvgPaint.Mix(Color, Nestable(Flat, Color), plate, opacity);
    }
}
