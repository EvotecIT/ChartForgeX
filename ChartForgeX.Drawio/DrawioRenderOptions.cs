namespace ChartForgeX.Drawio;

/// <summary>Controls fidelity requirements for the static projection of a draw.io page.</summary>
public sealed class DrawioRenderOptions {
    /// <summary>Gets or sets whether to reject a projection that omits or approximates visible content.</summary>
    public bool RequireLossless { get; set; }
}
