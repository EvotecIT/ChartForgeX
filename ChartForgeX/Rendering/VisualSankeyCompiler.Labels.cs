using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualSankeyCompiler {
    private static void Labels(VisualSceneBuilder builder, ChartRect plot, ChartSankeyModel model, TextStyle[] styles, string[] labels, VisualThemeColors colors, double gap, ChartSankeyOptions options) {
        var columns = LabelColumns(plot, model, options);
        var padding = options.LabelStyle == ChartSankeyLabelStyle.Outlined ? 2d : 0;
        var requests = new List<LabelPlacementRequest>();
        var requestedNodes = new List<ChartSankeyNode>();
        for (int layer = 0; layer <= model.MaxLayer; layer++) {
            var nodes = model.Nodes.Where(n => n.Layer == layer).OrderBy(n => n.Y).ToArray(); if (nodes.Length == 0) continue;
            var column = columns[layer]; var bounds = column.Bounds;
            if (bounds.Width < 1) { builder.AddDiagnostic(new VisualDiagnostic("sankey.label-overflow", "No label column remains; full text is retained in node semantics.")); continue; }
            for (int index = 0; index < nodes.Length; index++) {
                var node = nodes[index];
                var anchor = new ChartPoint(column.Anchor, node.Y + node.Height / 2);
                var text = labels[node.Index]; var style = styles[node.Index];
                var height = Math.Min(bounds.Height, node.Height) - padding * 2;
                var width = bounds.Width - padding * 2;
                if (height <= 0) {
                    // A bar thinner than its caption outline borrows the empty space up to its neighbours; placement still rejects collisions.
                    var above = index == 0 ? bounds.Top : (nodes[index - 1].Y + nodes[index - 1].Height + node.Y) / 2;
                    var below = index == nodes.Length - 1 ? bounds.Bottom : (node.Y + node.Height + nodes[index + 1].Y) / 2;
                    height = Math.Min(anchor.Y - above, below - anchor.Y) * 2 - padding * 2;
                    // At the plot edge the caption may sit wholly on the free side of its bar.
                    if (index == 0 || index == nodes.Length - 1) height = Math.Max(height, below - above - padding * 2);
                }
                if (padding > 0 && (height <= 0 || width <= 0)) {
                    builder.AddDiagnostic(new VisualDiagnostic("sankey.label-overflow", "No outlined label interior remains; full text is retained in node semantics."));
                    continue;
                }
                style = VisualTextFitting.FitOversized(builder, style, height, fittedStyle => {
                    var size = builder.MeasureText(text, fittedStyle);
                    return size.Width <= width && size.Height <= height;
                });
                var measured = builder.MeasureText(text, style);
                if (measured.Width > width) {
                    var lines = ChartLabelWrapping.BalancedTwoLine(text, style.EffectiveFontSize, width,
                        (value, _) => builder.MeasureText(value, style).Width);
                    var wrapped = string.Join("\n", lines); var wrappedSize = builder.MeasureText(wrapped, style);
                    if (lines.Length == 2 && wrappedSize.Width <= width && wrappedSize.Height <= node.Height - padding * 2) {
                        text = wrapped; measured = wrappedSize;
                    }
                }
                requests.Add(new LabelPlacementRequest(text, anchor, style, new[] {
                    new LabelCandidate(0, 0, column.Alignment, .5), new LabelCandidate(0, -gap, column.Alignment, 1),
                    new LabelCandidate(0, gap, column.Alignment, 0), new LabelCandidate(0, -gap * 2, column.Alignment, 1), new LabelCandidate(0, gap * 2, column.Alignment, 0)
                }, priority: 40) { MeasuredSize = measured, Bounds = bounds, Padding = padding });
                requestedNodes.Add(node);
            }
        }
        var placed = new LabelPlacementService().Place(requests, plot, null, 2, builder.MeasureText);
        for (int i = 0; i < placed.Count; i++) {
            var result = placed[i];
            if (result.IsDropped || result.IsEllipsized) builder.AddDiagnostic(new VisualDiagnostic("sankey.label-overflow", "Sankey labels were shortened or omitted to fit; full text is retained in node semantics."));
            if (result.IsDropped) continue;
            var style = result.Request.Style.Clone(); style.FontSize = style.EffectiveFontSize; style.Baseline = TextBaseline.Normal;
            var side = columns[requestedNodes[i].Layer].Side;
            style.TextCase = TextCaseTransform.None;
            style.Alignment = side == ChartSankeyLabelPlacement.Left ? TextAlignment.Right : side == ChartSankeyLabelPlacement.Center ? TextAlignment.Center : TextAlignment.Left;
            var id = ChartRelationshipMetadata.SourceId("node-label", requestedNodes[i].Id);
            using var caption = builder.PushGroup(id + "-source", "sankey-node-label-source",
                VisualMarkLabel.Metadata(labels[requestedNodes[i].Index], ChartRelationshipMetadata.SourceId("node", requestedNodes[i].Id)));
            if (options.LabelStyle == ChartSankeyLabelStyle.Backdrop)
                builder.Rect(result.Bounds, ChartColorMath.WithOpacity(colors.Surface, .92), radius: 2, role: "sankey-label-backdrop",
                    paint: VisualChartPaint.Fill(SvgPaint.Of(colors.Surface, SvgColorRole.Surface).WithOpacity(ChartColorMath.WithOpacity(colors.Surface, .92), .92)));
            // Without a backdrop the pointer would fall between glyphs onto the flow behind: the whole caption box targets its node.
            else builder.Rect(result.Bounds, ChartColor.Transparent, role: "sankey-label-hit-area");
            double x = side == ChartSankeyLabelPlacement.Left ? result.Bounds.Right - padding : side == ChartSankeyLabelPlacement.Center ? result.Bounds.X + result.Bounds.Width / 2 : result.Bounds.Left + padding;
            builder.Text(result.Text, x, result.Bounds.Y + padding + builder.TextAscent(style), style,
                "sankey-node-label", id, paint: VisualChartPaint.Text(style),
                stroke: options.LabelStyle == ChartSankeyLabelStyle.Outlined ? colors.Surface : null,
                strokeWidth: options.LabelStyle == ChartSankeyLabelStyle.Outlined ? 4 : 0,
                strokePaint: options.LabelStyle == ChartSankeyLabelStyle.Outlined ? SvgPaint.Of(colors.Surface, SvgColorRole.Surface) : null);
        }
    }
}
