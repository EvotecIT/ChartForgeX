using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;

namespace ChartForgeX.VisualBlocks;

internal sealed partial class SvgVisualBlockRenderer {
    private static void RenderBlockLayout(SvgMarkupWriter writer, BlockLayoutBlock block, string id) {
        var options = block.Options;
        var theme = options.ResolvedTheme;
        var content = VisualBlockRendering.ContentRect(options);
        var y = content.Y;
        RenderBlockHeading(writer, block, ref y, content.X, content.Width);
        if (VisualBlockRendering.ExtendedBlockLayout(block)) {
            RenderBlockHierarchy(writer, block, new ChartRect(content.Left, y, content.Width, Math.Max(0, content.Bottom - y)), id);
            return;
        }
        var placements = VisualBlockRendering.BlockLayoutPlacements(block);
        if (placements.Count == 0) return;

        var geometry = CreateBlockLayoutGeometry(block, placements, content, y, options.Padding.Bottom, options.Size.Height);
        var rects = BlockLayoutRects(block, placements, geometry);
        if (block.ShowEdges) {
            foreach (var edge in block.Edges) {
                if (!rects.TryGetValue(edge.SourceId, out var source) || !rects.TryGetValue(edge.TargetId, out var target)) continue;
                WriteBlockLayoutEdge(writer, edge, source, target, theme);
            }
        }

        for (var index = 0; index < placements.Count; index++) {
            var placement = placements[index];
            if (placement.Item.IsSpace || !rects.TryGetValue(placement.Item.Id, out var rect)) continue;
            WriteBlockLayoutNode(writer, placement.Item, index, rect, theme);
        }
    }

    private static void WriteBlockLayoutNode(SvgMarkupWriter writer, BlockLayoutItem item, int index, BlockLayoutRect rect, ChartForgeX.Themes.ResolvedVisualTheme theme) {
        var accent = VisualBlockRendering.PaletteAt(theme, index);
        if (item.Shape == BlockLayoutShape.Circle) {
            var radius = VisualBlockRendering.BlockLayoutCircleRadius(rect.Width, rect.Height);
            writer.StartElement("circle")
                .Attribute("data-cfx-role", "block-layout-node")
                .Attribute("data-block-id", item.Id)
                .Attribute("cx", F(rect.X + rect.Width / 2))
                .Attribute("cy", F(rect.Y + rect.Height / 2))
                .Attribute("r", F(radius))
                .Attribute("fill", accent.WithAlpha(42).ToCss())
                .Attribute("stroke", accent.ToCss())
                .EndEmptyElement()
                .Line();
        } else {
            var radius = item.Shape == BlockLayoutShape.Rounded ? Math.Min(14, rect.Height * 0.28) : Math.Min(7, rect.Height * 0.18);
            writer.StartElement("rect")
                .Attribute("data-cfx-role", "block-layout-node")
                .Attribute("data-block-id", item.Id)
                .Attribute("x", F(rect.X))
                .Attribute("y", F(rect.Y))
                .Attribute("width", F(rect.Width))
                .Attribute("height", F(rect.Height))
                .Attribute("rx", F(radius))
                .Attribute("fill", accent.WithAlpha(42).ToCss())
                .Attribute("stroke", accent.ToCss())
                .EndEmptyElement()
                .Line();
            if (item.Shape == BlockLayoutShape.Database) {
                writer.StartElement("path")
                    .Attribute("data-cfx-role", "block-layout-database-cap")
                    .Attribute("d", "M " + F(rect.X + 8) + " " + F(rect.Y + 10) + " C " + F(rect.X + rect.Width * 0.25) + " " + F(rect.Y + 2) + ", " + F(rect.X + rect.Width * 0.75) + " " + F(rect.Y + 2) + ", " + F(rect.X + rect.Width - 8) + " " + F(rect.Y + 10))
                    .Attribute("fill", "none")
                    .Attribute("stroke", accent.ToCss())
                    .EndEmptyElement()
                    .Line();
            }
        }

        var caption = VisualBlockRendering.BlockLayoutCaptionBounds(item.Shape, rect.X, rect.Y, rect.Width, rect.Height);
        var style = VisualBlockRendering.BlockLayoutText(theme, item.Label, Math.Max(10, Math.Min(14, rect.Height * 0.26)), caption.Width, caption.Height);
        WriteText(writer, item.Label, caption.X, VisualBlockRendering.BlockLayoutBaseline(style, rect.Y + rect.Height / 2), caption.Width, TextAlignment.Center, theme.Text, theme.FontFamily, style.FontSize, "700", "block-layout-node-label");
    }

