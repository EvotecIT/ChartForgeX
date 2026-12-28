using ChartForgeX.Rendering;
using System;
using System.Globalization;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.Core;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Provides ChartForgeX rendering adapters for parsed Mermaid Wardley maps.
/// </summary>
public static class MermaidWardleyRendering {
    /// <summary>
    /// Converts a Mermaid Wardley document into a reusable Wardley map block.
    /// </summary>
    public static WardleyMapBlock ToWardleyMapBlock(this MermaidWardleyDocument document, MermaidWardleyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidWardleyRenderOptions();
        var block = WardleyMapBlock.Create()
            .Title(ResolveTitle(document, options))
            .Subtitle(MermaidHeading.Subtitle(options.Subtitle))
            .Size(ResolveWidth(document, options), ResolveHeight(document, options))
            .Padding(document.Configuration.Wardley?.Padding ?? options.Padding);

        block.ShowGrid = document.Configuration.Wardley?.ShowGrid ?? false;
        block.Stages(document.Stages.Count > 0 ? document.Stages : new[] { "Genesis", "Custom Built", "Product", "Commodity" });
        if (document.Stages.Count > 0) {
            if (document.StageBoundaries.Count == document.Stages.Count) block.StageBoundaries(document.StageBoundaries);
            else {
                var equal = new double[document.Stages.Count]; for (var index = 0; index < equal.Length; index++) equal[index] = (double)(index + 1) / equal.Length;
                block.StageBoundaries(equal);
            }
        }
        foreach (var node in document.Nodes) {
            var mapped = block.AddNode(node.Id, node.Id, node.Visibility, node.Evolution, node.Kind);
            mapped.Inertia = node.Inertia;
            mapped.Strategy = node.Strategy;
            mapped.LabelOffsetX = node.LabelOffsetX;
            mapped.LabelOffsetY = node.LabelOffsetY;
        }

        foreach (var link in document.Links) block.AddLink(link.From, link.To, link.Label, link.Dashed, link.Flow);
        foreach (var evolution in document.Evolutions) block.AddEvolution(evolution.NodeId, evolution.TargetEvolution);
        foreach (var note in document.Notes) block.AddNote(note.Text, note.Visibility, note.Evolution);
        foreach (var annotation in document.Annotations) block.AddAnnotation(annotation.Number, annotation.Text, annotation.Visibility, annotation.Evolution);
        if (document.AnnotationsBox != null) block.AnnotationsBox(document.AnnotationsBox.Visibility, document.AnnotationsBox.Evolution);
        foreach (var marker in document.Markers) block.AddMarker(marker.Label, marker.Visibility, marker.Evolution, marker.Kind);
        foreach (var pipeline in document.Pipelines) {
            var mapped = block.AddPipeline(pipeline.ParentId);
            // Source grammar defines solid pipeline rails and increasing-evolution internal links.
            mapped.Outline = new ChartStrokeStyle(dash: Array.Empty<double>()); mapped.ShowEvolutionLinks = true;
            foreach (var component in pipeline.Components) {
                var child = mapped.AddComponent(pipeline.ParentId + "_" + component.Label, component.Label, component.Evolution);
                child.LabelOffsetX = component.LabelOffsetX; child.LabelOffsetY = component.LabelOffsetY;
            }
        }

        MermaidPresentation.Apply(block, document, options.Presentation);
        if (options.Presentation?.Theme == null) block.Style(document.Configuration.Wardley?.Style(MermaidFamilyPaints.Resolve(document, block.Options.ThemeMode, options.Presentation)));
        return block;
    }

    /// <summary>
    /// Wraps a Mermaid Wardley document in a visual artifact envelope.
    /// </summary>
    public static VisualArtifact ToVisualArtifact(this MermaidWardleyDocument document, MermaidWardleyRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidWardleyRenderOptions();
        var id = string.IsNullOrWhiteSpace(options.Id) ? "mermaid-wardley" : options.Id!.Trim();
        var block = document.ToWardleyMapBlock(options);
        var artifact = VisualArtifact.Create(id, VisualArtifactKind.Mermaid, block);
        artifact.SourceLanguage = VisualArtifactSourceLanguage.Mermaid;
        artifact.Title = block.Title;
        artifact.Subtitle = block.Subtitle;
        artifact.NaturalSize = new VisualSize(block.Options.Size.Width, block.Options.Size.Height);
        artifact.ExportFormats = VisualArtifactExportFormat.Svg | VisualArtifactExportFormat.Png;
        var fit = document.Configuration.Wardley?.UseMaxWidth;
        if (fit.HasValue) artifact.HtmlSizing = fit.Value ? VisualArtifactHtmlSizing.FitToWidth : VisualArtifactHtmlSizing.PreserveSize;
        artifact.Metadata["mermaid.kind"] = document.Kind.ToString();
        artifact.Metadata["mermaid.header"] = document.Header;
        artifact.Metadata["mermaid.nodes"] = document.Nodes.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.links"] = document.Links.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.evolves"] = document.Evolutions.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.pipelines"] = document.Pipelines.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.annotations"] = document.Annotations.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["mermaid.annotation-box"] = document.AnnotationsBox == null ? "false" : "true";
        artifact.Metadata["render.model"] = nameof(WardleyMapBlock);
        artifact.Metadata["render.note"] = "Deterministic Wardley map preview; browser-exact Mermaid styling and all advanced grammar are not runtime dependencies.";
        return MermaidPresentation.Apply(artifact, document);
    }

    /// <summary>Renders a Mermaid Wardley document to static SVG.</summary>
    public static string ToSvg(this MermaidWardleyDocument document, MermaidWardleyRenderOptions? options = null) =>
        document.ToVisualArtifact(options).ToSvg();

    /// <summary>Renders a Mermaid Wardley document to static PNG.</summary>
    public static byte[] ToPng(this MermaidWardleyDocument document, MermaidWardleyRenderOptions? options = null) =>
        document.ToVisualArtifact(options).ToPng();

    private static string ResolveTitle(MermaidWardleyDocument document, MermaidWardleyRenderOptions options) {
        return MermaidHeading.Title(document, options.Title, document.Title);
    }

    private static int ResolveWidth(MermaidWardleyDocument document, MermaidWardleyRenderOptions options) => options.Width > 0 ? options.Width : document.CanvasWidth ?? document.Configuration.Wardley?.Width ?? 900;

    private static int ResolveHeight(MermaidWardleyDocument document, MermaidWardleyRenderOptions options) => options.Height > 0 ? options.Height : document.CanvasHeight ?? document.Configuration.Wardley?.Height ?? 600;
}

/// <summary>
/// Defines conversion and rendering defaults for Mermaid Wardley maps.
/// </summary>
public sealed class MermaidWardleyRenderOptions : MermaidDiagramRenderOptions {
    /// <summary>Gets or sets the natural preview width. Zero uses the Mermaid size statement or renderer default.</summary>
    public int Width { get; set; }

    /// <summary>Gets or sets the natural preview height. Zero uses the Mermaid size statement or renderer default.</summary>
    public int Height { get; set; }

    /// <summary>Gets or sets the inner preview padding.</summary>
    public double Padding { get; set; } = 30;
}
