using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace ChartForgeX.Drawio;

/// <summary>Contains caller-supplied named stencil definitions from draw.io stencil XML.</summary>
public sealed class DrawioStencilLibrary
{
    private const int MaximumLibraryCharacters = 8 * 1024 * 1024;
    private const int MaximumNamedShapes = 4096;
    private const int MaximumNameLength = 256;
    private readonly Dictionary<string, XElement> _shapes;

    private DrawioStencilLibrary(Dictionary<string, XElement> shapes) => _shapes = shapes;

    /// <summary>Reads one shape, one named shape set, or a collection of shape sets.</summary>
    /// <param name="xml">The complete XML contents of a stencil definition or set.</param>
    /// <param name="namespacePrefix">An optional replacement for the package name in the XML.</param>
    /// <returns>A detached catalog keyed by lowercase registry names with spaces in shape names replaced by underscores.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xml"/> is null.</exception>
    /// <exception cref="FormatException">The stencil XML is malformed, exceeds the input limits, or contains invalid or duplicate names.</exception>
    public static DrawioStencilLibrary Parse(string xml, string? namespacePrefix = null)
    {
        if (xml == null) throw new ArgumentNullException(nameof(xml));
        if (xml.Length > MaximumLibraryCharacters)
            throw new FormatException("The draw.io stencil library exceeds the XML size limit.");

        if (namespacePrefix != null) ValidateName(namespacePrefix);
        var root = DrawioXmlReader.ReadStencilDefinition(xml, MaximumLibraryCharacters, compressed: false);
        var shapes = new Dictionary<string, XElement>(StringComparer.Ordinal);
        if (root.Name == "shape")
        {
            Register(root, namespacePrefix, shapes);
        }
        else if (root.Name == "shapes")
        {
            RegisterSet(root, namespacePrefix, shapes);
        }
        else if (root.Name == "stencils")
        {
            foreach (var set in root.Elements())
            {
                if (set.Name != "shapes")
                    throw new FormatException("A draw.io stencil collection must contain shape sets.");
                RegisterSet(set, namespacePrefix, shapes);
            }
        }
        else
        {
            throw new FormatException("Expected a draw.io shape, shapes, or stencils root.");
        }

        if (shapes.Count == 0) throw new FormatException("The draw.io stencil library contains no named shapes.");
        return new DrawioStencilLibrary(shapes);
    }

    // The catalog owns its XML tree. The stencil interpreter only reads each definition.
    internal XElement? Find(string name) => _shapes.TryGetValue(name, out var shape) ? shape : null;

    private static void RegisterSet(XElement set, string? namespacePrefix, Dictionary<string, XElement> shapes)
    {
        string? prefix = namespacePrefix ?? (string?)set.Attribute("name");
        if (prefix != null) ValidateName(prefix);
        foreach (var shape in set.Elements())
        {
            if (shape.Name != "shape")
                throw new FormatException("A draw.io stencil set must contain shape elements.");
            Register(shape, prefix, shapes);
        }
    }

    private static void Register(XElement shape, string? prefix, Dictionary<string, XElement> shapes)
    {
        string? name = (string?)shape.Attribute("name");
        ValidateName(name);
        if (shapes.Count >= MaximumNamedShapes)
            throw new FormatException("The draw.io stencil library exceeds the shape count limit.");

        // The draw.io registry normalizes registration keys, while style lookup uses the exact key.
        string normalizedName = name!.Replace(' ', '_').ToLowerInvariant();
        string key = prefix == null ? normalizedName : prefix.ToLowerInvariant() + "." + normalizedName;
        if (key.Length > MaximumNameLength)
            throw new FormatException("A draw.io stencil registry name exceeds the name length limit.");
        if (shapes.ContainsKey(key))
            throw new FormatException("The draw.io stencil library contains a duplicate registry name.");
        shapes.Add(key, shape);
    }

    private static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name!.Length > MaximumNameLength)
            throw new FormatException("A draw.io stencil or package name is empty or exceeds the name length limit.");
    }
}
