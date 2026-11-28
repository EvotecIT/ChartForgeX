using System;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity;

/// <summary>
/// Describes adapter-neutral graph node styling hints, including common vis-network node option concepts.
/// </summary>
[Fluent]
public sealed class GraphNodeStyle {
    /// <summary>Gets or sets the node fill color.</summary>
    public string? BackgroundColor { get; set; }

    /// <summary>Gets or sets the node border color.</summary>
    public string? BorderColor { get; set; }

    /// <summary>Gets or sets the node label color.</summary>
    public string? LabelColor { get; set; }

    /// <summary>Gets or sets an optional label background color.</summary>
    public string? LabelBackgroundColor { get; set; }

    /// <summary>Gets or sets whether the adapter should render a node shadow when supported.</summary>
    public bool Shadow { get; set; }

    internal void Validate(string nodeId) {
        GraphStyleGuards.ValidateCssColor(BackgroundColor, "node background color", nodeId);
        GraphStyleGuards.ValidateCssColor(BorderColor, "node border color", nodeId);
        GraphStyleGuards.ValidateCssColor(LabelColor, "node label color", nodeId);
        GraphStyleGuards.ValidateCssColor(LabelBackgroundColor, "node label background color", nodeId);
    }
}

/// <summary>
/// Describes adapter-neutral graph edge styling hints, including common vis-network edge option concepts.
/// </summary>
[Fluent]
public sealed class GraphEdgeStyle {
    internal const int MaximumDashPatternLength = 40;

    /// <summary>Gets or sets the edge stroke color.</summary>
    public string? Color { get; set; }

    /// <summary>Gets or sets the edge label color.</summary>
    public string? LabelColor { get; set; }

    /// <summary>Gets or sets the preferred edge stroke width.</summary>
    public double? Width { get; set; }

    /// <summary>Gets or sets an optional SVG-style dash pattern such as "8 5" or "2 5".</summary>
    public string? DashPattern { get; set; }

    /// <summary>Gets or sets whether the edge participates in runtime physics solvers.</summary>
    public bool Physics { get; set; } = true;

    /// <summary>Gets or sets whether the edge is hidden from visual output while remaining available in metadata.</summary>
    public bool Hidden { get; set; }

    /// <summary>Gets or sets the mark drawn at the source when <see cref="GraphSceneEdge.SourceArrow"/> is set.</summary>
    public GraphEdgeArrowShape SourceArrowShape { get; set; }

    /// <summary>Gets or sets the mark drawn halfway along the edge when <see cref="GraphSceneEdge.MiddleArrow"/> is set.</summary>
    public GraphEdgeArrowShape MiddleArrowShape { get; set; }

    /// <summary>Gets or sets the mark drawn at the target when the edge has a target arrow.</summary>
    public GraphEdgeArrowShape TargetArrowShape { get; set; }

    /// <summary>Gets or sets the size multiplier for every arrow mark on the edge.</summary>
    public double ArrowScale { get; set; } = 1;

    /// <summary>Gets or sets a relationship value mapped onto the scene's <see cref="GraphSceneOptions.EdgeWidthScale"/>. An explicit <see cref="Width"/> wins.</summary>
    public double? Value { get; set; }

    /// <summary>Gets or sets the stroke width used while the pointer rests on the edge.</summary>
    public double? HoverWidth { get; set; }

    /// <summary>Gets or sets the stroke width used while the edge is selected or highlighted.</summary>
    public double? SelectionWidth { get; set; }

    internal void Validate(string edgeId) {
        GraphStyleGuards.ValidateCssColor(Color, "edge color", edgeId);
        GraphStyleGuards.ValidateCssColor(LabelColor, "edge label color", edgeId);
        ValidateDashPattern(DashPattern, edgeId);
        ValidatePositive(Width, "width", edgeId);
        ValidatePositive(HoverWidth, "hover width", edgeId);
        ValidatePositive(SelectionWidth, "selection width", edgeId);
        ValidatePositive(ArrowScale, "arrow scale", edgeId);
        if (Value.HasValue && (double.IsNaN(Value.Value) || double.IsInfinity(Value.Value))) throw new InvalidOperationException("Graph scene edge value must be finite: " + edgeId);
        foreach (var shape in new[] { SourceArrowShape, MiddleArrowShape, TargetArrowShape }) {
            if (!Enum.IsDefined(typeof(GraphEdgeArrowShape), shape)) throw new InvalidOperationException("Graph scene edge arrow shape is unsupported: " + edgeId);
        }
    }

    private static void ValidatePositive(double? value, string name, string edgeId) {
        if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value) || value.Value <= 0)) throw new InvalidOperationException("Graph scene edge " + name + " must be finite and greater than zero: " + edgeId);
    }

    private static void ValidateDashPattern(string? value, string edgeId) {
        if (string.IsNullOrWhiteSpace(value)) return;
        if (value!.Length > MaximumDashPatternLength) throw new InvalidOperationException("Graph scene edge dash pattern is too long: " + edgeId);
        foreach (var ch in value) {
            if (char.IsDigit(ch) || ch is ' ' or '.' or ',') continue;
            throw new InvalidOperationException("Graph scene edge dash pattern contains unsupported characters: " + edgeId);
        }
    }
}

internal static class GraphStyleGuards {
    internal static void ValidateCssColor(string? value, string name, string id) {
        if (string.IsNullOrWhiteSpace(value)) return;
        var cssValue = value!;
        if (cssValue.Length > 80) throw new InvalidOperationException("Graph scene " + name + " is too long: " + id);
        foreach (var ch in cssValue) {
            if (char.IsLetterOrDigit(ch) || ch is '#' or '(' or ')' or ',' or '.' or '%' or '-' or '_' or ' ') continue;
            if (ch == '/' && GraphLiteralColor.Parse(cssValue) != null) continue; // Modern colour alpha separator.
            throw new InvalidOperationException("Graph scene " + name + " contains unsupported CSS color characters: " + id);
        }
    }
}
