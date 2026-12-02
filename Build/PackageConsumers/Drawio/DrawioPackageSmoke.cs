using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;

internal static class DrawioPackageSmoke {
    internal static void Run() {
        using var source = typeof(DrawioPackageSmoke).Assembly.GetManifestResourceStream("DrawioProbe.review-workflow-compressed.drawio")
            ?? throw new InvalidOperationException("The draw.io fixture is missing.");
        using var reader = new StreamReader(source);
        var diagram = DrawioDocument.Parse(reader.ReadToEnd());
        if (diagram.Pages.Count != 2 || diagram.Pages[0].Name != "Overview" || diagram.Pages[1].Name != "Details")
            throw new InvalidOperationException("The compressed diagram lost its original page order or names.");

        var rendered = diagram.Pages[1].Render();
        var semantic = rendered.Artifact.ToInterchangeEnvelope();
        if (!semantic.Nodes.Any(node => node.Id == "stage" && node.Label == "Scope + 100% Ω") ||
            !semantic.Edges.Any(edge => edge.Id == "connector" && edge.SourceId == "stage" && edge.TargetId == "destination"))
            throw new InvalidOperationException("The selected draw.io page lost the decoded label or the connected edge.");

        var svg = XDocument.Parse(rendered.Artifact.ToSvg());
        if (!svg.Descendants().Any(element => element.Name.LocalName == "text" && element.Value == "Schedule"))
            throw new InvalidOperationException("The selected draw.io page did not render its label in SVG.");
        var png = rendered.Artifact.ToPng();
        if (png.Length <= 64 || png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71)
            throw new InvalidOperationException("The selected draw.io page did not render PNG output.");
    }
}
