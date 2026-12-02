using System.IO;
using System.Text;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    internal DrawioDocument Read(Stream source)
    {
        var bytes = new byte[4096];
        int prefixLength = 0;
        while (prefixLength < 4)
        {
            int read = source.Read(bytes, prefixLength, 4 - prefixLength);
            if (read == 0) break;
            prefixLength += read;
        }

        // StreamReader's BOM detection replaces a strict decoder with replacement fallback.
        var (encoding, skip) = DetectEncoding(bytes, prefixLength);
        var decoder = encoding.GetDecoder();
        var characters = new char[encoding.GetMaxCharCount(bytes.Length)];
        var xml = new StringBuilder();

        void AppendDecoded(int start, int count, bool flush)
        {
            int length = decoder.GetChars(bytes, start, count, characters, 0, flush);
            if (length > _options.MaximumInputCharacters - xml.Length)
            {
                throw Error("InputLimitExceeded", "The draw.io XML exceeds the input character limit.");
            }
            xml.Append(characters, 0, length);
        }

        try
        {
            AppendDecoded(skip, prefixLength - skip, flush: false);
            int read;
            while ((read = source.Read(bytes, 0, bytes.Length)) != 0)
            {
                AppendDecoded(0, read, flush: false);
            }
            AppendDecoded(0, 0, flush: true);
        }
        catch (DecoderFallbackException e)
        {
            throw Error("InvalidXmlEncoding", "The draw.io stream contains invalid encoded text.", innerException: e);
        }
        return Read(xml.ToString());
    }

    private static (Encoding Encoding, int BomLength) DetectEncoding(byte[] prefix, int count)
    {
        if (count >= 4)
        {
            if (prefix[0] == 0xff && prefix[1] == 0xfe && prefix[2] == 0 && prefix[3] == 0)
                return (new UTF32Encoding(false, true, true), 4);
            if (prefix[0] == 0 && prefix[1] == 0 && prefix[2] == 0xfe && prefix[3] == 0xff)
                return (new UTF32Encoding(true, true, true), 4);
        }
        if (count >= 3 && prefix[0] == 0xef && prefix[1] == 0xbb && prefix[2] == 0xbf)
            return (StrictUtf8, 3);
        if (count >= 2 && prefix[0] == 0xff && prefix[1] == 0xfe)
            return (new UnicodeEncoding(false, true, true), 2);
        if (count >= 2 && prefix[0] == 0xfe && prefix[1] == 0xff)
            return (new UnicodeEncoding(true, true, true), 2);
        return (StrictUtf8, 0);
    }
}
