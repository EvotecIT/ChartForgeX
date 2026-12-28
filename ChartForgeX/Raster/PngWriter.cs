using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using ChartForgeX.Core;

namespace ChartForgeX.Raster;

internal static partial class PngWriter {
    public static byte[] WriteRgba(RgbaImage image) => WriteRgba(image.Width, image.Height, image.Pixels);

    public static byte[] WriteRgba(RgbaImage image, RasterImageOptions? options) => WriteRgba(image.Width, image.Height, image.Pixels, options);

    public static byte[] WriteRgba(int width, int height, byte[] rgba) => WriteRgba(width, height, rgba, null);

    public static byte[] WriteRgba(int width, int height, byte[] rgba, RasterImageOptions? options) =>
        WriteRgbaCore(width, height, rgba, options, null, null);

    private static byte[] WriteRgbaCore(int width, int height, byte[] rgba, RasterImageOptions? options,
        long? maximumBytes, Func<long, Exception>? overflow) {
        using var ms = new MemoryStream();
        Stream target = maximumBytes.HasValue ? new BoundedWriteStream(ms, maximumBytes.Value, overflow!) : ms;
        PngBinary.WriteSignature(target);
        var ihdr = new List<byte>();
        WriteUInt(ihdr, (uint)width); WriteUInt(ihdr, (uint)height);
        ihdr.Add(8); ihdr.Add(6); ihdr.Add(0); ihdr.Add(0); ihdr.Add(0);
        PngBinary.WriteChunk(target, "IHDR", ihdr.ToArray());
        if (options?.Dpi is double dpi) {
            var pixelsPerMeter = checked((uint)Math.Round(dpi / 0.0254, MidpointRounding.AwayFromZero));
            var physical = new List<byte>();
            WriteUInt(physical, pixelsPerMeter);
            WriteUInt(physical, pixelsPerMeter);
            physical.Add(1);
            PngBinary.WriteChunk(target, "pHYs", physical.ToArray());
        }
        var raw = RasterBufferPool.Rent(height * (width * 4 + 1), clear: false);
        try {
            var src = 0; var dst = 0;
            for (var y = 0; y < height; y++) {
                raw[dst++] = 0;
                Buffer.BlockCopy(rgba, src, raw, dst, width * 4);
                src += width * 4; dst += width * 4;
            }
            using var compressed = ZlibDeflate(raw, options, maximumBytes.HasValue ? maximumBytes.Value - 57 : (long?)null,
                maximumBytes.HasValue ? observed => overflow!(observed + 57) : overflow);
            var length = (int)compressed.Length;
            // Two more chunks frame the file, so its size is known and the stream's own array can be the result.
            ms.Capacity = checked((int)ms.Length + length + 2 * PngBinary.ChunkOverhead);
            PngBinary.WriteChunk(target, "IDAT", compressed.GetBuffer(), length);
        } finally { RasterBufferPool.Return(raw); }
        PngBinary.WriteChunk(target, "IEND", Array.Empty<byte>());
        return ms.Length == ms.Capacity ? ms.GetBuffer() : ms.ToArray();
    }

    private static MemoryStream ZlibDeflate(byte[] data, RasterImageOptions? options, long? maximumBytes = null, Func<long, Exception>? overflow = null) {
        var compressionLevel = options?.PngCompressionLevel ?? 6;
        var ms = new MemoryStream();
        Stream target = maximumBytes.HasValue ? new BoundedWriteStream(ms, maximumBytes.Value, overflow!) : ms;
        WriteZlibHeader(target, compressionLevel);
        using (var deflate = new DeflateStream(target, ToCompressionLevel(compressionLevel), true)) {
            deflate.Write(data, 0, data.Length);
        }

        PngBinary.WriteUInt32(target, PngBinary.Adler32(data, 0, data.Length));
        return ms;
    }

    /// <summary>Maps the shared PNG level contract to the compression modes available on every supported target.</summary>
    internal static CompressionLevel ToCompressionLevel(int compressionLevel) {
        if (compressionLevel < 0 || compressionLevel > 9) {
            throw new ArgumentOutOfRangeException(nameof(compressionLevel), compressionLevel, "PNG compression level must be between 0 and 9.");
        }
        if (compressionLevel <= 0) return CompressionLevel.NoCompression;
        if (compressionLevel <= 3) return CompressionLevel.Fastest;
        return CompressionLevel.Optimal;
    }

    /// <summary>Writes the zlib header describing the shared PNG compression mode.</summary>
    internal static void WriteZlibHeader(Stream stream, int compressionLevel) {
        stream.WriteByte(0x78);
        if (compressionLevel <= 0) stream.WriteByte(0x01);
        else if (compressionLevel <= 3) stream.WriteByte(0x5E);
        else stream.WriteByte(0x9C);
    }

    private static void WriteUInt(List<byte> bytes, uint value) {
        bytes.Add((byte)((value >> 24) & 255)); bytes.Add((byte)((value >> 16) & 255)); bytes.Add((byte)((value >> 8) & 255)); bytes.Add((byte)(value & 255));
    }
}
