using System;

namespace ChartForgeX.Interactivity;

internal static class VisNetworkMigrationNodes {
    internal static void Apply(VisJsonObject source, VisNetworkNode node, VisNetworkMigrationNodeExtras extras, VisNetworkMigrationReport? report, string path, bool global, VisJsonObject? nodeOverrides = null) {
        var scope = new VisNetworkMigrationScope(report, path);
        foreach (var entry in source.Entries) {
            var name = entry.Key;
            // An item override replaces the group's whole property. Label font fields are merged separately in vis-network.
            if (name != "font" && nodeOverrides != null && nodeOverrides.TryGet(name, out var nodeValue) && nodeValue != null) continue;
            var value = entry.Value;
            switch (name) {
                case "id":
                    if (global) { scope.Unsupported(name, "Shared node options can't set an id."); break; }
                    if (VisJsonValue.Id(value) is { } id) { node.Id = id; scope.Mapped(name, "Node id. Ids that aren't ChartForgeX tokens are rewritten and kept in vis.id metadata."); }
                    else scope.Invalid(name, value, "a string or number");
                    break;
                case "label":
                    if (value is string label) { node.Label = label; scope.Mapped(name, "Node label."); }
                    else scope.Invalid(name, value, "a string");
                    break;
                case "title":
                    if (value is string title && title.Trim().Length > 0) { extras.Tooltip = title; scope.Mapped(name, "Node tooltip, shown as plain text."); }
                    else scope.Unsupported(name, "Only plain-text titles are kept; HTML element titles can't be serialized.");
                    break;
                case "group":
                    if (VisJsonValue.Id(value) is { } group) { node.Group = group; scope.Mapped(name, "Node GroupId, with the group's options applied."); }
                    else scope.Invalid(name, value, "a string");
                    break;
                case "x":
                    if (VisJsonValue.Number(value) is { } x) { node.X = x; scope.Mapped(name, "Node position; it's used once both x and y are set."); }
                    else scope.Invalid(name, value, "a number");
                    break;
                case "y":
                    if (VisJsonValue.Number(value) is { } y) { node.Y = y; scope.Mapped(name, "Node position; it's used once both x and y are set."); }
                    else scope.Invalid(name, value, "a number");
                    break;
                case "level":
                    if (VisJsonValue.Number(value) is { } level && level >= 0 && level <= int.MaxValue) { node.Level = (int)Math.Round(level); scope.Mapped(name, "Node hierarchy level."); }
                    else scope.Invalid(name, value, "a non-negative number");
                    break;
                case "hidden":
                    if (VisJsonValue.Bool(value) is { } hidden) { extras.Hidden = hidden; scope.Mapped(name, "Node Hidden."); }
                    else scope.Invalid(name, value, "a boolean");
                    break;
                case "fixed":
                    ApplyFixed(extras, value, scope);
                    break;
                case "shape":
                    ApplyShape(node, value, scope);
                    break;
                case "size":
                    if (VisJsonValue.Number(value) is { } size && size > 0) { node.Size = size; scope.Mapped(name, "Node size."); }
                    else scope.Invalid(name, value, "a positive number");
                    break;
                case "color":
                    ApplyColor(node, value, scope);
                    break;
                case "font":
                    ApplyFont(node, value, scope);
                    break;
                case "image":
                    if (value is string image && !string.IsNullOrWhiteSpace(image)) { node.Image = image; scope.Mapped(name, "Node image."); }
                    else if (value is VisJsonObject images && images.TryGet("unselected", out var unselected) && unselected is string plain && !string.IsNullOrWhiteSpace(plain)) {
                        node.Image = plain;
                        scope.Approximated(name, "The unselected image is used in every state.");
                    } else scope.Invalid(name, value, "a non-empty image URL");
                    break;
                case "icon":
                    ApplyIcon(node, value, scope);
                    break;
                case "shadow":
                    ApplyShadow(node, value, scope);
                    break;
                case "physics":
                    scope.Unsupported(name, "Nodes can't leave the physics simulation one by one; set fixed to pin a node instead.");
                    break;
                case "value":
                case "scaling":
                    scope.Unsupported(name, "Value-based node scaling isn't available; set size.");
                    break;
                case "mass":
                    scope.Unsupported(name, "Node mass isn't adjustable; the solvers weight nodes by degree.");
                    break;
                case "opacity":
                    scope.Unsupported(name, "Node opacity isn't adjustable; hidden, filters and focus dimming cover the common uses.");
                    break;
                case "borderWidth":
                case "borderWidthSelected":
                case "chosen":
                case "labelHighlightBold":
                    scope.Unsupported(name, VisNetworkMigrationText.ThemeStates);
                    break;
                case "brokenImage":
                case "imagePadding":
                case "shapeProperties":
                case "margin":
                case "widthConstraint":
                case "heightConstraint":
                    scope.Unsupported(name, "Node box metrics are computed from the label and theme.");
                    break;
                case "ctxRenderer":
                    scope.Unsupported(name, VisNetworkMigrationText.NoCanvasHooks);
                    break;
                default:
                    scope.Unknown(name, "node");
                    break;
            }
        }
    }

