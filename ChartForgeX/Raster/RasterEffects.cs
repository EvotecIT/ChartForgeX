using System;
using System.Threading;

namespace ChartForgeX.Raster;

/// <summary>Opt-in scalar kernels over detached premultiplied RGBA16 or alpha16 buffers; legacy canvas arithmetic is untouched.</summary>
internal static partial class RasterEffects {
    /// <summary>Runs one already-budgeted operation once. Source pixels must remain frozen until its capture completes.</summary>
    internal static RasterEffectResult Execute(RasterEffectPreflight preflight, int index, bool orderedDither, CancellationToken cancellation) {
        if (preflight == null) throw new ArgumentNullException(nameof(preflight));
        cancellation.ThrowIfCancellationRequested();
        var plan = preflight.Take(index, out var source);
        return ExecutePlan(source, plan, orderedDither, cancellation);
    }

    private static RasterEffectResult ExecutePlan(RgbaImage source, RasterEffectPlan plan,
        bool orderedDither, CancellationToken cancellation) {
        if (plan.SurfaceOperation != RasterSurfaceOperation.None) throw new InvalidOperationException("A represented RGBA16 operation requires its surface permit.");
        if (plan.BackdropBlur != null) return ExecuteBackdrop(source, plan, orderedDither, cancellation);
        if (plan.IsBloom && !HasBrightSamples(source, plan, cancellation))
            return new RasterEffectResult(source, plan.SourceRegion);
        if (plan.PixelOperation != RasterPixelOperation.None) return ExecutePixels(source, plan, orderedDither, cancellation);
        int width = plan.OutputRegion.Width, height = plan.OutputRegion.Height, channels = plan.Channels;
        var first = new ushort[checked(width * height * channels)];
        cancellation.ThrowIfCancellationRequested();
        var second = new ushort[first.Length];
        if (plan.IsBloom) CaptureBrightPass(source, plan, first, cancellation);
        else if (plan.SpreadRadius == 0) Capture(source, plan, first, cancellation);
        else CaptureSpreadAlpha(source, plan, first, cancellation);
        Convolve16(ref first, ref second, plan, channels, cancellation);
        cancellation.ThrowIfCancellationRequested();
        var result = plan.ResultRegion;
        var rgba = new byte[checked(result.Width * result.Height * 4)];
        for (int y = 0; y < result.Height; y++) {
            cancellation.ThrowIfCancellationRequested();
            for (int x = 0; x < result.Width; x++) {
                var output = (y * result.Width + x) * 4;
                int r, g, b, a;
                if (plan.Shadow.HasValue) {
                    var color = plan.Shadow.Value;
                    long fx = (long)result.X + x - plan.OutputRegion.X, fy = (long)result.Y + y - plan.OutputRegion.Y;
                    var visible = plan.ShadowVisibleRegion;
                    var vx = (long)result.X + x;
                    var vy = (long)result.Y + y;
                    var inside = visible.HasValue && vx >= visible.Value.X &&
                        vx < (long)visible.Value.X + visible.Value.Width && vy >= visible.Value.Y &&
                        vy < (long)visible.Value.Y + visible.Value.Height;
                    var coverage = inside && fx >= 0 && fx < width && fy >= 0 && fy < height
                        ? first[(int)fy * width + (int)fx] : 0;
                    if (plan.IsInnerShadow) {
                        WriteInnerShadow(rgba, output, source, plan, vx, vy, coverage, orderedDither);
                        continue;
                    }
                    if (plan.IsOutline) {
                        var original = OriginalOffset(source, plan.SourceRegion, vx, vy);
                        coverage = Math.Max(0, coverage - (original < 0 ? 0 : source.Pixels[original + 3] * 257));
                    }
                    var tintAlpha = color.A * 257;
                    a = RasterEffectPixels.Multiply(coverage, tintAlpha);
                    // Keep the exact opacity1 arithmetic. Fractional authored opacity is
                    // applied to actual coverage before the existing final byte conversion.
                    if (plan.ShadowOpacity != 1) a = (int)Math.Floor(a * plan.ShadowOpacity + .5);
                    r = RasterEffectPixels.Premultiply(color.R, a); g = RasterEffectPixels.Premultiply(color.G, a); b = RasterEffectPixels.Premultiply(color.B, a);
                    if (plan.CompositeSource) {
                        var sx = (long)result.X + x; var sy = (long)result.Y + y;
                        if (sx >= 0 && sx < source.Width && sy >= 0 && sy < source.Height) {
                            var at = checked(((int)sy * source.Width + (int)sx) * 4);
                            if (a == 0 && (plan.IsOutline || source.Pixels[at + 3] > 0)) { Buffer.BlockCopy(source.Pixels, at, rgba, output, 4); continue; }
                            if (plan.IsOutline) RasterEffectPixels.AddSource(ref r, ref g, ref b, ref a, source.Pixels, at);
                            else RasterEffectPixels.SourceOver(ref r, ref g, ref b, ref a, source.Pixels, at);
                        }
                    }
                } else {
                    var input = (y * width + x) * 4; r = first[input]; g = first[input + 1]; b = first[input + 2]; a = first[input + 3];
                    if (plan.IsBloom) {
                        r = RasterEffectPixels.Multiply(r, plan.BloomStrength16);
                        g = RasterEffectPixels.Multiply(g, plan.BloomStrength16);
                        b = RasterEffectPixels.Multiply(b, plan.BloomStrength16);
                        a = RasterEffectPixels.Multiply(a, plan.BloomStrength16);
                        var original = OriginalOffset(source, plan.SourceRegion, (long)result.X + x, (long)result.Y + y);
                        if (a == 0 && original >= 0) {
                            Buffer.BlockCopy(source.Pixels, original, rgba, output, 4);
                            continue;
                        }
                        RasterEffectPixels.ScreenSource(ref r, ref g, ref b, ref a, source.Pixels, original);
                    }
                }
                RasterEffectPixels.Write(rgba, output, r, g, b, a, unchecked(result.X + x), unchecked(result.Y + y), orderedDither);
            }
        }
        return new RasterEffectResult(new RgbaImage(result.Width, result.Height, rgba), result);
    }

