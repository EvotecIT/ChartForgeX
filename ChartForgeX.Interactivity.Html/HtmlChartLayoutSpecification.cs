using System;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;

namespace ChartForgeX.Interactivity.Html;

// The portable layout IR retains native paint and source semantics. It contains no sampled widths or coordinate derivatives.
internal static class HtmlChartLayoutSpecification {
    internal static string Serialize(Chart chart, int minimum, int maximum, int height, int printWidth, string? scope, bool includeSeriesData, out string svg) {
        var matrixWindow = chart.Options.Heatmap.ColumnWindow;
        // Serialize every source column, retaining the caller's opening position independently of native preparation.
        chart.Options.Heatmap.ColumnWindow = ChartHeatmapColumnWindow.Squeeze;
        chart.Options.XAxis = chart.Options.XAxis.Clone(); chart.Options.XAxis.LabelDensity = ChartLabelDensity.All;
        chart.Options.YAxis = chart.Options.YAxis.Clone(); chart.Options.YAxis.LabelDensity = ChartLabelDensity.All;
        chart.Size(maximum, height);
        var authoredHeight = height;
        var context = VisualExportRequest.ForChart(chart).Context;
        if (HtmlRadialLayoutSpecification.Supports(chart)) context = HtmlRadialLayoutSpecification.SourceContext(chart, context);
        var prepared = chart.Prepare(context);
        height = (int)Math.Ceiling(prepared.Size.Height);
        svg = prepared.ToSvg(DrawingOptions(chart, scope).ForResponsiveLayout(printWidth));
        // A declared plot band stretches with the container while gutters before it stay fixed and gutters after it move
        // with the right edge. Drawings without a plot band stay centred; only their heading keeps its left inset.
        // Only state timelines stretch their schedule plot: Gantt marks (open ends, milestones, item captions) are not yet
        // safe to scale horizontally, so other schedules keep the centred projection.
        var stateLanes = chart.Series.Count > 0 && chart.Series.All(series => series.Kind == ChartSeriesKind.StateTimeline);
        var region = prepared.Regions.FirstOrDefault(item => item.Role is "cartesian-plot" or "matrix-plot" || stateLanes && item.Role == "schedule-plot");
        var plot = region?.Bounds ?? new ChartRect(24, 24, Math.Max(1, maximum - 48), Math.Max(1, height - 48));
        var matrix = chart.Series.Count > 0 && chart.Series.All(series => series.Kind == ChartSeriesKind.Heatmap);
        var matrixNode = matrix ? prepared.Scene.Nodes.OfType<VisualSceneGroup>().FirstOrDefault(group => group.Role == "heatmap") : null;
        var output = new StringBuilder("{\"schema\":\"chartforgex/layout-" + (HtmlRadialLayoutSpecification.Supports(chart) ? "4" : matrix ? "3" : "2") + "\",\"width\":").Append(maximum)
            .Append(",\"height\":").Append(height).Append(",\"minimum\":").Append(minimum).Append(",\"maximum\":").Append(maximum)
            .Append(",\"printWidth\":").Append(printWidth).Append(",\"plot\":[").Append(N(plot.X)).Append(',').Append(N(plot.Y)).Append(',').Append(N(plot.Width)).Append(',').Append(N(plot.Height)).Append(']')
            .Append(",\"cartesian\":").Append(region == null ? "false" : "true")
            .Append(stateLanes ? LaneGutter(prepared.Regions, plot) : string.Empty)
            .Append(matrixNode == null ? string.Empty : MatrixSettings(chart, matrixNode, prepared.Regions, plot, matrixWindow))
            .Append(",\"spacing\":").Append(N(chart.Options.Theme.Spacing))
            .Append(",\"legendPosition\":").Append(HtmlJsonString.Encode(chart.Options.Legend.Position.ToString()));
        if (HtmlRadialLayoutSpecification.Supports(chart)) HtmlRadialLayoutSpecification.Append(output, chart, context, prepared, authoredHeight, minimum);
        else output.Append(CompactTypeSizes(context.Theme.Typography, minimum));
        HtmlChartLayoutBars.Append(output, chart, prepared);
        // Reflow uses the native drawing and the bar slots. Only host data readers need a second point catalogue.
        if (!includeSeriesData) return output.Append('}').ToString();
        output.Append(",\"series\":["); var first = true;
        var nodes = prepared.Scene.Nodes;
        for (var index = 0; index < nodes.Count; index++) {
            if (nodes[index] is not VisualSceneGroup { Role: "series" } series) continue;
            if (!first) output.Append(','); first = false;
            output.Append("{\"kind\":").Append(HtmlJsonString.Encode(Text(series, "data-cfx-kind")))
                .Append(",\"name\":").Append(HtmlJsonString.Encode(Text(series, "data-cfx-series-name"))).Append(",\"points\":[");
            var pointFirst = true;
            var depth = 1;
            for (var inner = index + 1; depth > 0; inner++) {
                if (nodes[inner] is VisualSceneEndGroup) depth--;
                if (nodes[inner] is not VisualSceneGroup point) continue;
                depth++;
                if (point.Role != "point" || !double.TryParse(Text(point, "data-cfx-x"), NumberStyles.Float, CultureInfo.InvariantCulture, out var xv)
                    || !double.TryParse(Text(point, "data-cfx-y"), NumberStyles.Float, CultureInfo.InvariantCulture, out var yv)) continue;
                if (!pointFirst) output.Append(','); pointFirst = false;
                output.Append("{\"x\":").Append(N(xv)).Append(",\"y\":").Append(N(yv)).Append(",\"label\":")
                    .Append(HtmlJsonString.Encode(Text(point, "data-cfx-display-label"))).Append('}');
            }
            output.Append("]}");
        }
        return output.Append("]}").ToString();
    }
    /// <summary>The static drawing's export policy. A scope of any length becomes a short namespace of its own.</summary>
    internal static VisualSvgOptions DrawingOptions(Chart chart, string? scope) =>
        new VisualSvgOptions(scope == null ? null : VisualSceneSvgRenderer.ContentNamespace(scope + "|spec"), chart.Options.SvgColorVariables)
            .WithPatternTiles().WithoutProductFonts().WithBrowserRowText();
    // A fact as the drawing writes it, where characters markup cannot hold are replaced.
    private static string Text(VisualSceneGroup group, string key) => group.Metadata.TryGetValue(key, out var value) ? SvgMarkupWriter.MarkupText(value) : "";
    private static string MatrixSettings(Chart chart, VisualSceneGroup matrix, System.Collections.Generic.IEnumerable<VisualSemanticRegion> regions, ChartRect plot, ChartHeatmapColumnWindow window) {
        var labels = regions.Where(item => item.Role == "heatmap-row-label").ToArray();
        var start = labels.Length == 0 ? plot.Left : labels.Min(item => item.Bounds.Left);
        var columns = matrix.Metadata.TryGetValue("data-cfx-column-count", out var count) ? count : "0";
        var gap = matrix.Metadata.TryGetValue("data-cfx-cell-gap", out var space) ? space : "0";
        var rowLayout = ChartHeatmapRowLayout.Build(chart.Series.ToArray(), plot.Height, chart.Options.Theme.Typography.AxisSize);
        var cellGap = double.Parse(gap, CultureInfo.InvariantCulture);
        var cellHeight = (plot.Height - rowLayout.HeadersHeight - cellGap * (chart.Series.Count - 1)) / chart.Series.Count;
        var headers = rowLayout.Groups.Select(group => {
            var top = rowLayout.GroupTop(plot.Top, group, cellHeight, cellGap);
            if (chart.Options.YAxis.Reversed) top = plot.Top + plot.Bottom - top - group.Height;
            return new { Top = top, group.Height };
        }).OrderBy(group => group.Top);
        return ",\"matrix\":[" + columns + "," + gap + "," + N(start) + "," + chart.Series.Count + ",["
            + string.Join(",", headers.Select(group => "[" + N(group.Top) + "," + N(group.Height) + "]")) + "]],\"matrixWindow\":"
            + HtmlJsonString.Encode(window.ToString()) + ",\"matrixReversed\":" + (chart.Options.XAxis.Reversed ? "true" : "false");
    }
    // Schedule lane labels sit in a left gutter sized for the widest drawing. The browser may narrow it down to this
    // minimum and truncate labels there, so a narrow container keeps a usable plot instead of a fixed wide gutter.
    private static string LaneGutter(System.Collections.Generic.IEnumerable<VisualSemanticRegion> regions, ChartRect plot) {
        var labels = regions.Where(item => item.Role == ChartDomRoles.ScheduleRowLabel).ToArray();
        if (labels.Length == 0) return string.Empty;
        var start = labels.Min(item => item.Bounds.Left);
        if (start >= plot.Left) return string.Empty;
        var minimum = Math.Min(plot.Left, start + MinimumLaneGutter);
        return ",\"gutter\":[" + N(start) + "," + N(minimum) + "]";
    }
    private const double MinimumLaneGutter = 88;
    // Below the breakpoint the static drawing paints its frame, legend, axis and data-label roles at the compact sizes.
    // The source drawing is the wide one, so the runtime maps each painted role size to its compact size there.
    // A wide size shared by roles with different compact sizes stays unchanged rather than guessing the role.
    private static string CompactTypeSizes(ChartForgeX.Themes.VisualTypography wide, int minimum) {
        var compact = wide.ForWidth(0);
        if (ReferenceEquals(compact, wide) || minimum >= wide.CompactBreakpoint) return string.Empty;
        var pairs = new[] {
            (wide.TitleSize, compact.TitleSize), (wide.SubtitleSize, compact.SubtitleSize), (wide.LegendSize, compact.LegendSize),
            (wide.AxisSize, compact.AxisSize), (wide.AxisTitleSize, compact.AxisTitleSize), (wide.DataLabelSize, compact.DataLabelSize)
        }.Where(pair => pair.Item1 != pair.Item2).GroupBy(pair => pair.Item1)
            .Where(group => group.Select(pair => pair.Item2).Distinct().Count() == 1).Select(group => group.First()).ToArray();
        if (pairs.Length == 0) return string.Empty;
        return ",\"compact\":{\"breakpoint\":" + N(wide.CompactBreakpoint) + ",\"sizes\":["
            + string.Join(",", pairs.Select(pair => "[" + N(pair.Item1) + "," + N(pair.Item2) + "]")) + "]}";
    }
    private static string N(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
