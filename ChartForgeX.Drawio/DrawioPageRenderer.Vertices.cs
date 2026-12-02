using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.Typography;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private void AddNode(PlacedVertex vertex, DrawioCell cell, DrawioStyle style, string? parentGroup, DrawioCell? layer) {
        var isStencil = FindStencil(style.Peek("shape"), cell.Id, out var stencil);
        if (isStencil) style.Get("shape");
        var shape = NodeShape(style);
        bool textBox = shape == TopologyNodeShape.TextBlock;
        var bounds = vertex.Bounds;
        var text = Label(cell, style);
        var fill = style.Color("fillColor", shape == TopologyNodeShape.TextBlock ? ChartColor.Transparent : ChartColor.White, "fillOpacity");
        var stroke = style.Color("strokeColor", shape == TopologyNodeShape.TextBlock ? ChartColor.Transparent : ChartColor.Black, "strokeOpacity");
        if (shape == TopologyNodeShape.TextBlock && (fill.A != 0 || stroke.A != 0)) shape = TopologyNodeShape.Rectangle;
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var node = new TopologyNode {
            Id = cell.Id, GroupId = parentGroup, X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
            Shape = shape, BackgroundColor = fill, BorderColor = stroke, PreserveDisplayModeSize = true, ShowStatusBadge = false,
            LabelContent = text, ShowLabel = !string.IsNullOrWhiteSpace(text.PlainText), TextStyle = TextStyle(style), StrokeWidth = strokeWidth,
            Opacity = style.Number("opacity", 0, 100) / 100
        };
        var rounded = style.Flag("rounded", shape == TopologyNodeShape.Rounded);
        var absoluteArc = style.Flag("absoluteArcSize");
        var arc = style.Number("arcSize", 0, 100);
        if (shape is TopologyNodeShape.Rectangle or TopologyNodeShape.Rounded) {
            node.CornerRadius = rounded
                ? absoluteArc ? (arc ?? 20) / 2 : Math.Min(bounds.Width, bounds.Height) * (arc ?? 15) / 100
                : 0;
        } else if (arc.HasValue || rounded) style.UnsupportedValue("rounded");
        node.ContentPadding = style.Number("spacing", 0, 256);
        AddDashPattern(style, node.DashPattern, strokeWidth);
        if (stencil != null) {
            if (rounded || absoluteArc || arc.HasValue) style.UnsupportedValue("rounded");
            vertex.HasStencilSurface = PaintStencil(node, stencil, fill, stroke, strokeWidth);
        }
        if ((style.Get("align") ?? (textBox ? "left" : "center")) != "center") style.UnsupportedValue("align");
        if ((style.Get("verticalAlign") ?? (textBox ? "top" : "middle")) != "middle") style.UnsupportedValue("verticalAlign");
        var whiteSpace = style.Get("whiteSpace");
        if (whiteSpace is not (null or "wrap" or "nowrap")) style.UnsupportedValue("whiteSpace");
        if (node.ShowLabel) {
            if (whiteSpace == "wrap") _hasWrappedLabels = true;
            else _noWrapLabels.Add(cell.Id);
        }
        if (node.Opacity != 0) {
            if (vertex.HasStencilSurface) {
                vertex.StencilInkBounds = CaptureStencilInkBounds(node, bounds);
                vertex.HasVisibleInk = vertex.StencilInkBounds.HasValue;
            } else {
                vertex.HasVisibleInk = fill.A != 0 || stroke.A != 0 || node.ShowLabel;
            }
        }
        PreserveSource(node.Metadata, layer, vertex.Order);
        _chart.Nodes.Add(node);
    }

    private static ChartRect? CaptureStencilInkBounds(TopologyNode node, ChartRect cellBounds) {
        ChartRect? ink = node.ShowLabel ? cellBounds : null;
        foreach (var part in node.SurfacePaths) {
            if (!(part.Fill?.A > 0 || part.Stroke?.A > 0 && part.StrokeWidth > 0)) continue;
            var path = node.SurfacePathInkBounds(part);
            if (ink is not ChartRect previous) {
                ink = path;
                continue;
            }
            var left = Math.Min(previous.Left, path.Left);
            var top = Math.Min(previous.Top, path.Top);
            ink = new ChartRect(left, top, Math.Max(previous.Right, path.Right) - left, Math.Max(previous.Bottom, path.Bottom) - top);
        }
        return ink;
    }

    private void AddGroup(PlacedVertex vertex, DrawioCell cell, DrawioStyle style, string? parentGroup, DrawioCell? layer) {
        var sourceShape = style.Get("shape");
        var plainGroup = sourceShape == "group";
        if (!plainGroup && sourceShape is not (null or "rectangle"))
            Report("UnsupportedFeature", "The compound shape was approximated as a rectangular group.", cell.Id);
        if (style.Flag("rounded")) style.UnsupportedValue("rounded");
        var bounds = vertex.Bounds;
        var text = Label(cell, style);
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var group = new TopologyGroup {
            Id = cell.Id, ParentGroupId = parentGroup, X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
            LabelContent = text, ShowLabel = !string.IsNullOrWhiteSpace(text.PlainText),
            BackgroundColor = style.Color("fillColor", plainGroup ? ChartColor.Transparent : ChartColor.White, "fillOpacity"),
            BorderColor = style.Color("strokeColor", plainGroup ? ChartColor.Transparent : ChartColor.Black, "strokeOpacity"),
            TextStyle = TextStyle(style), StrokeWidth = strokeWidth,
            Opacity = style.Number("opacity", 0, 100) / 100
        };
        if (group.ShowLabel) Report("UnsupportedFeature", "A compound caption uses the native group headline position.", cell.Id);
        AddDashPattern(style, group.DashPattern, strokeWidth);
        vertex.HasVisibleInk = group.Opacity != 0 && (group.BackgroundColor.GetValueOrDefault().A != 0
            || group.BorderColor.GetValueOrDefault().A != 0 || group.ShowLabel);
        PreserveSource(group.Metadata, layer, vertex.Order);
        _chart.Groups.Add(group);
    }

    private static TopologyNodeShape NodeShape(DrawioStyle style) {
        var name = style.Get("shape");
        string expectedPerimeter = name switch { "ellipse" => "ellipsePerimeter", "rhombus" => "rhombusPerimeter", _ => "rectanglePerimeter" };
        style.Default("perimeter", expectedPerimeter);
        switch (name) {
            case null:
            case "rectangle":
                return TopologyNodeShape.Rectangle;
            case "ellipse":
                return TopologyNodeShape.Ellipse;
            case "rhombus":
                return TopologyNodeShape.Diamond;
            case "text":
                return TopologyNodeShape.TextBlock;
            default:
                style.UnsupportedValue("shape");
                return TopologyNodeShape.Rectangle;
        }
    }

    private TextContent Label(DrawioCell cell, DrawioStyle style) {
        var length = cell.Label?.Length ?? 0;
        if (length > MaximumCaptionLength || length > MaximumPageCaptionCharacters - _captionCharacters)
            throw RenderLimit("The draw.io page exceeds the caption rendering limit.", cell.Id);
        _captionCharacters += length;
        var html = style.Flag("html");
        return DrawioLabelText.Read(cell.Label, html, () =>
            Report("UnsupportedFeature", "Some markup in this caption was reduced to native text.", cell.Id));
    }

    private static TextStyleOverride TextStyle(DrawioStyle style, double defaultSize = 12) {
        var size = style.Number("fontSize", 1, 512) ?? defaultSize;
        var family = style.Get("fontFamily");
        if (family != null && (family.Length > 128 || family.Any(character =>
            !char.IsLetterOrDigit(character) && character != ' ' && character != '-' && character != ',' && character != '_'))) {
            style.UnsupportedValue("fontFamily");
            family = null;
        }
        var flags = style.Number("fontStyle", 0, 15) ?? 0;
        if (flags != Math.Floor(flags)) style.UnsupportedValue("fontStyle");
        int font = (int)flags;
        return new TextStyleOverride {
            FontSize = size, FontFamily = family, FontWeight = (font & 1) != 0 ? 700 : 400,
            Italic = (font & 2) != 0, Underline = (font & 4) != 0, Strikethrough = (font & 8) != 0,
            Color = style.Color("fontColor", ChartColor.Black, "textOpacity")
        };
    }

    private static void AddDashPattern(DrawioStyle style, ICollection<double> pattern, double strokeWidth) {
        var dashed = style.Flag("dashed");
        var fixedDash = style.Flag("fixDash");
        var source = style.Get("dashPattern");
        if (!dashed) return;
        var values = (source ?? "3 3").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length < 2 || values.Length > 16 || values.Length % 2 != 0) {
            style.UnsupportedValue("dashPattern");
            return;
        }
        foreach (var value in values) {
            if (!double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var length)
                || !(length > 0 && length <= 256)) {
                pattern.Clear();
                style.UnsupportedValue("dashPattern");
                return;
            }
            pattern.Add(length * (fixedDash ? 1 : strokeWidth));
        }
    }
}
