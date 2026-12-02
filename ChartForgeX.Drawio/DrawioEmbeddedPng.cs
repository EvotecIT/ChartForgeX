using System;
using System.IO;
using System.IO.Compression;
using ChartForgeX.Raster;

namespace ChartForgeX.Drawio;

/// <summary>Reads and annotates draw.io PNG metadata without interpreting any image pixels.</summary>
internal static class DrawioEmbeddedPng
{
    private const int ChunkOverhead = 12;
    private const uint ImageHeader = 0x49484452; // IHDR
    private const uint ImageData = 0x49444154; // IDAT
    private const uint ImageEnd = 0x49454e44; // IEND
    private const uint Text = 0x74455874; // tEXt
    private const uint CompressedText = 0x7a545874; // zTXt
    private const string FileKeyword = "mxfile";
    private const string ModelKeyword = "mxGraphModel";
    private const string HexDigits = "0123456789ABCDEF";

    internal static bool HasSignature(byte[] bytes, int count) =>
        count >= PngBinary.SignatureLength && PngBinary.HasSignature(bytes);

    internal static string Read(byte[] png, DrawioImportOptions options)
    {
        var diagram = Inspect(png, options, out _);
        if (!diagram.HasValue)
        {
            throw DrawioEmbeddedSource.Error("MissingEmbeddedDiagram", "The PNG contains no embedded draw.io diagram.");
        }

        var chunk = diagram.Value;
        if (chunk.IsCompressed)
        {
            return ReadCompressedText(png, chunk.PayloadOffset, chunk.PayloadLength, options);
        }
        return DrawioEmbeddedSource.Decode(png, chunk.PayloadOffset, chunk.PayloadLength, options, "InvalidPngCarrier");
    }

    internal static byte[] Write(byte[] png, string sourceXml, DrawioImportOptions options)
    {
        DrawioEmbeddedSource.RequireXmlLength(sourceXml, options);
        var diagram = Inspect(png, options, out int firstImageData);
        int previousStart = diagram?.Start ?? firstImageData;
        // The draw.io editor stops scanning for diagram metadata at the first IDAT.
        int start = Math.Min(previousStart, firstImageData);
        int previousLength = diagram?.Length ?? 0;
        int room = options.MaximumCarrierBytes - (png.Length - previousLength) - ChunkOverhead;
        byte[] text = MakeTextChunk(sourceXml, room);

        var editable = new byte[png.Length - previousLength + ChunkOverhead + text.Length];
        using var output = new MemoryStream(editable, writable: true);
        output.Write(png, 0, start);
        PngBinary.WriteChunk(output, "tEXt", text);
        output.Write(png, start, previousStart - start);
        int tail = previousStart + previousLength;
        output.Write(png, tail, png.Length - tail);
        return editable;
    }

    private static DiagramChunk? Inspect(byte[] png, DrawioImportOptions options, out int firstImageData)
    {
        if (png.Length > options.MaximumCarrierBytes)
        {
            throw DrawioEmbeddedSource.Error("InputLimitExceeded", "The PNG exceeds the carrier byte limit.");
        }
        if (!HasSignature(png, png.Length)) throw Invalid("The input does not have a PNG signature.");

        DiagramChunk? diagram = null;
        firstImageData = -1;
        bool afterImageData = false;
        int offset = PngBinary.SignatureLength;
        while (png.Length - offset >= ChunkOverhead)
        {
            uint bodyLength = PngBinary.ReadUInt32(png, offset);
            if (bodyLength > png.Length - offset - ChunkOverhead) throw Invalid("A PNG chunk extends beyond the input.");
            int length = (int)bodyLength;
            int typeOffset = offset + 4;
            int body = offset + 8;
            int end = body + length + 4;
            uint type = PngBinary.ReadUInt32(png, typeOffset);
            if (PngBinary.ReadUInt32(png, body + length) != PngBinary.Crc32(png, typeOffset, length + 4))
            {
                throw Invalid("A PNG chunk checksum does not match.");
            }

            bool first = offset == PngBinary.SignatureLength;
            if ((first && type != ImageHeader) || (type == ImageHeader && (!first || length != 13)))
            {
                throw Invalid("The PNG must begin with one 13-byte IHDR chunk.");
            }
            if (type == ImageData)
            {
                if (afterImageData) throw Invalid("PNG image data chunks must be consecutive.");
                if (firstImageData < 0) firstImageData = offset;
            }
            else if (type == ImageEnd)
            {
                if (length != 0 || firstImageData < 0 || end != png.Length) throw Invalid("The PNG end chunk is invalid or out of order.");
                return diagram;
            }
            else
            {
                if (firstImageData >= 0) afterImageData = true;
                if (type == Text || type == CompressedText)
                {
                    int keywordLength = DiagramKeywordLength(png, body, length);
                    if (keywordLength != 0)
                    {
                        if (diagram.HasValue) throw Invalid("The PNG contains multiple draw.io source chunks.");
                        int payload = body + keywordLength + 1;
                        int payloadLength = body + length - payload;
                        bool compressed = type == CompressedText;
                        if (compressed && (payloadLength == 0 || png[payload++] != 0))
                        {
                            throw Invalid("The PNG draw.io text chunk has an unsupported compression method.");
                        }
                        if (compressed) payloadLength--;
                        diagram = new DiagramChunk(offset, end - offset, payload, payloadLength, compressed);
                    }
                }
            }

            offset = end;
        }

        throw Invalid("The PNG is missing a complete end chunk.");
    }