    private static void WriteBlockLayoutEdge(SvgMarkupWriter writer, BlockLayoutEdge edge, BlockLayoutRect source, BlockLayoutRect target, ChartForgeX.Themes.ResolvedVisualTheme theme) {
        var route = BlockEdgeRoute(source, target);
        writer.StartElement("line")
            .Attribute("data-cfx-role", "block-layout-edge")
            .Attribute("data-source-id", edge.SourceId)
            .Attribute("data-target-id", edge.TargetId)
            .Attribute("x1", F(route.X1))
            .Attribute("y1", F(route.Y1))
            .Attribute("x2", F(route.X2))
            .Attribute("y2", F(route.Y2))
            .Attribute("stroke", theme.Axis.ToCss())
            .Attribute("stroke-width", 1.6)
            .Attribute("stroke-linecap", "round")
            .EndEmptyElement()
            .Line();

        if (edge.Directed) WriteBlockArrowHead(writer, route, theme.Axis);
        if (edge.Label.Length == 0) return;
        var style = VisualBlockRendering.BlockLayoutText(theme, edge.Label, 10.5, 90, Math.Min(16, Math.Min(source.Height, target.Height) * .4));
        WriteText(writer, edge.Label, (route.X1 + route.X2) / 2 - 45, VisualBlockRendering.BlockLayoutBaseline(style, (route.Y1 + route.Y2) / 2 - 7), 90, TextAlignment.Center, theme.MutedText, theme.FontFamily, style.FontSize, "700", "block-layout-connector-label");
    }

    private static void WriteBlockArrowHead(SvgMarkupWriter writer, VisualBlockRendering.BlockLayoutEdgeRoute route, ChartColor color) {
        var angle = Math.Atan2(route.Y2 - route.Y1, route.X2 - route.X1);
        var a1 = angle + Math.PI * 0.84;
        var a2 = angle - Math.PI * 0.84;
        var size = 8.0;
        var p1x = route.X2 + Math.Cos(a1) * size;
        var p1y = route.Y2 + Math.Sin(a1) * size;
        var p2x = route.X2 + Math.Cos(a2) * size;
        var p2y = route.Y2 + Math.Sin(a2) * size;
        writer.StartElement("path")
            .Attribute("data-cfx-role", "block-layout-edge-arrow")
            .Attribute("d", "M " + F(route.X2) + " " + F(route.Y2) + " L " + F(p1x) + " " + F(p1y) + " L " + F(p2x) + " " + F(p2y) + " Z")
            .Attribute("fill", color.ToCss())
            .EndEmptyElement()
            .Line();
    }

    // The frame height at which rows stop growing.
    internal static int? BlockLayoutContentHeight(BlockLayoutBlock block) {
        if (VisualBlockRendering.ExtendedBlockLayout(block)) {
            if (block.Items.Count == 0) return null;
            // Measuring follows parents, so duplicate or cyclic identities have to fail here first.
            VisualBlockRendering.ValidateBlockHierarchy(block);
            var nested = VisualBlockRendering.ContentRect(block.Options);
            var heading = VisualBlockRendering.Headings(block.Title, block.Subtitle, block.Options.ResolvedTheme, nested);
            var top = nested.Y + (block.Title.Length > 0 ? heading.TitleAdvance : 0) + (block.Subtitle.Length > 0 ? heading.SubtitleAdvance : 0);
            VisualBlockRendering.BlockHierarchy(block, new ChartRect(nested.Left, top, nested.Width, Math.Max(0, nested.Bottom - top)), out var natural);
            return Math.Min(block.Options.Size.Height, (int)Math.Ceiling(top + natural + block.Options.Padding.Bottom));
        }
        var placements = VisualBlockRendering.BlockLayoutPlacements(block);
        if (placements.Count == 0) return null;
        var options = block.Options;
        var height = options.Size.Height;
        for (var pass = 0; pass < 3; pass++) {
            var content = new ChartRect(options.Padding.Left, options.Padding.Top, Math.Max(1, options.Size.Width - options.Padding.Left - options.Padding.Right),
                Math.Max(1, height - options.Padding.Top - options.Padding.Bottom));
            var headings = VisualBlockRendering.Headings(block.Title, block.Subtitle, options.ResolvedTheme, content);
            var y = content.Y + (block.Title.Length > 0 ? headings.TitleAdvance : 0) + (block.Subtitle.Length > 0 ? headings.SubtitleAdvance : 0);
            var geometry = CreateBlockLayoutGeometry(block, placements, content, y, options.Padding.Bottom, height);
            var rows = 0;
            foreach (var placement in placements) rows = Math.Max(rows, placement.Row + 1);
            var bottom = y + rows * geometry.CellHeight + Math.Max(0, rows - 1) * geometry.RowGap + options.Padding.Bottom;
            height = Math.Min(height, (int)Math.Ceiling(bottom));
        }
        return height;
    }

