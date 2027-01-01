using System;
using System.IO;
using System.Threading;
using ChartForgeX.Core;
using ChartForgeX.Raster;

namespace ChartForgeX.Stories {
    public sealed partial class VisualStory : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>SVG and HTML play the story, raster formats hold its completed state, GIF and APNG hold sampled frames, and text is the transcript.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => format switch {
            OutputFormat.Gif => new RenderedOutput(format, this.ToGif()),
            OutputFormat.Apng => new RenderedOutput(format, this.ToApng()),
            OutputFormat.Text => new RenderedOutput(format, this.ToTranscript()),
            _ => OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, CompletedImage, this.ToPng)
        };

        /// <summary>Renders the story as an animation with explicit sampling settings.</summary>
        /// <param name="format"><see cref="OutputFormat.Gif"/> or <see cref="OutputFormat.Apng"/>.</param>
        /// <param name="animation">The cadence, scale and timing of the frames.</param>
        /// <returns>The rendered content.</returns>
        public RenderedOutput Render(OutputFormat format, VisualStoryAnimationOptions? animation) => format switch {
            OutputFormat.Gif => new RenderedOutput(format, this.ToGif(animation)),
            OutputFormat.Apng => new RenderedOutput(format, this.ToApng(animation)),
            _ => throw OutputRendering.NotAnimated(format)
        };

        private RgbaImage CompletedImage() {
            var prepared = Prepare();
            return prepared.RenderAt(prepared.ContentDuration);
        }
    }

    public sealed partial class PreparedVisualStory : IOutputSource {
        /// <inheritdoc/>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => format switch {
            OutputFormat.Gif or OutputFormat.Apng => new RenderedOutput(format, stream => Save(stream, format, (VisualStoryFrameOptions?)null)),
            _ => OutputRendering.Static(this, format, options, () => ToAnimatedSvg(), () => ToHtml(), () => RenderAt(ContentDuration), () => ToPng())
        };

        /// <summary>Streams the sampled animation without holding every frame.</summary>
        /// <param name="stream">A writable stream, which stays open.</param>
        /// <param name="format"><see cref="OutputFormat.Gif"/> or <see cref="OutputFormat.Apng"/>.</param>
        /// <param name="frames">The cadence and scale of the frames, or null for the defaults.</param>
        /// <param name="cancellationToken">Stops the encoding.</param>
        public void Save(Stream stream, OutputFormat format, VisualStoryFrameOptions? frames, CancellationToken cancellationToken = default) {
            var animation = format switch {
                OutputFormat.Gif => RasterAnimationFormat.Gif,
                OutputFormat.Apng => RasterAnimationFormat.Apng,
                _ => throw OutputRendering.NotAnimated(format)
            };
            RasterAnimationEncoder.WriteTo(stream, FrameSource(animation, frames), animation,
                new RasterAnimationOptions { PlayCount = Playback.PlayCount }, cancellationToken);
        }
    }
}

namespace ChartForgeX.Terminal {
    public sealed partial class TerminalStory : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>SVG and HTML play the story, raster formats hold its completed state, GIF and APNG hold sampled frames, and text is the transcript.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => format switch {
            OutputFormat.Gif => new RenderedOutput(format, this.ToGif()),
            OutputFormat.Apng => new RenderedOutput(format, this.ToApng()),
            OutputFormat.Text => new RenderedOutput(format, this.ToTranscript()),
            _ => OutputRendering.Static(this, format, options, this.ToSvg, this.ToHtml, () => RasterImageDecoder.Decode(this.ToPng()), this.ToPng)
        };

        /// <summary>Renders the story as an animation with explicit sampling settings.</summary>
        /// <param name="format"><see cref="OutputFormat.Gif"/> or <see cref="OutputFormat.Apng"/>.</param>
        /// <param name="animation">The cadence, scale and timing of the frames.</param>
        /// <returns>The rendered content.</returns>
        public RenderedOutput Render(OutputFormat format, TerminalStoryAnimationOptions? animation) => format switch {
            OutputFormat.Gif => new RenderedOutput(format, this.ToGif(animation)),
            OutputFormat.Apng => new RenderedOutput(format, this.ToApng(animation)),
            _ => throw OutputRendering.NotAnimated(format)
        };
    }
}

namespace ChartForgeX.Topology {
    public sealed partial class TopologyMotionPresentation : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>SVG and HTML animate, raster formats hold the configured progress sample, and GIF and APNG hold sampled frames.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => format switch {
            OutputFormat.Gif => Animation(format, AnimatedRasterFormat.Gif),
            OutputFormat.Apng => Animation(format, AnimatedRasterFormat.Apng),
            _ => OutputRendering.Static(this, format, options, ToSvg, ToHtml, ToRgbaImage, ToPng)
        };

        private RenderedOutput Animation(OutputFormat format, AnimatedRasterFormat animation) {
            var frames = Frames(animation, out _);
            return new RenderedOutput(format, stream => AnimatedRasterEncoder.Write(stream, animation, frames));
        }
    }
}

namespace ChartForgeX.Motion {
    public sealed partial class VisualMotionPresentation : IOutputSource {
        /// <inheritdoc/>
        /// <remarks>SVG and HTML animate; raster formats hold the static visual.</remarks>
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) =>
            OutputRendering.Static(this, format, options, () => ToSvg(), ToHtml, ToRgbaImage, ToPng);
    }
}
