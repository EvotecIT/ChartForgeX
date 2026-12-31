using System.IO;
using ChartForgeX.Core;

namespace ChartForgeX.Topology;

public static partial class TopologyChartExtensions {
    /// <summary>Saves the diagram with explicit render options, in the format the file extension names.</summary>
    /// <param name="chart">The topology chart to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="renderOptions">Layout, fit and appearance settings.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    public static void Save(this TopologyChart chart, string path, TopologyRenderOptions? renderOptions, RasterImageOptions? options = null) =>
        chart.Render(OutputFormatExtensions.FromFileExtension(path), renderOptions, options).Save(path);

    /// <summary>Saves the diagram with explicit render options in an explicit format.</summary>
    /// <param name="chart">The topology chart to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="renderOptions">Layout, fit and appearance settings.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    public static void Save(this TopologyChart chart, string path, OutputFormat format, TopologyRenderOptions? renderOptions, RasterImageOptions? options = null) =>
        chart.Render(format, renderOptions, options).Save(path);

    /// <summary>Writes the diagram with explicit render options to a stream and leaves the stream open.</summary>
    /// <param name="chart">The topology chart to render.</param>
    /// <param name="stream">A writable stream.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="renderOptions">Layout, fit and appearance settings.</param>
    /// <param name="options">Encoding settings for raster formats.</param>
    public static void Save(this TopologyChart chart, Stream stream, OutputFormat format, TopologyRenderOptions? renderOptions, RasterImageOptions? options = null) =>
        chart.Render(format, renderOptions, options).Save(stream);
}
