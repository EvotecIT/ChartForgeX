using System;
using System.Globalization;
using System.Linq;

namespace ChartForgeX.Interactivity;

internal static class VisNetworkMigrationEdges {
    internal static void Apply(VisJsonObject source, VisNetworkEdge edge, VisNetworkMigrationEdgeExtras extras, VisNetworkMigrationReport? report, string path, bool global) {
        var scope = new VisNetworkMigrationScope(report, path);
        foreach (var entry in source.Entries) {
            var name = entry.Key;
            var value = entry.Value;
            switch (name) {
                case "id":
                case "from":
                case "to":
                    if (global) { scope.Unsupported(name, "Shared edge options can't set " + name + "."); break; }
                    var id = VisJsonValue.Id(value);
                    if (id == null) { scope.Invalid(name, value, "a string or number"); break; }
                    if (name == "id") edge.Id = id;
                    else if (name == "from") edge.From = id;
                    else edge.To = id;
                    scope.Mapped(name, name == "id" ? "Edge id." : name == "from" ? "Edge SourceNodeId." : "Edge TargetNodeId.");
                    break;
                case "label":
                    if (value is string label) { edge.Label = label; scope.Mapped(name, "Edge label."); }
                    else scope.Invalid(name, value, "a string");
                    break;
                case "title":
                    if (value is string title && title.Trim().Length > 0) { extras.Tooltip = title; scope.Mapped(name, "Edge tooltip, shown as plain text."); }
                    else scope.Unsupported(name, "Only plain-text titles are kept; HTML element titles can't be serialized.");
                    break;
                case "value":
                    if (VisJsonValue.Number(value) is { } weight) { edge.Style.Value = weight; scope.Mapped(name, "Edge Style.Value, scaled by GraphSceneOptions.EdgeWidthScale."); }
                    else scope.Invalid(name, value, "a number");
                    break;
                case "length":
                    if (VisJsonValue.Number(value) is { } length && length > 0) { edge.Length = length; scope.Mapped(name, "Edge spring length."); }
                    else scope.Invalid(name, value, "a positive number");
                    break;
                case "width":
                    if (VisJsonValue.Number(value) is { } width && width > 0) { edge.Style.Width = width; scope.Mapped(name, "Edge Style.Width."); }
                    else scope.Invalid(name, value, "a positive number");
                    break;
                case "hoverWidth":
                case "selectionWidth":
                    if (VisJsonValue.Number(value) is not { } offset) { scope.Unsupported(name, "Expected a numeric width adjustment; width callbacks can't run."); break; }
                    if (name == "hoverWidth") extras.HoverWidthOffset = offset;
                    else extras.SelectionWidthOffset = offset;
                    scope.Approximated(name, "The adjustment is added to the edge width before value-based scaling.");
                    break;
                case "arrows":
                    ApplyArrows(edge, value, scope);
                    break;
                case "dashes":
                    if (VisJsonValue.Bool(value) is { } dashed) {
                        edge.Dashes = dashed;
                        edge.Style.DashPattern = null;
                        scope.Mapped(name, "Edge Dashed.");
                    } else if (value is System.Collections.Generic.List<object?> pattern && pattern.Count > 0 && pattern.All(part => part is double number && number >= 0)) {
                        var dashPattern = string.Join(" ", pattern.Select(part => ((double)part!).ToString("0.###", CultureInfo.InvariantCulture)));
                        if (dashPattern.Length > GraphEdgeStyle.MaximumDashPatternLength) {
                            scope.Unsupported(name, "The dash pattern exceeds the graph edge style length limit.");
                            break;
                        }
                        edge.Dashes = true;
                        edge.Style.DashPattern = dashPattern;
                        scope.Mapped(name, "Edge Style.DashPattern.");
                    } else scope.Invalid(name, value, "a boolean or a non-empty array of non-negative numbers");
                    break;
                case "color":
                    ApplyColor(edge, value, scope);
                    break;
                case "font":
                    ApplyFont(edge, value, scope);
                    break;
                case "hidden":
                    if (VisJsonValue.Bool(value) is { } hidden) { edge.Style.Hidden = hidden; scope.Mapped(name, "Edge Style.Hidden."); }
                    else scope.Invalid(name, value, "a boolean");
                    break;
                case "physics":
                    if (VisJsonValue.Bool(value) is { } physics) { edge.Style.Physics = physics; scope.Mapped(name, "Edge Style.Physics."); }
                    else scope.Invalid(name, value, "a boolean");
                    break;
                case "smooth":
                    ApplySmooth(extras, value, scope);
                    break;
                case "selfReference":
                case "selfReferenceSize":
                    scope.Approximated(name, "Self loops use the explorer's loop geometry.");
                    break;
                case "arrowStrikethrough":
                case "chosen":
                case "labelHighlightBold":
                    scope.Unsupported(name, VisNetworkMigrationText.ThemeStates);
                    break;
                case "shadow":
                case "scaling":
                case "widthConstraint":
                case "endPointOffset":
                    scope.Unsupported(name, "Edge " + name + " isn't adjustable; edges end at the node outline.");
                    break;
                default:
                    scope.Unknown(name, "edge");
                    break;
            }
        }
    }

