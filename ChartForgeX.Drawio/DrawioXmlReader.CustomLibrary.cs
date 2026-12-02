using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ChartForgeX.Core;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioXmlReader
{
    private const int MaximumLibraryEntries = 4096;

    internal DrawioCustomLibrary ReadCustomLibrary(Stream source)
    {
        var buffer = new byte[4096];
        int prefixLength = ReadPrefix(source, buffer);
        return ReadCustomLibrary(ReadXmlText(source, buffer, prefixLength).Xml);
    }

    internal DrawioCustomLibrary ReadCustomLibrary(string xml)
    {
        if (xml.Length > _options.MaximumInputCharacters)
            throw Error("InputLimitExceeded", "The draw.io library XML exceeds the input character limit.");
        var root = ReadRoot(xml, _options.MaximumInputCharacters, null);
        if (root.Name != "mxlibrary")
            throw Error("UnsupportedLibraryRoot", "Expected an mxlibrary root for a draw.io editor palette.");
        if (root.HasElements)
            throw Error("InvalidLibrary", "A draw.io library must contain a JSON array as XML text.");

        List<GeoJsonValue> values;
        try
        {
            var limits = new GeoJsonReadLimits(65_536, MaximumLibraryEntries, 128)
                .LimitDepth(Math.Min(_options.MaximumDepth, GeoJsonReadLimits.DefaultMaximumDepth))
                .RejectDuplicates();
            values = GeoJsonValue.Parse(root.Value, StringComparer.Ordinal, limits).AsArray("custom library entries");
        }
        catch (Exception e) when (e is ArgumentException || e is FormatException)
        {
            throw Error("InvalidLibrary", "The draw.io library contains invalid or oversized JSON.", innerException: e);
        }

        var entries = new List<DrawioCustomLibraryEntry>(values.Count);
        for (int i = 0; i < values.Count; i++)
        {
            entries.Add(ReadCustomLibraryEntry(values[i], i));
        }

        return new DrawioCustomLibrary((string?)root.Attribute("title"), (string?)root.Attribute("tags"),
            entries, DrawioSourceEncoding.NormalizeUtf8Declaration(xml));
    }

    internal DrawioDocument ReadCustomLibraryDiagram(string source)
    {
        // Embedded models use escaped XML or precisely the same compressed representation as a page.
        if (source.TrimStart().StartsWith("<", StringComparison.Ordinal)) return Read(source);
        return Read(ExpandPage(source, null));
    }

    private DrawioCustomLibraryEntry ReadCustomLibraryEntry(GeoJsonValue value, int index)
    {
        try
        {
            var fields = value.AsObject("custom library entry");
            string? xml = LibraryString(fields, "xml");
            string? image = LibraryString(fields, "data");
            if ((xml == null) == (image == null) || string.IsNullOrWhiteSpace(xml ?? image))
                throw new FormatException("Expected one non-empty xml or data payload.");

            var kind = xml != null ? DrawioCustomLibraryEntryKind.Diagram : DrawioCustomLibraryEntryKind.Image;
            return new DrawioCustomLibraryEntry(index, kind, xml ?? image!,
                LibraryDimension(fields, "w"), LibraryDimension(fields, "h"), LibraryString(fields, "title"),
                LibraryString(fields, "tags"), LibraryString(fields, "aspect"), LibraryString(fields, "style"), _options);
        }
        catch (Exception e) when (e is ArgumentException || e is FormatException)
        {
            string ordinal = (index + 1).ToString(CultureInfo.InvariantCulture);
            throw Error("InvalidLibraryEntry", "Invalid draw.io library entry " + ordinal + ". " + e.Message, innerException: e);
        }
    }

    private static string? LibraryString(Dictionary<string, GeoJsonValue> fields, string name) =>
        fields.TryGetValue(name, out var value) && !value.IsNull ? value.AsString(name) : null;

    private static double LibraryDimension(Dictionary<string, GeoJsonValue> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value)) throw new FormatException("Missing " + name + " dimension.");
        double result = value.AsNumber(name);
        if (result < 0 || double.IsNaN(result) || double.IsInfinity(result))
            throw new FormatException("Expected a finite nonnegative " + name + " dimension.");
        return result;
    }
}
