using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;

namespace ChartForgeX.Composition;

internal sealed partial class PngVisualCanvasRenderer {
    /// <summary>Paints the canvas up to its last glass tile and returns each tile's blurred backdrop, keyed by layer index.</summary>
    internal static IReadOnlyDictionary<int, VisualCanvasGlassSurface> CaptureGlass(VisualCanvas canvas) {
        var theme = canvas.ResolveStyle();
        var last = -1;
        for (var index = 0; index < canvas.Layers.Count; index++) if (VisualCanvasEffects.UsesGlass(canvas.Layers[index], theme)) last = index;
        var surfaces = new Dictionary<int, VisualCanvasGlassSurface>();
        if (last < 0) return surfaces;
        // The backdrop is averaged into coarse cells before the blur, so finer sampling would not show.
        var drawable = RasterAllocationGuard.Fits(canvas.DesignWidth, canvas.DesignHeight);
        if (drawable) PaintCanvas(canvas, theme, 1, last, surfaces, supersampling: 1);
        for (var index = 0; index <= last; index++) {
            if (!VisualCanvasEffects.UsesGlass(canvas.Layers[index], theme)) continue;
            var metrics = VisualCanvasInfoTileTextLayout.CalculateLayout((VisualCanvasInfoTileLayer)canvas.Layers[index], theme).Metrics;
            var tile = new ChartRect(metrics.X, metrics.Y, metrics.Width, metrics.Height);
            if (!drawable || VisualCanvasEffects.HasUnreadableBackdrop(canvas, index, tile, theme.Effects.Glass!.Sigma))
                surfaces[index] = VisualCanvasEffects.SolidGlass(tile, theme);
        }
        return surfaces;
    }

    private static void DrawBackdropEffects(RgbaCanvas output, VisualCanvas canvas, ResolvedVisualCanvasStyle theme) {
        if (!VisualCanvasEffects.HasBackdrop(canvas)) return;
        var ramp = theme.Effects.Vignette is { } vignette ? VisualCanvasEffects.VignetteStops(vignette) : null;
        var tile = theme.Effects.Grain is { Opacity: > 0 } grain ? VisualCanvasEffects.Grain(grain) : (RgbaImage?)null;
        if (ramp != null || tile != null) output.OverlayBackdrop(ramp, tile);
    }

    private static void DrawElevation(RgbaCanvas canvas, ResolvedVisualCanvasStyle theme, ChartRect bounds, double radius) {
        foreach (var layer in VisualElevation.Build(theme.Effects.TileElevation, bounds, radius))
            canvas.FillRoundedRect(layer.Bounds.X, layer.Bounds.Y, layer.Bounds.Width, layer.Bounds.Height, layer.Radius, layer.Color);
    }

    private static void DrawGlass(RgbaCanvas canvas, VisualCanvasGlassSurface glass, ChartRect bounds, double radius) {
        var shape = VisualSceneGeometry.Flatten(new VisualScenePath(ChartPathBuilder.RoundedRectangle(bounds, radius), true, null, null, 0, null, null), canvas.PixelsPerUnit);
        if (glass.Image is { } image) canvas.FillContoursStretched(shape, image, glass.Bounds);
        canvas.FillRoundedRectVerticalGradient(bounds.X, bounds.Y, bounds.Width, bounds.Height, radius, glass.TintTop, glass.TintBottom);
    }

    private static void DrawStroke(RgbaCanvas canvas, VisualCanvasStrokeLayer stroke) {
        var stops = new List<RasterGradientStop> { new(0, stroke.StartColor) };
        if (stroke.MiddleColor is ChartColor middle) stops.Add(new RasterGradientStop(.5, middle));
        stops.Add(new RasterGradientStop(1, stroke.EndColor));
        // SVG paints a gradient without length in its last colour, so both formats do.
        if (stroke.IsClosed) stops = new List<RasterGradientStop> { new(0, stroke.EndColor), new(1, stroke.EndColor) };
        canvas.FillContoursLinearGradient(new[] { stroke.Outline() }, stroke.Start, stroke.End, stops, RasterGradientSpreadMethod.Pad, RasterFillRule.NonZero);
    }
}
