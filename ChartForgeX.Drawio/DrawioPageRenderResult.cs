using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Diagnostics;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Drawio;

/// <summary>Contains one draw.io page projected to a shared static scene and typed topology.</summary>
public sealed class DrawioPageRenderResult {
    private readonly string _sourceXml;

    internal DrawioPageRenderResult(PreparedTopology topology, VisualArtifact artifact, DrawioDiagnostic[] diagnostics, string sourceXml) {
        _sourceXml = sourceXml;
        Topology = topology;
        Artifact = artifact;
        Diagnostics = Array.AsReadOnly(diagnostics);
    }

    /// <summary>Gets the detached topology, including the resolved node bounds and connector geometry for interchange.</summary>
    public PreparedTopology Topology { get; }

    /// <summary>Gets the artifact for static SVG, PNG, HTML and Office placement.</summary>
    /// <remarks>Host edits to this artifact are independent of the captured page used for editable exports.</remarks>
    public VisualArtifact Artifact { get; }

    /// <summary>Gets the page and cell diagnostics from import and projection.</summary>
    public IReadOnlyList<DrawioDiagnostic> Diagnostics { get; }

    /// <summary>Renders this page as SVG and embeds the full native draw.io document for later editing.</summary>
    /// <param name="limits">Optional XML character and carrier byte limits. Page, cell, depth and expansion limits apply when reading.</param>
    public string ToEditableSvg(DrawioImportOptions? limits = null) {
        limits ??= new DrawioImportOptions();
        limits.ValidateCarrierLimits();
        return DrawioEmbeddedSvg.Write(Topology.ToArtifact().ToSvg(new VisualArtifactRenderOptions { EmbedProductFonts = true }), _sourceXml, limits);
    }

    /// <summary>Renders this page as PNG and embeds the full native draw.io document for later editing.</summary>
    /// <param name="limits">Optional XML character and carrier byte limits. Page, cell, depth and expansion limits apply when reading.</param>
    public byte[] ToEditablePng(DrawioImportOptions? limits = null) {
        limits ??= new DrawioImportOptions();
        limits.ValidateCarrierLimits();
        return DrawioEmbeddedPng.Write(Topology.ToArtifact().ToPng(), _sourceXml, limits);
    }

    /// <summary>Rejects omissions and approximations in the projected visible content.</summary>
    /// <exception cref="DrawioFidelityException">The projection reported at least one warning or error.</exception>
    public void ThrowIfLoss() {
        var loss = Diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity != VisualDiagnosticSeverity.Information);
        if (loss != null) throw new DrawioFidelityException(loss, Diagnostics);
    }
}
