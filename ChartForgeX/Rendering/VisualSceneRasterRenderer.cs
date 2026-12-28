using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

/// <summary>Paints compiled scene decisions through the existing dependency-free raster engine.</summary>
internal static partial class VisualSceneRasterRenderer {
    internal static RgbaImage Render(VisualScene scene, int scale = 1, int supersampling = 2, long pixelBudget = 64000000, TextHinting? textHinting = null) {
        if (RenderIsolated(scene, scale, supersampling, pixelBudget, textHinting) is { } isolated) return isolated;
        var canvas = PaintScene(scene, scale, supersampling, textHinting);
        return new RgbaImage(canvas.OutputWidth, canvas.OutputHeight, canvas.DetachOutputPixels(poolOutput: false));
    }

    /// <summary>Encodes a scene whose pixels nobody keeps, so every buffer of the export is reused by the next one.</summary>
    internal static byte[] RenderPng(VisualScene scene, int scale, int supersampling, long pixelBudget, TextHinting? textHinting) {
        if (RenderIsolated(scene, scale, supersampling, pixelBudget, textHinting) is { } isolated) return PngWriter.WriteRgba(isolated);
        var canvas = PaintScene(scene, scale, supersampling, textHinting);
        var pixels = canvas.DetachOutputPixels(poolOutput: true);
        try { return PngWriter.WriteRgba(canvas.OutputWidth, canvas.OutputHeight, pixels); }
        finally { RasterBufferPool.Return(pixels); }
    }

    /// <summary>Validates the allocation, then draws a scene that needs isolated surfaces. Those own their buffers and are never pooled.</summary>
    private static RgbaImage? RenderIsolated(VisualScene scene, int scale, int supersampling, long pixelBudget, TextHinting? textHinting) {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        var allocation = CalculateAllocation(scene.Size, scale, supersampling, pixelBudget);
        var opacity = PrepareOpacity(scene, allocation, density: scale, coverage: supersampling, pixelBudget: pixelBudget, textHinting: textHinting);
        if (opacity == null) return null;
        return opacity.RootMask != null ? opacity.RootMask.Capture(System.Threading.CancellationToken.None)
            : RenderOpacity(scene, allocation, opacity, scale, supersampling, textHinting);
    }

    private static RgbaCanvas PaintScene(VisualScene scene, int scale, int supersampling, TextHinting? textHinting) {
        // Fonts are already retained by each text run. Do not resolve a canvas default font at export.
        var canvas = new RgbaCanvas(scene.Size.Width, scene.Size.Height, supersampling, null, scale, useDefaultOutlineFont: false, pooled: true);
        // An opaque background that covers the canvas clears it when it is painted.
        if (!(scene.Nodes.Count > 0 && scene.Nodes[0] is VisualSceneRectangle background && ReplacesCanvas(scene, canvas, background))) canvas.Clear(ChartColor.Transparent);
        var groups = new Stack<IDisposable?>();
        var transforms = new Stack<VisualSceneTransform>();
        var transform = VisualSceneTransform.Identity;
        try {
            for (var nodeIndex = 0; nodeIndex < scene.Nodes.Count; nodeIndex++) {
                var node = scene.Nodes[nodeIndex];
                if (node is VisualSceneGroup group) {
                    transforms.Push(transform);
                    if (group.Rotation.HasValue) transform = transform.Rotate(group.Rotation.Value);
                    if (group.Translation.HasValue) transform = transform.Translate(group.Translation.Value);
                    groups.Push(GroupClip(canvas, group, transform));
                }
                else if (node is VisualSceneEndGroup) { groups.Pop()?.Dispose(); transform = transforms.Pop(); }
                else PaintNativeNode(scene, canvas, node, nodeIndex, transform, textHinting);
            }
        } finally {
            while (groups.Count > 0) groups.Pop()?.Dispose();
        }
        return canvas;
    }

