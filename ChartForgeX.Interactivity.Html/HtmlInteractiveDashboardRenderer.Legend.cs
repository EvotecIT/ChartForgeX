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
    // A side legend leaves a wide empty column when it moves, so those panels keep theirs.
    private static IReadOnlyList<ChartGridLegend.Shared> SharedLegend(Chart[] charts) => ChartGridLegend.Merge(charts,
        chart => ChartGridLegend.PanelContext(chart, chart.Options.ThemeMode),
        chart => chart.Options.Legend.Position is not (ChartLegendPosition.Left or ChartLegendPosition.Right), followsViewer: true);

    private static void WriteLegend(HtmlMarkupWriter writer, HtmlInteractiveDashboardOptions options,
        IReadOnlyList<ChartGridLegend.Shared> legend) {
        if (legend.Count == 0) return;
        var toggles = options.Interaction.HasFeature(ChartInteractionFeatures.LegendToggles);
        writer.StartElement("div").Attribute("class", "cfx-dashboard-legend").Attribute("role", "group")
            .Attribute("aria-label", options.Localization[HtmlChartText.Legend]).EndStartElement().Line();
        foreach (var item in legend) {
            var button = toggles && !item.Entry.IsCustom;
            writer.StartElement(button ? "button" : "span").Attribute("type", button ? "button" : null)
                .Attribute("class", "cfx-dashboard-legend__item").Attribute("aria-pressed", button ? "true" : null)
                .Attribute("data-cfx-entries", button ? string.Join(" ", item.Members.Select(member => member.Panel.ToString(CultureInfo.InvariantCulture) + "/" + member.Id)) : null).EndStartElement();
            // Charts that follow the viewer draw other keys in dark mode, even on a page that stays light.
            writer.RawTrusted(Key(item.Light, item.Dark == null ? null : "cfx-dashboard-key-light"));
            if (item.Dark != null) writer.RawTrusted(Key(item.Dark, "cfx-dashboard-key-dark"));
            writer.StartElement("span").EndStartElement().Text(item.Entry.Label).EndElement().EndElement().Line();
        }
        writer.EndElement().Line();
    }

    // The button's text names the entry. An entry that is switched off keeps its colour as an outline, so the marks take theirs from the key.
    private static string Key(ChartGridLegend.Key key, string? mode) => key.Svg
        .Replace("role=\"img\"", (mode == null ? "" : "class=\"" + mode + "\" ") + "aria-hidden=\"true\" style=\"color:" + key.Color.ToCss() + "\"")
        .Replace("\"" + key.Color.ToCss() + "\"", "\"currentColor\"");
}
