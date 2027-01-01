using System;
using System.IO;
using ChartForgeX.Core;

namespace ChartForgeX;

/// <summary>Saves any ChartForgeX model to a file or stream.</summary>
public static class OutputExtensions {
    /// <summary>Saves the model in the format its file extension names.</summary>
    /// <param name="source">The model to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    /// <exception cref="ArgumentException">The extension is missing or unknown.</exception>
    public static void Save(this IOutputSource source, string path, RasterImageOptions? options = null) =>
        source.Save(path, OutputFormatExtensions.FromFileExtension(path), options);

    /// <summary>Saves the model in an explicit format, whatever the file is called.</summary>
    /// <param name="source">The model to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    public static void Save(this IOutputSource source, string path, OutputFormat format, RasterImageOptions? options = null) {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (path == null) throw new ArgumentNullException(nameof(path));
        source.Render(format, options).Save(path);
    }

    /// <summary>Writes the model to a stream and leaves the stream open.</summary>
    /// <param name="source">The model to render.</param>
    /// <param name="stream">A writable stream.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    public static void Save(this IOutputSource source, Stream stream, OutputFormat format, RasterImageOptions? options = null) {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (stream == null) throw new ArgumentNullException(nameof(stream));
        source.Render(format, options).Save(stream);
    }
}
