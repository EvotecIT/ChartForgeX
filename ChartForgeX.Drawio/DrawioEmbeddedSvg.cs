using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace ChartForgeX.Drawio;

/// <summary>Handles the editable SVG root content attribute used by draw.io.</summary>
internal static class DrawioEmbeddedSvg
{
    internal static bool IsSvg(string localName, string namespaceName) =>
        localName == "svg" && (namespaceName.Length == 0 || namespaceName == "http://www.w3.org/2000/svg");

    internal static string ReadContent(string? attribute, DrawioImportOptions options)
    {
        var content = DrawioEmbeddedSource.RequireXmlLength(attribute ?? string.Empty, options);
        if (DrawioEmbeddedSource.IsUriEncoded(content))
        {
            var bytes = DrawioEmbeddedSource.Utf8.GetBytes(content);
            return DrawioEmbeddedSource.Decode(bytes, 0, bytes.Length, options, "InvalidSvgCarrier");
        }
        return content;
    }

    internal static string Write(string svg, string sourceXml, DrawioImportOptions options)
    {
        DrawioEmbeddedSource.RequireXmlLength(sourceXml, options);
        RequireCarrierLength(svg, options);
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = options.MaximumInputCharacters
        };

        try
        {
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            var root = document.Root;
            if (root == null || !IsSvg(root.Name.LocalName, root.Name.NamespaceName))
            {
                throw DrawioEmbeddedSource.Error("InvalidSvgCarrier", "The editable SVG must have an svg root element.");
            }
            root.SetAttributeValue("content", sourceXml);
            var editable = document.ToString(SaveOptions.DisableFormatting);
            RequireCarrierLength(editable, options);
            return editable;
        }
        catch (XmlException e)
        {
            throw DrawioEmbeddedSource.Error("InvalidSvgCarrier", "The SVG preview could not be annotated with draw.io source.", e);
        }
    }

    private static void RequireCarrierLength(string svg, DrawioImportOptions options)
    {
        if (svg.Length > options.MaximumInputCharacters || DrawioEmbeddedSource.Utf8.GetByteCount(svg) > options.MaximumCarrierBytes)
        {
            throw DrawioEmbeddedSource.Error("InputLimitExceeded", "The editable SVG exceeds the carrier input limit.");
        }
    }
}
