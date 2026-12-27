using System;
using System.Collections.Generic;
using System.Threading;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;

namespace ChartForgeX.Composition;

/// <summary>A tile's blurred backdrop on a coarse grid, plus the tint that keeps its text readable.</summary>
internal sealed class VisualCanvasGlassSurface {
    internal VisualCanvasGlassSurface(RgbaImage? image, ChartRect bounds, ChartColor top, ChartColor bottom) {
        Image = image; Bounds = bounds; TintTop = top; TintBottom = bottom;
    }
    /// <summary>The blurred backdrop, or null when the tile is solid.</summary>
    internal RgbaImage? Image { get; }
    /// <summary>Where the image is drawn, in canvas units. It covers the tile and is clipped to it.</summary>
    internal ChartRect Bounds { get; }
    internal ChartColor TintTop { get; }
    internal ChartColor TintBottom { get; }
}

/// <summary>Effect geometry and pixels shared by the SVG and PNG canvas renderers, so both draw the same thing.</summary>
internal static class VisualCanvasEffects {
    internal const int GrainTile = 128;
    private const double MinimumTextContrast = 4.5;

    /// <summary>How many bottom layers belong to the backdrop: images that cover the whole canvas.</summary>
    internal static int BackdropLayers(VisualCanvas canvas) {
        var count = 0;
        while (count < canvas.Layers.Count && canvas.Layers[count] is VisualCanvasImageLayer image && image.X <= 0 && image.Y <= 0
            && image.X + image.Width >= canvas.DesignWidth && image.Y + image.Height >= canvas.DesignHeight) count++;
        return count;
    }

    /// <summary>Whether there is a backdrop to put grain or a vignette on; a transparent canvas floats over a foreign image.</summary>
    internal static bool HasBackdrop(VisualCanvas canvas) =>
        canvas.BackdropStyle != VisualCanvasBackdropStyle.Transparent || BackdropLayers(canvas) > 0;

    internal static bool UsesGlass(VisualCanvasLayer layer, ResolvedVisualCanvasStyle theme) =>
        theme.Effects.Glass != null && layer is VisualCanvasInfoTileLayer { SurfaceStyle: VisualCanvasInfoTileSurfaceStyle.Glass };

    /// <summary>Opacity stops of the vignette from the centre (0) to the corners (1), on a smooth ramp.</summary>
    internal static IReadOnlyList<RasterGradientStop> VignetteStops(VisualVignette vignette) {
        const int steps = 6;
        var stops = new List<RasterGradientStop>(steps + 1);
        for (var index = 0; index <= steps; index++) {
            var amount = index / (double)steps;
            stops.Add(new RasterGradientStop(vignette.Start + (1 - vignette.Start) * amount,
                vignette.Color.WithOpacity(vignette.Opacity * vignette.Color.A / 255d * amount * amount * (3 - 2 * amount))));
        }
        return stops;
    }

    /// <summary>One repeating tile of seeded black and white specks in eight opacity levels, which keeps the PNG small.</summary>
    internal static RgbaImage Grain(VisualGrain grain) {
        var pixels = new byte[GrainTile * GrainTile * 4];
        var state = unchecked((uint)grain.Seed * 2654435761u) ^ 0x9E3779B9u;
        if (state == 0) state = 1;
        for (var at = 0; at < pixels.Length; at += 4) {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            var alpha = (byte)Math.Round(255 * grain.Opacity * ((state >> 8) & 7) / 7d);
            if (alpha == 0) continue;
            pixels[at] = pixels[at + 1] = pixels[at + 2] = (state >> 16 & 1) == 0 ? (byte)0 : (byte)255;
            pixels[at + 3] = alpha;
        }
        return new RgbaImage(GrainTile, GrainTile, pixels);
    }