    private static void ApplyFixed(VisNetworkMigrationNodeExtras extras, object? value, VisNetworkMigrationScope scope) {
        if (value is bool fixedNode) {
            extras.FixedX = extras.FixedY = fixedNode;
            scope.Mapped("fixed", "Node Fixed.");
        } else if (value is VisJsonObject axes) {
            scope.Approximated("fixed", "Fixing one axis pins both.");
            var child = scope.Child("fixed");
            foreach (var axis in axes.Entries) {
                if (axis.Key is not ("x" or "y")) child.Unknown(axis.Key, "fixed axis");
                else if (axis.Value is not bool flag) child.Invalid(axis.Key, axis.Value, "a boolean");
                else {
                    if (axis.Key == "x") extras.FixedX = flag;
                    else extras.FixedY = flag;
                    child.Approximated(axis.Key, "A node with either axis fixed is pinned.");
                }
            }
        } else scope.Invalid("fixed", value, "a boolean or object");
    }

    private static void ApplyShadow(VisNetworkNode node, object? value, VisNetworkMigrationScope scope) {
        if (value is bool shadow) {
            node.Style.Shadow = shadow;
            scope.Mapped("shadow", "Node shadow.");
        } else if (value is VisJsonObject options) {
            if (!options.TryGet("enabled", out _)) node.Style.Shadow = true;
            var child = scope.Child("shadow");
            foreach (var option in options.Entries) {
                if (option.Key != "enabled") child.Unsupported(option.Key, "The shadow uses the theme's offset, blur and colour.");
                else if (option.Value is bool enabled) { node.Style.Shadow = enabled; child.Mapped(option.Key, "Node shadow."); }
                else child.Invalid(option.Key, option.Value, "a boolean");
            }
            scope.Approximated("shadow", "The shadow uses the theme's offset, blur and colour.");
        } else scope.Invalid("shadow", value, "a boolean or object");
    }