    private static void ApplyArrows(VisNetworkEdge edge, object? value, VisNetworkMigrationScope scope) {
        if (value is string text) {
            var ends = VisNetworkMigrationText.Words(text).ToArray();
            edge.ArrowsTo = ends.Contains("to", StringComparer.OrdinalIgnoreCase);
            edge.ArrowsFrom = ends.Contains("from", StringComparer.OrdinalIgnoreCase);
            edge.ArrowsMiddle = ends.Contains("middle", StringComparer.OrdinalIgnoreCase);
            scope.Mapped("arrows", "Edge TargetArrow, SourceArrow and MiddleArrow.");
            return;
        }

        if (value is not VisJsonObject arrows) {
            scope.Invalid("arrows", value, "a string or object");
            return;
        }

        var child = scope.Child("arrows");
        foreach (var entry in arrows.Entries) {
            if (entry.Key is not ("to" or "from" or "middle")) { child.Unknown(entry.Key, "arrow"); continue; }
            bool? enabled = entry.Value is true;
            GraphEdgeArrowShape? shape = null;
            if (entry.Value is VisJsonObject end) {
                enabled = end.TryGet("enabled", out var flag) ? VisJsonValue.Bool(flag) : true;
                var endScope = child.Child(entry.Key);
                foreach (var option in end.Entries) {
                    switch (option.Key) {
                        case "enabled":
                            if (enabled.HasValue) endScope.Mapped("enabled", "Arrow on or off.");
                            else endScope.Invalid("enabled", option.Value, "a boolean");
                            break;
                        case "type":
                            if (option.Value is not string type) { endScope.Invalid("type", option.Value, "a string"); break; }
                            shape = ArrowShape(type, out var exact);
                            if (exact) endScope.Mapped("type", "Arrow mark " + shape + ".");
                            else endScope.Approximated("type", "Arrow type " + type + " draws as an arrow.");
                            break;
                        case "scaleFactor":
                            if (VisJsonValue.Number(option.Value) is { } scale && scale > 0) { edge.Style.ArrowScale = scale; endScope.Approximated("scaleFactor", "One scale applies to every arrow on the edge."); }
                            else endScope.Invalid("scaleFactor", option.Value, "a positive number");
                            break;
                        default:
                            endScope.Unsupported(option.Key, "Image arrows and arrow offsets aren't available.");
                            break;
                    }
                }
            } else if (entry.Value is not bool) {
                child.Invalid(entry.Key, entry.Value, "a boolean or object");
                continue;
            } else child.Mapped(entry.Key, "Arrow on or off.");

            if (entry.Key == "to") { edge.ArrowsTo = enabled ?? edge.ArrowsTo; if (shape.HasValue) edge.Style.TargetArrowShape = shape.Value; }
            else if (entry.Key == "from") { edge.ArrowsFrom = enabled ?? edge.ArrowsFrom; if (shape.HasValue) edge.Style.SourceArrowShape = shape.Value; }
            else { edge.ArrowsMiddle = enabled ?? edge.ArrowsMiddle; if (shape.HasValue) edge.Style.MiddleArrowShape = shape.Value; }
        }
    }

    private static GraphEdgeArrowShape ArrowShape(string? type, out bool exact) {
        exact = true;
        switch (type) {
            case "arrow": return GraphEdgeArrowShape.Arrow;
            case "vee": return GraphEdgeArrowShape.Vee;
            case "triangle": return GraphEdgeArrowShape.Triangle;
            case "bar": return GraphEdgeArrowShape.Bar;
            case "circle": return GraphEdgeArrowShape.Circle;
            case "diamond": return GraphEdgeArrowShape.Diamond;
            default: exact = false; return GraphEdgeArrowShape.Arrow;
        }
    }

