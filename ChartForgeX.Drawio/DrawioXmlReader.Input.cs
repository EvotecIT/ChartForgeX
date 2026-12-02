using System.IO;
using System.Text;
using System.Xml;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    internal DrawioDocument Read(Stream source)
    {
        var bytes = new byte[4096];
        int prefixLength = ReadPrefix(source, bytes);

        if (DrawioEmbeddedPng.HasSignature(bytes, prefixLength))
        {
            return ReadPng(source, bytes, prefixLength);
        }

        var (xml, streamByteLength) = ReadXmlText(source, bytes, prefixLength);
        return ReadXml(xml, streamByteLength);
    }

    private static int ReadPrefix(Stream source, byte[] bytes)
    {
        int prefixLength = 0;
        const int signatureLength = 8;
        while (prefixLength < signatureLength)
        {
            int read = source.Read(bytes, prefixLength, signatureLength - prefixLength);
            if (read == 0) break;
            prefixLength += read;
        }
        return prefixLength;
    }

    private (string Xml, long ByteLength) ReadXmlText(Stream source, byte[] bytes, int prefixLength)
    {
        // StreamReader's BOM detection replaces a strict decoder with replacement fallback.
        var (encoding, skip) = DetectEncoding(bytes, prefixLength);
        var decoder = encoding.GetDecoder();
        var characters = new char[encoding.GetMaxCharCount(bytes.Length)];
        var xml = new StringBuilder();
        long streamByteLength = prefixLength;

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
                streamByteLength += read;
                AppendDecoded(0, read, flush: false);
            }
            AppendDecoded(0, 0, flush: true);
        }
        catch (DecoderFallbackException e)
        {
            throw Error("InvalidXmlEncoding", "The draw.io stream contains invalid encoded text.", innerException: e);
        }
        return (xml.ToString(), streamByteLength);
    }

    private DrawioDocument ReadPng(Stream source, byte[] buffer, int prefixLength)
    {
        if (prefixLength > _options.MaximumCarrierBytes)
        {
            throw Error("InputLimitExceeded", "The draw.io PNG exceeds the carrier byte limit.");
        }

        using var png = new MemoryStream();
        png.Write(buffer, 0, prefixLength);
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (read > _options.MaximumCarrierBytes - png.Length)
            {
                throw Error("InputLimitExceeded", "The draw.io PNG exceeds the carrier byte limit.");
            }
            png.Write(buffer, 0, read);
        }
        return Read(DrawioEmbeddedPng.Read(png.ToArray(), _options));
    }

    private string? ReadSvgSourceIfPresent(string xml, long byteLength)
    {
        // Desktop includes an SVG doctype. Ignore it only while inspecting the carrier;
        // the extracted drawing and ordinary draw.io XML still prohibit DTDs.
        var settings = CreateXmlSettings(_options.MaximumInputCharacters, DtdProcessing.Ignore);
        bool svg = false;
        try
        {
            using var reader = XmlReader.Create(new StringReader(xml), settings);
            svg = reader.MoveToContent() == XmlNodeType.Element &&
                DrawioEmbeddedSvg.IsSvg(reader.LocalName, reader.NamespaceURI);
            if (!svg)
            {
                return null;
            }

            if (byteLength > _options.MaximumCarrierBytes)
            {
                throw Error("InputLimitExceeded", "The draw.io SVG exceeds the carrier byte limit.");
            }
            string? content = reader.GetAttribute("content");
            while (reader.Read())
            {
                if (reader.Depth > _options.MaximumDepth)
                {
                    throw Error("XmlDepthExceeded", "The draw.io SVG exceeds the nesting limit.");
                }
            }
            return DrawioEmbeddedSvg.ReadContent(content, _options);
        }
        catch (XmlException e)
        {
            if (svg) throw Error("InvalidSvgCarrier", "Invalid draw.io SVG. " + e.Message, innerException: e);
            throw Error("InvalidXml", "Invalid draw.io XML. " + e.Message, innerException: e);
        }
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
