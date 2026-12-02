using System.Collections.Generic;

namespace ChartForgeX.Drawio;

/// <summary>Controls fidelity requirements for the static projection of a draw.io page.</summary>
public sealed class DrawioRenderOptions {
    /// <summary>Gets or sets whether to reject a projection that omits or approximates visible content.</summary>
    public bool RequireLossless { get; set; }

    /// <summary>Gets caller-supplied native stencil sets searched in order when resolving a named shape.</summary>
    /// <remarks>No stencil is fetched automatically. Each set is detached when parsed.</remarks>
    public IList<DrawioStencilLibrary> StencilLibraries { get; } = new List<DrawioStencilLibrary>();
}