    private static void ApplyColor(VisNetworkEdge edge, object? value, VisNetworkMigrationScope scope) {
        if (value is string) {
            if (VisJsonValue.Color(value) is { } color) { edge.Style.Color = color; scope.Mapped("color", "Edge Style.Color."); }
            else scope.Unsupported("color", "Only plain CSS colours are accepted.");
            return;
        }

        if (value is not VisJsonObject colors) {
            scope.Invalid("color", value, "a colour string or object");
            return;
        }

        var child = scope.Child("color");
        foreach (var entry in colors.Entries) {
            switch (entry.Key) {
                case "color":
                    if (VisJsonValue.Color(entry.Value) is { } color) { edge.Style.Color = color; child.Mapped("color", "Edge Style.Color."); }
                    else child.Unsupported("color", "Only plain CSS colours are accepted.");
                    break;
                case "inherit":
                    if (entry.Value is false) child.NotNeeded("inherit", "Edges use their own colour by default.");
                    else child.Unsupported("inherit", "Edges don't take their colour from a node; set color instead.");
                    break;
                case "highlight":
                case "hover":
                    child.Unsupported(entry.Key, VisNetworkMigrationText.ThemeStates);
                    break;
                case "opacity":
                    child.Unsupported("opacity", "Edge opacity isn't adjustable; focus and filters dim edges.");
                    break;
                default:
                    child.Unknown(entry.Key, "edge colour");
                    break;
            }
        }
    }

    private static void ApplyFont(VisNetworkEdge edge, object? value, VisNetworkMigrationScope scope) {
        if (value is string font && VisNetworkMigrationText.FontColor(font) is { } shorthandColor) {
            edge.Style.LabelColor = shorthandColor;
            scope.Approximated("font", "The label colour is kept. " + VisNetworkMigrationText.ThemeTypography);
        } else if (value is VisJsonObject options) {
            var child = scope.Child("font");
            foreach (var option in options.Entries) {
                if (option.Key != "color") child.Unsupported(option.Key, VisNetworkMigrationText.ThemeTypography);
                else if (VisJsonValue.Color(option.Value) is { } color) {
                    edge.Style.LabelColor = color;
                    child.Mapped(option.Key, "Edge label colour.");
                } else child.Unsupported(option.Key, "Only plain CSS colours are accepted.");
            }
        } else scope.Unsupported("font", VisNetworkMigrationText.ThemeTypography);
    }

    private static void ApplySmooth(VisNetworkMigrationEdgeExtras extras, object? value, VisNetworkMigrationScope scope) {
        if (value is bool enabled) {
            extras.SmoothEnabled = enabled;
            scope.Mapped("smooth", enabled ? "Use the configured curve type." : "Straight edge.");
            return;
        }

        if (value is not VisJsonObject smooth) {
            scope.Invalid("smooth", value, "a boolean or object");
            return;
        }

        var child = scope.Child("smooth");
        // An option object without an enabled flag turns on smoothing, as in vis-network.
        if (!smooth.TryGet("enabled", out var flag)) extras.SmoothEnabled = true;
        else if (flag is bool isEnabled) extras.SmoothEnabled = isEnabled;
        foreach (var entry in smooth.Entries) {
            switch (entry.Key) {
                case "enabled":
                    if (entry.Value is bool) child.Mapped("enabled", "Curved or straight edge.");
                    else child.Invalid("enabled", entry.Value, "a boolean");
                    break;
                case "type":
                    if (entry.Value is not string type) { child.Invalid("type", entry.Value, "a string"); break; }
                    if (type is "dynamic" or "continuous") {
                        extras.Shape = type == "continuous" ? GraphEdgeShape.ContinuousCurve : GraphEdgeShape.DynamicCurve;
                        child.Mapped("type", type == "continuous" ? "Continuous curved edge." : "Dynamic curved edge.");
                    } else {
                        extras.Shape = GraphEdgeShape.Curve;
                        child.Approximated("type", "Curve type " + type + " draws as a fixed curve.");
                    }
                    break;
                default:
                    child.Unsupported(entry.Key, "Curve roundness and direction are computed by the explorer.");
                    break;
            }
        }
    }
}
