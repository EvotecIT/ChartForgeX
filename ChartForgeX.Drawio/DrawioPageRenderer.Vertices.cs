using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.Typography;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private static void ApplyCaptionAlignment(TopologyNode node, DrawioStyle style, string align, string vertical, bool rectangular = true) {
        if (!rectangular) {
            if (align != "center") style.UnsupportedValue("align");
            if (vertical != "middle") style.UnsupportedValue("verticalAlign");
            return;
        }
        switch (align) {
            case "left": node.PrimaryLabelAlignment = TextAlignment.Left; break;
            case "right": node.PrimaryLabelAlignment = TextAlignment.Right; break;
            case "center": break;
            default: style.UnsupportedValue("align"); break;
        }
        switch (vertical) {
            case "top": node.ContentVerticalAlignment = TopologyLabelVerticalAlignment.Top; break;
            case "bottom": node.ContentVerticalAlignment = TopologyLabelVerticalAlignment.Bottom; break;
            case "middle": break;
            default: style.UnsupportedValue("verticalAlign"); break;
        }
        // Keep authored draw.io alignment available to editable consumers of the common envelope.
        if (node.PrimaryLabelAlignment.HasValue) node.Metadata["drawio.align"] = align;
        if (node.ContentVerticalAlignment.HasValue) node.Metadata["drawio.verticalAlign"] = vertical;
    }

    private void AddNode(PlacedVertex vertex, DrawioCell cell, DrawioStyle style, string? parentGroup, DrawioCell? layer) {
        var sourceShape = style.Peek("shape");
        var sourcePerimeter = style.Peek("perimeter");
        if (sourcePerimeter == "orthogonalPerimeter" && sourceShape is null or "rectangle") {
            vertex.OrthogonalPerimeter = true;
            style.Get("perimeter");
            style.Get("points");
        }
        var sourceDirection = style.Peek("direction");
        var isStencil = FindStencil(sourceShape, cell.Id, out var stencil);
        // The offline flowchart definitions draw one closed outline first, then
        // interior rules. Supplied definitions may have unrelated subpaths.
        var localSymbol = stencil != null && ReferenceEquals(stencil, DrawioFlowchartStencils.Library.Find(sourceShape!));
        if (localSymbol && sourcePerimeter == "ellipsePerimeter" &&
            sourceShape is "mxgraph.flowchart.on-page_reference" or "mxgraph.flowchart.or_2" or "mxgraph.flowchart.summing_junction")
            style.Get("perimeter");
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
        // Select the measured content layout even when no padding was authored.
        if (shape == TopologyNodeShape.TextBlock) node.ContentPadding ??= 0;
        AddDashPattern(style, node.DashPattern, strokeWidth);
        bool hasCustomSurface = false;
        if (stencil != null) {
            if (rounded || absoluteArc || arc.HasValue) style.UnsupportedValue("rounded");
            hasCustomSurface = PaintStencil(node, stencil, fill, stroke, strokeWidth);
        } else if (IsCommonPathShape(sourceShape)) {
            if (rounded || absoluteArc || arc.HasValue) style.UnsupportedValue("rounded");
            node.CornerRadius = 0;
            hasCustomSurface = PaintCommonPathShape(node, sourceShape!, style, fill, stroke, strokeWidth);
        }
        if (hasCustomSurface && sourcePerimeter != "rectanglePerimeter" && node.SurfacePaths.Count > 0) {
            var body = node.SurfacePaths[0];
            // A compound or open stencil has no unambiguous outer contour.
            if (body.Close && (!isStencil || localSymbol || node.SurfacePaths.Count == 1) &&
                !body.Commands.Skip(1).Any(command => command.Command == 'M')) {
                try { vertex.Contour = body.Capture().Flatten(1, 4096); }
                catch (ArgumentException) { /* Oversized curves retain the rectangular fallback below. */ }
            }
            vertex.ApproximatesPerimeter = vertex.Contour == null && (isStencil || body.Close || sourcePerimeter != null);
        }
        vertex.HasTurnedAnchors = hasCustomSurface && sourceDirection is "north" or "west" or "south";
        style.Default("shadow", "0");
        if (localSymbol && !node.ShowLabel) {
            // The palette places some optional captions below the shape.
            if (style.Peek("verticalLabelPosition") is "top" or "bottom" or "middle") style.Get("verticalLabelPosition");
            if (style.Peek("verticalAlign") is "top" or "bottom") style.Get("verticalAlign");
        }
        ApplyCaptionAlignment(node, style, style.Get("align") ?? (textBox ? "left" : "center"),
            style.Get("verticalAlign") ?? (textBox ? "top" : "middle"), sourceShape is null or "text" or "rectangle");
        var whiteSpace = style.Get("whiteSpace");
        if (whiteSpace is not (null or "wrap" or "nowrap")) style.UnsupportedValue("whiteSpace");
        if (node.ShowLabel) node.WrapPrimaryLabel = whiteSpace == "wrap";
        if (node.Opacity != 0) {
            vertex.InkBounds = hasCustomSurface
                ? CaptureSurfaceInkBounds(node, bounds)
                : CaptureOrdinaryInkBounds(bounds, fill.A > 0 || node.ShowLabel, stroke, strokeWidth);
        }
        PreserveSource(node.Metadata, layer, vertex.Order);
        vertex.Node = node;
        _chart.Nodes.Add(node);
    }

    private static ChartRect? CaptureOrdinaryInkBounds(ChartRect bounds, bool hasInteriorInk, ChartColor stroke, double strokeWidth) {
        if (stroke.A == 0) return hasInteriorInk ? bounds : null;
        var half = strokeWidth / 2;
        return new ChartRect(bounds.X - half, bounds.Y - half, bounds.Width + strokeWidth, bounds.Height + strokeWidth);
    }

    private static ChartRect? CaptureSurfaceInkBounds(TopologyNode node, ChartRect cellBounds) {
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
        if (sourceShape is "umlFrame" or "umlLifeline") {
            AddSequenceGroup(vertex, cell, style, parentGroup, layer, sourceShape == "umlFrame");
            return;
        }
        var plainGroup = sourceShape == "group";
        var swimlane = sourceShape == "swimlane";
        if (!plainGroup && !swimlane && sourceShape is not (null or "rectangle"))
            Report("UnsupportedFeature", "The compound shape was approximated as a rectangular group.", cell.Id);
        if (style.Flag("rounded")) style.UnsupportedValue("rounded");
        var bounds = vertex.Bounds;
        var text = Label(cell, style);
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var group = new TopologyGroup {
            Id = cell.Id, ParentGroupId = parentGroup, X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height,
            LabelContent = text, ShowLabel = !string.IsNullOrWhiteSpace(text.PlainText),
            BackgroundColor = swimlane ? null : style.Color("fillColor", plainGroup ? ChartColor.Transparent : ChartColor.White, "fillOpacity"),
            BorderColor = style.Color("strokeColor", plainGroup ? ChartColor.Transparent : ChartColor.Black, "strokeOpacity"),
            TextStyle = TextStyle(style), StrokeWidth = strokeWidth,
            Opacity = style.Number("opacity", 0, 100) / 100
        };
        if (swimlane) ApplySwimlaneStyle(group, style);
        else if (group.ShowLabel) Report("UnsupportedFeature", "A compound caption uses the native group headline position.", cell.Id);
        AddDashPattern(style, group.DashPattern, strokeWidth);
        if (swimlane && group.DashPattern.Count > 0 && group.Opacity != 0 && group.BorderColor.GetValueOrDefault().A > 0)
            Report("UnsupportedFeature", "A dashed swimlane uses a continuous outer-border dash phase.", cell.Id);
        if (group.Opacity != 0) {
            bool hasInteriorInk = group.BackgroundColor.GetValueOrDefault().A > 0 || group.HeaderBand?.Fill.A > 0 || group.ShowLabel;
            vertex.InkBounds = CaptureOrdinaryInkBounds(bounds, hasInteriorInk, group.BorderColor.GetValueOrDefault(), strokeWidth);
        }
        PreserveSource(group.Metadata, layer, vertex.Order);
        _chart.Groups.Add(group);
    }

    private static TopologyNodeShape NodeShape(DrawioStyle style) {
        var name = style.Get("shape");
        var perimeter = style.Get("perimeter");
        var expectedPerimeter = name switch {
            "ellipse" => "ellipsePerimeter",
            "rhombus" => "rhombusPerimeter",
            "triangle" => "trianglePerimeter",
            "hexagon" => "hexagonPerimeter2",
            "parallelogram" => "parallelogramPerimeter",
            _ => "rectanglePerimeter"
        };
        if (perimeter != null && perimeter != expectedPerimeter && !(name == "hexagon" && perimeter == "hexagonPerimeter")
            && !(perimeter == "rectanglePerimeter" && IsCommonPathShape(name)))
            style.UnsupportedValue("perimeter");
        switch (name) {
            case null:
            case "rectangle":
            case "triangle":
            case "hexagon":
            case "parallelogram":
            case "umlDestroy":
            case "cloud":
            case "cylinder":
            case "cylinder3":
            case "process":
            case "process2":
            case "document":
            case FlowchartDocument:
            case "line":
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
