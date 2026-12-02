using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

internal static class DrawioPackageSmoke {
    internal static void Run() {
        using var source = typeof(DrawioPackageSmoke).Assembly.GetManifestResourceStream("DrawioProbe.review-workflow-compressed.drawio")
            ?? throw new InvalidOperationException("The draw.io fixture is missing.");
        var diagram = DrawioDocument.Load(source);
        if (diagram.Pages.Count != 2 || diagram.Pages[0].Name != "Overview" || diagram.Pages[1].Name != "Details")
            throw new InvalidOperationException("The compressed diagram lost its original page order or names.");

        var rendered = diagram.Pages[1].Render();
        var semantic = rendered.Artifact.ToInterchangeEnvelope();
        if (!semantic.Nodes.Any(node => node.Id == "stage" && node.Label == "Scope + 100% Ω") ||
            !semantic.Edges.Any(edge => edge.Id == "connector" && edge.SourceId == "stage" && edge.TargetId == "destination"))
            throw new InvalidOperationException("The selected draw.io page lost the decoded label or the connected edge.");

        var wire = VisualArtifactInterchangeEnvelope.FromJson(rendered.Topology.ToInterchangeEnvelope().ToJson());
        var restored = wire.ToTopologyChart();
        var replay = restored.Prepare().ToArtifact();
        if (rendered.Artifact.SourceLanguage != VisualArtifactSourceLanguage.Drawio ||
            semantic.SourceLanguage != VisualArtifactSourceLanguage.Drawio ||
            wire.SourceLanguage != VisualArtifactSourceLanguage.Drawio ||
            replay.SourceLanguage != VisualArtifactSourceLanguage.Drawio ||
            restored.ToVisualArtifact().ToInterchangeEnvelope().SourceLanguage != VisualArtifactSourceLanguage.Drawio ||
            restored.ToVisualArtifact(VisualArtifactSourceLanguage.Native).SourceLanguage != VisualArtifactSourceLanguage.Native)
            throw new InvalidOperationException("The selected page lost its typed draw.io source language during rendering or interchange.");

        string svgText = rendered.ToEditableSvg();
        var svg = XDocument.Parse(svgText);
        if (!svg.Descendants().Any(element => element.Name.LocalName == "text" && element.Value == "Schedule"))
            throw new InvalidOperationException("The selected draw.io page did not render its label in SVG.");
        AssertRestoredSource(Encoding.UTF8.GetBytes(svgText), diagram.ToXml());
        AssertRestoredSource(rendered.ToEditablePng(), diagram.ToXml());

        AssertNativeFile(diagram);
        AssertStencil();
    }

    private static void AssertNativeFile(DrawioDocument diagram) {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".drawio");
        try {
            diagram.Save(path);
            diagram.Save(path);
            var native = XDocument.Load(path);
            if (native.Root?.Name != "mxfile" || native.Root.Elements("diagram").FirstOrDefault()?.Attribute("id")?.Value != "overview")
                throw new InvalidOperationException("Saving native source lost its document envelope.");
        }
        finally {
            File.Delete(path);
        }
    }

    private static void AssertRestoredSource(byte[] carrier, string expected) {
        using var input = new MemoryStream(carrier, writable: false);
        if (DrawioDocument.Load(input).ToXml() != expected)
            throw new InvalidOperationException("The editable carrier did not restore the full source diagram.");
    }

    private static void AssertStencil() {
        const string definition = "<shape name='flag' w='100' h='100'>" +
            "<foreground><path><move x='0' y='0'/><line x='100' y='35'/><line x='0' y='70'/><close/></path><fillstroke/></foreground></shape>";
        const string diagram = "<mxGraphModel><root><mxCell id='0'/><mxCell id='1' parent='0'/>" +
            "<mxCell id='flag' parent='1' vertex='1' style='shape=demo.flag;'>" +
            "<mxGeometry as='geometry' width='100' height='100'/></mxCell></root></mxGraphModel>";
        var options = new DrawioRenderOptions();
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse(definition, "demo"));
        var model = DrawioDocument.Parse(diagram).Pages.Single().Render(options).Artifact.ToInterchangeEnvelope();
        if (!model.Nodes.Any(node => node.Id == "flag" && node.Topology?.SurfacePaths.Count > 0))
            throw new InvalidOperationException("The packed draw.io adapter did not project native stencil geometry.");

        string xml = new XElement("mxlibrary",
            $"[{{\"xml\":\"{diagram}\",\"w\":100,\"h\":100,\"title\":\"Approval flag\"}}]").ToString();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml), writable: false);
        var entry = DrawioCustomLibrary.Load(stream).Entries.Single();
        var preview = entry.RenderPreview(options);
        var nodes = preview.Artifact?.ToInterchangeEnvelope().Nodes;
        if (entry.Title != "Approval flag" || entry.Kind != DrawioCustomLibraryEntryKind.Diagram || nodes == null ||
            !nodes.Any(node => node.Id == "flag" && node.Topology?.SurfacePaths.Count > 0))
            throw new InvalidOperationException("The packed draw.io adapter did not render the custom library entry through its supplied stencil.");
    }
}
