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
        chart => ChartGridLegend.PanelContext(chart, chart.Options.ThemeMode),
        chart => chart.Options.Legend.Position is not (ChartLegendPosition.Left or ChartLegendPosition.Right), followsViewer: true);

    // Charts that follow the viewer change their colours, even on a page that doesn't, so the legend carries both modes itself.
    private static AutoThemeStyle? LegendColors(Chart[] charts, IReadOnlyList<ChartGridLegend.Shared> legend) {
        var follower = legend.SelectMany(item => item.Members).Select(member => charts[member.Panel]).FirstOrDefault(chart => chart.Options.ThemeMode == ThemeMode.Auto);
        return follower == null ? null : AutoThemeStyle.ForHtml(follower.Options.Theme, ThemeMode.Auto, null)!.WithRule("&", mode => string.Join(";", legend.Select((item, index) => {
            var member = item.Members[0]; var chart = charts[member.Panel];
            var color = chart.Options.ThemeMode != ThemeMode.Auto ? item.Entry.Color
                : ChartGridLegend.PanelEntries(chart, chart.Options.Theme.Resolve(mode))[member.Index].Color;
            return KeyColor + "-" + index.ToString(CultureInfo.InvariantCulture) + ":" + color.ToCss();
        })));
    }

    private static void WriteLegend(HtmlMarkupWriter writer, HtmlInteractiveDashboardOptions options,
        IReadOnlyList<ChartGridLegend.Shared> legend, AutoThemeStyle? colors) {
        if (legend.Count == 0) return;
        var toggles = options.Interaction.HasFeature(ChartInteractionFeatures.LegendToggles);
        writer.StartElement("div").Attribute("class", "cfx-dashboard-legend").Attribute("role", "group")
            .Attribute("aria-label", options.Localization[HtmlChartText.Legend])
            .Attribute(AutoThemeStyle.ScopeAttribute, colors?.Id).EndStartElement().RawTrusted(colors?.StyleElement).Line();
        for (var index = 0; index < legend.Count; index++) {
            var item = legend[index]; var button = toggles && !item.Entry.IsCustom;
            var color = colors != null ? "var(" + KeyColor + "-" + index.ToString(CultureInfo.InvariantCulture) + ")" : item.Entry.Color.ToCss();
            writer.StartElement(button ? "button" : "span").Attribute("type", button ? "button" : null)
                .Attribute("class", "cfx-dashboard-legend__item").Attribute("aria-pressed", button ? "true" : null)
                .Attribute("data-cfx-entries", button ? string.Join(" ", item.Members.Select(member => member.Panel.ToString(CultureInfo.InvariantCulture) + "/" + member.Id)) : null)
                .Attribute("style", KeyColor + ":" + color).EndStartElement();
            writer.RawTrusted(Key(item));
            writer.StartElement("span").EndStartElement().Text(item.Entry.Label).EndElement().EndElement().Line();
        }
        writer.EndElement().Line();
    }

    // The button's text names the entry, and its colour follows the page.
    private static string Key(ChartGridLegend.Shared item) => item.KeySvg
        .Replace("role=\"img\"", "aria-hidden=\"true\"").Replace("\"" + item.Entry.Color.ToCss() + "\"", "\"currentColor\"");
}
