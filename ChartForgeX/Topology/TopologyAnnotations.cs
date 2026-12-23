using System;
using System.Collections.Generic;

namespace ChartForgeX.Topology;

/// <summary>The side on which a diagram annotation is placed.</summary>
public enum TopologyAnnotationSide {
    /// <summary>The left side of the graph.</summary>
    Left,
    /// <summary>The right side of the graph.</summary>
    Right
}

/// <summary>The top left corner of a placed note and the corners of the line from its target to it.</summary>
internal sealed class TopologyNotePlacement {
    internal TopologyNotePlacement(ChartForgeX.Primitives.ChartPoint origin, IEnumerable<ChartForgeX.Primitives.ChartPoint> leader) {
        Origin = origin; Leader = new List<ChartForgeX.Primitives.ChartPoint>(leader);
    }

    internal ChartForgeX.Primitives.ChartPoint Origin { get; }
    internal IReadOnlyList<ChartForgeX.Primitives.ChartPoint> Leader { get; }

    internal TopologyNotePlacement Transform(Func<ChartForgeX.Primitives.ChartPoint, ChartForgeX.Primitives.ChartPoint> move) {
        var leader = new List<ChartForgeX.Primitives.ChartPoint>(Leader.Count);
        foreach (var point in Leader) leader.Add(move(point));
        return new TopologyNotePlacement(move(Origin), leader);
    }
}

/// <summary>A visible note that does not introduce a graph node or relationship.</summary>
public sealed class TopologyAnnotation {
    internal double PreparedDefaultUnits { get; set; } = 1;
    internal ChartForgeX.Primitives.ChartRect? PreparedRoutingViewport { get; set; }
    /// <summary>Gets or sets the note's width and height as measured before layout.</summary>
    internal ChartForgeX.Primitives.ChartPoint? MeasuredSize { get; set; }
    /// <summary>Gets or sets where the layout put the note, with the line from its target; null keeps it in the side gutter.</summary>
    internal TopologyNotePlacement? Placement { get; set; }
    /// <summary>Creates a note with stable identity and complete visible text.</summary>
    public TopologyAnnotation(string id, string text, string? targetId = null, TopologyAnnotationSide side = TopologyAnnotationSide.Right) {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Annotation ids must not be empty.", nameof(id));
        if (text == null) throw new ArgumentNullException(nameof(text));
        TopologyModelGuards.EnumDefined(side, nameof(side));
        Id = id;
        Text = text;
        TargetId = targetId;
        Side = side;
    }

    /// <summary>Gets the stable annotation id.</summary>
    public string Id { get; }

    /// <summary>Gets the note text, including authored line breaks.</summary>
    public string Text { get; }

    /// <summary>Gets the attached node or group id, or null for an unattached note.</summary>
    public string? TargetId { get; }

    /// <summary>Gets the graph side used for the note gutter.</summary>
    public TopologyAnnotationSide Side { get; }
}

public sealed partial class TopologyNode {
    /// <summary>Gets or sets whether the node's visible caption is painted; its semantic label remains available.</summary>
    public bool ShowLabel { get; set; } = true;
}

public sealed partial class TopologyChart {
    /// <summary>Gets diagram notes, separate from semantic nodes and edges.</summary>
    /// <remarks>A layered chart with aligned ranks places an attached note beside its node or group; other notes stand in side gutters. All are included in natural-size and fitted exports.
    /// Attached notes use dashed leaders. Their ids must be unique and attachments must reference existing nodes or groups.</remarks>
    public List<TopologyAnnotation> Annotations { get; } = new();
}