    /// <summary>Blurs what the canvas shows behind a tile and picks the lightest tint that keeps the tile text at 4.5:1.</summary>
    /// <remarks>A blur of sigma s holds no detail finer than about s, so the region is averaged down to cells of s / 3
    /// first. That makes even a full-canvas glass cheap, and its embedded PNG a few kilobytes. A fine blur over a very large
    /// tile can still pass the raster limits; that tile is solid. All tiles of a canvas share <paramref name="work"/>, which bounds their time and
    /// the pixels an SVG holds on to; tiles past it are solid as well.</remarks>
    internal static VisualCanvasGlassSurface CaptureGlass(RgbaCanvas canvas, double canvasWidth, double canvasHeight, ChartRect tile,
        ResolvedVisualCanvasStyle theme, ref long work) {
        var glass = theme.Effects.Glass!;
        var cell = Math.Max(1, Math.Min(8, Math.Floor(glass.Sigma / 3)));
        var margin = (int)Math.Ceiling(glass.Sigma * 3 / cell);
        var sigma = RasterEffectPlan.SigmaQ8(glass.Sigma / cell, nameof(glass));
        var plan = RasterEffectPlan.BlurWithinLimits(Math.Ceiling(tile.Right / cell) - Math.Floor(tile.X / cell) + 2 + margin * 2,
            Math.Ceiling(tile.Bottom / cell) - Math.Floor(tile.Y / cell) + 2 + margin * 2, sigma);
        if (plan == null || plan.WorkSamples > work) return SolidGlass(tile, theme);
        work -= plan.WorkSamples;
        int left = (int)Math.Floor(tile.X / cell) - 1, top = (int)Math.Floor(tile.Y / cell) - 1;
        int columns = (int)Math.Ceiling(tile.Right / cell) + 1 - left, rows = (int)Math.Ceiling(tile.Bottom / cell) + 1 - top;
        var source = canvas.BorrowDeviceSurfaceForEffects();
        var density = canvas.PixelsPerUnit;
        int wide = columns + margin * 2, high = rows + margin * 2;
        var cells = new byte[checked(wide * high * 4)];
        for (var row = 0; row < high; row++) {
            Span(top - margin + row, cell, canvasHeight, density, source.Height, out var y0, out var y1);
            for (var column = 0; column < wide; column++) {
                Span(left - margin + column, cell, canvasWidth, density, source.Width, out var x0, out var x1);
                Average(source, x0, y0, x1, y1, cells, (row * wide + column) * 4);
            }
        }
        var blurred = RasterEffects.Execute(RasterEffectPreflight.Prepare(new[] { plan }, new[] { new RgbaImage(wide, high, cells) }), 0, false, CancellationToken.None);
        var pixels = new byte[columns * rows * 4];
        for (var row = 0; row < rows; row++)
            Buffer.BlockCopy(blurred.Image.Pixels, ((row + margin - blurred.Region.Y) * blurred.Image.Width + margin - blurred.Region.X) * 4,
                pixels, row * columns * 4, columns * 4);
        var opacity = TintOpacity(pixels, glass, theme);
        return new VisualCanvasGlassSurface(new RgbaImage(columns, rows, pixels), new ChartRect(left * cell, top * cell, columns * cell, rows * cell),
            (glass.Tint ?? theme.TileGlassTop).WithOpacity(opacity), (glass.Tint ?? theme.TileGlassBottom).WithOpacity(opacity));
    }

    // Cells outside the canvas repeat its edge, so a tile near a border does not fade toward transparent black.
    private static void Span(int index, double cell, double limit, double density, int pixels, out int start, out int end) {
        var position = Math.Max(0, Math.Min(index * cell, Math.Max(0, limit - cell)));
        start = Math.Min(pixels - 1, (int)Math.Floor(position * density));
        end = Math.Max(start + 1, Math.Min(pixels, (int)Math.Floor((position + cell) * density)));
    }

    private static void Average(RgbaImage source, int x0, int y0, int x1, int y1, byte[] target, int output) {
        long r = 0, g = 0, b = 0, a = 0;
        for (var y = y0; y < y1; y++) for (int at = (y * source.Width + x0) * 4, end = (y * source.Width + x1) * 4; at < end; at += 4) {
            int alpha = source.Pixels[at + 3];
            r += source.Pixels[at] * alpha; g += source.Pixels[at + 1] * alpha; b += source.Pixels[at + 2] * alpha; a += alpha;
        }
        if (a == 0) return;
        target[output] = (byte)((r + a / 2) / a); target[output + 1] = (byte)((g + a / 2) / a); target[output + 2] = (byte)((b + a / 2) / a);
        var count = (long)(x1 - x0) * (y1 - y0);
        target[output + 3] = (byte)((a + count / 2) / count);
    }

