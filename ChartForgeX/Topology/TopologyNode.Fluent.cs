using System.Collections.Generic;
using System.Globalization;
using System;

namespace ChartForgeX.Topology;

/// <summary>Hand-written fluent methods of <see cref="TopologyNode"/> that do more than set one property.</summary>
public static partial class TopologyNodeFluent {
    /// <summary>Adds a named badge, preserving every meaning in static and interactive exports.</summary>
    public static global::ChartForgeX.Topology.TopologyNode Badge(this global::ChartForgeX.Topology.TopologyNode topologyNode, global::ChartForgeX.Topology.TopologyNodeBadge badge)
        => (topologyNode ?? throw new System.ArgumentNullException(nameof(topologyNode))).SetBadge(badge);
}
