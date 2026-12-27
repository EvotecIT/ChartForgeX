using System;
#if NET8_0_OR_GREATER
using System.Runtime.InteropServices;
#endif
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal sealed partial class RgbaCanvas {
    /// <summary>Blends one color into the pixels of a row from <paramref name="xStart"/> through <paramref name="xEnd"/>, as BlendPixel does for each.</summary>
    private void FillPixelRun(int y, int xStart, int xEnd, ChartColor color) {
        if (color.A == 0) return;
        if (_polygonClips is { Count: > 0 } || _contourClips is { Count: > 0 }) {
            for (var x = xStart; x <= xEnd; x++) BlendPixel(x, y, color);
            return;
        }

        if (_hasClip) {
            if (y < _clipTop || y >= _clipBottom) return;
            xStart = Math.Max(xStart, _clipLeft);
            xEnd = Math.Min(xEnd, _clipRight - 1);
        }

        if (xStart > xEnd) return;
        var start = (y * _pixelWidth + xStart) * 4;
        var end = start + (xEnd - xStart + 1) * 4;
        if (color.A == 255) {
            RepeatPixel(start, end, color.R, color.G, color.B, 255);
            return;
        }

        // Neighbours in a flat area start equal, so they also end equal.
        for (var next = start; next < end;) {
            var red = Pixels[next]; var green = Pixels[next + 1]; var blue = Pixels[next + 2]; var alpha = Pixels[next + 3];
            var run = next + 4;
            while (run < end && Pixels[run] == red && Pixels[run + 1] == green && Pixels[run + 2] == blue && Pixels[run + 3] == alpha) run += 4;
            var column = xStart + (next - start) / 4;
            BlendPixel(column, y, color);
            RepeatPixel(next, run, Pixels[next], Pixels[next + 1], Pixels[next + 2], Pixels[next + 3]);
            next = run;
        }
    }

    /// <summary>Writes one pixel value from a byte offset up to another, copying what is already written.</summary>
    private void RepeatPixel(int start, int end, byte red, byte green, byte blue, byte alpha) {
        if (start >= end) return;
        Pixels[start] = red; Pixels[start + 1] = green; Pixels[start + 2] = blue; Pixels[start + 3] = alpha;
#if NET8_0_OR_GREATER
        MemoryMarshal.Cast<byte, uint>(Pixels.AsSpan(start, end - start)).Fill(MemoryMarshal.Read<uint>(Pixels.AsSpan(start)));
#else
        for (var written = 4; written < end - start;) {
            var count = Math.Min(written, end - start - written);
            Buffer.BlockCopy(Pixels, start, Pixels, start + written, count);
            written += count;
        }
#endif
    }

    public byte[] ToOutputPixels() {
        if (_scale == 1) return Pixels;
        var output = new byte[OutputWidth * 4 * OutputHeight];
        WriteOutputPixels(output);
        return output;
    }

    /// <summary>Finishes a pooled canvas: its working samples go back to the pool and the canvas can no longer be drawn on.</summary>
    /// <param name="poolOutput">Whether the returned pixels are pooled too, for a caller that gives them back.</param>
    internal byte[] DetachOutputPixels(bool poolOutput) {
        if (!_pooled) throw new InvalidOperationException("Only a pooled canvas can be detached.");
        var samples = Pixels;
        var output = samples;
        if (_scale != 1 || !poolOutput) {
            var length = OutputWidth * 4 * OutputHeight;
            output = poolOutput ? RasterBufferPool.Rent(length, clear: true) : new byte[length];
            if (_scale == 1) Buffer.BlockCopy(samples, 0, output, 0, length);
            else WriteOutputPixels(output);
            RasterBufferPool.Return(samples);
        }
        Pixels = Array.Empty<byte>();
        return output;
    }

    // Fully transparent pixels are not written, so the output arrives zeroed.
    private void WriteOutputPixels(byte[] output) {
        var rowBytes = OutputWidth * 4;
        for (var y = 0; y < OutputHeight; y++) {
            // A flat area repeats whole rows, and equal samples average to an equal output row.
            if (y > 0 && RepeatsPreviousSamples(y)) Buffer.BlockCopy(output, (y - 1) * rowBytes, output, y * rowBytes, rowBytes);
            else AverageSamples(output, y);
        }
    }

    private bool RepeatsPreviousSamples(int outputRow) {
        var sampleBytes = _pixelWidth * _supersamplingScale * 4;
        return SameBytes(Pixels, (outputRow - 1) * sampleBytes, outputRow * sampleBytes, sampleBytes);
    }

    private static bool SameBytes(byte[] bytes, int first, int second, int count) {
#if NET8_0_OR_GREATER
        return bytes.AsSpan(first, count).SequenceEqual(bytes.AsSpan(second, count));
#else
        for (var i = 0; i < count; i++) if (bytes[first + i] != bytes[second + i]) return false;
        return true;
#endif
    }

    private void AverageSamples(byte[] output, int y) {
        var samples = _supersamplingScale * _supersamplingScale;
        for (var x = 0; x < OutputWidth; x++) {
#if NET8_0_OR_GREATER
            if (_supersamplingScale == 2) {
                // Most of a chart is flat, and four equal samples average to themselves.
                var top = MemoryMarshal.Read<ulong>(Pixels.AsSpan((y * 2 * _pixelWidth + x * 2) * 4));
                if ((uint)top == (uint)(top >> 32) && top == MemoryMarshal.Read<ulong>(Pixels.AsSpan(((y * 2 + 1) * _pixelWidth + x * 2) * 4))) {
                    // A transparent pixel stays unwritten whatever colour its samples hold.
                    var alphaByte = (y * 2 * _pixelWidth + x * 2) * 4 + 3;
                    if (Pixels[alphaByte] != 0) MemoryMarshal.Write(output.AsSpan((y * OutputWidth + x) * 4), (uint)top);
                    continue;
                }
            }
#endif
            var sumA = 0;
            var sumR = 0;
            var sumG = 0;
            var sumB = 0;

            for (var sy = 0; sy < _supersamplingScale; sy++) for (var sx = 0; sx < _supersamplingScale; sx++) {
                var src = ((y * _supersamplingScale + sy) * _pixelWidth + x * _supersamplingScale + sx) * 4;
                var alpha = Pixels[src + 3];
                sumA += alpha;
                sumR += Pixels[src] * alpha;
                sumG += Pixels[src + 1] * alpha;
                sumB += Pixels[src + 2] * alpha;
            }

            var dst = (y * OutputWidth + x) * 4;
            if (sumA == 0) continue;
            output[dst] = (byte)(sumR / sumA);
            output[dst + 1] = (byte)(sumG / sumA);
            output[dst + 2] = (byte)(sumB / sumA);
            output[dst + 3] = (byte)(sumA / samples);
        }
    }
}
