using System.IO;
#if NET8_0_OR_GREATER
using System.Runtime.Intrinsics;
#endif
using System.Text;

namespace ChartForgeX.Raster;

/// <summary>Shared binary PNG framing and checksums for image and metadata operations.</summary>
internal static class PngBinary {
    internal const int SignatureLength = 8;
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    private static readonly uint[] CrcTable = CreateCrcTable();

    internal static bool HasSignature(byte[]? data) {
        if (data == null || data.Length < SignatureLength) return false;
        for (int i = 0; i < SignatureLength; i++) {
            if (data[i] != Signature[i]) return false;
        }
        return true;
    }

    internal static void WriteSignature(Stream stream) => stream.Write(Signature, 0, SignatureLength);

    internal static uint ReadUInt32(byte[] data, int offset) =>
        ((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

    internal static void WriteUInt32(Stream stream, uint value) {
        stream.WriteByte((byte)(value >> 24));
        stream.WriteByte((byte)((value >> 16) & 255));
        stream.WriteByte((byte)((value >> 8) & 255));
        stream.WriteByte((byte)(value & 255));
    }

    /// <summary>What a chunk takes besides its payload: the length, the type and the checksum.</summary>
    internal const int ChunkOverhead = 12;

    internal static void WriteChunk(Stream stream, string type, byte[] payload) => WriteChunk(stream, type, payload, payload.Length);

    internal static void WriteChunk(Stream stream, string type, byte[] payload, int length) {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        WriteUInt32(stream, (uint)length);
        stream.Write(typeBytes, 0, typeBytes.Length);
        stream.Write(payload, 0, length);
        uint typeCrc = AppendCrc32(uint.MaxValue, typeBytes, 0, typeBytes.Length);
        WriteUInt32(stream, ~AppendCrc32(typeCrc, payload, 0, length));
    }

#if NET8_0_OR_GREATER
    private static readonly Vector128<ushort> LowAdlerWeights = Vector128.Create((ushort)16, 15, 14, 13, 12, 11, 10, 9);
    private static readonly Vector128<ushort> HighAdlerWeights = Vector128.Create((ushort)8, 7, 6, 5, 4, 3, 2, 1);
#endif

    internal static uint Adler32(byte[] data, int offset, int length) {
        const uint mod = 65521;
        uint a = 1;
        uint b = 0;
        int end = offset + length;
        // 5552 bytes is the longest block whose sums still fit 32 bits before they are reduced.
        for (int i = offset; i < end;) {
            int blockEnd = i + System.Math.Min(5552, end - i);
#if NET8_0_OR_GREATER
            // Sixteen bytes at a time: b gains sixteen times the running a plus each byte weighted by how many sums it is still part of.
            for (; blockEnd - i >= 16; i += 16) {
                var (low, high) = Vector128.Widen(Vector128.Create(data, i));
                b += a * 16 + Vector128.Sum(low * LowAdlerWeights + high * HighAdlerWeights);
                a += Vector128.Sum(low + high);
            }
#endif
            for (; i < blockEnd; i++) {
                a += data[i];
                b += a;
            }
            a %= mod;
            b %= mod;
        }
        return (b << 16) | a;
    }

    internal static uint Crc32(byte[] data, int offset, int length) =>
        ~AppendCrc32(uint.MaxValue, data, offset, length);

    private static uint AppendCrc32(uint crc, byte[] data, int offset, int length) {
        int end = offset + length;
        for (int i = offset; i < end; i++) {
            crc = CrcTable[(crc ^ data[i]) & 0xff] ^ (crc >> 8);
        }
        return crc;
    }

    private static uint[] CreateCrcTable() {
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++) {
            uint crc = value;
            for (int bit = 0; bit < 8; bit++) {
                crc = (crc & 1) != 0 ? 0xedb88320u ^ (crc >> 1) : crc >> 1;
            }
            table[value] = crc;
        }
        return table;
    }
}
