using System.Collections.Generic;

namespace ChartForgeX.Interactivity.Html;

public sealed partial class HtmlChartLocalization {
    // The text travels on the listen button, so charts without it carry none of it.
    private static Dictionary<HtmlChartText, string> SonificationDefaults() => new() {
        [HtmlChartText.SonificationListen] = "Listen to chart",
        [HtmlChartText.SonificationStop] = "Stop listening",
        [HtmlChartText.SonificationSeries] = "Series to play",
        [HtmlChartText.SonificationAll] = "All series",
        [HtmlChartText.SonificationSummary] = "{series}, points: {count}, from {first} to {last}, lowest {low} at {lowAt}, highest {high} at {highAt}.",
        [HtmlChartText.SonificationManySeries] = "Series: {count}, from {first} to {last}.",
        [HtmlChartText.SonificationFinished] = "Finished playing",
        [HtmlChartText.SonificationStopped] = "Stopped playing",
        [HtmlChartText.SonificationEmpty] = "No visible values to play"
    };
}
