using System.IO;

namespace ChartForgeX.VisualArtifacts;

public static partial class VisualArtifactRendering {
    /// <summary>Saves the artifact with explicit render options, in the format the file extension names.</summary>
    /// <param name="artifact">The artifact to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="renderOptions">Topology, sizing and raster settings.</param>
    public static void Save(this VisualArtifact artifact, string path, VisualArtifactRenderOptions? renderOptions) =>
        artifact.Render(OutputFormatExtensions.FromFileExtension(path), renderOptions).Save(path);

    /// <summary>Saves the artifact with explicit render options in an explicit format.</summary>
    /// <param name="artifact">The artifact to render.</param>
    /// <param name="path">The file to create or replace. Its folder is created when needed.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="renderOptions">Topology, sizing and raster settings.</param>
    public static void Save(this VisualArtifact artifact, string path, OutputFormat format, VisualArtifactRenderOptions? renderOptions) =>
        artifact.Render(format, renderOptions).Save(path);

    /// <summary>Writes the artifact with explicit render options to a stream and leaves the stream open.</summary>
    /// <param name="artifact">The artifact to render.</param>
    /// <param name="stream">A writable stream.</param>
    /// <param name="format">The format to write.</param>
    /// <param name="renderOptions">Topology, sizing and raster settings.</param>
    public static void Save(this VisualArtifact artifact, Stream stream, OutputFormat format, VisualArtifactRenderOptions? renderOptions) =>
        artifact.Render(format, renderOptions).Save(stream);
}
