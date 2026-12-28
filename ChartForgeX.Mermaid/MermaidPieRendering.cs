using System;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Mermaid;

/// <summary>
/// Provides ChartForgeX rendering adapters for parsed Mermaid pie charts.
/// </summary>
public static class MermaidPieRendering {
    /// <summary>
    /// Converts a Mermaid pie document into a renderer-independent ChartForgeX chart.
    /// </summary>
    public static Chart ToChart(this MermaidPieDocument document, MermaidPieRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidPieRenderOptions();
        var chart = Chart.Create()
            .Title(ResolveTitle(document, options))
            .Subtitle(MermaidHeading.Subtitle(options.Subtitle))
            .Size(options.Width, options.Height)
            .Legend(l => l.ShowPoints())
            .XLabels(GetLabels(document));
        if (document.ShowData) chart.DataLabels().Pie(p => p.SliceLabelContent(ChartPieSliceLabelContent.LabelAndValue));
        else chart.DataLabels().Pie(p => p.SliceLabelContent(ChartPieSliceLabelContent.LabelAndPercent));
        chart.AddPie(string.IsNullOrWhiteSpace(options.SeriesName) ? "Slices" : options.SeriesName!, GetPoints(document));
        // Mermaid draws every authored slice in source order; the native default groups small slices and sorts by value.
        chart.Pie(p => p.PreserveSourceOrder(true).MaxSlices(Math.Max(2, document.Slices.Count)));
        return MermaidPresentation.Apply(chart, document, options.Presentation);
    }

    /// <summary>
    /// Wraps a Mermaid pie document in a visual artifact envelope backed by a ChartForgeX chart.
    /// </summary>
    public static VisualArtifact ToVisualArtifact(this MermaidPieDocument document, MermaidPieRenderOptions? options = null) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        options ??= new MermaidPieRenderOptions();
        var id = string.IsNullOrWhiteSpace(options.Id) ? "mermaid-pie" : options.Id!.Trim();
        var chart = document.ToChart(options);
        var artifact = chart.ToVisualArtifact(id, VisualArtifactKind.Mermaid, VisualArtifactSourceLanguage.Mermaid);
        artifact.Metadata["mermaid.kind"] = document.Kind.ToString();
        artifact.Metadata["mermaid.header"] = document.Header;
        artifact.Metadata["mermaid.showData"] = document.ShowData ? "true" : "false";
        artifact.Metadata["mermaid.slices"] = document.Slices.Count.ToString(CultureInfo.InvariantCulture);
        artifact.Metadata["render.model"] = nameof(Chart);
        return MermaidPresentation.Apply(artifact, document);
    }

    /// <summary>
    /// Renders a Mermaid pie document to static SVG through ChartForgeX chart rendering.
    /// </summary>
    public static string ToSvg(this MermaidPieDocument document, MermaidPieRenderOptions? options = null) =>
        document.ToVisualArtifact(options).ToSvg();

    /// <summary>
    /// Renders a Mermaid pie document to static PNG through ChartForgeX chart rendering.
    /// </summary>
    public static byte[] ToPng(this MermaidPieDocument document, MermaidPieRenderOptions? options = null) =>
        document.ToVisualArtifact(options).ToPng();

    private static string ResolveTitle(MermaidPieDocument document, MermaidPieRenderOptions options) {
        return MermaidHeading.Title(document, options.Title, document.Title);
    }

    private static string[] GetLabels(MermaidPieDocument document) {
        var labels = new string[document.Slices.Count];
        for (var i = 0; i < labels.Length; i++) labels[i] = document.Slices[i].Label;
        return labels;
    }

    private static ChartPoint[] GetPoints(MermaidPieDocument document) {
        var points = new ChartPoint[document.Slices.Count];
        for (var i = 0; i < points.Length; i++) points[i] = new ChartPoint(i + 1, document.Slices[i].Value);
        return points;
    }
}

/// <summary>
/// Defines conversion and rendering defaults for Mermaid pie charts.
/// </summary>
public sealed class MermaidPieRenderOptions : MermaidDiagramRenderOptions {
    /// <summary>Gets or sets the chart series name.</summary>
    public string? SeriesName { get; set; }

    /// <summary>Gets or sets the natural preview width.</summary>
    public int Width { get; set; } = 820;

    /// <summary>Gets or sets the natural preview height.</summary>
    public int Height { get; set; } = 460;
}
