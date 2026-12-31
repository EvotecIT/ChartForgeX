using System;
using ChartForgeX.Core;
using ChartForgeX.Raster;

namespace ChartForgeX;

/// <summary>Dispatches one format request to the renderers a model has.</summary>
internal static class OutputRendering {
    internal static RenderedOutput Static(object source, OutputFormat format, RasterImageOptions? options, Func<string>? svg, Func<string>? html, Func<RgbaImage> image, Func<byte[]>? png = null) {
        if (format == OutputFormat.Svg && svg != null) return new RenderedOutput(format, svg());
        if (format == OutputFormat.Html && html != null) return new RenderedOutput(format, html());
        if (format == OutputFormat.Png && options == null && png != null) return new RenderedOutput(format, png());
        if (format.IsRasterImage()) return Pixels(image(), format, options);
        throw Unsupported(source, format);
    }

    internal static RenderedOutput Pixels(RgbaImage image, OutputFormat format, RasterImageOptions? options) =>
        new(format, stream => RasterImageEncoder.WriteTo(stream, image, format, options));

    internal static ArgumentException NotAnimated(OutputFormat format) => new("Animation settings apply to Gif and Apng, not " + format + ".", nameof(format));

    internal static NotSupportedException Unsupported(object source, OutputFormat format) {
        format.GetMediaType();
        return new NotSupportedException(source.GetType().Name + " has no " + format + " output.");
    }
}
