using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

/// <summary>Report-oriented examples that protect monitoring and assessment scenarios.</summary>
internal static class ReportingExamples {
    private static readonly DateTime WindowStart = new(2026, 9, 24, 6, 0, 0, DateTimeKind.Utc);

    internal static void Write(string output, ChartRasterScale pngOutputScale) {
        WriteTimeAxis(output, pngOutputScale);
        WriteTimeAxisRegressions(output, pngOutputScale);
        WriteStateTimeline(output, pngOutputScale);
        WriteStatusMatrix(output, pngOutputScale);
        WriteIncidentLanes(output, pngOutputScale);
        WriteChangeHistory(output, pngOutputScale);
        foreach (var dark in new[] { false, true })
            ExampleArtifactWriter.SaveGrid(SharedLegendExamples.CreateGrid(dark), output, "reporting-shared-legend-" + (dark ? "dark" : "light"), pngOutputScale);
        WriteHourWeekday(output, pngOutputScale);
        WriteChangeCalendar(output, pngOutputScale);
        ReportHostExamples.Write(output, pngOutputScale);
    }

    private static string Days(int count) => count + (count == 1 ? " Tag" : " Tage");

    private static void WriteChangeCalendar(string output, ChartRasterScale pngOutputScale) {
        // Two weeks of configuration changes in a report localized to German: weeks start on Monday, the days, months,
        // and scale words come from the host, days without changes are neutral, and cells grow to fill the card.
        var counts = new[] { 3, 0, 5, 2, 7, 0, 0, 1, 4, 0, 9, 2, 0, 0 };
        var start = new DateTime(2026, 9, 7);
        var items = counts.Select((count, day) => new ChartCalendarHeatmapItem(start.AddDays(day), count)).ToArray();
        var chart = Chart.Create()
            .Title("Konfigurationsänderungen pro Tag")
            .Subtitle("Letzte zwei Wochen; Tage ohne Änderungen bleiben neutral")
            .Theme(VisualTheme.Graphite())
            .Size(800, 379)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .Calendar(options => {
                options.MaximumCellSize = 30;
                options.FirstDayOfWeek = DayOfWeek.Monday;
                options.DayNames = new[] { "So", "Mo", "Di", "Mi", "Do", "Fr", "Sa" };
                options.MonthNames = new[] { "Jan", "Feb", "Mär", "Apr", "Mai", "Jun", "Jul", "Aug", "Sep", "Okt", "Nov", "Dez" };
            })
            .Labels(labels => {
                labels.Less = "Weniger";
                labels.More = "Mehr";
                labels.NoData = "Keine Daten";
                labels.AccessibleTextFormatter = facts => facts.Kind switch {
                    ChartDescriptionKind.CalendarHeatmapGroup => facts.SeriesNames[0] + " vom " + facts.FirstDate!.Value.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture) + " bis " + facts.LastDate!.Value.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture) + ": Tage mit Änderungen " + facts.Count + " von " + (facts.Count + facts.ZeroCount) + (facts.MissingCount > 0 ? ", " + Days(facts.MissingCount) + " ohne Daten" : string.Empty),
                    ChartDescriptionKind.CalendarHeatmap => (facts.Title ?? "Diagramm") + ": Kalender, Tage mit Änderungen " + facts.Count + " von " + (facts.Count + facts.ZeroCount),
                    _ => null
                };
            })
            .AddCalendarHeatmap("Änderungen", items, ChartColor.FromHex("#2a78d6"));

        chart.SaveSvg(Path.Combine(output, "reporting-change-calendar.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-change-calendar.html"));
        chart.SavePng(Path.Combine(output, "reporting-change-calendar.png"));
    }

    private static void WriteHourWeekday(string output, ChartRasterScale pngOutputScale) {
        // Four weeks of synthetic sign-in failures: business-hour peaks, a Monday-morning spike, and quiet weekends.
        var events = new List<ChartTimedValue>();
        var monday = new DateTime(2026, 8, 31, 0, 0, 0, DateTimeKind.Utc);
        for (var day = 0; day < 28; day++) {
            var weekday = day % 7;
            for (var hour = 0; hour < 24; hour++) {
                var business = hour is >= 7 and <= 17 ? 6 + (hour == 9 ? 4 : 0) : 1;
                var weekend = weekday >= 5 ? 0.25 : 1;
                var spike = weekday == 0 && hour is 8 or 9 ? 6 : 0;
                var total = (int)Math.Round(business * weekend + spike + ((day * 31 + hour * 17) % 5) * 0.4);
                for (var i = 0; i < total; i++) events.Add(new ChartTimedValue(monday.AddDays(day).AddHours(hour).AddMinutes(i * 7 % 60)));
            }
        }

        var chart = Chart.Create()
            .Title("Sign-in failures by hour and weekday")
            .Subtitle("Four weeks of events; darker cells had more failures")
            .Theme(VisualTheme.Graphite())
            .Size(800, 298)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .Heatmap(h => h.ValueTextMode(ChartHeatmapValueTextMode.Hidden))
            .AddHourWeekdayHeatmap(events, color: ChartColor.FromHex("#2a78d6"));

        chart.SaveSvg(Path.Combine(output, "reporting-hour-weekday.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-hour-weekday.html"));
        chart.SavePng(Path.Combine(output, "reporting-hour-weekday.png"));
    }

    private static void WriteIncidentLanes(string output, ChartRasterScale pngOutputScale) {
        // Severity colours come from the Graphite palette v1 defaults of VisualStatusTokens.
        var start = WindowStart;
        ChartGanttLaneItem Incident(double fromHours, double? toHours, string severity, string label, string? detail = null) =>
            new(start.AddHours(fromHours), toHours.HasValue ? start.AddHours(toHours.Value) : null, severity, label, detail);
        var chart = Chart.Create()
            .Title("Incidents by service")
            .Subtitle("Last 48 hours; overlapping incidents stack within a lane and open incidents run to now")
            .Theme(VisualTheme.Graphite())
            .Size(800, 380)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.TimeScale(showTimeZone: true))
            .GanttLaneNow(start.AddHours(44))
            .StateCategories(new VisualStatusTokens().SeverityCategories());
        chart.Options.StateTimeline.SummaryHeader = "Incidents";
        chart.AddGanttLane("LDAP", new[] { Incident(2, 5.5, "high", "Bind latency", "p95 above 250 ms"), Incident(20, 21, "low", "Slow search") }, "Warsaw", "2")
            .AddGanttLane("Replication", new[] { Incident(8, 30, "critical", "USN rollback suspected"), Incident(12, 16, "medium", "Queue backlog"), Incident(26, null, "medium", "Link flapping") }, "Warsaw", "3")
            .AddGanttLane("DNS", Array.Empty<ChartGanttLaneItem>(), "Warsaw", "0")
            .AddGanttLane("Kerberos", new[] { Incident(33, 36, "high", "KDC errors") }, "Frankfurt", "1")
            .AddGanttLane("Time sync", new[] { Incident(1, 3, "info", "Drift 2 s"), Incident(40, null, "low", "Drift 4 s") }, "Frankfurt", "2")
            .AddGanttLane("Certificates", new[] { Incident(14, 38, "medium", "Template expiring") }, "London", "1");

        chart.SaveSvg(Path.Combine(output, "reporting-incident-lanes.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-incident-lanes.html"));
        chart.SavePng(Path.Combine(output, "reporting-incident-lanes.png"));
    }

    private static void WriteChangeHistory(string output, ChartRasterScale pngOutputScale) {
        // Changes and deployments are points beside the incidents they led to or ended.
        var start = new DateTime(2026, 9, 21, 0, 0, 0, DateTimeKind.Utc);
        var tokens = new VisualStatusTokens();
        ChartGanttLaneItem Change(double hours, string label, string detail) => ChartGanttLaneItem.At(start.AddHours(hours), "change", label, detail);
        ChartGanttLaneItem Incident(double from, double? to, string severity, string label) =>
            new(start.AddHours(from), to.HasValue ? start.AddHours(to.Value) : null, severity, label);
        var chart = Chart.Create()
            .Title("Changes and incidents")
            .Subtitle("Diamonds are changes; bars are incidents, and open incidents run to now")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.TimeScale(showTimeZone: true))
            .GanttLaneNow(start.AddHours(44))
            .StateCategories(new ChartStateCategory("critical", "Critical", tokens.Critical.Fill), new ChartStateCategory("medium", "Medium", tokens.Medium.Fill, ChartStatePattern.Hatched),
                new ChartStateCategory("change", "Change", ChartColor.FromHex("#4263EB")))
            .AddLaneGroup("eu", "Europe").AddLaneGroup("eu/dc", "Domain controllers", "eu").AddLaneGroup("eu/mail", "Mail", "eu").AddLaneGroup("us", "United States")
            .AddGanttLane("DC1", new[] { Change(4, "Firmware", "Firmware 2.1"), Incident(9, 20, "critical", "Replication failed"), Change(21, "Rollback", "Firmware 2.0") }, "eu/dc")
            .AddGanttLane("DC2", new[] { Change(24, "Patch", "Monthly update") }, "eu/dc")
            .AddGanttLane("EX1", new[] { Change(28, "Connector", "New send connector"), Incident(31, null, "medium", "Queue growing") }, "eu/mail")
            .AddGanttLane("DC3", new[] { Incident(12, 15, "medium", "Slow search"), Change(36, "Memory", "64 GB added") }, "us");

        chart.SaveSvg(Path.Combine(output, "reporting-change-history.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-change-history.html"));
        chart.SavePng(Path.Combine(output, "reporting-change-history.png"));
    }

    private static void WriteStatusMatrix(string output, ChartRasterScale pngOutputScale) {
        // Graphite palette v1 (light): a failed check is coloured by its severity. The three neutral outcomes differ by
        // pattern, not colour: not evaluated is hatched, could not evaluate is outlined. Passed is quiet so findings stand out.
        var chart = Chart.Create()
            .Title("Directory health by domain controller")
            .Subtitle("Worst finding per check, grouped by site; select a cell to open its evidence")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .StateCategories(
                new ChartStateCategory("pass", "Passed", ChartColor.FromHex("#1d8a52"), emphasis: ChartStateEmphasis.Quiet),
                new ChartStateCategory("low", "Low", ChartColor.FromHex("#0c8aa8")),
                new ChartStateCategory("medium", "Medium", ChartColor.FromHex("#c78404")),
                new ChartStateCategory("high", "High", ChartColor.FromHex("#dd5a17")),
                new ChartStateCategory("critical", "Critical", ChartColor.FromHex("#d4302f")),
                new ChartStateCategory("notEvaluated", "Not evaluated", ChartColor.FromHex("#7c818a"), ChartStatePattern.Hatched),
                new ChartStateCategory("couldNotEvaluate", "Could not evaluate", ChartColor.FromHex("#7c818a"), ChartStatePattern.Outlined))
            .XLabels("Replication", "SYSVOL", "DNS", "Time sync", "LDAP", "Kerberos", "Certificates", "Backups", "Services", "Disk");
        var severities = new[] { "pass", "pass", "pass", "low", "pass", "medium", "pass", "high", "pass", "critical" };
        var names = new[] { "DC01-WAW", "DC02-WAW", "DC03-KRK", "DC04-GDN", "DC05-FRA", "DC06-FRA", "DC07-LON", "DC08-NYC" };
        var sites = new[] { "Poland", "Poland", "Poland", "Poland", "Germany", "Germany", "United Kingdom", "United States" };
        for (var row = 0; row < names.Length; row++) {
            var cells = new ChartHeatmapCell?[10];
            // Nothing is known about the last server yet: its row stays in the matrix without cells.
            for (var column = 0; column < cells.Length && row != names.Length - 1; column++) {
                if (row == 6 && column == 7) continue;
                var state = row == 3 && column >= 8 ? "notEvaluated" : row == 5 && column is 2 or 3 ? "couldNotEvaluate" : severities[(row * 7 + column * 3) % severities.Length];
                var findings = state is "pass" or "notEvaluated" or "couldNotEvaluate" ? null : ((row + column) % 4 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                cells[column] = new ChartHeatmapCell(state, findings, state == "couldNotEvaluate" ? "The collector timed out" : null, "#" + names[row].ToLowerInvariant() + "-check-" + (column + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            chart.AddHeatmapCategoryRow(names[row], cells, sites[row]);
        }

        chart.SaveSvg(Path.Combine(output, "reporting-status-matrix.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-status-matrix.html"));
        chart.SaveInteractiveHtml(Path.Combine(output, "reporting-status-matrix-interactive.html"));
        chart.SavePng(Path.Combine(output, "reporting-status-matrix.png"));
    }

    private static void WriteStateTimeline(string output, ChartRasterScale pngOutputScale) {
        // Graphite palette v1 (light): operational states reuse the severity and outcome hues, never series colours.
        var states = new[] {
            new ChartStateCategory("up", "Up", ChartColor.FromHex("#1d8a52")),
            new ChartStateCategory("degraded", "Degraded", ChartColor.FromHex("#c78404")),
            new ChartStateCategory("down", "Down", ChartColor.FromHex("#d4302f")),
            new ChartStateCategory("recovering", "Recovering", ChartColor.FromHex("#0c8aa8")),
            new ChartStateCategory("maintenance", "Maintenance", ChartColor.FromHex("#6b5bd2")),
            new ChartStateCategory("notObservable", "Not observable", ChartColor.FromHex("#7c818a"), ChartStatePattern.Hatched),
            new ChartStateCategory("unknown", "Unknown", ChartColor.FromHex("#7c818a"), ChartStatePattern.Outlined)
        };
        var chart = Chart.Create()
            .Title("Domain controller availability")
            .Subtitle("15-minute rollups over the last 24 hours, grouped by site; gaps mean no data was collected")
            .Theme(VisualTheme.Graphite())
            .Size(800, 420)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.TimeScale(showTimeZone: true))
            .StateCategories(states)
            .GridLineStyle(style => { style.StrokeWidth = 1; style.VerticalOpacity = 0.35; style.Dash = 3; style.Gap = 4; });
        chart.Options.StateTimeline.SummaryHeader = "Available";
        var start = WindowStart.AddHours(12);
        var names = new[] { "DC01-WAW", "DC02-WAW", "DC03-KRK", "DC04-GDN", "DC05-FRA", "DC06-FRA", "DC07-LON", "DC08-NYC" };
        var sites = new[] { "Poland", "Poland", "Poland", "Poland", "Germany", "Germany", "United Kingdom", "United States" };
        for (var lane = 0; lane < names.Length; lane++) {
            var segments = new List<ChartStateTimelineSegment>();
            var up = 0.0;
            var observed = 0.0;
            for (var bucket = 0; bucket < 96; bucket++) {
                var state = BucketState(lane, bucket);
                if (state == null) continue;
                var from = start.AddMinutes(bucket * 15);
                segments.Add(new ChartStateTimelineSegment(from, from.AddMinutes(15), state, state == "down" ? "LDAP bind failed" : null));
                if (state is not ("notObservable" or "unknown")) observed += 15;
                if (state == "up") up += 15;
            }

            chart.AddStateTimelineLane(names[lane], segments, sites[lane], (up / observed).ToString("0.0%", System.Globalization.CultureInfo.InvariantCulture));
        }

        chart.SaveSvg(Path.Combine(output, "reporting-state-timeline.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-state-timeline.html"));
        chart.SavePng(Path.Combine(output, "reporting-state-timeline.png"));
        chart.SaveInteractiveHtml(Path.Combine(output, "reporting-state-timeline-interactive.html"), options => {
            options.PageTitle = "Domain controller availability";
            options.IdScope = "reporting-state-timeline-interactive";
        });
    }

    private static string? BucketState(int lane, int bucket) {
        if (lane == 3 && bucket is >= 40 and < 46) return null;
        if (lane == 5 && bucket is >= 8 and < 16) return "maintenance";
        if (lane == 2 && bucket is >= 60 and < 63) return "down";
        if (lane == 2 && bucket is >= 63 and < 66) return "recovering";
        if (lane == 6 && bucket is >= 70 and < 80) return "notObservable";
        if (lane == 7 && bucket is >= 20 and < 30) return "unknown";
        var hash = (lane * 7919 + bucket * 104729) % 97;
        return hash < 4 ? "degraded" : "up";
    }

    private static void WriteTimeAxisRegressions(string output, ChartRasterScale pngOutputScale) {
        var start = WindowStart.ToOADate();
        var end = start + 200.0 / 86400000;
        var fast = Chart.Create().Title("Sub-second time-axis fallback")
            .Subtitle("Fractional OLE Automation dates keep distinct values below one second")
            .Theme(VisualTheme.Graphite()).Size(800, 272).Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.TimeScale().Title("Observed (OLE Automation days)")).YAxis(y => y.Title("Sample"))
            .AddLine("Signal", new[] { new ChartPoint(start, 1), new ChartPoint(end, 2) });
        fast.Options.XAxis.Bounds(start, end);
        fast.SaveSvg(Path.Combine(output, "reporting-time-axis-subsecond.svg"));
        fast.SaveHtml(Path.Combine(output, "reporting-time-axis-subsecond.html"));
        fast.SavePng(Path.Combine(output, "reporting-time-axis-subsecond.png"));

        var zone = TimeZoneInfo.CreateCustomTimeZone("Example/Plus5", TimeSpan.FromHours(5), "UTC+05", "UTC+05");
        var schedule = Chart.Create().Title("Classic wall-clock schedule")
            .Subtitle("Date inputs keep their fields; calendar ticks align to midnight in the UTC+05 display zone")
            .Theme(VisualTheme.Graphite()).Size(800, 272).Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.Title("Window").TimeScale(timeZone: zone, showTimeZone: true, label: "UTC+05"))
            .TickCount(3)
            .AddGanttTask("Maintenance", WindowStart.Date, WindowStart.Date.AddDays(2));
        schedule.SaveSvg(Path.Combine(output, "reporting-classic-wall-clock.svg"));
        schedule.SaveHtml(Path.Combine(output, "reporting-classic-wall-clock.html"));
        schedule.SavePng(Path.Combine(output, "reporting-classic-wall-clock.png"));
    }

    private static void WriteTimeAxis(string output, ChartRasterScale pngOutputScale) {
        // 36 hours of 5-minute LDAP bind latency with a 50-minute collection outage.
        var samples = Enumerable.Range(0, 36 * 12 + 1)
            .Where(index => index < 200 || index >= 210)
            .Select(index => (Index: index, Time: WindowStart.AddMinutes(index * 5)))
            .ToArray();
        ChartPoint Point((int Index, DateTime Time) sample, double value) => new(sample.Time, value, sample.Index == 210);
        double P50(int index) => 18 + Math.Sin(index / 24d) * 3 + Math.Sin(index / 3.1) * 0.8;
        double P95(int index) => P50(index) + 14 + Math.Sin(index / 9d) * 4 + (index is > 300 and < 318 ? 38 : 0);

        var chart = Chart.Create()
            .Title("LDAP bind latency")
            .Subtitle("5-minute rollups; the collection outage stays empty instead of being bridged")
            .Theme(VisualTheme.Graphite())
            .Size(800, 325)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .XAxis(x => x.Title("Observed"))
            .YAxis(y => y.Title("Latency (ms)"))
            .XAxis(x => x.TimeScale(showTimeZone: true))
            .AddLine("p50", samples.Select(sample => Point(sample, P50(sample.Index))), ChartColor.FromHex("#2a78d6"))
            .AddLine("p95", samples.Select(sample => Point(sample, P95(sample.Index))), ChartColor.FromHex("#0f9f8c"));
        foreach (var series in chart.Series) series.StrokeWidth(2).Markers(markers => markers.Radius = 0);

        chart.SaveSvg(Path.Combine(output, "reporting-time-axis-utc.svg"));
        chart.SaveHtml(Path.Combine(output, "reporting-time-axis-utc.html"));
        chart.SavePng(Path.Combine(output, "reporting-time-axis-utc.png"));
    }
}