    /// <summary>Copies only the explicitly selected atomic source region; outside it and the source image is transparent black.</summary>
    private static void Capture(RgbaImage source, RasterEffectPlan plan, ushort[] target, CancellationToken cancellation) {
        var region = plan.OutputRegion; var selected = plan.SourceRegion;
        for (int y = 0; y < region.Height; y++) {
            cancellation.ThrowIfCancellationRequested();
            long sy = (long)region.Y + y - plan.OffsetY;
            if (sy < selected.Y || sy >= (long)selected.Y + selected.Height || sy < 0 || sy >= source.Height) continue;
            for (int x = 0; x < region.Width; x++) {
                long sx = (long)region.X + x - plan.OffsetX;
                if (sx < selected.X || sx >= (long)selected.X + selected.Width || sx < 0 || sx >= source.Width) continue;
                int input = checked(((int)sy * source.Width + (int)sx) * 4), output = (y * region.Width + x) * plan.Channels;
                var alpha = source.Pixels[input + 3] * 257;
                if (plan.Channels == 1) { target[output] = (ushort)alpha; continue; }
                target[output] = (ushort)RasterEffectPixels.Premultiply(source.Pixels[input], alpha);
                target[output + 1] = (ushort)RasterEffectPixels.Premultiply(source.Pixels[input + 1], alpha);
                target[output + 2] = (ushort)RasterEffectPixels.Premultiply(source.Pixels[input + 2], alpha); target[output + 3] = (ushort)alpha;
            }
        }
    }

    /// <summary>One convolution sequence shared by existing byte wrappers and retained RGBA16 surfaces.</summary>
    private static void Convolve16(ref ushort[] first, ref ushort[] second, RasterEffectPlan plan, int channels, CancellationToken cancellation) {
        var width = plan.OutputRegion.Width; var height = plan.OutputRegion.Height;
        foreach (var radius in plan.HorizontalRadii) if (radius > 0) {
            BoxPass(first, second, width, height, channels, radius, true, cancellation); Swap(ref first, ref second);
        }
        foreach (var radius in plan.VerticalRadii) if (radius > 0) {
            BoxPass(first, second, width, height, channels, radius, false, cancellation); Swap(ref first, ref second);
        }
    }

    // A 1024-value strip keeps the column sums in the first-level cache and their buffer at a constant 4 KiB.
    private const int ColumnStrip = 1024;

