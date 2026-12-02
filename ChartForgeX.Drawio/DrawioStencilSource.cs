using System;
using System.Xml.Linq;

namespace ChartForgeX.Drawio;

internal static class DrawioStencilSource
{
    private const string InlinePrefix = "stencil(";
    private const int MaximumInlineStyleCharacters = 65_536;
    private const int MaximumInlineExpandedBytes = 512 * 1024;

    internal static XElement ParseInline(string styleValue)
    {
        if (styleValue.Length > MaximumInlineStyleCharacters)
            throw new FormatException("The inline draw.io stencil exceeds the encoded size limit.");
        if (!styleValue.StartsWith(InlinePrefix, StringComparison.Ordinal) ||
            styleValue.Length <= InlinePrefix.Length + 1 || styleValue[styleValue.Length - 1] != ')')
            throw new FormatException("Expected a draw.io stencil with a compressed XML payload.");

        string payload = styleValue.Substring(InlinePrefix.Length, styleValue.Length - InlinePrefix.Length - 1);
        var root = DrawioXmlReader.ReadStencilDefinition(payload, MaximumInlineExpandedBytes, compressed: true);
        if (root.Name != "shape") throw new FormatException("An inline draw.io stencil must contain a shape root.");
        return root;
    }
}

internal sealed partial class DrawioXmlReader
{
    // Apply the same secure XML, strict DEFLATE, and URI decoding policies as compressed diagram pages.
    private const int MaximumStencilXmlDepth = 16;

    internal static XElement ReadStencilDefinition(string source, int maximumLength, bool compressed)
    {
        var reader = new DrawioXmlReader(new DrawioImportOptions
        {
            MaximumDepth = MaximumStencilXmlDepth,
            MaximumExpandedPageBytes = maximumLength,
            MaximumExpandedBytes = maximumLength
        });
        string xml = compressed ? reader.ExpandPage(source, "stencil") : source;
        return reader.ReadRoot(xml, maximumLength, null);
    }
}
