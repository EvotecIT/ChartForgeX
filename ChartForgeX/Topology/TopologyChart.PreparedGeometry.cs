using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Topology;

public sealed partial class TopologyChart {
    /// <summary>Retains the originating format when topology is captured or restored.</summary>
    internal VisualArtifactSourceLanguage SourceLanguage { get; set; } = VisualArtifactSourceLanguage.Native;

    internal IReadOnlyDictionary<string, IReadOnlyList<ChartPoint>>? PreparedRegionRoutes { get; set; }
    internal TopologyRegionPaintPlan? PreparedRegionPaintPlan { get; set; }
    /// <summary>Fewer grid columns a readable dense layout gives its panels so one row of them fits the viewport.</summary>
    internal int? DenseGridColumnLimit { get; set; }
    /// <summary>
    /// Identifies bounds restored from a typed prepared-scene envelope. Only Manual rendering
    /// keeps this scene coordinate domain; explicit fitting and fresh automatic layout resolve it anew.
    /// Raw hierarchy-source restoration and ordinary authored charts leave this false.
    /// </summary>
    internal bool UsesPreparedSceneCoordinates { get; set; }

    /// <summary>
    /// Retains native painted header parts in chart coordinates on detached prepared geometry only.
    /// Fresh layout clears this snapshot; diagnostics and caption clearance reuse its immutable rectangles.
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<ChartRect>>? PreparedGroupHeaderParts { get; set; }

    /// <summary>Retains the layout-policy reservations used to plan routes, separately from actual painted glyph bounds.</summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<ChartRect>>? PreparedGroupHeaderLayoutParts { get; set; }

    /// <summary>Reuses policy-based header reservations only within the current detached layout pass.</summary>
    internal TopologyGroupHeaderLayout? GroupHeaderLayout { get; set; }
}
