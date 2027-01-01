using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ChartForgeX.Drawio;

/// <summary>A draw.io source document with pages in authored order.</summary>
public sealed class DrawioDocument
{
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly string _sourceXml;

    internal DrawioDocument(List<DrawioPage> pages, string sourceXml)
    {
        Pages = pages.AsReadOnly();
        _sourceXml = sourceXml;
    }

    /// <summary>The pages in source order. Cell IDs are scoped to a page.</summary>
    public IReadOnlyList<DrawioPage> Pages { get; }

    /// <summary>Returns the original draw.io XML, with any encoding declaration normalized for UTF-8 output.</summary>
    /// <remarks>The source retains every page and its native metadata, including features that the renderer cannot project.</remarks>
    public string ToXml() => _sourceXml;

    /// <summary>Writes the native draw.io source as UTF-8. The caller retains ownership of the stream.</summary>
    /// <param name="stream">A writable stream.</param>
    public void Save(Stream stream)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        using var writer = new StreamWriter(stream, Utf8, 4096, leaveOpen: true);
        writer.Write(_sourceXml);
    }

    /// <summary>Saves the native draw.io source as a UTF-8 file, creating its folder when needed. A finished file in the same folder replaces
    /// an existing one, so a program that has the old diagram open keeps reading it.</summary>
    /// <param name="path">The destination file path.</param>
    public void Save(string path)
    {
        if (path == null) throw new ArgumentNullException(nameof(path));
        var target = Path.GetFullPath(path);
        if (Path.GetFileName(target).Length == 0) throw new ArgumentException("Expected a file path.", nameof(path));
        var folder = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, "." + Guid.NewGuid().ToString("N") + ".drawio.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) Save(stream);
            if (File.Exists(target)) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Reads draw.io XML, including plain and compressed pages.</summary>
    /// <param name="xml">An mxfile document or a standalone mxGraphModel.</param>
    /// <param name="options">Optional input and decompression limits.</param>
    /// <exception cref="DrawioImportException">The input was malformed or exceeded a resource limit.</exception>
    public static DrawioDocument Parse(string xml, DrawioImportOptions? options = null)
    {
        if (xml == null) throw new ArgumentNullException(nameof(xml));
        return new DrawioXmlReader(options ?? new DrawioImportOptions()).Read(xml);
    }

    /// <summary>Reads native draw.io XML or an SVG or PNG export carrying draw.io source.</summary>
    /// <remarks>Formats are detected by content. XML is read as UTF-8 unless a supported byte-order mark is present.</remarks>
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
        List<DrawioDiagnostic> importDiagnostics,
        string sourceXml)
    {
        SourceXml = sourceXml;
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

    internal string SourceXml { get; }
    internal string RootId { get; }
    internal string? Background { get; }
    internal IReadOnlyList<DrawioCell> Cells { get; }
    internal IReadOnlyList<DrawioDiagnostic> ImportDiagnostics { get; }

    /// <summary>Projects this page to a prepared topology and static visual artifact.</summary>
    /// <param name="options">Optional rendering and fidelity policy.</param>
    /// <exception cref="DrawioImportException">The page exceeds a rendering limit. The diagnostic code is <c>RenderLimitExceeded</c>.</exception>
    /// <exception cref="DrawioFidelityException"><see cref="DrawioRenderOptions.RequireLossless"/> is set and the projection omits or approximates visible content.</exception>
    /// <exception cref="ArgumentOutOfRangeException">More than 32 stencil libraries were supplied.</exception>
    /// <exception cref="ArgumentException">The stencil library list contains null.</exception>
    public DrawioPageRenderResult Render(DrawioRenderOptions? options = null) =>
        DrawioPageRenderer.Render(this, options);
}