    /// <summary>Fixed-denominator running sums implement transparent edges, with round-half-up after each one-dimensional pass.</summary>
    /// <remarks>The largest sum is 65,535 times a box of at most 263 samples, so sums fit 32 bits and
    /// the 40-bit reciprocal in <see cref="RoundedMean"/> equals the integer division for every reachable sum.</remarks>
    private static void BoxPass(ushort[] source, ushort[] target, int width, int height, int channels, int radius,
        bool horizontal, CancellationToken cancellation) {
        var divisor = radius * 2 + 1;
        var reciprocal = ((1UL << 40) + (ulong)divisor - 1) / (ulong)divisor;
        if (horizontal) HorizontalBoxPass(source, target, width, height, channels, radius, reciprocal, cancellation);
        else VerticalBoxPass(source, target, checked(width * channels), height, radius, reciprocal, cancellation);
    }

    internal static ushort RoundedMean(uint sum, int radius, ulong reciprocal) => (ushort)(((sum + (uint)radius) * reciprocal) >> 40);

    private static void HorizontalBoxPass(ushort[] source, ushort[] target, int width, int height, int channels, int radius,
        ulong reciprocal, CancellationToken cancellation) {
        for (int y = 0; y < height; y++) {
            cancellation.ThrowIfCancellationRequested();
            if (channels == 4) { HorizontalColorRow(source, target, y * width * 4, width, radius, reciprocal); continue; }
            for (int channel = 0; channel < channels; channel++) {
                int start = y * width * channels + channel, end = start + width * channels;
                int reach = radius * channels, add = start;
                uint sum = 0;
                for (; add < end && add <= start + reach; add += channels) sum += source[add];
                for (int at = start; at < end; at += channels, add += channels) {
                    target[at] = RoundedMean(sum, radius, reciprocal);
                    if (at - reach >= start) sum -= source[at - reach];
                    if (add < end) sum += source[add];
                }
            }
        }
    }

    /// <summary>Carries the four premultiplied sums together, so a colour row is read once instead of four times.</summary>
    private static void HorizontalColorRow(ushort[] source, ushort[] target, int start, int width, int radius, ulong reciprocal) {
        int end = start + width * 4, reach = radius * 4, add = start;
        uint r = 0, g = 0, b = 0, a = 0;
        for (; add < end && add <= start + reach; add += 4) {
            r += source[add]; g += source[add + 1]; b += source[add + 2]; a += source[add + 3];
        }
        for (int at = start; at < end; at += 4, add += 4) {
            target[at] = RoundedMean(r, radius, reciprocal); target[at + 1] = RoundedMean(g, radius, reciprocal);
            target[at + 2] = RoundedMean(b, radius, reciprocal); target[at + 3] = RoundedMean(a, radius, reciprocal);
            var remove = at - reach;
            if (remove >= start) { r -= source[remove]; g -= source[remove + 1]; b -= source[remove + 2]; a -= source[remove + 3]; }
            if (add < end) { r += source[add]; g += source[add + 1]; b += source[add + 2]; a += source[add + 3]; }
        }
    }

    /// <summary>Walks rows in memory order and keeps one running sum per column, instead of one cache miss per sample.</summary>
    private static void VerticalBoxPass(ushort[] source, ushort[] target, int stride, int height, int radius,
        ulong reciprocal, CancellationToken cancellation) {
        var sums = new uint[Math.Min(stride, ColumnStrip)];
        for (int left = 0; left < stride; left += ColumnStrip) {
            var count = Math.Min(ColumnStrip, stride - left);
            Array.Clear(sums, 0, count);
            for (int y = 0; y < height && y <= radius; y++) AddRow(y);
            for (int y = 0; y < height; y++) {
                cancellation.ThrowIfCancellationRequested();
                var output = y * stride + left;
                for (int i = 0; i < count; i++) target[output + i] = RoundedMean(sums[i], radius, reciprocal);
                if (y - radius >= 0) {
                    var remove = (y - radius) * stride + left;
                    for (int i = 0; i < count; i++) sums[i] -= source[remove + i];
                }
                if (y + radius + 1 < height) AddRow(y + radius + 1);
            }

            void AddRow(int row) {
                var input = row * stride + left;
                for (int i = 0; i < count; i++) sums[i] += source[input + i];
            }
        }
    }

    private static void Swap(ref ushort[] first, ref ushort[] second) { var previous = first; first = second; second = previous; }
}

internal readonly struct RasterEffectResult {
    internal RasterEffectResult(RgbaImage image, RasterEffectRegion region) { Image = image; Region = region; }
    internal RgbaImage Image { get; }
    internal RasterEffectRegion Region { get; }
}
