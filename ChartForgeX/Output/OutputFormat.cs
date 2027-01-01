namespace ChartForgeX;

/// <summary>Names every file format ChartForgeX and its add-on packages write.</summary>
/// <remarks>A model supports the formats that make sense for it: static visuals write everything up to <see cref="Tiff"/>,
/// pixels write the raster formats, and stories and topology motion add animation. Asking for another format throws
/// <see cref="System.NotSupportedException"/>.</remarks>
public enum OutputFormat {
    /// <summary>Scalable vector graphics.</summary>
    Svg,
    /// <summary>A complete HTML document.</summary>
    Html,
    /// <summary>Portable Network Graphics with RGBA alpha.</summary>
    Png,
    /// <summary>Baseline JPEG flattened against the configured raster background.</summary>
    Jpeg,
    /// <summary>Uncompressed 24-bit BMP.</summary>
    Bmp,
    /// <summary>Binary P6 portable pixmap.</summary>
    Ppm,
    /// <summary>Baseline uncompressed RGB TIFF.</summary>
    Tiff,
    /// <summary>GIF with adaptive or exact palettes, binary transparency and centisecond timing.</summary>
    Gif,
    /// <summary>Animated PNG with lossless RGBA pixels and rational frame timing.</summary>
    Apng,
    /// <summary>A plain-text transcript.</summary>
    Text
}
