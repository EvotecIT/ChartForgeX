using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;

namespace ChartForgeX.Composition;

internal sealed partial class SvgVisualCanvasRenderer {
    // Readers who ask the system for forced colours or less transparency get a solid tile and a plain backdrop.
    private const string FallbackStyle = "@media (forced-colors:active),(prefers-reduced-transparency:reduce)"
        + "{[data-cfx-effect]{display:none}[data-cfx-role=\"effect-glass-tint\"]{fill-opacity:1}}";

    private static void WriteEffectDefinitions(SvgMarkupWriter writer, VisualCanvas canvas, string id, ResolvedVisualCanvasStyle theme,
        IReadOnlyDictionary<int, VisualCanvasGlassSurface> glass) {
        if (HasEffects(theme)) writer.StartElement("style").Raw(FallbackStyle).EndElement().Line();
        if (VisualCanvasEffects.HasBackdrop(canvas)) {
            if (theme.Effects.Vignette is { } vignette) {
                writer.StartElement("radialGradient").Attribute("id", id + "-vignette").Attribute("cx", .5).Attribute("cy", .5).Attribute("r", Math.Sqrt(.5)).EndStartElement();
                foreach (var stop in VisualCanvasEffects.VignetteStops(vignette)) WriteStop(writer, stop.Offset, stop.Color);
                writer.EndElement().Line();
            }
            if (theme.Effects.Grain is { Opacity: > 0 } grain) {
                writer.StartElement("pattern").Attribute("id", id + "-grain").Attribute("patternUnits", "userSpaceOnUse")
                    .Attribute("width", VisualCanvasEffects.GrainTile).Attribute("height", VisualCanvasEffects.GrainTile).EndStartElement();
                WriteImage(writer, VisualCanvasEffects.Grain(grain), new ChartRect(0, 0, VisualCanvasEffects.GrainTile, VisualCanvasEffects.GrainTile)).EndEmptyElement();
                writer.EndElement().Line();
            }
        }
        foreach (var layer in canvas.Layers) {
            if (layer is not VisualCanvasStrokeLayer) continue;
            // Strokes often start or end off the canvas, and an embedding page may let an SVG overflow its box.
            writer.StartElement("clipPath").Attribute("id", id + "-stroke-frame").EndStartElement().StartElement("rect")
                .Attribute("width", canvas.DesignWidth).Attribute("height", canvas.DesignHeight).EndEmptyElement().EndElement().Line();
            break;
        }
        foreach (var entry in glass) {
            var name = id + "-glass-" + F(entry.Key);
            writer.StartElement("linearGradient").Attribute("id", name + "-tint").Attribute("x1", 0).Attribute("y1", 0).Attribute("x2", 0).Attribute("y2", 1).EndStartElement();
            WriteStop(writer, 0, entry.Value.TintTop.WithAlpha(255)); WriteStop(writer, 1, entry.Value.TintBottom.WithAlpha(255));
            writer.EndElement().Line();
        }
    }

    private static bool HasEffects(ResolvedVisualCanvasStyle theme) =>
        theme.Effects.Glass != null || theme.Effects.Grain != null || theme.Effects.Vignette != null || theme.Effects.TileElevation != null;

    private static void WriteBackdropEffects(SvgMarkupWriter writer, VisualCanvas canvas, string id, ResolvedVisualCanvasStyle theme) {
        if (!VisualCanvasEffects.HasBackdrop(canvas)) return;
        if (theme.Effects.Vignette != null) Cover("vignette");
        if (theme.Effects.Grain is { Opacity: > 0 }) Cover("grain");

        void Cover(string effect) => writer.StartElement("rect").Attribute("data-cfx-effect", effect).Attribute("width", canvas.DesignWidth)
            .Attribute("height", canvas.DesignHeight).Attribute("fill", "url(#" + id + "-" + effect + ")").EndEmptyElement().Line();
    }

