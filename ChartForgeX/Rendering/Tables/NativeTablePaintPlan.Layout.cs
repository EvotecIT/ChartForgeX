using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Rendering;

internal sealed partial class NativeTablePaintPlan {
    internal static NativeTablePaintPlan Capture(NativeTableData data) {
        var plan = new NativeTablePaintPlan(data); plan.Build(); plan._scene = plan._builder.Build(); return plan;
    }
    private void Build() {
        var data = _data; var theme = data.Theme; var content = data.Bounds; var s = data.Scale; var y = content.Y;
        if (data.Title.Length > 0 || data.Subtitle.Length > 0) {
            var absolute = data.AbsoluteDataLabelSize.HasValue;
            var headings = absolute
                ? VisualBlockRendering.Headings(data.Title, data.Subtitle, theme.FontFamily,
                    OutputFontSize(data, theme.TitleFontSize), OutputFontSize(data, theme.SubtitleFontSize), content, s)
                : VisualBlockRendering.Headings(data.Title, data.Subtitle, theme, new ChartRect(0, 0, content.Width / s, content.Height / s));
            var headingScale = absolute ? 1 : s;
            if (data.Title.Length > 0) { Text(data.Title, content.X, y + headings.TitleAscent * headingScale, content.Width, TextAlignment.Left, data.Foreground ?? theme.Text, headings.TitleFontSize * headingScale, 700, "table-title"); y += headings.TitleAdvance * headingScale; }
            if (data.Subtitle.Length > 0) { Text(data.Subtitle, content.X, y + headings.SubtitleAscent * headingScale, content.Width, TextAlignment.Left, theme.MutedText, headings.SubtitleFontSize * headingScale, 400, "table-subtitle"); y += headings.SubtitleAdvance * headingScale; }
        }
        var bodyScale = theme.DataLabelFontSize / 12;
        var headerHeight = data.AbsoluteDataLabelSize is double absoluteHeader
            ? (data.Dense ? 26d : 32d) * Math.Max(s, absoluteHeader / 12)
            : (data.Dense ? 26d : 32d) * Math.Max(1, bodyScale) * s;
        var ordinaryRowHeight = data.AbsoluteDataLabelSize is double absoluteRows
            ? (data.Dense ? 24d : 31d) * (absoluteRows / 12)
            : (data.Dense ? 24d : 31d) * bodyScale * s;
        var cellSize = data.AbsoluteDataLabelSize is double absoluteText ? (data.Dense ? 10.5 : 11.5) * (absoluteText / 12)
            : (data.Dense ? 10.5 : 11.5) * bodyScale * s;
        var widths = ColumnWidths(data, content.Width);
        var rowHeights = data.Rows.Select(row => row.Cells.Select((cell, index) => CellHeight(cell, cellSize, ordinaryRowHeight,
            widths[index] - (data.StatusColumn == index ? 28 : 16) * s)).DefaultIfEmpty(ordinaryRowHeight).Max()).ToArray();
        var gridTop = y;
        foreach (var width in widths) RequiredWidth += width;
        RequiredHeight = y - content.Y + (data.ShowHeader ? headerHeight + 4 * s : 0) + rowHeights.Sum();
        if (data.ShowHeader) {
            // Inside a card the header is a borderless band; the card outline already frames the grid.
            Rect("table-header", new ChartRect(content.X, y, content.Width, headerHeight), Math.Min(6, theme.PlotCornerRadius) * s,
                theme.PlotBackground, data.Embedded ? null : theme.PlotBorder, data.Embedded ? null : ChartVisualPrimitives.SvgGuideStrokeClass);
            var x = content.X;
            for (var i = 0; i < data.Columns.Count; i++) {
                var column = data.Columns[i];
                using (Identity(ChildId("header", column.Id), "table-header-cell", new Dictionary<string, string> { ["data-column-id"] = column.Id }))
                    Text(column.Label, x + 9 * s, y + headerHeight * .66, widths[i] - 18 * s, column.Alignment,
                        data.Foreground ?? BandInk(data, theme.PlotBackground, data.Embedded ? theme.MutedText : theme.Text), data.Embedded ? cellSize : OutputFontSize(data, theme.SubtitleFontSize), 700,
                        paint: data.Foreground.HasValue ? null : BandInkPaint(data, theme.PlotBackground, data.Embedded ? theme.MutedText : theme.Text));
                x += widths[i];
            }
            y += headerHeight + 4 * s;
        }
        var maximum = Math.Max(0, (int)Math.Floor(((data.RowWindowBottom ?? content.Bottom) - y) / ordinaryRowHeight));
        // Finite embedded content has already allocated every row. Reuse that measured total
        // instead of losing a row to cancellation in a scaled height / row-height quotient.
        // Optional ordinary tables retain their incumbent explicit row-window arithmetic.
        if (!data.RowWindowBottom.HasValue && RequiredHeight <= content.Height + 1e-8) maximum = data.Rows.Count;
        for (var rowIndex = 0; rowIndex < data.Rows.Count && rowIndex < maximum; rowIndex++) {
            var rowHeight = rowHeights[rowIndex];
            if (data.RowWindowBottom.HasValue && y + rowHeight > data.RowWindowBottom.Value) break;
            var row = data.Rows[rowIndex]; var x = content.X;
            var background = row.Background ?? (data.RowStriping && rowIndex % 2 == 1 ? theme.PlotBackground.WithAlpha(110) : ChartColor.Transparent);
            using (Identity(ChildId("row", row.Key), "table-row-content", new Dictionary<string, string> { ["data-row-key"] = row.Key })) {
                if (background.A > 0) Rect("table-row", new ChartRect(content.X, y, content.Width, rowHeight), 4 * s, background);
                for (var i = 0; i < row.Cells.Count; i++) {
                    var cell = row.Cells[i]; var column = data.Columns[i]; var box = new ChartRect(x, y, widths[i], rowHeight);
                    var cellId = ChildId("cell", row.Key.Length + ":" + row.Key + "/" + column.Id);
                    using (Identity(cellId, "table-cell", new Dictionary<string, string> { ["data-row-key"] = row.Key, ["data-column-id"] = column.Id, ["data-table-id"] = data.ContentId })) {
                        if (cell.Background.HasValue) Rect("table-cell-background", new ChartRect(x + 2 * s, y + 2 * s, Math.Max(s, widths[i] - 4 * s), Math.Max(s, rowHeight - 4 * s)), 4 * s, cell.Background.Value);
                        var status = cell.Status != Tone.None ? cell.Status : data.StatusColumn == i ? VisualBlockRendering.ParseStatus(cell.Text) : Tone.None;
                        var textX = x + 9 * s;
                        if (status != Tone.None && data.StatusColumn == i) { Circle("table-status", x + 10 * s, y + rowHeight / 2, 4 * s, VisualBlockRendering.StatusColor(theme, status)); textX += 12 * s; }
                        var cellWidth = widths[i] - (textX - x) - 7 * s;
                        if (cell.MicroVisual != NativeTableMicroVisual.None) MicroVisual(cell, textX, y + 4 * s, cellWidth, rowHeight - 8 * s, i);
                        else if (cell.BadgeText.Length > 0) Badge(cell, textX, y + 4 * s, cellWidth, rowHeight - 8 * s);
                        else CellText(cell, new ChartRect(textX, y, cellWidth, rowHeight), cell.Alignment ?? column.Alignment, cell.Foreground ?? row.Foreground ?? data.Foreground ?? BandInk(data, cell.Background ?? background, theme.Text), cellSize,
                            (cell.Foreground ?? row.Foreground ?? data.Foreground).HasValue ? null : BandInkPaint(data, cell.Background ?? background, theme.Text));
                        if (cellId != null) _builder.AddRegion(new VisualSemanticRegion(cellId, "table-cell", box, column.Label + ": " + cell.Text));
                    }
                    x += widths[i];
                }
            }
            y += rowHeight; VisibleRows++;
        }
        if (data.Grid) {
            var x = content.X;
            foreach (var width in widths.Take(widths.Length - 1)) {
                x += width;
                Polyline(new[] { new ChartPoint(x, gridTop), new ChartPoint(x, y) }, theme.PlotBorder, s, "table-column-divider");
            }
            var firstRow = gridTop + (data.ShowHeader ? headerHeight + 4 * s : 0);
            var lineY = firstRow;
            for (var index = 0; index <= VisibleRows; index++) {
                Polyline(new[] { new ChartPoint(content.X, lineY), new ChartPoint(content.Right, lineY) }, theme.PlotBorder, s, "table-row-divider");
                if (index < VisibleRows) lineY += rowHeights[index];
            }
        }
    }
    private static double[] ColumnWidths(NativeTableData data, double width) {
        var result = new double[data.Columns.Count]; var fixedWidth = 0d; var flexible = 0;
        for (var i = 0; i < result.Length; i++) {
            if (data.Columns[i].Width.HasValue) { result[i] = data.Columns[i].Width!.Value * data.Scale; fixedWidth += result[i]; }
            else flexible++;
        }
        var flexibleWidth = flexible == 0 ? 0 : Math.Max(24 * data.Scale, (width - fixedWidth) / flexible);
        if (data.Grid) {
            var required = 0d;
            for (var i = 0; i < result.Length; i++) if (result[i] <= 0) { result[i] = ColumnMinimumWidth(data, i); required += result[i]; }
            var extra = flexible == 0 ? 0 : Math.Max(0, width - fixedWidth - required) / flexible;
            for (var i = 0; i < result.Length; i++) if (!data.Columns[i].Width.HasValue) result[i] += extra;
            return result;
        }
        for (var i = 0; i < result.Length; i++) if (result[i] <= 0) result[i] = flexibleWidth;
        return result;
    }

    // The container's fill can be a host variable, so the ink is written with everything it is read against, as node captions are.
    private SvgPaint? BandInkPaint(NativeTableData data, ChartColor band, ChartColor preferred) {
        if (data.Surface == null || data.SurfacePaints is not { } surface) return null;
        var layers = new List<SvgPaint>(surface);
        if (band.A > 0) layers.Add(SvgPaint.Of(band, SvgColorRole.Any));
        return SvgPaint.ContrastOver(Paint(BandInk(data, band, preferred)), SvgPaint.Of(Paint(preferred), SvgColorRole.Text), layers);
    }

    private static ChartColor BandInk(NativeTableData data, ChartColor band, ChartColor preferred) {
        if (data.Surface is not { } surface) return preferred;
        var under = ChartColorMath.CompositeOverOpaque(band, surface);
        return ChartColorMath.ContrastRatio(preferred, under) >= 4.5 ? preferred : ChartColorMath.AccessibleTextOnBackground(under);
    }
}
