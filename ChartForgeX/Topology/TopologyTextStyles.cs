using System;
using ChartForgeX.Typography;

namespace ChartForgeX.Topology;

/// <summary>Positions the content block within a rectangular topology node.</summary>
public enum TopologyLabelVerticalAlignment {
    /// <summary>Align with the top of the usable area.</summary>
    Top,
    /// <summary>Center within the usable area.</summary>
    Middle,
    /// <summary>Align with the bottom of the usable area.</summary>
    Bottom
}

public sealed partial class TopologyNode {
    private double? _maximumTextWidth;
    private double? _contentPadding;
    /// <summary>Gets or sets base typography for this node's captions. Native role sizes remain relative to this base; heading emphasis is the fallback when FontWeight is omitted.</summary>
    /// <remarks>Preparation clones this override before measuring or capturing the immutable native text scene.</remarks>
    public TextStyleOverride? TextStyle { get; set; }
    /// <summary>Gets or sets typography for the node subtitle, overriding the base caption style only for that role.</summary>
    /// <remarks>Null preserves ordinary sizing and paint. Preparation and interchange detach this mutable override.</remarks>
    public TextStyleOverride? SubtitleTextStyle { get; set; }
    /// <summary>Gets or sets whether the primary caption wraps at word boundaries. Null inherits the chart's presentation.</summary>
    /// <remarks>Imported diagrams use it to keep each caption's authored wrapping. Topology interchange preserves it.</remarks>
    public bool? WrapPrimaryLabel { get; set; }
    private ChartForgeX.Typography.TextAlignment? _primaryLabelAlignment;
    /// <summary>Gets or sets horizontal alignment of primary caption lines inside enclosed shapes. Null preserves the default layout.</summary>
    public ChartForgeX.Typography.TextAlignment? PrimaryLabelAlignment {
        get => _primaryLabelAlignment;
        set {
            if (value.HasValue) TopologyModelGuards.EnumDefined(value.Value, nameof(value));
            _primaryLabelAlignment = value;
        }
    }
    private ChartForgeX.Topology.TopologyLabelVerticalAlignment? _contentVerticalAlignment;
    /// <summary>Gets or sets vertical positioning of the content block inside rectangular and text shapes. Null preserves the default layout.</summary>
    public ChartForgeX.Topology.TopologyLabelVerticalAlignment? ContentVerticalAlignment {
        get => _contentVerticalAlignment;
        set {
            if (value.HasValue) TopologyModelGuards.EnumDefined(value.Value, nameof(value));
            _contentVerticalAlignment = value;
        }
    }
    /// <summary>Gets or sets additional authored padding inside the shared native shape-content allocation; null retains incumbent geometry.</summary>
    public double? ContentPadding {
        get => _contentPadding;
        set { if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value) || value.Value < 0)) throw new ArgumentOutOfRangeException(nameof(value)); _contentPadding = value; }
    }
    /// <summary>Gets or sets a measured text wrapping width in logical units. Null retains incumbent natural-width sizing.</summary>
    /// <remarks>FitLabelToContent grows the node vertically at this width. The shared text owner retains grapheme-safe wrapping and explicit row ceilings.</remarks>
    public double? MaximumTextWidth {
        get => _maximumTextWidth;
        set { if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value) || value.Value <= 0)) throw new ArgumentOutOfRangeException(nameof(value)); _maximumTextWidth = value; }
    }
}

public sealed partial class TopologyGroup {
    /// <summary>Gets or sets base typography for this region's measured native header and routing reservation.</summary>
    public TextStyleOverride? TextStyle { get; set; }
}

public sealed partial class TopologyEdge {
    /// <summary>Gets or sets base typography for this relationship's measured native label and placement obstacle.</summary>
    public TextStyleOverride? TextStyle { get; set; }
}
