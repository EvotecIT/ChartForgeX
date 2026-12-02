using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

public sealed partial class TopologyNode {
    /// <summary>Gets the ordered native paths that replace the built-in node surface when present.</summary>
    /// <remarks>Manual layout is required. Path coordinates are relative to the node's top-left corner, in the same units as its width and height.
    /// Node placement translates these paths. Uniform output fitting scales them with the rest of the diagram.
    /// The built-in shape still provides caption placement and connector attachment geometry.</remarks>
    public List<TopologyPathDecoration> SurfacePaths { get; } = new();

    internal ChartRect SurfacePathInkBounds(TopologyPathDecoration path) {
        var bounds = path.Capture().Bounds();
        // SVG and native raster default to a miter limit of four half-stroke widths.
        var allowance = path.Stroke.HasValue ? path.StrokeWidth * 2 : 0;
        return new ChartRect(X + bounds.X - allowance, Y + bounds.Y - allowance,
            bounds.Width + allowance * 2, bounds.Height + allowance * 2);
    }
}