    /// <summary>Observes operation cancellation without retaining its token in the scene.</summary>
    internal static RgbaImage Render(VisualScene scene, int scale, int supersampling, long pixelBudget,
        TextHinting? textHinting, System.Threading.CancellationToken cancellation) {
        if (scene == null) throw new ArgumentNullException(nameof(scene));
        cancellation.ThrowIfCancellationRequested();
        var allocation = CalculateAllocation(scene.Size, scale, supersampling, pixelBudget);
        var opacity = PrepareOpacity(scene, allocation, density: scale, coverage: supersampling, pixelBudget: pixelBudget, textHinting: textHinting);
        var result = opacity?.RootMask != null ? opacity.RootMask.Capture(cancellation)
            : opacity == null ? Render(scene, scale, supersampling, pixelBudget, textHinting)
            : RenderOpacity(scene, allocation, opacity, scale, supersampling, textHinting, cancellation);
        cancellation.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>One native mark/text/image painter shared by ordinary and isolated group/element passes.</summary>
    private static void PaintNativeNode(VisualScene scene, RgbaCanvas canvas, VisualSceneNode node, int nodeIndex, VisualSceneTransform transform, TextHinting? textHinting) {
        if (node is VisualSceneMarkerRun markers) {
            foreach (var center in markers.Centers) for (var part = 0; part < markers.Template.Count; part++) {
                var mark = markers.Template[part];
                if (mark is VisualSceneEllipse circle && transform.IsIdentity) PaintEllipse(canvas, circle, center.X + circle.Cx, center.Y + circle.Cy);
                else PaintNativeNode(scene, canvas, VisualSceneMarkerRun.At(mark, center), nodeIndex, transform, textHinting);
            }
        }
        else if (node is VisualSceneImage image) PaintImage(canvas, image, transform);
        else if (node is VisualSceneGradient gradient) PaintGradient(canvas, gradient, transform);
        else if (!transform.IsIdentity && node is VisualSceneMark transformedMark) PaintContours(canvas, transform.Apply(Contours(transformedMark, canvas.PixelsPerUnit)), transformedMark);
        else if (node is VisualSceneRectangle partial && partial.HasPartialCorners) PaintContours(canvas, Contours(partial, canvas.PixelsPerUnit), partial);
        else if (node is VisualSceneRectangle rect) {
            var b = rect.Bounds;
            // Only an un-clipped first opaque viewport paint can replace contour blending.
            if (nodeIndex == 0 && ReplacesCanvas(scene, canvas, rect)) {
                canvas.Clear(rect.Fill!.Value);
                return;
            }
            if (rect.Fill.HasValue) canvas.FillRoundedRect(b.X, b.Y, b.Width, b.Height, rect.Radius, rect.Fill.Value);
            if (rect.Stroke.HasValue && rect.StrokeWidth > 0) canvas.StrokeRoundedRectCentered(b.X, b.Y, b.Width, b.Height, rect.Radius, rect.Stroke.Value, rect.StrokeWidth);
        } else if (node is VisualSceneEllipse ellipse) PaintEllipse(canvas, ellipse, ellipse.Cx, ellipse.Cy);
        else if (node is VisualSceneLine line) {
            if (line.StrokeWidth > 0) canvas.StrokePolylines(new IReadOnlyList<ChartPoint>[] { new[] { line.Start, line.End } },
                line.Stroke!.Value, line.StrokeWidth, RasterLineCap.Round, RasterLineJoin.Round, line.Dash, dashOffset: line.DashOffset);
        } else if (node is VisualScenePath path) PaintContours(canvas, VisualSceneGeometry.Flatten(path, canvas.PixelsPerUnit), path);
        else if (node is VisualSceneSlice slice) PaintContours(canvas, VisualSceneGeometry.Flatten(slice, canvas.PixelsPerUnit), slice);
        else if (node is VisualSceneText text) {
            if (transform.IsIdentity && (!text.Stroke.HasValue || text.StrokeWidth <= 0)) PaintText(canvas, text, textHinting);
            else PaintTransformedText(canvas, text, transform, textHinting);
        }
    }

    private static void PaintEllipse(RgbaCanvas canvas, VisualSceneEllipse ellipse, double cx, double cy) {
        if (ellipse.Fill.HasValue) canvas.FillEllipse(cx, cy, ellipse.Rx, ellipse.Ry, ellipse.Fill.Value);
        if (ellipse.Stroke.HasValue && ellipse.StrokeWidth > 0) canvas.StrokeEllipse(cx, cy, ellipse.Rx, ellipse.Ry, ellipse.Stroke.Value, ellipse.StrokeWidth);
    }

    private static bool ReplacesCanvas(VisualScene scene, RgbaCanvas canvas, VisualSceneRectangle rect) =>
        !rect.Stroke.HasValue && rect.Radius == 0 && !rect.HasPartialCorners && rect.Fill.HasValue && rect.Fill.Value.A == 255 && rect.Bounds.X == 0 && rect.Bounds.Y == 0
        && scene.Size.Width == canvas.Width && scene.Size.Height == canvas.Height && rect.Bounds.Width == canvas.Width && rect.Bounds.Height == canvas.Height;

    /// <summary>Plans the exact raster canvas before either static or animated frame allocation.</summary>
    internal static RasterAllocation CalculateAllocation(VisualSize size, int scale, int supersampling, long pixelBudget) {
        if (scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale));
        if (supersampling <= 0) throw new ArgumentOutOfRangeException(nameof(supersampling));
        if (pixelBudget <= 0) throw new ArgumentOutOfRangeException(nameof(pixelBudget));
        var width = Dimension(size.Width * scale); var height = Dimension(size.Height * scale);
        var allocation = RasterAllocationGuard.Calculate(width, height, supersampling, 1);
        if ((long)allocation.PixelWidth * allocation.PixelHeight > pixelBudget)
            throw new ArgumentOutOfRangeException(nameof(pixelBudget), "Prepared visual exceeds the configured raster pixel budget, including supersampling.");
        return allocation;
    }

