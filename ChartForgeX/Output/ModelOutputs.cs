using System;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;

// Every model renders itself through one instance method, so Render is available from PowerShell as well as C#.
namespace ChartForgeX.Core {
    public sealed partial class Chart : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, this.ToRgbaImage, this.ToPng);
    }

    public sealed partial class ChartGrid : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, this.ToRgbaImage, this.ToPng);
    }
}

namespace ChartForgeX.Raster {
    public readonly partial struct RgbaImage : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>GIF holds the image as its only frame.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) {
            var image = this;
            if (format == OutputFormat.Gif) return new RenderedOutput(format, stream => GifWriter.WriteRgba(stream, new[] { image }, 10, false));
            return OutputRendering.Static(this, format, options, null, null, () => image);
        }
    }
}

namespace ChartForgeX.Rendering {
    public sealed partial class PreparedVisual : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, ToSvg,
                () => VisualArtifacts.VisualArtifactRendering.WrapSvgPage(Accessibility.Name ?? string.Empty, ToSvg(), Accessibility.Language),
                () => ToRgbaImage(), () => ToPng());
    }
}

namespace ChartForgeX.Topology {
    public sealed partial class TopologyChart : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => Render(format, null, options);

        /// <summary>Renders the diagram with explicit render options.</summary>
        /// <param name="format">The format to render.</param>
        /// <param name="renderOptions">Layout, fit and appearance settings, or null for the chart's own defaults.</param>
        /// <param name="options">Encoding settings for raster formats; text formats ignore them.</param>
        /// <returns>The rendered content.</returns>
        public RenderedOutput Render(OutputFormat format, TopologyRenderOptions? renderOptions, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, () => this.ToSvg(renderOptions), () => this.ToHtml(renderOptions),
                () => this.ToRgbaImage(renderOptions), () => this.ToPng(renderOptions));
    }

    public sealed partial class PreparedTopology : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, ToSvg,
                () => VisualArtifacts.VisualArtifactRendering.WrapSvgPage(_title ?? string.Empty, ToSvg(), Visual.Accessibility.Language),
                ToRgbaImage, ToPng);
    }
}

namespace ChartForgeX.VisualArtifacts {
    public sealed partial class VisualArtifact : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>SVG output is a standalone file with its product fonts; use <see cref="VisualArtifactRendering.ToSvg(VisualArtifact)"/>
        /// for markup a host embeds.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => Render(format, null, options);

        /// <summary>Renders the artifact with explicit render options.</summary>
        /// <param name="format">The format to render.</param>
        /// <param name="renderOptions">Topology, sizing and raster settings, or null for the artifact's own defaults.</param>
        /// <param name="options">Encoding settings for raster formats, which replace those in <paramref name="renderOptions"/>.</param>
        /// <returns>The rendered content.</returns>
        public RenderedOutput Render(OutputFormat format, VisualArtifactRenderOptions? renderOptions, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options ?? (format == OutputFormat.Png ? null : renderOptions?.Raster),
                () => this.ToSvg(VisualArtifactRendering.StandaloneFile(renderOptions)), () => this.ToHtml(renderOptions),
                () => this.ToRgbaImage(renderOptions), () => this.ToPng(renderOptions));
    }

    public sealed partial class FlowArtifact : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml,
                () => Prepare(VisualExportRequest.ForFlow(this).Context).ToRgbaImage(), this.ToPng);
    }

    public sealed partial class SequenceArtifact : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml,
                () => SequencePreparedCompiler.PrepareDefault(this).ToRgbaImage(), this.ToPng);
    }
}

namespace ChartForgeX.VisualBlocks {
    public abstract partial class VisualBlock<TSelf> {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => VisualBlockOutput.Render(this, format, options);
    }

    /// <summary>Renders any visual block, so a custom <see cref="IVisualBlock"/> implements <see cref="IOutputSource.Render"/> in one line.</summary>
    public static class VisualBlockOutput {
        /// <summary>Renders the block through its own SVG and pixels.</summary>
        /// <param name="block">The block.</param>
        /// <param name="format">The format to render.</param>
        /// <param name="options">Encoding settings for raster formats; text formats ignore them.</param>
        /// <returns>The rendered content.</returns>
        public static RenderedOutput Render(IVisualBlock block, OutputFormat format, RasterImageOptions? options = null) {
            if (block == null) throw new ArgumentNullException(nameof(block));
            return OutputRendering.Static(block, format, options, block.ToSvg, block.ToHtml, block.ToRgbaImage, block.ToPng);
        }
    }
}
