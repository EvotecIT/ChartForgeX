using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Rendering;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void SegmentedCapsuleBarsRenderAsReusableStyle() {
        var chart = new Chart().Theme(VisualTheme.Graphite())
            .Size(640, 360)
            .Theme(VisualTheme.Graphite())
            .Palette(ChartPalettes.FromHex("#FBBF24", "#22C55E", "#3B82F6", "#8B5CF6"))
            .Bars(b => b.Stacked())
            .DashboardBarStyle()
            .FocusXAxisCategory(2, paletteIndex: 3)
            .XLabels("Sun", "Mon", "Tue")
            .Bar("Applied", Points(20, 24, 31))
            .Bar("Reviewed", Points(28, 22, 18))
            .Bar("Saved", Points(38, 25, 30))
            .Bar("Outreach", Points(18, 24, 15));

        var svg = chart.ToSvg();
        Assert(chart.Options.Bars.Style == ChartBarStyle.SegmentedCapsule, "Bar style should be stored on renderer-independent chart options.");
        Assert(chart.Options.Bars.VisualStyle.CapThickness == 7, "Reusable bar style presets should carry cap sizing tokens.");
        Assert(chart.Options.Bars.VisualStyle.CornerRadius == 0, "Dashboard capsule bodies should stay square so stacked segment joins do not create rounded connector bulges.");
        Assert(chart.Options.Bars.VisualStyle.CapShadowSpread == 3 && chart.Options.Bars.VisualStyle.CapHighlightOpacity > 0, "Dashboard capsule style should carry premium cap lighting tokens.");
        AssertThrows<ArgumentOutOfRangeException>(() => new Chart().Theme(VisualTheme.Graphite()).Options.Bars.Style = (ChartBarStyle)999, "Bar style should reject invalid enum values instead of silently falling back to solid bars.");
        Assert(!chart.Options.ShowCard && !chart.Options.ShowPlotBackground && !chart.Options.ShowAxisLines, "Dashboard bar style should remove default chart chrome without hiding axes or legends.");
        Assert(svg.Contains("fill=\"#8B5CF6\"", StringComparison.Ordinal), "Charts should render reusable x-axis label highlights from theme palette tokens.");
        Assert(svg.Contains("fill=\"#FBBF24\"", StringComparison.Ordinal) && svg.Contains("fill=\"#8B5CF6\"", StringComparison.Ordinal), "Dashboard bar styles should compose with reusable palette tokens instead of one-off mark colors.");
        Assert(System.Xml.Linq.XDocument.Parse(svg).Descendants().Count(element => element.Name.LocalName == "path" && (string?)element.Attribute("data-cfx-role") == "annotation-line") == 2, "Focused x-axis categories should render reusable boundary guide lines.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"bar\"") == 12, "Segmented capsule style should preserve bar metadata roles.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"bar-cap-shadow-soft\"") == 3, "Each complete stack should render one softer premium cap shadow layer.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"bar-cap\"") == 3, "Each complete stack should render one outer value-edge cap.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"bar-cap-highlight\"") == 3, "Each complete stack should render its outer cap highlight sheen.");
        Assert(CountOccurrences(svg, "data-cfx-role=\"bar-cap-shadow\"") == 3, "Each complete stack should render its outer soft cap shadow.");
        Assert(chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.Nodes.OfType<VisualSceneRectangle>().Count(node => node.Role == "bar" && node.Fill!.Value.A == (byte)Math.Round(.22 * 255)) == 12, "Segmented capsule bars should render translucent segment bodies from style tokens.");
        Assert(svg.Contains("stroke-dasharray=\"4 6\"", StringComparison.Ordinal), "Dashboard grid styles should render dashed guide lines.");
        Assert(ChartOptions.AxisValueEquals(2, 2 + 5e-10) && !ChartOptions.AxisValueEquals(1_000_000_000_000, 1_000_000_000_000 + 0.01), "X-axis label highlight tolerance should cover generated tick drift without bleeding across dense high-magnitude axes.");
        var highlightedRangeChart = new Chart().Theme(VisualTheme.Graphite())
            .XLabels("8am", "9am", "10am", "11am")
            .HighlightXAxisRange(1.5, 3.5, ChartColor.FromHex("#DE442F"), 0.08, "peak-window")
            .Bar("Reviews", Points(3, 9, 10, 4));
        var highlightedRangeSvg = highlightedRangeChart.ToSvg();
        Assert(HasAnnotation(highlightedRangeSvg, ChartAnnotationKind.VerticalBand, "1.5", "3.5", "peak-window"), "Highlighted x-axis ranges should render selected-window metadata as annotation bands.");
        Assert(highlightedRangeChart.Options.XAxisLabelHighlights.Count == 2 && highlightedRangeChart.Options.XAxisLabelHighlights.ContainsKey(2) && highlightedRangeChart.Options.XAxisLabelHighlights.ContainsKey(3), "Highlighted x-axis ranges should color explicit labels inside the selected window.");
        Assert(highlightedRangeChart.ClearHighlightedXAxisLabels().Options.XAxisLabelHighlights.Count == 0 && highlightedRangeChart.Annotations.Count == 0, "Clearing x-axis highlights should remove selected-window bands.");
        AssertThrows<ArgumentOutOfRangeException>(() => new Chart().Theme(VisualTheme.Graphite()).HighlightXAxisRange(1, 2, paletteIndex: -1), "Palette-based x-axis range highlights should reject negative palette indexes.");
        var pointRange = new Chart().Theme(VisualTheme.Graphite()).Bar("Peak", Points(3, 6, 9, 4)).Series[0].PointColorRange(1, 2, ChartColor.FromHex("#DE442F"));
        Assert(pointRange.PointColors.Count == 3 && pointRange.PointColors[1]!.Value.ToHex() == "#DE442F" && pointRange.PointColors[2]!.Value.ToHex() == "#DE442F", "Point color ranges should support compact highlighted bar windows.");
        AssertThrows<ArgumentOutOfRangeException>(() => pointRange.PointColorRange(2, 0, ChartColor.FromHex("#DE442F")), "Point color ranges should reject empty ranges.");
        AssertThrows<ArgumentOutOfRangeException>(() => pointRange.PointColorRange(3, 2, ChartColor.FromHex("#DE442F")), "Point color ranges should reject ranges outside the series.");
        var clearedFocus = new Chart().Theme(VisualTheme.Graphite()).FocusXAxisCategory(2, paletteIndex: 1).ClearHighlightedXAxisLabels();
        Assert(clearedFocus.Options.XAxisLabelHighlights.Count == 0 && clearedFocus.Annotations.Count == 0, "Clearing x-axis label highlights should also clear focus guide annotations.");
        var keptManualGuide = new Chart().Theme(VisualTheme.Graphite())
            .VerticalLine(1.5, "", ChartColor.FromHex("#111827"))
            .FocusXAxisCategory(2, halfWidth: 0.5, color: ChartColor.FromHex("#8B5CF6"))
            .ClearHighlightedXAxisLabels();
        Assert(keptManualGuide.Annotations.Count == 1 && Math.Abs(keptManualGuide.Annotations[0].Value - 1.5) < 1e-9, "Clearing x-axis focus should preserve caller-added unlabeled vertical annotations even at the same value.");

        var trendSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(420, 260)
            .Theme(VisualTheme.Graphite())
            .DashboardCartesianStyle()
            .SmoothArea("Saved", Points(10, 24, 32), ChartColor.FromHex("#22C55E"))
            .ToSvg();
        Assert(new Chart().Theme(VisualTheme.Graphite()).DashboardCartesianStyle().Options.Bars.Style == ChartBarStyle.Flat, "Dashboard cartesian style should preserve the default flat bar treatment.");
        Assert(trendSvg.Contains("stroke-dasharray=\"4 6\"", StringComparison.Ordinal), "Dashboard cartesian style should be reusable by non-bar charts.");
        Assert(trendSvg.Contains("data-cfx-role=\"line-highlight\"", StringComparison.Ordinal), "Dashboard cartesian line and area charts should pick up shared premium stroke layers.");
        var panel = new Chart().Theme(VisualTheme.Graphite()).DashboardBarPanelStyle();
        Assert(panel.Options.ShowCard && !panel.Options.ShowPlotBackground && !panel.Options.ShowAxisLines && panel.Options.Bars.Style == ChartBarStyle.SegmentedCapsule, "Dashboard panel style should preserve premium card composition without forcing inner plot chrome.");
        var panelSvg = new Chart().Size(320, 200).Theme(VisualTheme.Graphite().Configure(builder => builder.CardShadowOpacity = .05)).DashboardPanelStyle().Line("A", Points(10, 20)).ToSvg();
        Assert(System.Xml.Linq.XDocument.Parse(panelSvg).Descendants().Count(element => element.Name.LocalName == "rect" && (string?)element.Attribute("data-cfx-role") == "frame-card-shadow") > 1, "Dashboard panels should use shared native rounded shadow layers in SVG and PNG.");
        Assert(System.Xml.Linq.XDocument.Parse(panelSvg).Descendants().Any(element => element.Name.LocalName == "rect" && (string?)element.Attribute("data-cfx-role") == "frame-card" && element.Attribute("fill") != null && element.Attribute("stroke") != null), "Dashboard panels should retain the shared filled and stroked card shell.");
        var trendPanel = new Chart().Theme(VisualTheme.Graphite())
            .Size(520, 300)
            .Theme(VisualTheme.Graphite())
            .DashboardTrendPanelStyle(showLegend: true)
            .XLabels("Jan", "Feb", "Mar", "Apr")
            .SmoothLine("On-time", Points(21, 23, 25, 37), ChartColor.FromHex("#7057E6"))
            .SmoothLine("Absent", Points(18, 22, 17, 14), ChartColor.FromHex("#5FD3D9"))
            .DashboardTrendFocus(4, 37, "Apr", ChartColor.FromHex("#7057E6"), ChartDataLabelPlacement.Right);
        var trendPanelSvg = trendPanel.ToSvg();
        Assert(trendPanel.Options.ShowCard && trendPanel.Options.Legend.Visible && !trendPanel.Options.YAxis.Visible && !trendPanel.Options.ShowAxisLines, "Dashboard trend panels should preserve card composition with compact axes.");
        Assert(trendPanelSvg.Contains(">Apr</text>", StringComparison.Ordinal) && trendPanelSvg.Contains("data-cfx-role=\"data-label\"", StringComparison.Ordinal), "Dashboard trend focus should render a point callout label.");
        Assert(HasAnnotation(trendPanelSvg, ChartAnnotationKind.VerticalLine, "4", null, "Apr"), "Dashboard trend focus should render crosshair marker metadata.");
        Assert(trendPanelSvg.Contains("data-cfx-role=\"line-highlight\"", StringComparison.Ordinal), "Dashboard trend panels should reuse premium line highlight layers.");
        AssertThrows<ArgumentNullException>(() => new Chart().Theme(VisualTheme.Graphite()).DashboardTrendFocus(1, 2, null!), "Dashboard trend focus should reject null labels.");

        var horizontalSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(640, 360)
            .Bars(b => b.Stacked().Style(ChartBarStyle.SegmentedCapsule))
            .HighlightXAxisLabel(40, ChartColor.FromHex("#E11D48"))
            .XLabels("Alpha", "Beta")
            .HorizontalBar("Done", Points(32, 45), ChartColor.FromHex("#22C55E"))
            .HorizontalBar("Open", Points(18, 22), ChartColor.FromHex("#8B5CF6"))
            .ToSvg();
        Assert(CountOccurrences(horizontalSvg, "data-cfx-role=\"horizontal-bar-cap\"") == 2, "Segmented capsule style should cap only the outer end of each horizontal stack.");
        Assert(CountOccurrences(horizontalSvg, "data-cfx-role=\"horizontal-bar-cap-highlight\"") == 2, "Segmented capsule style should highlight only the outer cap of each horizontal stack.");
        Assert(horizontalSvg.Contains("fill=\"#E11D48\"", StringComparison.Ordinal), "SVG horizontal-bar x-axis labels should honor highlighted x-axis label colors.");
        var horizontalPanelSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(640, 240)
            .Padding(160, 34, 26, 34)
            .DashboardBarPanelStyle()
            .Bars(b => b.Stacked())
            .XAxis(x => x.Visible(false))
            .XLabels("Alpha", "Beta", "Gamma", "Delta")
            .HorizontalBar("Done", Points(32, 45, 28, 36), ChartColor.FromHex("#22C55E"))
            .HorizontalBar("Open", Points(18, 22, 31, 20), ChartColor.FromHex("#8B5CF6"))
            .ToSvg();
        var horizontalPanelYPositions = ExtractHorizontalBarYPositions(horizontalPanelSvg);
        Assert(horizontalPanelYPositions.Length == 8 && horizontalPanelYPositions.Max() - horizontalPanelYPositions.Min() > 80, "Dashboard horizontal bars should use left padding for category labels and preserve usable vertical row spacing.");
        var stackedRowSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(640, 300)
            .Theme(VisualTheme.Graphite())
            .DashboardStackedRowStyle(showTotals: true)
            .XLabels("Engineering", "Maintenance", "HSEQ")
            .HorizontalBar("All employee", Points(68, 62, 74), ChartColor.FromHex("#7057E6"))
            .HorizontalBar("Terminated", Points(25, 28, 24), ChartColor.FromHex("#5FD3D9"))
            .HorizontalBar("New hires", Points(14, 12, 15), ChartColor.FromHex("#FFB05C"))
            .ToSvg();
        Assert(new Chart().Theme(VisualTheme.Graphite()).DashboardStackedRowStyle(showTotals: true).Options.Bars.ShowTotals, "Dashboard stacked row style should enable trailing totals when requested.");
        Assert(new Chart().Theme(VisualTheme.Graphite()).DashboardStackedRowStyle(showLegend: false).Options.Legend.Visible == false, "Dashboard stacked row style should make inline legends optional.");
        Assert(stackedRowSvg.Contains("data-cfx-role=\"horizontal-bar-cap\"", StringComparison.Ordinal), "Dashboard stacked rows should reuse segmented horizontal bar caps.");
        Assert(CountOccurrences(stackedRowSvg, "data-cfx-role=\"stack-total-label\"") == 3, "Dashboard stacked rows should render one complete total for each category, including the row reaching the value-axis maximum.");
        Assert(ChartLabelScene.Inspect(stackedRowSvg, ChartForgeX.Typography.FontSpec.SystemSans()).LabelMark == 0,
            "Dashboard stack totals should clear the full segmented row rather than overlap its body or cap.");
        Assert(!stackedRowSvg.Contains("data-cfx-role=\"axis-x\"", StringComparison.Ordinal), "Dashboard stacked rows should hide the numeric x-axis by default.");

        var rangeSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(640, 360)
            .Bars(b => b.VisualStyle(ChartBarVisualStyle.DashboardCapsule()))
            .RangeBar("Window", new[] {
                new ChartInterval(1, 20, 42),
                new ChartInterval(2, 30, 70)
            }, ChartColor.FromHex("#3B82F6"))
            .ToSvg();
        Assert(CountOccurrences(rangeSvg, "data-cfx-role=\"range-bar\"") == 2, "Reusable bar styles should preserve range-bar metadata roles.");
        Assert(CountOccurrences(rangeSvg, "data-cfx-role=\"range-bar-cap-shadow\"") == 4, "Range bars should reuse segmented capsule cap shadow tokens.");
        Assert(CountOccurrences(rangeSvg, "data-cfx-role=\"range-bar-cap-highlight\"") == 4, "Range bars should reuse segmented capsule cap highlight tokens.");

        var rangeAreaSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(420, 260)
            .Lines(l => l.VisualStyle(ChartLineVisualStyle.Premium().HaloOpacity(0.22).HaloStrokeExtra(11)))
            .RangeArea("Band", new[] { new ChartRangeBand(1, 10, 24), new ChartRangeBand(2, 18, 38) }, ChartColor.FromHex("#3B82F6"))
            .ToSvg();
        Assert(rangeAreaSvg.Contains("data-cfx-role=\"range-upper-halo\"", StringComparison.Ordinal) && rangeAreaSvg.Contains("stroke-width=\"" + (VisualTheme.Graphite().SeriesStrokeWidth + 11).ToString(System.Globalization.CultureInfo.InvariantCulture) + "\"", StringComparison.Ordinal), "SVG range-area halos should honor reusable line halo width tokens.");
        var transparentStroke = ChartColor.FromRgba(59, 130, 246, 0);
        var transparentLineSvg = new Chart().Theme(VisualTheme.Graphite()).Size(420, 260).Lines(l => l.VisualStyle(ChartLineVisualStyle.Premium())).Line("Hidden", Points(10, 20, 30), transparentStroke).ToSvg();
        var transparentTrendSvg = new Chart().Theme(VisualTheme.Graphite()).Size(420, 260).Lines(l => l.VisualStyle(ChartLineVisualStyle.Premium())).TrendLine("Hidden trend", Points(10, 20, 30), transparentStroke).ToSvg();
        var transparentRangeSvg = new Chart().Theme(VisualTheme.Graphite()).Size(420, 260).Lines(l => l.VisualStyle(ChartLineVisualStyle.Premium())).RangeArea("Hidden band", new[] { new ChartRangeBand(1, 10, 24), new ChartRangeBand(2, 18, 38) }, transparentStroke).ToSvg();
        Assert(!transparentLineSvg.Contains("data-cfx-role=\"line-highlight\"", StringComparison.Ordinal) && !transparentTrendSvg.Contains("data-cfx-role=\"trend-line-highlight\"", StringComparison.Ordinal) && !transparentRangeSvg.Contains("data-cfx-role=\"range-upper-highlight\"", StringComparison.Ordinal), "Premium SVG highlight layers should stay hidden when the source series stroke is transparent.");
        var compactSegmentedSvg = new Chart().Theme(VisualTheme.Graphite())
            .Size(220, 140)
            .YAxis(y => y.Bounds(0, 100000))
            .Bars(b => b.Style(ChartBarStyle.SegmentedCapsule))
            .Bar("Tiny", Points(1))
            .ToSvg();
        Assert(CountOccurrences(compactSegmentedSvg, "data-cfx-role=\"bar\"") == 1 && compactSegmentedSvg.Contains("height=\"1\"", StringComparison.Ordinal), "Segmented capsule bars should keep tiny non-zero values visible instead of dropping them.");

        AssertThrows<ArgumentOutOfRangeException>(() => new Chart().Theme(VisualTheme.Graphite()).FocusXAxisCategory(1, paletteIndex: -1), "Palette-based x-axis focus should reject negative palette indexes.");

        var reusableStyle = ChartBarVisualStyle.DashboardCapsule().CapThickness(9).BodyOpacity(0.3);
        var reused = new Chart().Theme(VisualTheme.Graphite()).Bars(b => b.VisualStyle(reusableStyle));
        reusableStyle.CapThickness(3);
        Assert(reused.Options.Bars.VisualStyle.CapThickness == 9, "Charts should clone reusable bar style instances so later caller changes do not mutate chart output.");

        Assert(chart.Options.Theme.Resolve(chart.Options.ThemeMode).ElevatedSurface.Equals(VisualTheme.Graphite().Resolve(chart.Options.ThemeMode).ElevatedSurface) && chart.Options.Theme.Resolve(chart.Options.ThemeMode).Palette[3].ToHex() == "#8B5CF6" && chart.Options.Theme.CardShadowOpacity == VisualTheme.Graphite().CardShadowOpacity && chart.Options.Theme.CardShadowColor.Equals(VisualTheme.Graphite().CardShadowColor), "Dashboard styles should keep the theme surface and shadow tokens with the authored palette.");

        var defaultPng = new Chart().Theme(VisualTheme.Graphite()).Size(360, 220).Bars(b => b.Stacked()).Bar("A", Points(20, 24)).Bar("B", Points(18, 22)).ToPng();
        var segmentedPng = new Chart().Theme(VisualTheme.Graphite()).Size(360, 220).Bars(b => b.Stacked().VisualStyle(ChartBarVisualStyle.DashboardCapsule())).Bar("A", Points(20, 24)).Bar("B", Points(18, 22)).ToPng();
        Assert(defaultPng.Length > 64 && segmentedPng.Length > 64 && !defaultPng.SequenceEqual(segmentedPng), "PNG output should render the segmented capsule style distinctly from default bars.");
        var flatPanelPng = new Chart().Theme(VisualTheme.Graphite()).Size(320, 200).Theme(VisualTheme.Graphite().Configure(builder => { builder.CardShadowOpacity = 0; })).DashboardPanelStyle().Line("A", Points(10, 20)).ToPng();
        var shadowPanelPng = new Chart().Theme(VisualTheme.Graphite()).Size(320, 200).Theme(VisualTheme.Graphite().Configure(builder => { builder.CardShadowOpacity = 0.22; })).DashboardPanelStyle().Line("A", Points(10, 20)).ToPng();
        Assert(!flatPanelPng.SequenceEqual(shadowPanelPng), "PNG dashboard panels should honor theme shadow opacity instead of rendering flat cards.");
        Assert(!shadowPanelPng.SequenceEqual(new Chart().Theme(VisualTheme.Graphite()).Size(320, 200).Theme(VisualTheme.Graphite().Configure(builder => { builder.CardShadowOpacity = 0.22; }).Configure(builder => builder.CardShadowColor = ChartColor.FromHex("#7C3AED"))).DashboardPanelStyle().Line("A", Points(10, 20)).ToPng()), "PNG dashboard panels should honor theme shadow color.");
    }

    private static bool HasAnnotation(string svg, ChartAnnotationKind kind, string value, string? end, string label) =>
        System.Xml.Linq.XDocument.Parse(svg).Descendants().Any(element => element.Name.LocalName == "g"
            && (string?)element.Attribute("data-cfx-kind") == kind.ToString()
            && (string?)element.Attribute("data-cfx-value") == value
            && (string?)element.Attribute("data-cfx-label") == label
            && (end == null || (string?)(element.Attribute("data-cfx-end-value") ?? element.Attribute("data-cfx-end")) == end));

    private static double[] ExtractHorizontalBarYPositions(string svg) => System.Xml.Linq.XDocument.Parse(svg).Descendants()
        .Where(element => element.Name.LocalName == "rect" && (string?)element.Attribute("data-cfx-role") == "horizontal-bar")
        .Select(element => double.Parse((string)element.Attribute("y")!, CultureInfo.InvariantCulture)).ToArray();
    private static double? ExtractSvgDoubleAttribute(string svg, int startIndex, string attribute) {
        var index = svg.IndexOf(" " + attribute + "=\"", startIndex, StringComparison.Ordinal);
        if (index < 0) return null;
        index += attribute.Length + 3;
        var end = svg.IndexOf("\"", index, StringComparison.Ordinal);
        if (end < 0) return null;
        return double.Parse(svg.Substring(index, end - index), CultureInfo.InvariantCulture);
    }
}