    private static void WriteElevation(SvgMarkupWriter writer, ResolvedVisualCanvasStyle theme, ChartRect bounds, double radius) {
        var layers = VisualElevation.Build(theme.Effects.TileElevation, bounds, radius);
        if (layers.Count == 0) return;
        writer.StartElement("g").Attribute("data-cfx-effect", "elevation").Attribute("fill", layers[0].Color.ToCss()).EndStartElement();
        foreach (var layer in layers) writer.StartElement("rect").Attribute("x", layer.Bounds.X).Attribute("y", layer.Bounds.Y)
            .Attribute("width", layer.Bounds.Width).Attribute("height", layer.Bounds.Height).Attribute("rx", layer.Radius).EndEmptyElement();
        writer.EndElement().Line();
    }

    private static void WriteGlass(SvgMarkupWriter writer, VisualCanvasGlassSurface glass, string name, ChartRect bounds, double radius) {
        if (glass.Image is { } image) {
            writer.StartElement("clipPath").Attribute("id", name + "-clip").EndStartElement();
            Shape().EndEmptyElement(); writer.EndElement();
            WriteImage(writer, image, glass.Bounds).Attribute("data-cfx-effect", "glass").Attribute("clip-path", "url(#" + name + "-clip)").EndEmptyElement().Line();
        }
        Shape().Attribute("data-cfx-role", "effect-glass-tint").Attribute("fill", "url(#" + name + "-tint)")
            .Attribute("fill-opacity", glass.TintTop.A / 255d).EndEmptyElement().Line();

        SvgMarkupWriter Shape() => writer.StartElement("rect").Attribute("x", bounds.X).Attribute("y", bounds.Y)
            .Attribute("width", bounds.Width).Attribute("height", bounds.Height).Attribute("rx", radius);
    }

    private static void RenderStroke(SvgMarkupWriter writer, VisualCanvasStrokeLayer stroke, string id, int layerIndex) {
        var name = id + "-stroke-" + F(layerIndex);
        writer.StartElement("linearGradient").Attribute("id", name).Attribute("gradientUnits", "userSpaceOnUse")
            .Attribute("x1", stroke.Start.X).Attribute("y1", stroke.Start.Y).Attribute("x2", stroke.End.X).Attribute("y2", stroke.End.Y).EndStartElement();
        if (!stroke.IsClosed) WriteStop(writer, 0, stroke.StartColor);
        if (!stroke.IsClosed && stroke.MiddleColor is ChartColor middle) WriteStop(writer, .5, middle);
        WriteStop(writer, 1, stroke.EndColor);
        writer.EndElement();
        var data = new SvgPathDataBuilder(); var first = true;
        foreach (var point in stroke.Outline()) {
            if (first) data.MoveTo(point.X, point.Y); else data.LineTo(point.X, point.Y);
            first = false;
        }
        writer.StartElement("path").Attribute("data-cfx-role", "visual-canvas-stroke").Attribute("d", data.Close().Build())
            .Attribute("fill", "url(#" + name + ")").Attribute("clip-path", "url(#" + id + "-stroke-frame)").EndEmptyElement().Line();
    }

    private static void WriteStop(SvgMarkupWriter writer, double offset, ChartColor color) => writer.StartElement("stop").Attribute("offset", offset)
        .Attribute("stop-color", color.WithAlpha(255).ToCss()).Attribute("stop-opacity", color.A == 255 ? null : F(color.A / 255d)).EndEmptyElement();

    private static SvgMarkupWriter WriteImage(SvgMarkupWriter writer, RgbaImage image, ChartRect bounds) => writer.StartElement("image")
        .Attribute("x", bounds.X).Attribute("y", bounds.Y).Attribute("width", bounds.Width).Attribute("height", bounds.Height)
        .Attribute("preserveAspectRatio", "none").Attribute("href", "data:image/png;base64," + Convert.ToBase64String(PngWriter.WriteRgba(image)));
}

internal static class VisualCanvasHaloMarkup {
    /// <summary>Adds the theme text halo as an outline painted under the glyphs; writes nothing when the theme has none.</summary>
    internal static SvgMarkupWriter TextHalo(this SvgMarkupWriter writer, ResolvedVisualCanvasStyle theme) => theme.TextHaloColor is ChartColor color
        ? writer.Attribute("stroke", color.ToCss()).Attribute("stroke-width", VisualCanvasStyledText.HaloWidth(theme)).Attribute("stroke-linejoin", "round").Attribute("paint-order", "stroke")
        : writer;
}