    private static int DiagramKeywordLength(byte[] data, int offset, int length)
    {
        if (Matches(FileKeyword)) return FileKeyword.Length;
        return Matches(ModelKeyword) ? ModelKeyword.Length : 0;

        bool Matches(string keyword)
        {
            if (length <= keyword.Length || data[offset + keyword.Length] != 0) return false;
            for (int i = 0; i < keyword.Length; i++)
            {
                if (data[offset + i] != keyword[i]) return false;
            }
            return true;
        }
    }

    private static string ReadCompressedText(byte[] png, int offset, int length, DrawioImportOptions options)
    {
        if (length < 2) throw Invalid("The compressed PNG draw.io text is incomplete.");

        // Old Desktop CLI exports used raw DEFLATE in zTXt. If the payload identifies
        // itself as zlib, a damaged header or checksum must remain a framing error.
        int method = png[offset];
        bool framed = (method & 0x0f) == 8 && (method >> 4) <= 7;
        int payloadOffset = offset;
        int payloadLength = length;
        if (framed)
        {
            int flags = png[offset + 1];
            if (length < 8 || ((method << 8) | flags) % 31 != 0 || (flags & 0x20) != 0)
            {
                throw Invalid("The PNG draw.io zlib header is invalid.");
            }
            payloadOffset += 2;
            payloadLength -= 6;
        }

        try
        {
            using var input = new DrawioDeflatePayloadStream(png, payloadOffset, payloadLength);
            using var inflater = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = inflater.Read(buffer, 0, buffer.Length)) != 0)
            {
                if (read > options.MaximumExpandedBytes - output.Length)
                {
                    throw DrawioEmbeddedSource.Error("ExpansionLimitExceeded", "The compressed PNG draw.io metadata exceeds the expansion limit.");
                }
                output.Write(buffer, 0, read);
            }
            byte[] expanded = output.GetBuffer();
            int size = checked((int)output.Length);
            if (framed && PngBinary.ReadUInt32(png, offset + length - 4) != PngBinary.Adler32(expanded, 0, size))
            {
                throw Invalid("The PNG draw.io zlib checksum does not match.");
            }
            return DrawioEmbeddedSource.Decode(expanded, 0, size, options, "InvalidPngCarrier", formUrlEncoding: true);
        }
        catch (InvalidDataException e)
        {
            throw DrawioEmbeddedSource.Error("InvalidPngCarrier", "The PNG contains invalid compressed draw.io metadata.", e);
        }
    }

    private static byte[] MakeTextChunk(string source, int maximumLength)
    {
        byte[] bytes = DrawioEmbeddedSource.Utf8.GetBytes(source);
        long length = FileKeyword.Length + 1;
        foreach (byte value in bytes) length += UriSafe(value) ? 1 : 3;
        if (length > maximumLength)
        {
            throw DrawioEmbeddedSource.Error("InputLimitExceeded", "The editable PNG exceeds the carrier byte limit.");
        }
        var text = new byte[(int)length];
        for (int i = 0; i < FileKeyword.Length; i++) text[i] = (byte)FileKeyword[i];
        int offset = FileKeyword.Length + 1;
        foreach (byte value in bytes)
        {
            if (UriSafe(value)) text[offset++] = value;
            else
            {
                text[offset++] = (byte)'%';
                text[offset++] = (byte)HexDigits[value >> 4];
                text[offset++] = (byte)HexDigits[value & 0x0f];
            }
        }
        return text;
    }

    private static bool UriSafe(byte value) =>
        (value >= 'A' && value <= 'Z') || (value >= 'a' && value <= 'z') || (value >= '0' && value <= '9') ||
        value == '-' || value == '_' || value == '.' || value == '!' || value == '~' || value == '*' || value == '\'' ||
        value == '(' || value == ')';

    private static DrawioImportException Invalid(string message) => DrawioEmbeddedSource.Error("InvalidPngCarrier", message);

    private readonly struct DiagramChunk
    {
        internal DiagramChunk(int start, int length, int payloadOffset, int payloadLength, bool isCompressed)
        {
            Start = start;
            Length = length;
            PayloadOffset = payloadOffset;
            PayloadLength = payloadLength;
            IsCompressed = isCompressed;
        }

        internal int Start { get; }
        internal int Length { get; }
        internal int PayloadOffset { get; }
        internal int PayloadLength { get; }
        internal bool IsCompressed { get; }
    }
}
