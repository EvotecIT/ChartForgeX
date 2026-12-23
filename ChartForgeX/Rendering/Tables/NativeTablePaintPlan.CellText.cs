using System;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal sealed partial class NativeTablePaintPlan {
    private TextStyle CellStyle(double size, ChartColor color, TextAlignment alignment = TextAlignment.Left) {
        var font = _data.Font.Clone(); font.Weight = _data.WeightOverride ?? 400;
        return new TextStyle { Font = font, FontSize = size, Color = color, Alignment = alignment, LineHeight = 1.2 };
    }

    private double CellHeight(NativeTableCell cell, double size, double ordinary, double width) {
        var style = CellStyle(size, ChartColor.Black); var wraps = Wraps(cell, size, width);
        if (cell.Content == null && !wraps) return ordinary;
        var height = wraps ? TextLayoutEngine.Layout(CellContent(cell), width, style).Metrics.Height : TextLayoutEngine.Measure(CellContent(cell), style).Height;
        return Math.Max(ordinary, height + 8 * _data.Scale);
    }

    private bool Wraps(NativeTableCell cell, double size, double width) => WrapsCells(_data) && width > 0 && cell.Text.IndexOf(' ') > 0
        && TextLayoutEngine.Measure(CellContent(cell), CellStyle(size, ChartColor.Black)).Width > width;

    private static TextContent CellContent(NativeTableCell cell) => cell.Content ?? TextContent.Plain(cell.Text);

    private void CellText(NativeTableCell cell, ChartRect bounds, TextAlignment alignment, ChartColor color, double size, SvgPaint? paint = null) {
        var wraps = Wraps(cell, size, bounds.Width);
        if (!wraps && (cell.Content == null || !cell.Content.IsStructured && cell.Content.PlainText.IndexOf('\n') < 0)) {
            Text(cell.Text, bounds.X, bounds.Y + bounds.Height * .66, bounds.Width, alignment, color, size, 400, paint: paint);
            return;
        }
        var area = new ChartRect(bounds.X, bounds.Y + 4 * _data.Scale, bounds.Width, Math.Max(1, bounds.Height - 8 * _data.Scale));
        _builder.InlineText(CellContent(cell), area, CellStyle(size, Paint(color), alignment), wraps ? TextWrapMode.Word : TextWrapMode.NoWrap, null,
            "table-cell-text", null, paint, verticallyCentered: true);
        Text(cell.Text, bounds.X, bounds.Y + bounds.Height * .66, bounds.Width, alignment, color, size, 400, native: false, complete: wraps);
    }
}
