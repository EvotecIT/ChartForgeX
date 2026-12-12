using System;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    // A sequence frame's fill applies to the title tab. Its body and the area
    // under a participant head must let the messages and activation bars show.
    private void AddSequenceGroup(PlacedVertex vertex, DrawioCell cell, DrawioStyle style,
        string? parentGroup, DrawioCell? layer, bool frame) {
        var box = vertex.Bounds;
        var strokeWidth = style.Number("strokeWidth", .01, 1024) ?? 1;
        var stroke = style.Color("strokeColor", ChartColor.Black, "strokeOpacity");
        var fill = style.Color("fillColor", ChartColor.White, "fillOpacity");
        var opacity = style.Number("opacity", 0, 100) / 100;
        var group = new TopologyGroup {
            Id = cell.Id, ParentGroupId = parentGroup, X = box.X, Y = box.Y, Width = box.Width, Height = box.Height,
            ShowLabel = false, Opacity = opacity, StrokeWidth = strokeWidth,
            BackgroundColor = frame ? style.Color("swimlaneFillColor", ChartColor.Transparent) : ChartColor.Transparent,
            BorderColor = frame ? stroke : ChartColor.Transparent
        };
        PreserveSource(group.Metadata, layer, vertex.Order);
        _chart.Groups.Add(group);
        var label = Label(cell, style);
        var textStyle = TextStyle(style);
        var width = frame ? Math.Min(box.Width, Math.Max(10, style.Number("width", 0, MaximumResolvedCoordinate) ?? 60)) : box.Width;
        var height = frame ? Math.Min(box.Height, Math.Max(15, style.Number("height", 0, MaximumResolvedCoordinate) ?? 30))
            : Math.Min(box.Height, style.Number("size", 0, MaximumResolvedCoordinate) ?? 40);
        var participant = frame ? null : style.Get("participant");
        var whiteSpace = style.Get("whiteSpace");
        if (whiteSpace is not (null or "wrap" or "nowrap")) style.UnsupportedValue("whiteSpace");
        style.Default("verticalAlign", participant == null ? "middle" : "top");
        style.Default("align", "center");
        style.Get("container");
        style.Get("collapsible");
        style.Get("recursiveResize");
        var header = new TopologyNode {
            Id = NextId("header"), GroupId = cell.Id, X = box.X, Y = box.Y, Width = width, Height = Math.Max(1, height),
            Shape = TopologyNodeShape.Rectangle, CornerRadius = 0, BackgroundColor = fill, BorderColor = stroke,
            LabelContent = label, ShowLabel = !string.IsNullOrWhiteSpace(label.PlainText), TextStyle = textStyle,
            WrapPrimaryLabel = whiteSpace == "wrap", ContentPadding = 1, PreserveDisplayModeSize = true,
            StrokeWidth = strokeWidth, Opacity = opacity, ShowStatusBadge = false
        };
        header.Metadata["drawio.headerOf"] = cell.Id;
        if (frame) {
            var tab = ChartPathBuilder.FromPoints(new[] { new ChartPoint(0, 0), new ChartPoint(width, 0),
                new ChartPoint(width, Math.Max(0, height - 15)), new ChartPoint(Math.Max(0, width - 10), height),
                new ChartPoint(0, height) });
            if (!TryAddSurfacePaths(header, new[] { new TopologyPathDecoration("tab", Geometry(tab), fill, stroke, strokeWidth, close: true) }))
                Report("UnsupportedFeature", "The frame tab was simplified to a rectangle.", cell.Id);
            style.Get("boundedLbl");
        } else {
            style.Default("perimeter", "lifelinePerimeter");
            style.Default("outlineConnect", "0");
            vertex.ApproximatesPerimeter = true;
            if (height < box.Height) {
                var line = ChartPathBuilder.FromPoints(new[] { new ChartPoint(vertex.Center.X, box.Top + height),
                    new ChartPoint(vertex.Center.X, box.Bottom) });
                AddDecoration(line, null, false, new[] { 4d, 4d });
            }
            if (participant != null) {
                var fontSize = textStyle.FontSize ?? 12;
                var textWidth = ChartForgeX.Raster.RgbaCanvas.MeasureTextWidth(label.PlainText, fontSize, null);
                header.Width = Math.Max(width, Math.Min(512, textWidth + 18));
                header.X = vertex.Center.X - header.Width / 2;
                if (height > 0 && participant is "umlActor" or "umlEntity") {
                    var actor = participant == "umlActor";
                    var radius = Math.Min(width, height) * (actor ? .24 : .45);
                    var center = vertex.Center.X;
                    var circle = ChartPathBuilder.Ellipse(center, box.Top + radius, radius, radius);
                    AddDecoration(circle, fill.WithOpacity(fill.A / 255d * (opacity ?? 1)), true);
                    var body = new SymbolPath(p => new ChartPoint(box.Left + p.X * width, box.Top + p.Y * height));
                    if (actor) {
                        body.Move(.5, 2 * radius / height);
                        body.Line(.5, .65);
                        body.Move(0, .4);
                        body.Line(1, .4);
                        body.Move(0, 1);
                        body.Line(.5, .65);
                        body.Line(1, 1);
                    } else {
                        body.Move(0, 2 * radius / height);
                        body.Line(1, 2 * radius / height);
                    }
                    AddDecoration(body.Build(), null, false);
                    header.Y = box.Top + (style.Number("spacingTop", 0, 4096) ?? height);
                    header.Height = Math.Max(26, fontSize * 2);
                    header.Shape = TopologyNodeShape.TextBlock;
                    header.CornerRadius = null;
                    header.BorderColor = ChartColor.Transparent;
                    header.BackgroundColor = ChartColor.Transparent;
                    Report("ParticipantApproximated", "The participant symbol uses native proportions and caption spacing.", cell.Id);
                } else Report("UnsupportedFeature", "The custom participant uses a labelled lifeline head.", cell.Id);
            }
            if (height == 0) {
                header.BackgroundColor = header.BorderColor = ChartColor.Transparent;
                header.ShowLabel = false;
                if (label.PlainText.Length > 0) Report("UnsupportedFeature", "The zero-height lifeline head omits its caption.", cell.Id);
            }
        }
        _chart.Nodes.Add(header);
        if (opacity != 0) {
            var bounds = frame ? box : new ChartRect(header.X, box.Top, header.Width, Math.Max(box.Height, header.Y + header.Height - box.Top));
            var hasInterior = header.ShowLabel || header.BackgroundColor.GetValueOrDefault().A > 0 || group.BackgroundColor.GetValueOrDefault().A > 0;
            vertex.InkBounds = CaptureOrdinaryInkBounds(bounds, hasInterior, stroke, strokeWidth);
        }

        void AddDecoration(ChartPath path, ChartColor? background, bool close, double[]? dash = null) {
            if (_authoredPaths >= TopologyPathDecoration.MaximumPaths ||
                path.Commands.Count > TopologyPathDecoration.MaximumTotalCommands - _authoredPathCommands)
                throw RenderLimit("The sequence exceeds the page path budget.", cell.Id);
            _chart.PathDecorations.Add(new TopologyPathDecoration(NextId("lifeline"), Geometry(path), background,
                stroke.WithOpacity(stroke.A / 255d * (opacity ?? 1)), strokeWidth, close, dash));
            _authoredPaths++;
            _authoredPathCommands += path.Commands.Count;
        }
    }

    private static SvgPathData Geometry(ChartPath path) => new(TopologyPathGeometry.FromNativePath(path).Commands);

    private static ChartPath DestroyContour(Func<ChartPoint, ChartPoint> project) {
        var cross = new SymbolPath(project);
        cross.Move(0, 0);
        cross.Line(1, 1);
        cross.Move(1, 0);
        cross.Line(0, 1);
        return cross.Build();
    }
}