    private static int Dimension(double value) {
        if (value <= 0 || double.IsNaN(value) || double.IsInfinity(value) || value > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "Raster dimensions must be finite positive integers after rounding.");
        return (int)Math.Ceiling(value);
    }

    private static void PaintContours(RgbaCanvas canvas, List<List<ChartPoint>> contours, VisualSceneMark mark) {
        if (mark.Fill.HasValue) canvas.FillContours(contours, mark.Fill.Value, RasterFillRule.EvenOdd);
        StrokeContours(canvas, contours, mark);
    }

    private static void StrokeContours(RgbaCanvas canvas, List<List<ChartPoint>> contours, VisualSceneMark mark) {
        if (mark.Stroke.HasValue && mark.StrokeWidth > 0) {
            var lines = new List<IReadOnlyList<ChartPoint>>(contours.Count);
            // SVG strokes no subpath that only moves; a zero-length line still paints its caps.
            foreach (var contour in contours) if (contour.Count > 1 || mark is VisualScenePath { Close: true }) lines.Add(contour);
            canvas.StrokePolylines(lines, mark.Stroke.Value, mark.StrokeWidth,
                mark is VisualScenePath path ? (RasterLineCap)path.Cap : RasterLineCap.Round,
                mark is VisualScenePath joined ? (RasterLineJoin)joined.Join : RasterLineJoin.Round,
                mark is VisualSceneLine line ? line.Dash : mark is VisualScenePath dashed ? dashed.Dash : null,
                dashOffset: mark is VisualSceneLine phasedLine ? phasedLine.DashOffset : mark is VisualScenePath phasedPath ? phasedPath.DashOffset : 0);
        }
    }

    private static void PaintText(RgbaCanvas canvas, VisualSceneText node, TextHinting? textHinting = null) {
        var prepared = node.Text;
        var oldHinting = canvas.TextHinting; canvas.TextHinting = textHinting ?? prepared.Style.Hinting;
        try {
            for (var i = 0; i < prepared.Lines.Count; i++) {
                var line = prepared.Lines[i];
                var y = node.Baseline + i * prepared.Metrics.LineHeight - prepared.Ascent;
                var boldOffset = prepared.Face.SynthesizeBold ? RgbaCanvas.EmphasisOffset(prepared.Size) : 0;
                if (prepared.Face.Font != null) prepared.Face.Font.DrawGlyphs(canvas, node.LineLeft(line), y, line.Glyphs,
                    node.Color, prepared.Size, prepared.Face.SynthesizeItalic, boldOffset);
                else if (prepared.NativeGlyphInk || prepared.Style.LetterSpacing != 0) {
                    var cursor = node.LineLeft(line);
                    var tracked = prepared.Style.LetterSpacing == 0 ? null : TinyFont.SpacedGlyphs(line.Text, prepared.Size, prepared.Style.LetterSpacing, cursor);
                    var characterIndex = 0;
                    foreach (var character in line.Text) {
                        if (tracked != null) cursor = tracked[characterIndex++].X;
                        var ink = TinyFont.Ink(character, prepared.Size, prepared.Face.SynthesizeItalic, boldOffset);
                        var translated = new List<List<ChartPoint>>(ink.Count);
                        foreach (var contour in ink) {
                            var points = new List<ChartPoint>(contour.Count);
                            foreach (var point in contour) points.Add(new ChartPoint(point.X + cursor, point.Y + y));
                            translated.Add(points);
                        }
                        canvas.FillCapturedTextStrokeContours(translated, node.Color);
                        cursor += TinyFont.AdvanceFor(character) * TinyFont.ScaleForFontSize(prepared.Size);
                    }
                }
                else canvas.DrawBitmapText(node.LineLeft(line), y, line.Text, node.Color,
                    prepared.Size, prepared.Face.SynthesizeItalic, boldOffset);
            }
        } finally { canvas.TextHinting = oldHinting; }
    }
}