    private static BlockLayoutGeometry CreateBlockLayoutGeometry(BlockLayoutBlock block, IReadOnlyList<VisualBlockRendering.BlockLayoutPlacement> placements, ChartRect content, double y, double bottomPadding, double totalHeight) {
        var rows = 0;
        for (var index = 0; index < placements.Count; index++) rows = Math.Max(rows, placements[index].Row + 1);
        var columnGap = Math.Min(18, Math.Max(8, content.Width * 0.018));
        var rowGap = Math.Min(22, Math.Max(10, content.Height * 0.035));
        var cellWidth = Math.Max(8, (content.Width - columnGap * (block.Columns - 1)) / block.Columns);
        var available = Math.Max(24, totalHeight - bottomPadding - y);
        var cellHeight = Math.Max(26, Math.Min(78, (available - rowGap * Math.Max(0, rows - 1)) / Math.Max(1, rows)));
        return new BlockLayoutGeometry(content.X, y, cellWidth, cellHeight, columnGap, rowGap);
    }

    private static Dictionary<string, BlockLayoutRect> BlockLayoutRects(BlockLayoutBlock block, IReadOnlyList<VisualBlockRendering.BlockLayoutPlacement> placements, BlockLayoutGeometry geometry) {
        var rects = new Dictionary<string, BlockLayoutRect>(StringComparer.Ordinal);
        for (var index = 0; index < placements.Count; index++) {
            var placement = placements[index];
            if (placement.Item.IsSpace) continue;
            var x = geometry.X + placement.Column * (geometry.CellWidth + geometry.ColumnGap);
            var y = geometry.Y + placement.Row * (geometry.CellHeight + geometry.RowGap);
            var width = placement.ColumnSpan * geometry.CellWidth + (placement.ColumnSpan - 1) * geometry.ColumnGap;
            rects[placement.Item.Id] = new BlockLayoutRect(x, y, width, geometry.CellHeight, placement.Item.Shape);
        }

        return rects;
    }

    private static VisualBlockRendering.BlockLayoutEdgeRoute BlockEdgeRoute(BlockLayoutRect source, BlockLayoutRect target) =>
        VisualBlockRendering.BlockLayoutRoute(source.Bounds, source.Shape, target.Bounds, target.Shape);

    private readonly struct BlockLayoutGeometry {
        public BlockLayoutGeometry(double x, double y, double cellWidth, double cellHeight, double columnGap, double rowGap) {
            X = x;
            Y = y;
            CellWidth = cellWidth;
            CellHeight = cellHeight;
            ColumnGap = columnGap;
            RowGap = rowGap;
        }

        public double X { get; }
        public double Y { get; }
        public double CellWidth { get; }
        public double CellHeight { get; }
        public double ColumnGap { get; }
        public double RowGap { get; }
    }

    private readonly struct BlockLayoutRect {
        public BlockLayoutRect(double x, double y, double width, double height, BlockLayoutShape shape) {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Shape = shape;
        }

        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }
        public BlockLayoutShape Shape { get; }
        public ChartRect Bounds => new(X, Y, Width, Height);
    }

}
