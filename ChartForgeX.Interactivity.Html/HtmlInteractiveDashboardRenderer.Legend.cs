using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlInteractiveDashboardRenderer {
    private const string KeyColor = "--cfx-dashboard-key";

    // A side legend leaves a wide empty column when it moves, so those panels keep theirs.
    private static IReadOnlyList<ChartGridLegend.Shared> SharedLegend(Chart[] charts) => ChartGridLegend.Merge(charts,
        chart => chart.Options.Theme.Resolve(chart.Options.ThemeMode),
        chart => chart.Options.Legend.Position is not (ChartLegendPosition.Left or ChartLegendPosition.Right));

    // The page follows the viewer when its first chart does, and the keys then need both modes.
    private static void AddLegendColors(AutoThemeStyle? page, Chart[] charts, IReadOnlyList<ChartGridLegend.Shared> legend) {
        if (page == null || legend.Count == 0) return;
        page.WithRule("& .cfx-dashboard-legend", mode => string.Join(";", legend.Select((item, index) => {
            var member = item.Members[0]; var chart = charts[member.Panel];
            var color = chart.Options.ThemeMode != ThemeMode.Auto ? item.Entry.Color
                : ChartGridLegend.PanelEntries(chart, chart.Options.Theme.Resolve(mode))[member.Index].Color;
            return KeyColor + "-" + index.ToString(CultureInfo.InvariantCulture) + ":" + color.ToCss();
        })));
    }

    private static void WriteLegend(HtmlMarkupWriter writer, HtmlInteractiveDashboardOptions options,
        IReadOnlyList<ChartGridLegend.Shared> legend, bool followsViewer) {
        if (legend.Count == 0) return;
        var toggles = options.Interaction.HasFeature(ChartInteractionFeatures.LegendToggles);
        writer.StartElement("div").Attribute("class", "cfx-dashboard-legend").Attribute("role", "group")
            .Attribute("aria-label", options.Localization[HtmlChartText.Legend]).EndStartElement().Line();
        for (var index = 0; index < legend.Count; index++) {
            var item = legend[index]; var button = toggles && !item.Entry.IsCustom;
            var color = followsViewer ? "var(" + KeyColor + "-" + index.ToString(CultureInfo.InvariantCulture) + ")" : item.Entry.Color.ToCss();
            writer.StartElement(button ? "button" : "span").Attribute("type", button ? "button" : null)
                .Attribute("class", "cfx-dashboard-legend__item").Attribute("aria-pressed", button ? "true" : null)
                .Attribute("data-cfx-entries", button ? string.Join(" ", item.Members.Select(member => member.Panel.ToString(CultureInfo.InvariantCulture) + "/" + member.Id)) : null)
                .Attribute("style", KeyColor + ":" + color).EndStartElement();
            WriteKey(writer, item);
            writer.StartElement("span").EndStartElement().Text(item.Entry.Label).EndElement().EndElement().Line();
        }
        writer.EndElement().Line();
    }

    private static void WriteKey(HtmlMarkupWriter writer, ChartGridLegend.Shared item) {
        var glyph = VisualFrameLayout.Glyph(item.Entry); var line = glyph == VisualFrameLayout.LegendGlyph.Line;
        writer.StartElement("svg").Attribute("width", line ? "20" : "12").Attribute("height", "12").Attribute("viewBox", line ? "0 0 20 12" : "0 0 12 12")
            .Attribute("fill", "currentColor").Attribute("stroke", "currentColor").Attribute("stroke-width", line ? "2.5" : "1.5")
            .Attribute("aria-hidden", "true").EndStartElement();
        if (line) writer.StartElement("line").Attribute("x1", "1").Attribute("x2", "19").Attribute("y1", "6").Attribute("y2", "6")
            .Attribute("stroke-dasharray", item.Dash.Length == 0 ? null : item.Dash).EndStartElement().EndElement();
        else if (glyph == VisualFrameLayout.LegendGlyph.Dot) writer.StartElement("circle").Attribute("cx", "6").Attribute("cy", "6").Attribute("r", "4").EndStartElement().EndElement();
        else writer.StartElement("rect").Attribute("x", "1").Attribute("y", "1").Attribute("width", "10").Attribute("height", "10").Attribute("rx", "2").EndStartElement().EndElement();
        writer.EndElement();
    }
}
