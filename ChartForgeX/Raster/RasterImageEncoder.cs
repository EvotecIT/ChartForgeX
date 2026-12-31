using System;
using System.IO;
using ChartForgeX.Core;

namespace ChartForgeX.Raster;

internal static class RasterImageEncoder {
    internal static void ThrowIfNull(Stream stream) {
        if (stream == null) throw new ArgumentNullException(nameof(stream));
    }

    internal static void ThrowIfUnsupported(OutputFormat format) {
        if (!format.IsRasterImage()) throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported raster image format.");
    }

    internal static byte[] Encode(RgbaImage image, OutputFormat format, RasterImageOptions? options = null) {
        switch (format) {
            case OutputFormat.Png:
                return PngWriter.WriteRgba(image, options);
            case OutputFormat.Jpeg:
                return JpegWriter.WriteRgba(image, options);
            case OutputFormat.Bmp:
                return BmpWriter.WriteRgba(image, options);
            case OutputFormat.Ppm:
                return PpmWriter.WriteRgba(image, options);
            case OutputFormat.Tiff:
                return TiffWriter.WriteRgba(image, options);
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported raster image format.");
        }
    }

    internal static void WriteTo(Stream stream, RgbaImage image, OutputFormat format, RasterImageOptions? options = null) {
        ThrowIfNull(stream);
        switch (format) {
            case OutputFormat.Png:
                var png = PngWriter.WriteRgba(image, options);
                stream.Write(png, 0, png.Length);
                break;
            case OutputFormat.Jpeg:
                JpegWriter.WriteRgba(stream, image, options);
                break;
            case OutputFormat.Bmp:
                BmpWriter.WriteRgba(stream, image, options);
                break;
            case OutputFormat.Ppm:
                PpmWriter.WriteRgba(stream, image, options);
                break;
            case OutputFormat.Tiff:
                TiffWriter.WriteRgba(stream, image, options);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported raster image format.");
        }
    }
}
