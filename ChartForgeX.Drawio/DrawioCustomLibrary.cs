using System;
using System.Collections.Generic;
using System.IO;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Drawio;

/// <summary>Contains the ordered entries of a draw.io editor custom shape palette.</summary>
/// <remarks>Palette entries are independent selections. Use <see cref="DrawioStencilLibrary"/> for named stencil registry sets.</remarks>
public sealed class DrawioCustomLibrary
{
    private readonly string _sourceXml;

    internal DrawioCustomLibrary(string? title, string? tags, List<DrawioCustomLibraryEntry> entries, string sourceXml)
    {
        Title = title;
        Tags = tags;
        Entries = entries.AsReadOnly();
        _sourceXml = sourceXml;
    }

    /// <summary>Gets the authored palette title, when present.</summary>
    public string? Title { get; }

    /// <summary>Gets the authored library-wide search tags, when present.</summary>
    public string? Tags { get; }

    /// <summary>Gets the library entries in editor order.</summary>
    public IReadOnlyList<DrawioCustomLibraryEntry> Entries { get; }

    /// <summary>Returns the original custom library XML, with any encoding declaration normalized for UTF-8 output.</summary>
    public string ToXml() => _sourceXml;

    /// <summary>Reads the metadata and payloads of a draw.io editor palette. Payloads are opened only when requested.</summary>
    /// <param name="xml">The complete mxlibrary XML document.</param>
    /// <param name="options">Optional bounds for reading the library and opening each selected entry.</param>
    /// <exception cref="DrawioImportException">The library is malformed or exceeds an input limit.</exception>
    public static DrawioCustomLibrary Parse(string xml, DrawioImportOptions? options = null)
    {
        if (xml == null) throw new ArgumentNullException(nameof(xml));
        return new DrawioXmlReader(Snapshot(options)).ReadCustomLibrary(xml);
    }

    /// <summary>Reads a draw.io editor palette stream. The caller retains ownership.</summary>
    /// <param name="stream">A readable UTF-8 stream, or XML with a supported byte-order mark.</param>
    /// <param name="options">Optional bounds for reading the library and opening each selected entry.</param>
    /// <exception cref="DrawioImportException">The library is malformed or exceeds an input limit.</exception>
    public static DrawioCustomLibrary Load(Stream stream, DrawioImportOptions? options = null)
    {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        return new DrawioXmlReader(Snapshot(options)).ReadCustomLibrary(stream);
    }

    private static DrawioImportOptions Snapshot(DrawioImportOptions? options) =>
        options == null ? new DrawioImportOptions() : new DrawioImportOptions
        {
            MaximumInputCharacters = options.MaximumInputCharacters,
            MaximumCarrierBytes = options.MaximumCarrierBytes,
            MaximumExpandedPageBytes = options.MaximumExpandedPageBytes,
            MaximumExpandedBytes = options.MaximumExpandedBytes,
            MaximumPages = options.MaximumPages,
            MaximumCells = options.MaximumCells,
            MaximumDepth = options.MaximumDepth
        };
}

/// <summary>Distinguishes a reusable diagram selection from an image entry in an editor palette.</summary>
public enum DrawioCustomLibraryEntryKind
{
    /// <summary>A native diagram model, which may contain inline vector stencils.</summary>
    Diagram,
    /// <summary>An image source supplied by the editor library.</summary>
    Image
}

/// <summary>Contains one custom palette item and its original payload.</summary>
public sealed class DrawioCustomLibraryEntry
{
    private readonly DrawioImportOptions _limits;

    internal DrawioCustomLibraryEntry(int index, DrawioCustomLibraryEntryKind kind, string source, double width, double height,
        string? title, string? tags, string? aspect, string? style, DrawioImportOptions limits)
    {
        Index = index;
        Kind = kind;
        Source = source;
        Width = width;
        Height = height;
        Title = title;
        Tags = tags;
        Aspect = aspect;
        Style = style;
        _limits = limits;
    }

    /// <summary>Gets the entry's zero-based position in editor order.</summary>
    public int Index { get; }

    /// <summary>Gets the kind of source supplied by the palette.</summary>
    public DrawioCustomLibraryEntryKind Kind { get; }

    /// <summary>Gets the original entry payload, as native or compressed diagram XML or an image source string.</summary>
    public string Source { get; }

    /// <summary>Gets the authored width in pixels.</summary>
    public double Width { get; }

    /// <summary>Gets the authored height in pixels.</summary>
    public double Height { get; }

    /// <summary>Gets the authored display title, when present.</summary>
    public string? Title { get; }

    /// <summary>Gets the entry's authored search tags, when present.</summary>
    public string? Tags { get; }

    /// <summary>Gets the authored aspect ratio policy, when present.</summary>
    public string? Aspect { get; }

    /// <summary>Gets the authored image-cell style, when present.</summary>
    public string? Style { get; }

    /// <summary>Loads the native diagram stored in this entry under the library's input limits.</summary>
    /// <exception cref="InvalidOperationException">The entry contains an image.</exception>
    /// <exception cref="DrawioImportException">The model is malformed or exceeds the import limits.</exception>
    public DrawioDocument LoadDiagram()
    {
        if (Kind != DrawioCustomLibraryEntryKind.Diagram)
            throw new InvalidOperationException("The selected draw.io library entry contains an image.");
        return new DrawioXmlReader(_limits).ReadCustomLibraryDiagram(Source);
    }

    /// <summary>Renders the first page of a diagram entry or the supported embedded image as a static visual.</summary>
    /// <param name="options">Optional diagram stencil and strict fidelity settings.</param>
    /// <returns>A preview artifact where supported, with any source fidelity diagnostics.</returns>
    public DrawioCustomLibraryPreview RenderPreview(DrawioRenderOptions? options = null)
    {
        if (Kind == DrawioCustomLibraryEntryKind.Image)
            return DrawioCustomLibraryImage.Render(this, _limits, options?.RequireLossless == true);

        var result = LoadDiagram().Pages[0].Render(options);
        return new DrawioCustomLibraryPreview(result.Artifact, result.Diagnostics);
    }
}

/// <summary>Contains a selected library entry's static preview and fidelity diagnostics.</summary>
public sealed class DrawioCustomLibraryPreview
{
    internal DrawioCustomLibraryPreview(VisualArtifact? artifact, IReadOnlyList<DrawioDiagnostic> diagnostics)
    {
        Artifact = artifact;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets the generated artifact if the selected entry has a supported preview.</summary>
    public VisualArtifact? Artifact { get; }

    /// <summary>Gets any fidelity warnings or omissions reported while rendering the preview.</summary>
    public IReadOnlyList<DrawioDiagnostic> Diagnostics { get; }
}
