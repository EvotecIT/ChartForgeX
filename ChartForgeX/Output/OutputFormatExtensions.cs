using System;
using System.IO;

namespace ChartForgeX;

/// <summary>Maps output formats to file extensions and media types.</summary>
public static class OutputFormatExtensions {
    private static readonly string[][] Extensions = {
        new[] { ".svg" }, new[] { ".html", ".htm" }, new[] { ".png" }, new[] { ".jpg", ".jpeg" }, new[] { ".bmp" },
        new[] { ".ppm" }, new[] { ".tiff", ".tif" }, new[] { ".gif" }, new[] { ".apng" }, new[] { ".txt" }
    };

    private static readonly string[] MediaTypes = {
        "image/svg+xml", "text/html", "image/png", "image/jpeg", "image/bmp", "image/x-portable-pixmap", "image/tiff",
        "image/gif", "image/apng", "text/plain"
    };

    /// <summary>Gets the media type of the format, such as <c>image/png</c>.</summary>
    /// <param name="format">The output format.</param>
    /// <returns>The media type without parameters.</returns>
    public static string GetMediaType(this OutputFormat format) => MediaTypes[Index(format)];

    /// <summary>Gets the conventional file extension of the format, such as <c>.png</c>.</summary>
    /// <param name="format">The output format.</param>
    /// <returns>The lowercase extension with its leading dot.</returns>
    public static string GetFileExtension(this OutputFormat format) => Extensions[Index(format)][0];

    /// <summary>Determines whether the format holds pixels of one still image.</summary>
    /// <param name="format">The output format.</param>
    /// <returns>True for PNG, JPEG, BMP, PPM and TIFF.</returns>
    public static bool IsRasterImage(this OutputFormat format) => format >= OutputFormat.Png && format <= OutputFormat.Tiff;

    /// <summary>Resolves the format a file extension selects.</summary>
    /// <param name="pathOrExtension">A file path, or an extension with or without its leading dot.</param>
    /// <param name="format">The resolved format when the method returns true.</param>
    /// <returns>True when the extension is known.</returns>
    public static bool TryFromFileExtension(string? pathOrExtension, out OutputFormat format) {
        format = default;
        var extension = NormalizeExtension(pathOrExtension);
        if (extension.Length == 0) return false;
        for (var index = 0; index < Extensions.Length; index++) {
            if (Array.IndexOf(Extensions[index], extension) < 0) continue;
            format = (OutputFormat)index;
            return true;
        }
        return false;
    }

    /// <summary>Resolves the format a file extension selects.</summary>
    /// <param name="pathOrExtension">A file path, or an extension with or without its leading dot.</param>
    /// <returns>The resolved format.</returns>
    /// <exception cref="ArgumentException">The extension is missing or unknown.</exception>
    public static OutputFormat FromFileExtension(string pathOrExtension) {
        if (pathOrExtension == null) throw new ArgumentNullException(nameof(pathOrExtension));
        if (TryFromFileExtension(pathOrExtension, out var format)) return format;
        var extension = NormalizeExtension(pathOrExtension);
        throw new ArgumentException(extension.Length == 0
            ? "The output path needs a file extension that names its format."
            : "Unsupported output file extension '" + extension + "'.", nameof(pathOrExtension));
    }

    private static int Index(OutputFormat format) {
        var index = (int)format;
        if (index < 0 || index >= Extensions.Length) throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown output format.");
        return index;
    }

    private static string NormalizeExtension(string? pathOrExtension) {
        var value = pathOrExtension?.Trim() ?? string.Empty;
        if (value.Length == 0) return string.Empty;
        var bare = value.IndexOf('.') < 0 && value.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }) < 0;
        return (bare ? "." + value : Path.GetExtension(value)).ToLowerInvariant();
    }
}
