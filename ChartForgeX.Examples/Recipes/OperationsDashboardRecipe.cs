/// <summary>An operations dashboard: one ChartGrid of a trend, a share, a heatmap and a gauge.</summary>
public static class OperationsDashboardRecipe {
    public static ChartGrid Create(string variant = "wide", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("wide" or "compact")) throw new ArgumentOutOfRangeException(nameof(variant));
        var weeks = Enumerable.Range(1, 12).ToArray();
        var trend = new Chart().Title("Tickets per week").Subtitle("Opened against resolved")
            .XLabels(weeks.Select(week => "W" + week).ToArray())
            .Series(ChartSeries.CreateArea(new ChartSeriesId("opened"), "Opened",
                weeks.Select(week => new ChartPoint(week, Math.Round(420 + Math.Sin(week * .8) * 60 + week * 6)))))
            .Series(ChartSeries.CreateLine(new ChartSeriesId("resolved"), "Resolved",
                weeks.Select(week => new ChartPoint(week, Math.Round(400 + Math.Sin(week * .8 - .6) * 55 + week * 9)))));
        var channels = new Chart().Title("Tickets by channel").Subtitle("This quarter")
            .XLabels("Portal", "Email", "Phone", "Chat")
            .Donut("Tickets", new[] { new ChartPoint(1, 2430), new ChartPoint(2, 1320), new ChartPoint(3, 870), new ChartPoint(4, 640) });
        var hours = new[] { "08", "10", "12", "14", "16", "18" };
        var days = new[] { "Mon", "Tue", "Wed", "Thu", "Fri" };
        var load = new Chart().Title("Calls by hour").Subtitle("Average per weekday").XLabels(hours)
            .HeatmapRows(days, days.Select((day, d) => hours.Select((hour, h) => Math.Round(42 + 24 * Math.Sin((h + 1) * .9) + (d == 0 ? 12 : 0) - d * 3))))
            .Heatmap(heatmap => heatmap.ColorDimension(dimension => dimension.ShowLegend = false));
        var sla = new Chart().Title("Resolved within SLA").Subtitle("Target 95%")
            .Series(ChartSeries.CreateGauge(new ChartSeriesId("sla"), "Within SLA",
                new ChartGaugeValue(92.4, targets: new[] { new ChartGaugeTarget(95) })));
        var compact = variant == "compact";
        var grid = new ChartGrid().ThemeMode(mode).Columns(compact ? 1 : 3).Gap(16)
            .PanelSize(compact ? 360 : 320, 260).PanelFit(VisualPanelFit.Stretch);
        return compact ? grid.Add(trend).Add(channels).Add(sla)
            : grid.Add(trend, 2).Add(channels).Add(load, 2).Add(sla);
    }
}
