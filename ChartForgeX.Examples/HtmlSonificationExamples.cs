using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

/// <summary>Shows charts a reader can listen to: value as pitch, category as time and stereo position.</summary>
public static class HtmlSonificationExamples {
    /// <summary>Creates a dashboard whose charts each get a listen button, covering time, categories, a logarithmic scale and negative values.</summary>
    /// <param name="dark">Whether to use the dark Graphite palette.</param>
    /// <returns>A self-contained interactive page.</returns>
    public static string CreatePage(bool dark = false) {
        var mode = dark ? ThemeMode.Dark : ThemeMode.Light;
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var temperature = Frame(mode, "Daily temperature", "One year, °C; three weeks without readings in May")
            .XAxis(axis => axis.TimeScale(TimeZoneInfo.Utc))
            .AddLine("Temperature", ChartPoints.FromXY(
                Enumerable.Range(0, 365).Select(day => start.AddDays(day).ToOADate()),
                Enumerable.Range(0, 365).Select(day => day is >= 130 and < 151 ? (double?)null
                    : Math.Round(8 - 11 * Math.Cos(2 * Math.PI * (day - 20) / 365) + 2.5 * Math.Sin(day / 4d), 1))));
        var requests = Frame(mode, "Requests by weekday", "Thousands; the two sites play one after the other")
            .XLabels("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun")
            .AddBar("Warsaw", ChartPoints.FromValues(42, 47, 51, 49, 38, 14, 9))
            .AddBar("Berlin", ChartPoints.FromValues(18, 22, 21, 27, 33, 36, 30));
        var latency = Frame(mode, "Response time by payload", "Milliseconds on a logarithmic scale")
            .YAxis(axis => axis.LogarithmicScale())
            .AddScatter("Response time", Enumerable.Range(0, 40).Select(index => new ChartPoint(index * 5,
                Math.Round(4 * Math.Pow(10, index / 16d) * (1 + .35 * Math.Sin(index * 2.3)), 1))));
        var change = Frame(mode, "Change by region", "Percent against last year; bars below zero sound lower")
            .XLabels("North", "East", "South", "West", "Central")
            .AddHorizontalBar("Change", ChartPoints.FromValues(12, -7, 4, -15, 9));
        return new[] { temperature, requests, latency, change }.ToInteractiveHtmlDashboardPage(options => {
            options.PageTitle = "Charts you can listen to";
            options.Interaction.Enable(ChartInteractionFeatures.Sonification).Enable(ChartInteractionFeatures.Zoom);
        });
    }

    private static Chart Frame(ThemeMode mode, string title, string subtitle) => Chart.Create().Size(620, 340)
        .Theme(VisualTheme.Graphite()).ThemeMode(mode).Title(title).Subtitle(subtitle);
}
