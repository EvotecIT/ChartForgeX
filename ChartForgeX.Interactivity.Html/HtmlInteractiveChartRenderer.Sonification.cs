using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlInteractiveChartRenderer {
    // One value per category position reads as one tone. Ranges, distributions, shares and maps do not, so their charts get no button.
    private static readonly ChartSeriesKind[] SonificationKinds = {
        ChartSeriesKind.Line, ChartSeriesKind.StepLine, ChartSeriesKind.Area, ChartSeriesKind.StepArea, ChartSeriesKind.StackedArea,
        ChartSeriesKind.Scatter, ChartSeriesKind.Bar, ChartSeriesKind.HorizontalBar
    };

    // A chart is played whole or not at all: leaving one of its series out silently would misreport it.
    // Additional value axes have no captured browser projection, so their values have no scale to follow.
    internal static bool CanSonify(Chart chart) => chart.Series.Count > 0
        && chart.Series.All(series => Array.IndexOf(SonificationKinds, series.Kind) >= 0 && series.AdditionalValueAxis == null);

    private const string ListenIcon = "<path d=\"M2 6v4h2.5L8 13V3L4.5 6zM10.5 5.75a3 3 0 0 1 0 4.5M12.5 3.75a6 6 0 0 1 0 8.5\"/>";

    // The runtime shows the button once it can play, so a page without scripts or audio offers nothing that does not work.
    private static void AppendSonification(HtmlMarkupWriter writer, HtmlChartLocalization text) =>
        AppendToolbarIcon(writer, text[HtmlChartText.SonificationListen], ListenIcon, ("data-cfx-sonify", text.ToSonificationJson()),
            ("aria-keyshortcuts", "S"), ("hidden", "hidden"));
}
