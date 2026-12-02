using System.Collections.Generic;
using ChartForgeX.Topology;

namespace ChartForgeX.VisualArtifacts;

public sealed partial class VisualArtifactInterchangeTopologyNode {
    /// <summary>Gets the ordered vector surface relative to the prepared node's top-left corner.</summary>
    public List<TopologyPathDecoration> SurfacePaths { get; } = new();
}
