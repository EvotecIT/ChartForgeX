using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    private const int BackdropRampSize = 4096;

    /// <summary>Lays a radial ramp and then a repeating tile over the whole surface in one pass.</summary>
    /// <remarks>Both cover every pixel, which the general fills reach through coverage and a callback per row. The ramp
    /// runs from the centre to the corners along an ellipse and is sampled by squared distance, so no pixel needs a root.</remarks>
    internal void OverlayBackdrop(IReadOnlyList<RasterGradientStop>? ramp, RgbaImage? tile) {
        var table = new uint[BackdropRampSize + 1];
        var tint = ChartColor.Transparent;
        var first = BackdropRampSize + 1;
        if (ramp != null) {
            tint = ramp[ramp.Count - 1].Color;
            for (var index = 0; index <= BackdropRampSize; index++) {
                table[index] = RampAlpha(ramp, Math.Sqrt(index / (double)BackdropRampSize));
                if (table[index] > 0 && first > BackdropRampSize) first = index;
            }
        }
        var hasTile = tile.HasValue;
        var texture = tile.GetValueOrDefault();
        var columns = new double[_pixelWidth];
        for (var x = 0; x < _pixelWidth; x++) { var part = (x + .5) / _pixelWidth * 2 - 1; columns[x] = part * part * BackdropRampSize / 2; }
        for (var y = 0; y < _pixelHeight; y++) {
            var part = (y + .5) / _pixelHeight * 2 - 1;
            var row = part * part * BackdropRampSize / 2 + .5;
            var tileRow = hasTile ? y / _scale % texture.Height * texture.Width : 0;
            int output = y * _pixelWidth * 4, column = 0, repeat = 0;
            for (var x = 0; x < _pixelWidth; x++, output += 4) {
                var at = (int)(columns[x] + row);
                if (at >= first) Overlay(output, tint.R, tint.G, tint.B, table[Math.Min(at, BackdropRampSize)]);
                if (!hasTile) continue;
                var source = (tileRow + column) * 4;
                uint alpha = texture.Pixels[source + 3];
                if (alpha > 0) Overlay(output, texture.Pixels[source], texture.Pixels[source + 1], texture.Pixels[source + 2], alpha * 257);
                if (++repeat == _scale) { repeat = 0; if (++column == texture.Width) column = 0; }
            }
        }
    }

    /// <summary>Fills contours with a small image stretched over <paramref name="bounds"/>, sampled between its cell centres.</summary>
    /// <remarks>Edge cells repeat outwards. Only the shape's own pixels are visited, so a surface full of tiles stays cheap.</remarks>
    internal void FillContoursStretched(IReadOnlyList<List<ChartPoint>> contours, RgbaImage image, ChartRect bounds) {
        var scaled = new List<List<ChartPoint>>(contours.Count);
        foreach (var contour in contours) {
            var points = new List<ChartPoint>(contour.Count);
            foreach (var point in contour) points.Add(new ChartPoint(point.X * _scale, point.Y * _scale));
            scaled.Add(points);
        }
        var pixels = image.Pixels;
        double stepX = image.Width / (bounds.Width * _scale), stepY = image.Height / (bounds.Height * _scale);
        ScanFillCoverage(scaled, RasterFillRule.NonZero, (y, start, end, coverage) => {
            Cell((y + .5 - bounds.Y * _scale) * stepY - .5, image.Height, out var top, out var bottom, out var down);
            for (var x = start; x <= end; x++) {
                if (coverage[x] <= 0) continue;
                Cell((x + .5 - bounds.X * _scale) * stepX - .5, image.Width, out var left, out var right, out var across);
                int a = (top * image.Width + left) * 4, b = (top * image.Width + right) * 4, c = (bottom * image.Width + left) * 4, d = (bottom * image.Width + right) * 4;
                byte Mix(int channel) {
                    var upper = pixels[a + channel] * (256 - across) + pixels[b + channel] * across;
                    var lower = pixels[c + channel] * (256 - across) + pixels[d + channel] * across;
                    return (byte)((upper * (256 - down) + lower * down + 32768) >> 16);
                }
                var color = ChartColor.FromRgba(Mix(0), Mix(1), Mix(2), Mix(3));
                BlendPixel(x, y, coverage[x] >= FullCoverage ? color : WithOpacity(color, coverage[x]));
            }
        });

        static void Cell(double position, int count, out int first, out int second, out int weight) {
            var floor = Math.Floor(position);
            weight = (int)((position - floor) * 256);
            first = Math.Max(0, Math.Min(count - 1, (int)floor)); second = Math.Max(0, Math.Min(count - 1, (int)floor + 1));
        }
    }

    private static uint RampAlpha(IReadOnlyList<RasterGradientStop> ramp, double position) {
        if (position <= ramp[0].Offset) return (uint)ramp[0].Color.A * 257;
        for (var index = 1; index < ramp.Count; index++) {
            if (position > ramp[index].Offset) continue;
            var span = ramp[index].Offset - ramp[index - 1].Offset;
            var amount = span <= 0 ? 1 : (position - ramp[index - 1].Offset) / span;
            return (uint)Math.Round((ramp[index - 1].Color.A + (ramp[index].Color.A - ramp[index - 1].Color.A) * amount) * 257);
        }
        return (uint)ramp[ramp.Count - 1].Color.A * 257;
    }

    // Source-over with a 16-bit source alpha; a translucent destination goes through the unassociated form.
    private void Overlay(int at, byte red, byte green, byte blue, uint alpha) {
        var pixels = Pixels;
        if (pixels[at + 3] == 255) {
            var keep = 65535 - alpha;
            pixels[at] = (byte)((pixels[at] * keep + red * alpha + 32767) / 65535);
            pixels[at + 1] = (byte)((pixels[at + 1] * keep + green * alpha + 32767) / 65535);
            pixels[at + 2] = (byte)((pixels[at + 2] * keep + blue * alpha + 32767) / 65535);
            return;
        }
        double source = alpha / 65535d, behind = pixels[at + 3] / 255d * (1 - source), total = source + behind;
        if (total <= 0) return;
        pixels[at] = (byte)Math.Round((red * source + pixels[at] * behind) / total);
        pixels[at + 1] = (byte)Math.Round((green * source + pixels[at + 1] * behind) / total);
        pixels[at + 2] = (byte)Math.Round((blue * source + pixels[at + 2] * behind) / total);
        pixels[at + 3] = (byte)Math.Round(total * 255);
    }
}
