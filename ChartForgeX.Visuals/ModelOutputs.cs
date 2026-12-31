using ChartForgeX.Core;
using ChartForgeX.Raster;

namespace ChartForgeX.Composition {
    public sealed partial class VisualCanvas : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, this.ToRgbaImage, this.ToPng);
    }

    public sealed partial class ImageComposition : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => ToRgbaImage().Render(format, options);
    }
}

namespace ChartForgeX.VisualBlocks {
    public sealed partial class VisualGrid : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, this.ToRgbaImage, this.ToPng);
    }
}
