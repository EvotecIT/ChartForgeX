using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Tests;

/// <summary>Charts for the data table, block, reader and hover tests.</summary>
internal static class ChartDataFixtures {
    internal const string ZoneName = "(UTC+01:00) Central European Time (Warsaw)";
    internal static readonly DateTime Start = new(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
    internal static TimeZoneInfo Warsaw => TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    /// <summary>Response times as a monitoring page draws them: milliseconds below a second, seconds above.</summary>
    internal static string Duration(double milliseconds) => milliseconds < 1000
        ? milliseconds.ToString("0.#", CultureInfo.InvariantCulture) + " ms" : (milliseconds / 1000).ToString("0.#", CultureInfo.InvariantCulture) + " s";

    internal static Chart Lines(int series, int points, Func<double, string>? format = null, TimeZoneInfo? zone = null, DateTime? start = null, double minutes = 15, int seed = 1) {
        var noise = new Random(seed);
        var chart = Chart.Create().Title("Response").Size(800, 320);
        chart.Options.Theme = VisualTheme.Graphite().WithFontFamily("Segoe UI, system-ui, sans-serif");
        chart.Options.XAxis.TimeScale(zone ?? Warsaw, true, zone == null ? ZoneName : null);
        chart.Options.YAxis.LabelFormatter = format ?? Duration;
        chart.Options.YAxis.Title = "Response time";
        for (var line = 0; line < series; line++) {
            var offset = line;
            chart.AddLine("corp-dc" + (line + 1).ToString("000", CultureInfo.InvariantCulture), Enumerable.Range(0, points).Select(index =>
                new ChartPoint((start ?? Start).AddMinutes(index * minutes), 2 + noise.Next(130) / 10d + ((index + offset * 17) % 97 == 5 ? 400 : 0))).ToArray());
        }
        return chart;
    }

    internal static Chart Timeline(int lanes, int segments) {
        var chart = Chart.Create().Title("Targets").Size(800, 384).StateCategories(
            new ChartStateCategory("up", "Up", ChartColor.FromRgb(29, 138, 82), emphasis: ChartStateEmphasis.Quiet),
            new ChartStateCategory("down", "Down", ChartColor.FromRgb(200, 30, 30)));
        chart.Options.XAxis.TimeScale(Warsaw, true, ZoneName);
        for (var lane = 0; lane < lanes; lane++)
            chart.AddStateTimelineLane("corp-dc00" + (lane + 1), Enumerable.Range(0, segments).Select(index => new ChartStateTimelineSegment(
                Start.AddMinutes(15 * index), Start.AddMinutes(15 * index + 15), index % 17 == 3 ? "down" : "up", "Bucket " + index.ToString(CultureInfo.InvariantCulture))), group: lane % 2 == 0 ? "Warsaw" : null);
        return chart;
    }

    /// <summary>A lane with a gap, an unregistered state, an open item, links, labels and details.</summary>
    internal static Chart Incidents() {
        var chart = Chart.Create().Title("Incidents").Size(800, 300).StateCategories(new ChartStateCategory("critical", "Critical", ChartColor.FromRgb(200, 30, 30)));
        chart.Options.XAxis.TimeScale(Warsaw, true, ZoneName);
        chart.Options.Gantt.Today = Start.AddHours(9).ToOADate();
        return chart.AddLaneGroup("site", "Poznań").AddLaneGroup("site/mail", "Mail", "site")
            .AddGanttLane("Exchange", new[] {
                new ChartGanttLaneItem(Start, Start.AddHours(1), "critical", "INC-1", "Queue <full>").WithMarkOptions(new ChartMarkOptions("https://example.test/inc/1")),
                new ChartGanttLaneItem(Start.AddHours(3), Start.AddHours(3).AddSeconds(90), "odd"),
                new ChartGanttLaneItem(Start.AddHours(8), null, "critical", "INC-2")
            }, "site/mail")
            .AddGanttLane("DNS", new[] { new ChartGanttLaneItem(Start.AddHours(2), Start.AddHours(5), "critical") });
    }
}
