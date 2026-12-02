using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

    private string ExpandPage(string data, string pageId)
    {
        try
        {
            using var input = new CompressedPageStream(Convert.FromBase64String(data));
            using var inflater = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = inflater.Read(buffer, 0, buffer.Length)) != 0)
            {
                if (read > _options.MaximumExpandedPageBytes - output.Length ||
                    read > _options.MaximumExpandedBytes - _expandedBytes)
                {
                    throw Error("ExpansionLimitExceeded", "Compressed draw.io XML exceeds the expansion limit.", pageId);
                }

                _expandedBytes += read;
                output.Write(buffer, 0, read);
            }

            return DecodeUriComponent(output.GetBuffer(), checked((int)output.Length));
        }
        catch (DrawioImportException)
        {
            throw;
        }
        catch (Exception e) when (e is FormatException || e is InvalidDataException || e is DecoderFallbackException)
        {
            throw Error("InvalidCompressedPage", "The draw.io page has invalid compressed data.", pageId, innerException: e);
        }
    }

    private static string DecodeUriComponent(byte[] buffer, int count)
    {
        // Decode one percent-encoding layer in place. A literal plus remains a plus.
        int write = 0;
        for (int read = 0; read < count; read++)
        {
            int value = buffer[read];
            if (value == '%')
            {
                if (count - read < 3)
                {
                    throw new FormatException("Incomplete percent escape.");
                }

                int high = HexDigit(buffer[++read]);
                int low = HexDigit(buffer[++read]);
                if (high < 0 || low < 0)
                {
                    throw new FormatException("Invalid percent escape.");
                }
                value = (high << 4) | low;
            }
            buffer[write++] = (byte)value;
        }
        return StrictUtf8.GetString(buffer, 0, write);
    }

    private static int HexDigit(byte value)
    {
        if (value >= '0' && value <= '9') return value - '0';
        if (value >= 'A' && value <= 'F') return value - 'A' + 10;
        if (value >= 'a' && value <= 'f') return value - 'a' + 10;
        return -1;
    }
    // DeflateStream can otherwise return EOF before seeing the end of a raw DEFLATE block.
    // The inflater asks the underlying stream for more data only while decoding is unfinished.
    private sealed class CompressedPageStream : MemoryStream
    {
        internal CompressedPageStream(byte[] bytes) : base(bytes, writable: false) { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = base.Read(buffer, offset, count);
            if (read == 0 && count != 0)
            {
                throw new InvalidDataException("A compressed draw.io page ended before its final DEFLATE block.");
            }
            return read;
        }
    }
}
