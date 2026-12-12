using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Checks that one Auto drawing writes text readable on its filled marks in the light and in the dark colours.</summary>
public sealed class AutoThemeMarkTextTests {
    private static readonly ChartRegionMapItem[] States = { new("WA", 10), new("TX", 60), new("CA", 100), new("CO", 35) };
    private static readonly ChartPoint[] Parts = Enumerable.Range(0, 6).Select(index => new ChartPoint(index, 10)).ToArray();

    // A palette of one colour, so later slices take tints of it: pale in the light colours and deep in the dark ones, or translucent.
    private static VisualTheme Theme(string family) => family.StartsWith("repeated-", StringComparison.Ordinal)
        ? VisualTheme.Graphite().WithPalette(ThemeMode.Light, ChartColor.FromHex("#DCE8FF")).WithPalette(ThemeMode.Dark, ChartColor.FromHex("#101C3C")) : family.StartsWith("tinted-", StringComparison.Ordinal)
        ? VisualTheme.Graphite().WithPalette(ThemeMode.Light, ChartColor.FromRgba(0, 0, 0, 40)).WithPalette(ThemeMode.Dark, ChartColor.FromRgba(255, 255, 255, 40)) : VisualTheme.Graphite();

    private static Chart Draw(string family, ThemeMode mode) {
        var chart = Chart.Create().Size(960, 640).Theme(Theme(family)).ThemeMode(mode).DataLabels();
        var nodes = Enumerable.Range(0, 8).Select(index => new ChartHierarchyItem("n" + index, "N" + index, family == "sunburst" ? "root" : null, 10));
        switch (family) {
            case "treemap": return chart.AddTreemap("Shares", nodes);
            case "sunburst": return chart.AddSunburst("Shares", nodes.Prepend(new ChartHierarchyItem("root", "Root")));
            case "tile-map": chart.AddTileMap("Users", ChartTileMapCatalog.Get("us-states"), States); break;
            case "region-map": chart.AddRegionMap("Users", ChartMapCatalog.Get("us-states"), States); break;
            case "polar-area" or "tinted-polar-area" or "repeated-polar-area": return chart.AddPolarArea("Load", Parts);
            case "pie" or "tinted-pie" or "repeated-pie": return chart.AddPie("Load", Parts);
            case "translucent-pie": return chart.Pie(pie => pie.SliceOpacity = .35).AddPie("Load", Parts);
            case "gantt": return chart.AddGanttTask("Design", 1, 5, 1).AddGanttTask("Build", 2, 6, .9);
            default: throw new ArgumentOutOfRangeException(nameof(family));
        }
        chart.Options.Map.ShowLabels = true;
        return chart;
    }

    // A label is found by its role and matched to its mark by region code on maps and by order elsewhere, whatever its ink.
    [Theory]
    [InlineData("treemap", "treemap-tile-mark", "treemap-label", 16)]
    [InlineData("sunburst", "sunburst-segment-mark", "sunburst-label", 9)]
    [InlineData("tile-map", "tile-map-region", "tile-map-label", 51)]
    [InlineData("region-map", "region-map-region", "region-map-label", 48)]
    [InlineData("polar-area", "polar-area-segment", "polar-data-label", 6)]
    [InlineData("repeated-polar-area", "polar-area-segment", "polar-data-label", 6)]
    [InlineData("repeated-pie", "pie-slice", "data-label", 6)]
    [InlineData("tinted-polar-area", "polar-area-segment", "polar-data-label", 6)]
    [InlineData("pie", "pie-slice", "data-label", 6)]
    [InlineData("tinted-pie", "pie-slice", "data-label", 6)]
    [InlineData("translucent-pie", "pie-slice", "data-label", 6)]
    [InlineData("gantt", "gantt-progress", "data-label", 2)]
    public void TextOnFilledMarksIsReadableInBothModes(string family, string markRole, string labelRole, int expected) {
        var theme = Theme(family);
        var codes = family == "tile-map" ? ChartTileMapCatalog.Get("us-states").Regions.Select(region => region.Code).ToList()
            : family == "region-map" ? ChartMapCatalog.Get("us-states").Regions.Select(region => region.Code).ToList() : null;
        var svg = Draw(family, ThemeMode.Auto).SvgColorVariables(AutoThemeStyle.ForHtml(theme, ThemeMode.Auto, null)!.Variables).ToSvg();
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            string Ink(XElement text) {
                var fill = text.Attribute("fill")!.Value;
                return fill.Contains(SvgColorVariables.LightWhiteInk, StringComparison.Ordinal) ? mode == ThemeMode.Light ? "#FFFFFF" : "#000000"
                    : fill.Contains(SvgColorVariables.LightBlackInk, StringComparison.Ordinal) ? mode == ThemeMode.Light ? "#000000" : "#FFFFFF" : fill;
            }
            var labels = XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text" && (string?)element.Parent!.Attribute("data-cfx-role") == labelRole).ToArray();
            var fills = XDocument.Parse(Draw(family, mode).ToSvg()).Descendants()
                .Where(element => (string?)element.Attribute("data-cfx-role") == markRole && element.Attribute("fill") != null)
                .Select(element => Color(element.Attribute("fill")!.Value)).ToArray();
            Assert.Equal(expected, labels.Length);
            if (codes != null) Assert.All(States, state => Assert.Contains(labels, label => label.Value == state.Region));
            for (var index = 0; index < labels.Length; index++) {
                var fill = ChartColorMath.CompositeOverOpaque(fills[codes?.IndexOf(labels[index].Value) ?? index * fills.Length / labels.Length], theme.Resolve(mode).ElevatedSurface);
                var ratio = ChartColorMath.ContrastRatio(ChartColor.Parse(Ink(labels[index])), fill);
                Assert.True(ratio >= 4.5, mode + " " + labels[index].Value + " " + ratio + " on " + fill.ToCss());
            }
        }
    }

    private static ChartColor Color(string css) {
        if (!css.StartsWith("rgba(", StringComparison.Ordinal)) return ChartColor.Parse(css);
        var parts = css.Substring(5, css.Length - 6).Split(',').Select(part => double.Parse(part, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return ChartColor.FromRgba((byte)parts[0], (byte)parts[1], (byte)parts[2], (byte)Math.Round(parts[3] * 255));
    }
}
