using ChartForgeX.Primitives;
using System;

namespace ChartForgeX.Topology;

public static partial class TopologyChartExtensions {

    /// <summary>
    /// Applies node-specific artwork directly to an existing topology node.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="nodeId">The node id.</param>
    /// <param name="artwork">Trusted SVG or image artwork for SVG and HTML renderers.</param>
    /// <param name="displayMode">The display mode to apply with the artwork.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart NodeArtwork(this TopologyChart chart, string nodeId, TopologyIconArtwork artwork, TopologyNodeDisplayMode displayMode = TopologyNodeDisplayMode.Artwork) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        nodeId = RequiredText(nodeId, nameof(nodeId), "Topology node ids");
        ValidateArtwork(artwork);
        ValidateEnum(typeof(TopologyNodeDisplayMode), displayMode, nameof(displayMode), "Topology node display modes");
        foreach (var node in chart.Nodes) {
            if (!string.Equals(node.Id, nodeId, StringComparison.Ordinal)) continue;
            ApplyArtwork(node, artwork, displayMode);
            return chart;
        }

        throw new ArgumentException("Topology node '" + nodeId + "' was not found.", nameof(nodeId));
    }

    /// <summary>
    /// Removes node-specific artwork from an existing topology node.
    /// </summary>
    /// <param name="chart">The topology chart.</param>
    /// <param name="nodeId">The node id.</param>
    /// <param name="resetArtworkDisplayMode">Whether to clear an artwork-only display override so icon catalog display defaults can apply again.</param>
    /// <returns>The current topology chart.</returns>
    public static TopologyChart ClearNodeArtwork(this TopologyChart chart, string nodeId, bool resetArtworkDisplayMode = true) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        nodeId = RequiredText(nodeId, nameof(nodeId), "Topology node ids");
        foreach (var node in chart.Nodes) {
            if (!string.Equals(node.Id, nodeId, StringComparison.Ordinal)) continue;
            node.Artwork = null;
            if (resetArtworkDisplayMode && node.DisplayMode == TopologyNodeDisplayMode.Artwork) node.DisplayMode = null;
            return chart;
        }

        throw new ArgumentException("Topology node '" + nodeId + "' was not found.", nameof(nodeId));
    }

    private static void ApplyArtwork(TopologyNode node, TopologyIconArtwork artwork, TopologyNodeDisplayMode displayMode) {
        node.Artwork = artwork;
        node.DisplayMode = displayMode;
    }

    private static void ValidateArtwork(TopologyIconArtwork artwork) {
        if (artwork == null) throw new ArgumentNullException(nameof(artwork));
        if (!artwork.IsSafe) throw new ArgumentException("Topology node artwork contains unsafe SVG or image href content.", nameof(artwork));
        if (!artwork.HasSvgBody && !artwork.HasImageHref) throw new ArgumentException("Topology node artwork must define inline SVG or an image href.", nameof(artwork));
    }
}
