using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Topology;

internal sealed partial class VisualTopologyCompiler {
    private void BuildGroupHeaderBand(TopologyGroup group, TopologyGroupHeaderBand band, ChartRect bounds,
        ChartColor fill, SvgPaint fillPaint, ChartColor stroke, SvgPaint strokePaint, double strokeWidth,
        GroupCaptionSurface parent, bool active, List<ChartRect> headerParts) {
        var sourceBand = band.Bounds(group);
        var header = Bounds(sourceBand.X, sourceBand.Y, sourceBand.Width, sourceBand.Height);
        var body = band.OnLeft
            ? new ChartRect(header.Right, bounds.Top, Math.Max(0, bounds.Right - header.Right), bounds.Height)
            : new ChartRect(bounds.Left, header.Bottom, bounds.Width, Math.Max(0, bounds.Bottom - header.Bottom));
        var headerFill = Highlight(band.Fill, active);
        var headerPaint = SvgPaint.Literal(headerFill);
        var surfaceOpacity = group.SurfaceOpacity ?? 1;
        var dash = SurfaceDash(group.DashPattern);
        if (body.Width > 0 && body.Height > 0)
            _builder.Rect(body, fill, role: "topology-group-body", paint: new VisualScenePaintBinding(fillPaint), opacity: surfaceOpacity);
        if (header.Width > 0 && header.Height > 0)
            _builder.Rect(header, headerFill, role: "topology-group-header", paint: new VisualScenePaintBinding(headerPaint), opacity: surfaceOpacity);
        SurfaceRectangle(bounds, null, stroke, strokeWidth, 0, "topology-group-surface", dash,
            new VisualScenePaintBinding(stroke: strokePaint), surfaceOpacity);
        if (band.DrawDivider && band.Thickness > 0 && body.Width > 0 && body.Height > 0) {
            var divider = band.OnLeft
                ? new[] { new ChartPoint(header.Right, bounds.Top), new ChartPoint(header.Right, bounds.Bottom) }
                : new[] { new ChartPoint(bounds.Left, header.Bottom), new ChartPoint(bounds.Right, header.Bottom) };
            _builder.Path(ChartPathBuilder.FromPoints(divider), null, stroke, strokeWidth, "topology-group-divider",
                dash: dash, paint: new VisualScenePaintBinding(stroke: strokePaint), opacity: surfaceOpacity);
        }
        if (!_options.IncludeGroupLabels || !group.ShowLabel) return;

        var opacity = (group.Opacity ?? 1) * surfaceOpacity;
        var captionFill = opacity == 1 ? headerFill : headerFill.WithOpacity(headerFill.A / 255d * opacity);
        var captionSurface = parent.Over(captionFill, opacity == 1 ? headerPaint : headerPaint.WithOpacity(captionFill, opacity), true);
        var titleColor = Highlight(Color(group.LabelColor, GroupCaptionInk(captionSurface, _colors.Foreground)), active);
        var titlePaint = group.LabelColor == null
            ? GroupCaptionPaint(captionSurface, titleColor, active, false) : GroupLabelPaint(group, titleColor, active);
        var x = header.Left + header.Width / 2;
        var y = header.Top + header.Height / 2;
        var width = band.OnLeft ? header.Height : header.Width;
        var height = band.OnLeft ? header.Width : header.Height;
        var padding = band.LabelPadding * _scale;
        var title = new ChartRect(x - width / 2 + padding, y - height / 2 + padding,
            Math.Max(0, width - padding * 2), Math.Max(0, height - padding * 2));
        using (band.OnLeft ? _builder.PushRotation(-90, x, y) : null) {
            var rows = band.WrapLabel ? _options.MaxNodeLabelLines : TopologyGroupHeader.CaptionRows(group.Label, _options);
            var ink = Text(group.LabelContent, title, TextPolicySize(_context.Theme.Typography.DataLabelSize), titleColor, 600,
                "topology-group-label", maxLines: rows, centered: true, paint: titlePaint, opacity: HighlightFactor(active),
                verticallyCentered: true, wrapLabel: band.WrapLabel);
            if (ink.HasValue) headerParts.Add(sourceBand);
        }
    }
}
