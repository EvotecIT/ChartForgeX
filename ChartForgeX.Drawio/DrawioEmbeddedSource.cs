using System;
using System.Text;
using ChartForgeX.Diagnostics;

namespace ChartForgeX.Drawio;

/// <summary>Decodes inert diagram text carried by an image.</summary>
internal static class DrawioEmbeddedSource
{
    internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

    internal static string Decode(byte[] data, int offset, int length, DrawioImportOptions options, string invalidCode, bool formUrlEncoding = false)
    {
        int position = offset;
        int end = offset + length;
        while (position < end && IsEncodedSpace((char)data[position], formUrlEncoding)) position++;
        bool encoded = position < end && data[position] == '%';
        // Two layers can each use three bytes per escape, and UTF-8 needs at most
        // three bytes per UTF-16 code unit. Larger metadata cannot fit even after decoding.
        if (encoded && length > 27L * options.MaximumInputCharacters) throw InputLimit();

        string source;
        try
        {
            if (encoded)
            {
                source = DecodeUriLayer(data, offset, length, formUrlEncoding);
                // Some legacy carriers escaped their already escaped XML a second time.
                if (IsUriEncoded(source, formUrlEncoding))
                {
                    var secondLayer = Utf8.GetBytes(source);
                    source = DecodeUriLayer(secondLayer, 0, secondLayer.Length, formUrlEncoding);
                }
            }
            else
            {
                if (Utf8.GetCharCount(data, offset, length) > options.MaximumInputCharacters) throw InputLimit();
                source = Utf8.GetString(data, offset, length);
            }
        }
        catch (Exception e) when ((e is FormatException && e is not DrawioImportException) || e is DecoderFallbackException)
        {
            throw Error(invalidCode, "The image contains invalid encoded draw.io source.", e);
        }
        return RequireXmlLength(source, options);
    }

    internal static bool IsUriEncoded(string source, bool formUrlEncoding = false)
    {
        int position = 0;
        while (position < source.Length && IsEncodedSpace(source[position], formUrlEncoding)) position++;
        return position < source.Length && source[position] == '%';
    }

    private static string DecodeUriLayer(byte[] data, int offset, int length, bool formUrlEncoding)
    {
        // URI decoding compacts the bytes in place. Keep the caller's image intact.
        var encoded = new byte[length];
        Buffer.BlockCopy(data, offset, encoded, 0, length);
        if (formUrlEncoding)
        {
            for (int i = 0; i < length; i++)
            {
                if (encoded[i] == '+') encoded[i] = (byte)' ';
            }
        }
        return DrawioXmlReader.DecodeUriComponent(encoded, length);
    }

    internal static string RequireXmlLength(string source, DrawioImportOptions options)
    {
        if (source.Length > options.MaximumInputCharacters)
        {
            throw InputLimit();
        }
        if (string.IsNullOrWhiteSpace(source))
        {
            throw Error("MissingEmbeddedDiagram", "The image contains no embedded draw.io diagram.");
        }
        return source;
    }

    internal static DrawioImportException Error(string code, string message, Exception? inner = null) =>
        new DrawioImportException(new DrawioDiagnostic(code, message, VisualDiagnosticSeverity.Error, null, null), inner);

    private static DrawioImportException InputLimit() =>
        Error("InputLimitExceeded", "The embedded draw.io XML exceeds the input character limit.");

    private static bool IsEncodedSpace(char value, bool formUrlEncoding) =>
        value == ' ' || value == '\t' || value == '\r' || value == '\n' || (formUrlEncoding && value == '+');
}
