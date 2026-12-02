using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using ChartForgeX.Diagnostics;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    private readonly DrawioImportOptions _options;
    private int _cellCount;
    private int _expandedBytes;

    internal DrawioXmlReader(DrawioImportOptions options)
    {
        options.Validate();
        _options = options;
    }

    internal DrawioDocument Read(string xml) => ReadXml(xml, null);

    private DrawioDocument ReadXml(string xml, long? streamByteLength)
    {
        if (xml.Length > _options.MaximumInputCharacters)
        {
            throw Error("InputLimitExceeded", "The draw.io XML exceeds the input character limit.");
        }
        if (streamByteLength is long byteLength && ReadSvgSourceIfPresent(xml, byteLength) is string embedded)
        {
            return Read(embedded);
        }

        var root = ReadRoot(xml, _options.MaximumInputCharacters, null);
        string sourceXml = DrawioSourceEncoding.NormalizeUtf8Declaration(xml);
        if (root.Name == "mxGraphModel")
        {
            return new DrawioDocument(new List<DrawioPage> { ReadPage(root, "page-1", "Page 1", sourceXml) }, sourceXml);
        }
        if (root.Name != "mxfile")
        {
            throw Error("UnsupportedRoot", "Expected an mxfile or mxGraphModel draw.io root.");
        }

        var elements = root.Elements("diagram").Take(_options.MaximumPages).ToList();
        if (elements.Count == 0)
        {
            throw Error("MissingPages", "The draw.io document has no diagram pages.");
        }
        if (root.Elements("diagram").Skip(elements.Count).Any())
        {
            throw Error("PageLimitExceeded", "The draw.io document exceeds the page limit.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in elements)
        {
            var id = ReadIdentifier(element, "id");
            if (id != null && !ids.Add(id))
            {
                throw Error("DuplicatePageId", "The draw.io page ID is duplicated.", id);
            }
        }

        var pages = new List<DrawioPage>(elements.Count);
        for (int i = 0; i < elements.Count; i++)
        {
            var element = elements[i];
            string ordinal = (i + 1).ToString(CultureInfo.InvariantCulture);
            string id = ReadIdentifier(element, "id") ?? GeneratePageId(ids, ordinal);
            string name = ReadIdentifier(element, "name") ?? "Page " + ordinal;
            pages.Add(ReadPage(ReadModel(element, id), id, name, sourceXml));
        }
        return new DrawioDocument(pages, sourceXml);
    }

    private XElement ReadModel(XElement diagram, string pageId)
    {
        var model = diagram.Elements().FirstOrDefault();
        if (model != null)
        {
            if (model.Name != "mxGraphModel" || model.ElementsAfterSelf().Any() ||
                diagram.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
            {
                throw Error("InvalidPage", "The page must contain one mxGraphModel or compressed page text.", pageId);
            }
            return model;
        }

        string data = diagram.Value;
        if (string.IsNullOrWhiteSpace(data))
        {
            // The editor treats an empty diagram element as a blank page.
            return new XElement("mxGraphModel", new XElement("root",
                new XElement("mxCell", new XAttribute("id", "0")),
                new XElement("mxCell", new XAttribute("id", "1"), new XAttribute("parent", "0"))));
        }

        model = ReadRoot(ExpandPage(data, pageId), _options.MaximumExpandedPageBytes, pageId);
        if (model.Name != "mxGraphModel")
        {
            throw Error("InvalidPage", "A compressed draw.io page must contain an mxGraphModel.", pageId);
        }
        return model;
    }

    private XElement ReadRoot(string xml, int maxCharacters, string? pageId)
    {
        var settings = CreateXmlSettings(maxCharacters);

        try
        {
            // Reject excessive nesting before materializing the XML tree.
            using (var scan = XmlReader.Create(new StringReader(xml), settings))
            {
                while (scan.Read())
                {
                    if (scan.Depth > _options.MaximumDepth)
                    {
                        throw Error("XmlDepthExceeded", "The draw.io XML exceeds the nesting limit.", pageId);
                    }
                }
            }

            using var reader = XmlReader.Create(new StringReader(xml), settings);
            return XDocument.Load(reader).Root!;
        }
        catch (XmlException e)
        {
            throw Error("InvalidXml", "Invalid draw.io XML. " + e.Message, pageId, innerException: e);
        }
    }

    private static XmlReaderSettings CreateXmlSettings(int maxCharacters, DtdProcessing dtdProcessing = DtdProcessing.Prohibit) =>
        new XmlReaderSettings
        {
            DtdProcessing = dtdProcessing,
            XmlResolver = null,
            MaxCharactersInDocument = maxCharacters
        };

    private static string GeneratePageId(HashSet<string> ids, string ordinal)
    {
        string id = "page-" + ordinal;
        for (int suffix = 2; !ids.Add(id); suffix++)
        {
            id = "page-" + ordinal + "-" + suffix.ToString(CultureInfo.InvariantCulture);
        }
        return id;
    }

    private static string? ReadIdentifier(XElement element, string name)
    {
        var value = (string?)element.Attribute(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static DrawioImportException Error(
        string code,
        string message,
        string? pageId = null,
        string? cellId = null,
        Exception? innerException = null) =>
        new DrawioImportException(
            new DrawioDiagnostic(code, message, VisualDiagnosticSeverity.Error, pageId, cellId),
            innerException);
}