    private static void ApplyShape(VisNetworkNode node, object? value, VisNetworkMigrationScope scope) {
        if (value is not string shape) {
            scope.Invalid("shape", value, "a string");
            return;
        }

        var mapped = shape switch {
            "dot" => VisNetworkNodeShape.Dot,
            "circle" => VisNetworkNodeShape.Circle,
            "ellipse" => VisNetworkNodeShape.Ellipse,
            "box" => VisNetworkNodeShape.Box,
            "database" => VisNetworkNodeShape.Database,
            "text" => VisNetworkNodeShape.Text,
            "image" => VisNetworkNodeShape.Image,
            "circularImage" => VisNetworkNodeShape.CircularImage,
            "diamond" => VisNetworkNodeShape.Diamond,
            "square" => VisNetworkNodeShape.Square,
            "star" => VisNetworkNodeShape.Star,
            "triangle" => VisNetworkNodeShape.Triangle,
            "triangleDown" => VisNetworkNodeShape.TriangleDown,
            "icon" => VisNetworkNodeShape.Icon,
            _ => (VisNetworkNodeShape?)null
        };
        if (mapped.HasValue) {
            node.Shape = mapped;
            scope.Mapped("shape", "Node shape " + shape + ".");
        } else if (shape == "custom") {
            scope.Unsupported("shape", VisNetworkMigrationText.NoCanvasHooks + " The node keeps its group or default shape.");
        } else {
            node.Shape = VisNetworkNodeShape.Circle;
            scope.Approximated("shape", "Shape " + shape + " has no Graph Explorer equivalent and draws as a circle.");
        }
    }

    private static void ApplyColor(VisNetworkNode node, object? value, VisNetworkMigrationScope scope) {
        if (value is string) {
            if (VisJsonValue.Color(value) is { } color) {
                node.Style.BackgroundColor = color;
                node.Style.BorderColor = color;
                scope.Mapped("color", "Node fill and border colour.");
            } else scope.Unsupported("color", "Only plain CSS colours are accepted.");
            return;
        }

        if (value is not VisJsonObject colors) {
            scope.Invalid("color", value, "a colour string or object");
            return;
        }

        var child = scope.Child("color");
        foreach (var entry in colors.Entries) {
            switch (entry.Key) {
                case "background":
                case "border":
                    var color = VisJsonValue.Color(entry.Value);
                    if (color == null) { child.Unsupported(entry.Key, "Only plain CSS colours are accepted."); break; }
                    if (entry.Key == "background") node.Style.BackgroundColor = color;
                    else node.Style.BorderColor = color;
                    child.Mapped(entry.Key, entry.Key == "background" ? "Node fill colour." : "Node border colour.");
                    break;
                case "highlight":
                case "hover":
                    child.Unsupported(entry.Key, VisNetworkMigrationText.ThemeStates);
                    break;
                default:
                    child.Unknown(entry.Key, "node colour");
                    break;
            }
        }
    }

    private static void ApplyFont(VisNetworkNode node, object? value, VisNetworkMigrationScope scope) {
        if (value is string font) {
            // The vis-network shorthand is "size face color".
            var color = VisNetworkMigrationText.FontColor(font);
            if (color != null) node.Style.LabelColor = color;
            scope.Approximated("font", "Only the colour of a font shorthand is kept. " + VisNetworkMigrationText.ThemeTypography);
            return;
        }

        if (value is not VisJsonObject options) {
            scope.Invalid("font", value, "a string or object");
            return;
        }

        var child = scope.Child("font");
        foreach (var entry in options.Entries) {
            if (entry.Key is "color" or "background") {
                var color = VisJsonValue.Color(entry.Value);
                if (color == null) { child.Unsupported(entry.Key, "Only plain CSS colours are accepted."); continue; }
                if (entry.Key == "color") node.Style.LabelColor = color;
                else node.Style.LabelBackgroundColor = color;
                child.Mapped(entry.Key, entry.Key == "color" ? "Node label colour." : "Node label background colour.");
            } else child.Unsupported(entry.Key, VisNetworkMigrationText.ThemeTypography);
        }
    }

    private static void ApplyIcon(VisNetworkNode node, object? value, VisNetworkMigrationScope scope) {
        if (value is not VisJsonObject icon) {
            scope.Invalid("icon", value, "an object");
            return;
        }

        var child = scope.Child("icon");
        foreach (var entry in icon.Entries) {
            if (entry.Key == "code" && entry.Value is string code && !string.IsNullOrWhiteSpace(code)) {
                node.Icon = code;
                child.Mapped("code", "Node icon text.");
            } else child.Unsupported(entry.Key, "Icon fonts aren't loaded; the icon code is drawn as text in the theme font.");
        }
    }
}
