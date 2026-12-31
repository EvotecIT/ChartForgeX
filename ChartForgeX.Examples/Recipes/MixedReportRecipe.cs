/// <summary>Builds the mixed charts an infrastructure monitoring report combines: latency, volume, thresholds and events on one time axis.</summary>
public static class MixedReportRecipe {
    private static readonly DateTime Start = new(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);
    private static readonly ChartColor Warning = ChartColor.FromHex("#B45309");
    private static readonly ChartColor Critical = ChartColor.FromHex("#B91C1C");

    /// <summary>The supported report shapes. A <c>compact-</c> prefix keeps the same data for a narrow frame.</summary>
    public static readonly string[] Shapes = { "latency-volume", "secondary-thresholds", "stacked-volume", "area-threshold", "dc-fleet" };

    /// <summary>Creates one report shape.</summary>
    public static Chart Create(string variant = "latency-volume", ThemeMode mode = ThemeMode.Light) {
        var shape = variant switch {
            "wide" or "compact" => "latency-volume",
            _ when variant.StartsWith("compact-", StringComparison.Ordinal) => variant.Substring(8),
            _ => variant
        };
        var chart = new Chart().XAxis(x => x.TimeScale(timeZone: TimeZoneInfo.Utc))
            .ValueFormat(ChartValueFormat.Number("0.#", CultureInfo.InvariantCulture));
        switch (shape) {
            case "latency-volume":
                // Columns first so the latency line paints above them.
                chart.Series(ChartSeries.CreateBar(new ChartSeriesId("requests"), "Requests", Hourly(48, Volume)).SecondaryAxis());
                chart.Series(ChartSeries.CreateLine(new ChartSeriesId("latency"), "Latency", Hourly(48, Latency)));
                chart.YAxis(y => y.Title("Latency (ms)")).SecondaryYAxis(y => y.Title("Requests per hour"));
                chart.HorizontalLine(100, "Warning 100 ms", Warning).HorizontalLine(150, "Critical 150 ms", Critical);
                AddEvents(chart);
                return chart;
            case "secondary-thresholds":
                // Volume owns the primary axis; the latency limits follow the line's secondary axis.
                chart.Series(ChartSeries.CreateBar(new ChartSeriesId("requests"), "Requests", Hourly(48, Volume)));
                chart.Series(ChartSeries.CreateLine(new ChartSeriesId("latency"), "Latency", Hourly(48, Latency)).SecondaryAxis());
                chart.YAxis(y => y.Title("Requests per hour")).SecondaryYAxis(y => y.Title("Latency (ms)"));
                chart.HorizontalLine(100, ChartAxisSide.Secondary, "Warning 100 ms", Warning)
                    .HorizontalBand(150, 250, ChartAxisSide.Secondary, "Critical", Critical, .1);
                AddEvents(chart);
                return chart;
            case "stacked-volume":
                foreach (var (site, share) in new[] { ("Warsaw", .45), ("London", .35), ("Berlin", .2) })
                    chart.Series(ChartSeries.CreateBar(new ChartSeriesId(site.ToLowerInvariant()), site, Hourly(24, hour => Math.Round(Volume(hour) * share))));
                chart.Options.Bars.Mode = ChartBarMode.Stacked;
                chart.Series(ChartSeries.CreateLine(new ChartSeriesId("latency"), "Latency", Hourly(24, Latency)).SecondaryAxis());
                chart.YAxis(y => y.Title("Requests per hour")).SecondaryYAxis(y => y.Title("Latency (ms)"));
                chart.VerticalBand(Start.AddHours(9), Start.AddHours(11), "Maintenance", opacity: .1);
                return chart;
            case "area-threshold":
                chart.Series(ChartSeries.CreateArea(new ChartSeriesId("cpu"), "Processor time", Hourly(48, hour => Math.Round(42 + 28 * Math.Sin(hour / 4.0), 1))));
                chart.YAxis(y => y.Title("Processor time (%)").Bounds(0, 100));
                chart.HorizontalBand(60, 80, "Warning", Warning, .1).HorizontalBand(80, 100, "Critical", Critical, .1);
                chart.VerticalLine(Start.AddHours(30), "Reboot DC02");
                return chart;
            case "dc-fleet":
                // 150 domain controllers: the legend would hide the plot, so the report names them in its table instead.
                for (var controller = 0; controller < 150; controller++) {
                    var offset = controller % 17;
                    chart.Series(ChartSeries.CreateLine(new ChartSeriesId("dc-" + controller.ToString("000", CultureInfo.InvariantCulture)),
                        "DC" + controller.ToString("000", CultureInfo.InvariantCulture), Hourly(96, hour => Math.Round(24 + offset + 9 * Math.Sin((hour + controller) / 6.0), 1))));
                }
                chart.Legend(false).YAxis(y => y.Title("Round-trip time (ms)"));
                chart.HorizontalLine(55, "Warning 55 ms", Warning);
                chart.VerticalBand(Start.AddHours(40), Start.AddHours(44), "Patch window", opacity: .1);
                return chart;
            default:
                throw new ArgumentOutOfRangeException(nameof(variant));
        }
    }

    private static void AddEvents(Chart chart) {
        chart.VerticalLine(Start.AddHours(12), "Deploy 2026.11.2");
        chart.VerticalBand(Start.AddHours(30), Start.AddHours(34), "DC01 outage", Critical, .1);
    }

    private static double Latency(int hour) => Math.Round(40 + 30 * Math.Sin(hour / 5.0) + (hour is > 30 and < 34 ? 120 : 0), 1);
    private static double Volume(int hour) => Math.Round(1200 + 400 * Math.Cos(hour / 7.0));

    private static ChartPoint[] Hourly(int hours, Func<int, double> value) =>
        Enumerable.Range(0, hours).Select(hour => new ChartPoint(Start.AddHours(hour), value(hour))).ToArray();
}
