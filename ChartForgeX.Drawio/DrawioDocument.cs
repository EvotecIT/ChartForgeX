using System;
using System.Collections.Generic;
using System.IO;

namespace ChartForgeX.Drawio;

/// <summary>A draw.io source document with pages in authored order.</summary>
public sealed class DrawioDocument
{
    internal DrawioDocument(List<DrawioPage> pages)
    {
        Pages = pages.AsReadOnly();
    }

    /// <summary>The pages in source order. Cell IDs are scoped to a page.</summary>
    public IReadOnlyList<DrawioPage> Pages { get; }

    /// <summary>Reads draw.io XML, including plain and compressed pages.</summary>
    /// <param name="xml">An mxfile document or a standalone mxGraphModel.</param>
    /// <param name="options">Optional input and decompression limits.</param>
    /// <exception cref="DrawioImportException">The input was malformed or exceeded a resource limit.</exception>
    public static DrawioDocument Parse(string xml, DrawioImportOptions? options = null)
    {
        if (xml == null) throw new ArgumentNullException(nameof(xml));
        return new DrawioXmlReader(options ?? new DrawioImportOptions()).Read(xml);
    }

    /// <summary>Reads a UTF-8 draw.io source or an XML stream with a supported byte-order mark.</summary>
    /// <param name="stream">A readable stream. The caller retains ownership.</param>
    /// <param name="options">Optional input and decompression limits.</param>
    /// <exception cref="DrawioImportException">The input was malformed or exceeded a resource limit.</exception>
    public static DrawioDocument Load(Stream stream, DrawioImportOptions? options = null)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        var parser = new DrawioXmlReader(options ?? new DrawioImportOptions());
        return parser.Read(stream);
    }
}

/// <summary>An authored draw.io page that can be rendered independently.</summary>
public sealed class DrawioPage
{
    internal DrawioPage(
        string id,
        string name,
        string rootId,
        string? background,
        List<DrawioCell> cells,
        List<DrawioDiagnostic> importDiagnostics)
    {
        Id = id;
        Name = name;
        RootId = rootId;
        Background = background;
        Cells = cells.AsReadOnly();
        ImportDiagnostics = importDiagnostics.AsReadOnly();
    }

    /// <summary>The source page ID, or a generated ID if absent.</summary>
    public string Id { get; }

    /// <summary>The source page name, or a generated name if absent.</summary>
    public string Name { get; }

    internal string RootId { get; }
    internal string? Background { get; }
    internal IReadOnlyList<DrawioCell> Cells { get; }
    internal IReadOnlyList<DrawioDiagnostic> ImportDiagnostics { get; }

    /// <summary>Projects this page to a prepared topology and static visual artifact.</summary>
    /// <param name="options">Optional rendering and fidelity policy.</param>
    public DrawioPageRenderResult Render(DrawioRenderOptions? options = null) =>
        DrawioPageRenderer.Render(this, options);
}
