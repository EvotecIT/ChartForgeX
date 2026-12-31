using System.IO;
using ChartForgeX.Core;
using ChartForgeX.Raster;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX;

public static partial class ChartExtensions {

    /// <summary>
    /// Encodes RGBA pixels to PNG bytes.
    /// </summary>
    /// <param name="image">The image to encode.</param>
    /// <returns>A PNG image.</returns>
    public static byte[] ToPng(this RgbaImage image) => RasterImageEncoder.Encode(image, OutputFormat.Png);

    /// <summary>
    /// Encodes an RGBA image as PNG bytes using dependency-free raster options.
    /// </summary>
    public static byte[] ToPng(this RgbaImage image, RasterImageOptions? options) => RasterImageEncoder.Encode(image, OutputFormat.Png, options);
}
