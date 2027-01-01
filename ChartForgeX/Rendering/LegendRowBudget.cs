using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static class LegendRowBudget {
    private const double PortableLineHeightEm = 1.2;

    internal static List<T> Apply<T>(List<T> rows, Chart chart, Func<T, int> count, Func<int, T> summary, double? availableHeight = null, ChartLegendPosition? position = null) {
        return Apply(rows, MaximumRows(chart, availableHeight, position), count, summary);
    }

    /// <summary>Applies the same overflow policy to rows whose height budget was measured by a prepared frame.</summary>
    internal static List<T> Apply<T>(List<T> rows, int maximumRows, Func<T, int> count, Func<int, T> summary) {
        if (maximumRows <= 0) {
            rows.Clear();
            return rows;
        }
        if (rows.Count <= maximumRows) return rows;
        var omitted = 0;
        for (var i = maximumRows - 1; i < rows.Count; i++) omitted += count(rows[i]);
        rows.RemoveRange(maximumRows - 1, rows.Count - maximumRows + 1);
        rows.Add(summary(omitted));
        return rows;
    }

    internal static int MaximumRows(Chart chart, double? availableHeight = null, ChartLegendPosition? position = null) {
        var height = chart.Options.Size.Height * chart.Options.Legend.MaxHeightFraction;
        if (availableHeight.HasValue) height = Math.Min(height, Math.Max(0, availableHeight.Value));
        var rowHeight = RowHeight(chart);
        if (height < rowHeight) return 0;
        var fixedSpacing = IsHorizontal(position ?? chart.Options.Legend.Position)
            ? Math.Min(6, Math.Max(0, height - rowHeight))
            : Math.Min(18, Math.Max(0, height - rowHeight));
        var maximumRows = Math.Max(1, (int)Math.Floor(Math.Max(0, height - fixedSpacing) / rowHeight));
        if (chart.Options.Legend.MaxRows.HasValue) maximumRows = Math.Min(maximumRows, chart.Options.Legend.MaxRows.Value);
        return maximumRows;
    }

    internal static double RowHeight(Chart chart) {
        return RowHeight(chart, MeasureLegendTextHeight(chart));
    }

    internal static double RowHeight(Chart chart, double measuredTextHeight) => Math.Max(20, Math.Max(0, measuredTextHeight) + 6);

    internal static string Summary(int omitted) => "+ " + omitted.ToString(CultureInfo.InvariantCulture) + " more entries";

    private static double MeasureLegendTextHeight(Chart chart) {
        var style = chart.Options.LegendStyle;
        var fontSize = style?.FontSize ?? chart.Options.ResolvedTheme.LegendFontSize;
        if (style?.Baseline is TextBaseline.Superscript or TextBaseline.Subscript) fontSize *= 0.65;
        var height = fontSize * PortableLineHeightEm;
        var underline = style?.UnderlineStyle ?? (style?.Underline == true ? TextDecorationStyle.Single : TextDecorationStyle.None);
        if (underline != TextDecorationStyle.None) {
            var thickness = Math.Max(1, fontSize / 13.0);
            height = Math.Max(height, fontSize + 2 + TextDecorationMetrics.OuterExtent(underline, thickness));
        }
        if (style?.Baseline == TextBaseline.Superscript) height += fontSize * 0.35;
        else if (style?.Baseline == TextBaseline.Subscript) height += fontSize * 0.22;
        return height;
    }

    private static bool IsHorizontal(ChartLegendPosition position) =>
        position != ChartLegendPosition.Left && position != ChartLegendPosition.Right;
}
