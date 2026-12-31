using ChartForgeX.Core;

namespace ChartForgeX;

/// <summary>A model that renders itself into a file format. <see cref="OutputExtensions"/> adds <c>Save</c> on top.</summary>
public interface IOutputSource {
    /// <summary>Renders the model with its own defaults.</summary>
    /// <param name="format">The format to render.</param>
    /// <param name="options">Encoding settings for raster formats; text formats ignore them.</param>
    /// <returns>The rendered content.</returns>
    /// <exception cref="System.NotSupportedException">The model has no output in this format.</exception>
    RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null);
}
