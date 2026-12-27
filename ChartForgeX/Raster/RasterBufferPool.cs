using System;

namespace ChartForgeX.Raster;

/// <summary>
/// Reuses the large pixel buffers of finished PNG exports. Report runs draw many charts of one size, and a fresh
/// multi-megabyte array each time costs both the zeroing and the full garbage collections it leads to.
/// </summary>
/// <remarks>Buffers have exactly the requested length and are held weakly, so an idle process keeps none of them.</remarks>
internal static class RasterBufferPool {
    // Below this an array is not on the large object heap, where ordinary allocation is already cheap.
    internal const int MinimumLength = 85_000;
    private const int Capacity = 8;
    private static readonly WeakReference<byte[]>?[] Buffers = new WeakReference<byte[]>?[Capacity];
    private static readonly object Sync = new();
    private static int _next;

    /// <summary>Takes a buffer. Without <paramref name="clear"/> its content is undefined and the caller overwrites every byte.</summary>
    internal static byte[] Rent(int length, bool clear) {
        if (length >= MinimumLength) {
            byte[]? found = null;
            lock (Sync) {
                for (var i = 0; i < Buffers.Length && found == null; i++) {
                    if (Buffers[i] == null || !Buffers[i]!.TryGetTarget(out var buffer) || buffer.Length != length) continue;
                    found = buffer; Buffers[i] = null;
                }
            }
            if (found != null) {
                if (clear) Array.Clear(found, 0, found.Length);
                return found;
            }
        }
        return new byte[length];
    }

    /// <summary>Gives a buffer back. The caller must hold the only remaining reference to it.</summary>
    internal static void Return(byte[] buffer) {
        if (buffer.Length < MinimumLength) return;
        lock (Sync) {
            var slot = -1;
            for (var i = 0; i < Buffers.Length && slot < 0; i++)
                if (Buffers[i] == null || !Buffers[i]!.TryGetTarget(out _)) slot = i;
            if (slot < 0) { slot = _next; _next = (_next + 1) % Buffers.Length; }
            Buffers[slot] = new WeakReference<byte[]>(buffer);
        }
    }
}
