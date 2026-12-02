using System;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

/// <summary>Defines an authored title band and optional divider for a manually positioned container.</summary>
public sealed class TopologyGroupHeaderBand {
    /// <summary>Captures the header's thickness, side, fill, divider and caption presentation in model units.</summary>
    public TopologyGroupHeaderBand(double thickness, bool onLeft, ChartColor fill, bool drawDivider = true,
        bool wrapLabel = false, double labelPadding = 2) {
        TopologyModelGuards.NonNegativeFinite(thickness, nameof(thickness));
        TopologyModelGuards.NonNegativeFinite(labelPadding, nameof(labelPadding));
        Thickness = thickness;
        OnLeft = onLeft;
        Fill = fill;
        DrawDivider = drawDivider;
        WrapLabel = wrapLabel;
        LabelPadding = labelPadding;
    }

    /// <summary>Gets the maximum thickness of the band within the group bounds.</summary>
    public double Thickness { get; }
    /// <summary>Gets whether the band is on the left with a rotated title. The default horizontal band is at the top.</summary>
    public bool OnLeft { get; }
    /// <summary>Gets the band fill, independent of the container's body fill.</summary>
    public ChartColor Fill { get; }
    /// <summary>Gets whether the body's shared boundary with the band is stroked.</summary>
    public bool DrawDivider { get; }
    /// <summary>Gets whether the title can wrap onto further rows within the band.</summary>
    public bool WrapLabel { get; }
    /// <summary>Gets the symmetric inset for the title.</summary>
    public double LabelPadding { get; }

    internal ChartRect Bounds(TopologyGroup group) => OnLeft
        ? new ChartRect(group.X, group.Y, Math.Min(Thickness, group.Width), group.Height)
        : new ChartRect(group.X, group.Y, group.Width, Math.Min(Thickness, group.Height));

    internal TopologyGroupHeaderBand Scale(double scale) => scale == 1 ? this
        : new TopologyGroupHeaderBand(Thickness * scale, OnLeft, Fill, DrawDivider, WrapLabel, LabelPadding * scale);
}

public sealed partial class TopologyGroup {
    /// <summary>Gets or sets the optional manual title band used in place of the ordinary themed headline.</summary>
    public TopologyGroupHeaderBand? HeaderBand { get; set; }
}