    // Text has to stay readable between the cells and between the two tint colours as well, so the test uses the darkest and
    // brightest mix the channels allow. When the text colours can't reach the contrast on the tint itself, the tile ends up solid.
    private static double TintOpacity(byte[] pixels, VisualGlass glass, ResolvedVisualCanvasStyle theme) {
        byte lowR = 255, lowG = 255, lowB = 255, highR = 0, highG = 0, highB = 0;
        for (var at = 0; at < pixels.Length; at += 4) {
            // What shows through a translucent cell is unknown, so assume the worst on both sides.
            if (pixels[at + 3] < 255) { lowR = lowG = lowB = 0; highR = highG = highB = 255; break; }
            lowR = Math.Min(lowR, pixels[at]); lowG = Math.Min(lowG, pixels[at + 1]); lowB = Math.Min(lowB, pixels[at + 2]);
            highR = Math.Max(highR, pixels[at]); highG = Math.Max(highG, pixels[at + 1]); highB = Math.Max(highB, pixels[at + 2]);
        }
        ChartColor darkest = ChartColor.FromRgb(lowR, lowG, lowB), lightest = ChartColor.FromRgb(highR, highG, highB);
        ChartColor top = glass.Tint ?? theme.TileGlassTop, bottom = glass.Tint ?? theme.TileGlassBottom;
        var opacity = glass.TintOpacity;
        while (opacity < 1 && !Readable(opacity)) opacity = Math.Min(1, opacity + .05);
        return opacity;

        bool Readable(double tint) {
            ChartColor low = Mix(tint, darkest, Math.Min), high = Mix(tint, lightest, Math.Max);
            foreach (var text in new[] { theme.TileValueColor, theme.TileLabelColor, theme.TileDetailColor }) {
                ChartColor onLow = ChartColorMath.CompositeOverOpaque(text, low), onHigh = ChartColorMath.CompositeOverOpaque(text, high);
                if (ChartColorMath.ContrastRatio(onLow, low) < MinimumTextContrast || ChartColorMath.ContrastRatio(onHigh, high) < MinimumTextContrast) return false;
                // Text lighter than one end and darker than the other matches some shade in between.
                if (ChartColorMath.Lightness(onLow) > ChartColorMath.Lightness(low) != ChartColorMath.Lightness(onHigh) > ChartColorMath.Lightness(high)) return false;
                // Translucent text takes on the colour below it, so the mixes don't stand in for the colours that really occur.
                foreach (var behind in new[] { darkest, lightest }) foreach (var paint in new[] { top, bottom }) {
                    var actual = ChartColorMath.CompositeOverOpaque(paint.WithOpacity(tint), behind);
                    if (ChartColorMath.ContrastRatio(ChartColorMath.CompositeOverOpaque(text, actual), actual) < MinimumTextContrast) return false;
                }
            }
            return true;
        }

        ChartColor Mix(double tint, ChartColor behind, Func<byte, byte, byte> pick) {
            ChartColor first = ChartColorMath.CompositeOverOpaque(top.WithOpacity(tint), behind), second = ChartColorMath.CompositeOverOpaque(bottom.WithOpacity(tint), behind);
            return ChartColor.FromRgb(pick(first.R, second.R), pick(first.G, second.G), pick(first.B, second.B));
        }
    }

    /// <summary>A solid tile, for a backdrop that cannot be drawn or blurred here.</summary>
    internal static VisualCanvasGlassSurface SolidGlass(ChartRect tile, ResolvedVisualCanvasStyle theme) =>
        new(null, tile, (theme.Effects.Glass!.Tint ?? theme.TileGlassTop).WithOpacity(1), (theme.Effects.Glass.Tint ?? theme.TileGlassBottom).WithOpacity(1));

    /// <summary>Whether a layer is a linked picture that an SVG draws fully transparent, while a PNG shows its placeholder.</summary>
    internal static bool IsInvisibleLink(VisualCanvasLayer layer) => layer is VisualCanvasImageLayer { Rgba: null, Opacity: <= 0, Href.Length: > 0 };

    /// <summary>Whether a picture the library cannot read, because only its address is known, reaches the blur behind a tile.</summary>
    internal static bool HasUnreadableBackdrop(VisualCanvas canvas, int tileIndex, ChartRect tile, double sigma) {
        var reach = sigma * 3;
        for (var index = 0; index < tileIndex; index++) {
            var layer = canvas.Layers[index];
            if (layer is VisualCanvasImageLayer { Rgba: null, Opacity: > 0 } image && !string.IsNullOrWhiteSpace(image.Href)
                && Reaches(image.X, image.Y, image.Width, image.Height)) return true;
            // Without the picture's pixels a PNG badge shows its symbol, which the SVG leaves out even under an invisible picture.
            if (layer is VisualCanvasHeroBadgeLayer { ImageHref.Length: > 0 } badge
                && (badge.ImageRgba == null || badge.ImageSourceWidth <= 0 || badge.ImageSourceHeight <= 0)
                && Reaches(badge.X, badge.Y, badge.Width, badge.Height)) return true;
        }
        return false;

        bool Reaches(double x, double y, double width, double height) => x < tile.Right + reach && x + width > tile.X - reach
            && y < tile.Bottom + reach && y + height > tile.Y - reach;
    }
}
