using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Drawio;

/// <summary>Contains one draw.io page projected to a shared static scene and typed topology.</summary>
public sealed class DrawioPageRenderResult {
    internal DrawioPageRenderResult(PreparedTopology topology, VisualArtifact artifact, DrawioDiagnostic[] diagnostics) {
        Topology = topology;
        Artifact = artifact;
        Diagnostics = Array.AsReadOnly(diagnostics);
    }

    /// <summary>Gets the detached topology, including the resolved node bounds and connector geometry for interchange.</summary>
    public PreparedTopology Topology { get; }

    /// <summary>Gets the artifact for static SVG, PNG, HTML and Office placement.</summary>
    public VisualArtifact Artifact { get; }

    /// <summary>Gets the page and cell diagnostics from import and projection.</summary>
    public IReadOnlyList<DrawioDiagnostic> Diagnostics { get; }

    /// <summary>Rejects omissions and approximations in the projected visible content.</summary>
    /// <exception cref="DrawioFidelityException">The projection reported at least one warning or error.</exception>
    public void ThrowIfLoss() {
        var loss = Diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity != DrawioDiagnosticSeverity.Information);
        if (loss != null) throw new DrawioFidelityException(loss, Diagnostics);
    }
}
