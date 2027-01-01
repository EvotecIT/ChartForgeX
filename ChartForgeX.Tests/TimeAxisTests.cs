using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TimeAxisTests {
    private static readonly DateTime Day = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValueAxis_OutOfRangeCaptionPreservesSubsecondFormatting(bool horizontal) {
        var start = Day.AddHours(12).ToOADate();
        var end = start + 200.0 / 86400000;
        var chart = Chart.Create().Size(900, 450).ShowHeader(false).Legend(false)
            .AddLine("Readings", new[] { new ChartPoint(1, start), new ChartPoint(2, end) });
        if (horizontal) chart.Options.Lines.Orientation = ChartOrientation.Horizontal;
        var axis = horizontal ? chart.Options.XAxis : chart.Options.YAxis;
        axis.TimeScale().Bounds(start, end);
        var role = horizontal ? "axis-x-label" : "axis-y-label";
        string[] Labels() => XDocument.Parse(chart.ToSvg()).Descendants()
            .Where(element => (string?)element.Attribute("data-cfx-role") == role)
            .Select(element => element.Value).ToArray();
        var expected = Labels();
        var png = chart.ToPng();
        Assert.True(expected.Length > 1);
        Assert.Equal(expected.Length, expected.Distinct(StringComparer.Ordinal).Count());

        axis.Labels.Add(new ChartAxisLabel(start + 1, "Future"));

        Assert.Equal(expected, Labels());
        Assert.Equal(png, chart.ToPng());
    }

    [Fact]
    public void RadialScale_SubSecondRange_PreservesFallbackAndInteriorTicks() {
        var start = Day.AddHours(12).ToOADate();
        var end = start + 200.0 / 86400000;
        var chart = Chart.Create().AddRadar("Fast", new[] { new ChartPoint(0, start), new ChartPoint(1, end), new ChartPoint(2, start) });
        var axis = chart.Options.YAxis.TimeScale().Bounds(start, end);
        var scale = RadialValueScale.Create(axis, chart.Series, "Radar");
        Assert.True(ChartTicks.IsNumericTimeFallback(scale.Ticks));
        Assert.False(scale.IsMaximum(scale.Ticks[scale.Ticks.Count - 2]));
        var labels = scale.Ticks.Select(value => ChartAxisValueFormatter.Format(axis, value, ticks: scale.Ticks)).ToArray();
        Assert.Equal(labels.Length, labels.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void ExactRadialGuides_PreserveDistinctSubSecondCaptions(bool radar, bool reversed) {
        var start = Day.AddHours(12).ToOADate();
        var end = start + 200.0 / 86400000;
        var values = new[] { new ChartPoint(0, start), new ChartPoint(1, end), new ChartPoint(2, start) };
        var chart = Chart.Create().Size(900, 700).ShowHeader(false).Legend(false).DataLabels(false);
        if (radar) chart.AddRadar("Fast", values);
        else chart.AddPolar("Fast", values);
        var axis = chart.Options.YAxis.TimeScale().Bounds(start, end);
        axis.Reversed = reversed;
        chart.Options.Polar.GridRingCount = 3;
        var ticks = RadialValueScale.Create(axis, chart.Series, "Polar").EqualIntervalTicks(3);
        Assert.True(ChartTicks.IsNumericTimeFallback(ticks));
        var labels = XDocument.Parse(chart.ToSvg()).Descendants()
            .Where(element => (string?)element.Attribute("data-cfx-role") == (radar ? "radar-ring-label" : "polar-radius-label"))
            .Select(element => element.Value).ToArray();
        Assert.Equal(2, labels.Length);
        Assert.Equal(2, labels.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(labels, label => label.Contains(':'));
        var png = chart.ToPng();
        axis.LabelFormatter = value => value.ToString("G17", CultureInfo.InvariantCulture);
        Assert.Equal(png, chart.ToPng());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_VerticalSubSecondRange_PreservesNumericFallback(bool secondary) {
        var start = Day.AddHours(12).ToOADate();
        var end = start + 200.0 / 86400000;
        var chart = Chart.Create().Size(900, 450).Legend(false)
            .AddLine("Fast", new[] { new ChartPoint(1, start), new ChartPoint(2, end) });
        if (secondary) chart.Series[0].SecondaryAxis();
        var axis = secondary ? chart.Options.SecondaryYAxis : chart.Options.YAxis;
        axis.TimeScale().Bounds(start, end);
        var role = secondary ? "axis-secondary-y-label" : "axis-y-label";
        var labels = XDocument.Parse(chart.ToSvg()).Descendants()
            .Where(element => (string?)element.Attribute("data-cfx-role") == role)
            .Select(element => element.Value).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(labels.Length, labels.Distinct(StringComparer.Ordinal).Count());
        var png = chart.ToPng();
        axis.LabelFormatter = value => value.ToString("G17", CultureInfo.InvariantCulture);
        Assert.Equal(png, chart.ToPng());
    }

    [Theory]
    [InlineData(200)]
    [InlineData(0.2)]
    public void Render_SubSecondRange_UsesDistinctNumericFallbackLabels(double milliseconds) {
        var start = Day.AddHours(12).ToOADate();
        var end = start + milliseconds / 86400000;
        var chart = Chart.Create().Size(900, 300).Legend(false).XAxis(x => x.TimeScale())
            .AddLine("Fast", new[] { new ChartPoint(start, 1), new ChartPoint(end, 2) });
        chart.Options.XAxis.Bounds(start, end);
        var svg = XDocument.Parse(chart.ToSvg());
        var labels = svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "axis-x-label")
            .Select(element => element.Value).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(labels.Length, labels.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(labels, label => label.Contains(':'));
        var defaultPng = chart.ToPng();
        chart.Options.XAxis.LabelFormatter = value => value.ToString("G17", CultureInfo.InvariantCulture);
        Assert.Equal(defaultPng, chart.ToPng());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ClassicDateSchedules_ApplyRequestedTimeZoneAndTitleLabel(bool gantt) {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus5", TimeSpan.FromHours(5), "Test +05", "Test +05");
        Chart Create(bool show) {
            var chart = Chart.Create().Size(640, 300).XAxis(x => x.Title("Window").TimeScale(timeZone: zone, showTimeZone: show, label: "UTC+05"));
            return gantt ? chart.AddGanttTask("Maintenance", Day, Day.AddDays(2)) : chart.AddTimelineItem("Maintenance", Day, Day.AddDays(2));
        }
        var chart = Create(true);
        var svg = XDocument.Parse(chart.ToSvg());
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("data-cfx-role") == "schedule-x-axis-title"
            && element.Value.Contains("UTC+05", StringComparison.Ordinal));
        Assert.NotEqual(Create(false).ToPng(), chart.ToPng());
        Assert.Contains("+05", ChartTimeScale.FormatInstant(chart.Options.XAxis, Day.ToOADate()), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_ExplicitSubsecondLabels_PreserveBothMappings() {
        var start = Day.AddHours(12).ToOADate();
        var end = start + 20.0 / 86400000;
        var chart = Chart.Create().Size(900, 300).Legend(false).XAxis(x => x.TimeScale())
            .AddLine("Fast", new[] { new ChartPoint(start, 1), new ChartPoint(end, 2) });
        chart.Options.XAxis.Bounds(start, end);
        chart.Options.XAxis.Labels.Add(new ChartAxisLabel(start, "Start"));
        chart.Options.XAxis.Labels.Add(new ChartAxisLabel(end, "End"));
        var labels = XDocument.Parse(chart.ToSvg()).Descendants()
            .Where(element => (string?)element.Attribute("data-cfx-role") == "axis-x-label")
            .Select(element => element.Value).ToArray();
        Assert.Equal(new[] { "Start", "End" }, labels);
        Assert.Equal("End", ChartAxisValueFormatter.Format(chart.Options.XAxis, end));
        var png = chart.ToPng();
        chart.Options.XAxis.Labels[1] = new ChartAxisLabel(end, "Start");
        Assert.False(png.SequenceEqual(chart.ToPng()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Render_ClassicSchedules_KeepTickPositionsDistinct(bool gantt) {
        var chart = Chart.Create().Size(1000, 340).TickCount(3);
        chart = gantt ? chart.AddGanttTask("Work", Day, Day.AddDays(2))
            : chart.AddTimelineItem("Work", Day, Day.AddDays(2));
        var svg = XDocument.Parse(chart.ToSvg());
        var labels = svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "schedule-tick-label").ToArray();
        Assert.NotEmpty(labels);
        Assert.Equal(ChartScaleKind.Time, chart.Options.XAxis.Scale);
        Assert.Contains(labels, label => label.Value == "2026-03-01");
        Assert.Contains(labels, label => label.Value == "2026-03-03");
        var positions = labels.Select(element => (string?)element.RenderedAttribute("x")).ToArray();
        Assert.Equal(positions.Length, positions.Distinct().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DateScheduleDefaults_PreserveExplicitScaleConfigurationAndNumericOverloads(bool gantt) {
        var numeric = Chart.Create();
        if (gantt) numeric.AddGanttTask("Numeric", 1d, 3d); else numeric.AddTimelineItem("Numeric", 1d, 3d);
        Assert.Equal(ChartScaleKind.Linear, numeric.Options.XAxis.Scale);

        var authored = Chart.Create();
        authored.Options.XAxis.Scale(ChartScaleKind.Linear).Bounds(Day.ToOADate(), Day.AddDays(2).ToOADate());
        authored.Options.XAxis.LabelFormatter = _ => "Authored numeric tick";
        if (gantt) authored.AddGanttTask("Date", Day, Day.AddDays(2)); else authored.AddTimelineItem("Date", Day, Day.AddDays(2));
        Assert.Equal(ChartScaleKind.Linear, authored.Options.XAxis.Scale);
        Assert.Equal(Day.ToOADate(), authored.Options.XAxis.Min);
        Assert.Contains("Authored numeric tick", authored.ToSvg(), StringComparison.Ordinal);

        var milestone = Chart.Create().AddGanttMilestone("Date milestone", Day);
        Assert.Equal(ChartScaleKind.Time, milestone.Options.XAxis.Scale);
    }

    [Fact]
    public void GenerateInside_UtcDay_UsesSixHourTicksWithDateAtMidnight() {
        var axis = new ChartAxis().TimeScale();
        var labels = Labels(axis, ChartTicks.GenerateInside(axis, Day.ToOADate(), Day.AddDays(1).ToOADate()));
        Assert.Equal(new[] { "2026-03-01", "06:00", "12:00", "18:00", "2026-03-02" }, labels);
    }

    [Fact]
    public void GenerateInside_OneHour_UsesMinuteTicks() {
        var axis = new ChartAxis().TimeScale();
        var start = Day.AddHours(9);
        var labels = Labels(axis, ChartTicks.GenerateInside(axis, start.AddMinutes(3).ToOADate(), start.AddHours(1).ToOADate()));
        Assert.Equal(new[] { "09:15", "09:30", "09:45", "10:00" }, labels);
    }

    [Fact]
    public void GenerateInside_TwoWeeks_UsesAnIntermediateDayInterval() {
        var axis = new ChartAxis().TimeScale();
        var ticks = ChartTicks.GenerateInside(axis, new DateTime(2026, 7, 25).ToOADate(), new DateTime(2026, 8, 6).ToOADate());
        Assert.InRange(ticks.Count, 4, axis.TickCount);
        Assert.All(ticks, tick => Assert.Equal(TimeSpan.Zero, DateTime.FromOADate(tick).TimeOfDay));
        for (var index = 1; index < ticks.Count; index++) Assert.Equal(3, ticks[index] - ticks[index - 1]);
    }

    [Fact]
    public void GenerateInside_ThreeYears_UsesAnAdequateYearInterval() {
        var axis = new ChartAxis().TimeScale();
        var labels = Labels(axis, ChartTicks.GenerateInside(axis, new DateTime(2025, 11, 20).ToOADate(), new DateTime(2028, 11, 20).ToOADate()));
        Assert.Equal(new[] { "2026-01-01", "2027-01-01", "2028-01-01" }, labels);
    }

    [Fact]
    public void Generate_PartialHours_ExpandsToAlignedBounds() {
        var axis = new ChartAxis().TimeScale();
        var min = Day.AddHours(1).AddMinutes(20).ToOADate();
        var max = Day.AddHours(23).AddMinutes(40).ToOADate();
        var ticks = ChartTicks.Generate(axis, min, max);
        Assert.True(ticks[0] <= min && ticks[ticks.Count - 1] >= max);
        Assert.Equal(new[] { "2026-03-01", "06:00", "12:00", "18:00", "2026-03-02" }, Labels(axis, ticks));
    }

    [Fact]
    public void GenerateInside_FixedOffsetZone_AlignsTicksToLocalWallClock() {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus0530", TimeSpan.FromMinutes(330), "Test +05:30", "Test +05:30");
        var axis = new ChartAxis().TimeScale(zone);
        var ticks = ChartTicks.GenerateInside(axis, Day.ToOADate(), Day.AddDays(1).ToOADate());
        Assert.Equal(new[] { "06:00", "12:00", "18:00", "2026-03-02" }, Labels(axis, ticks));
        Assert.Equal(Day.AddMinutes(30).ToOADate(), ticks[0], 9);
    }

    [Fact]
    public void GenerateInside_DaylightSavingStart_SkipsMissingHourAndKeepsLocalAlignment() {
        var axis = new ChartAxis().TimeScale(CentralTestZone());
        var start = new DateTime(2026, 3, 28, 18, 0, 0);
        var ticks = ChartTicks.GenerateInside(axis, start.ToOADate(), start.AddDays(1).ToOADate());
        Assert.Equal(new[] { "2026-03-29", "06:00", "12:00", "18:00" }, Labels(axis, ticks));
        Assert.Equal(5.0 / 24.0, ticks[1] - ticks[0], 9);

        axis.TickCount = 25;
        var hourlyTicks = ChartTicks.GenerateInside(axis, start.ToOADate(), start.AddDays(1).ToOADate());
        var hourly = Labels(axis, hourlyTicks);
        Assert.DoesNotContain("02:00", hourly);
        Assert.Contains("03:00", hourly);
        Assert.Equal(1.0 / 24.0, hourlyTicks[Array.IndexOf(hourly, "03:00")] - hourlyTicks[Array.IndexOf(hourly, "01:00")], 9);
    }

    [Fact]
    public void GenerateInside_DaylightSavingEnd_TicksRepeatedHourAtEvenSpacing() {
        var axis = new ChartAxis().TimeScale(CentralTestZone());
        axis.TickCount = 13;
        var start = new DateTime(2026, 10, 24, 22, 0, 0);
        var ticks = ChartTicks.GenerateInside(axis, start.ToOADate(), start.AddHours(6).ToOADate());
        Assert.Equal(13, ticks.Count);
        for (var i = 1; i < ticks.Count; i++) Assert.Equal(1.0 / 48.0, ticks[i] - ticks[i - 1], 9);
        Assert.Equal(2, Labels(axis, ticks).Count(label => label == "02:30"));
    }

    [Fact]
    public void Generate_BoundInsideRepeatedHour_KeepsEvenQuarterHourSpacing() {
        var axis = new ChartAxis().TimeScale(CentralTestZone());
        axis.TickCount = 11;
        var inside = ChartTicks.GenerateInside(axis, new DateTime(2026, 10, 25, 0, 35, 0).ToOADate(), new DateTime(2026, 10, 25, 3, 0, 0).ToOADate());
        Assert.Equal(new DateTime(2026, 10, 25, 0, 45, 0).ToOADate(), inside[0], 9);
        Assert.Equal(10, inside.Count);
        for (var i = 1; i < inside.Count; i++) Assert.Equal(1.0 / 96.0, inside[i] - inside[i - 1], 9);

        var outer = ChartTicks.Generate(axis, new DateTime(2026, 10, 24, 22, 0, 0).ToOADate(), new DateTime(2026, 10, 25, 0, 35, 0).ToOADate());
        Assert.Equal(new DateTime(2026, 10, 25, 1, 0, 0).ToOADate(), outer[outer.Count - 1], 9);
        Assert.True(outer.Count <= axis.TickCount);
        for (var i = 1; i < outer.Count; i++) Assert.Equal(1.0 / 48.0, outer[i] - outer[i - 1], 9);
    }

    [Fact]
    public void Generate_FloorInSkippedHour_StillCoversMinimum() {
        var axis = new ChartAxis().TimeScale(CentralTestZone());
        var min = new DateTime(2026, 3, 29, 1, 10, 0).ToOADate();
        var max = new DateTime(2026, 3, 29, 11, 10, 0).ToOADate();
        var ticks = ChartTicks.Generate(axis, min, max);
        Assert.True(ticks[0] <= min && ticks[ticks.Count - 1] >= max);
        Assert.DoesNotContain("02:00", Labels(axis, ticks));
    }

    [Theory]
    [InlineData(-657434, -657400, 6)]
    [InlineData(-500000, 500000, 3)]
    [InlineData(2958000, 2958465, 6)]
    public void Generate_NearDateLimits_DoesNotThrowAndStaysOrdered(double min, double max, int tickCount) {
        var axis = new ChartAxis().TimeScale(TimeZoneInfo.CreateCustomTimeZone("Test/Minus5", TimeSpan.FromHours(-5), "Test -05", "Test -05"));
        axis.TickCount = tickCount;
        foreach (var ticks in new[] { ChartTicks.Generate(axis, min, max), ChartTicks.GenerateInside(axis, min, max) }) {
            Assert.True(ticks.Count >= 2);
            for (var i = 1; i < ticks.Count; i++) Assert.True(ticks[i] > ticks[i - 1]);
        }

        var outer = ChartTicks.Generate(axis, min, max);
        Assert.True(outer[0] <= min && outer[outer.Count - 1] >= max);
    }

    [Fact]
    public void Format_UsesConfiguredTimeZoneAndSeconds() {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Minus3", TimeSpan.FromHours(-3), "Test -03", "Test -03");
        var value = Day.AddHours(14).AddSeconds(30).ToOADate();
        Assert.Equal("14:00:30", ChartTimeScale.Format(new ChartAxis().TimeScale(), value));
        Assert.Equal("11:00:30", ChartTimeScale.Format(new ChartAxis().TimeScale(zone), value));
    }

    [Fact]
    public void Render_ShowTimeZone_DecoratesAxisTitleInSvgAndPng() {
        Chart Create(bool show, string? label = null) => Chart.Create().Size(640, 300).Legend(false)
            .XAxis(x => x.Title("Observed").TimeScale(timeZone: (TimeZoneInfo?)null, showTimeZone: show, label: label))
            .AddLine("Latency", HourlyPoints(24));

        Assert.Contains(">Observed (UTC)</text>", Create(true).ToSvg(), StringComparison.Ordinal);
        Assert.Contains(">Observed (Europe/Warsaw)</text>", Create(true, "Europe/Warsaw").ToSvg(), StringComparison.Ordinal);
        Assert.DoesNotContain("(UTC)", Create(false).ToSvg(), StringComparison.Ordinal);
        Assert.False(Create(true).ToPng().SequenceEqual(Create(false).ToPng()), "The PNG axis title should include the zone designator.");

        var untitled = Chart.Create().Size(640, 300).Legend(false).XAxis(x => x.TimeScale(showTimeZone: true)).AddLine("Latency", HourlyPoints(24));
        Assert.Contains(">UTC</text>", untitled.ToSvg(), StringComparison.Ordinal);

        var timeline = Chart.Create().Size(640, 300).XAxis(x => x.Title("Window").TimeScale(showTimeZone: true))
            .AddTimelineItem("Maintenance", Day.AddHours(2), Day.AddHours(5));
        Assert.Contains(">Window (UTC)</text>", timeline.ToSvg(), StringComparison.Ordinal);
    }

    [Fact]
    public void Render_TimeAxisWithBreakBefore_KeepsGapAndHourLabelsDeterministic() {
        var points = HourlyPoints(24).Select((point, index) => index == 12 ? new ChartPoint(point.X, point.Y, true) : point).ToArray();
        Chart Create() => Chart.Create().Size(720, 320).Legend(false).XAxis(x => x.TimeScale()).AddLine("Availability", points);

        var svgText = Create().ToSvg();
        var svg = XDocument.Parse(svgText);
        var lines = svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "line").ToArray();
        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.Equal(2, ((string)line.Attribute("d")!).Count(character => character == 'M')));
        var labels = svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "axis-x-label").Select(element => element.Value).ToArray();
        Assert.Contains("06:00", labels);
        Assert.All(labels, label => Assert.True(label.Length == 10 || label.EndsWith(":00", StringComparison.Ordinal), label));
        Assert.Equal(svgText, Create().ToSvg());
        var png = Create().ToPng();
        Assert.Equal(png, Create().ToPng());
        Assert.True(PngReader.Decode(png).Width > 0);
    }

    [Fact]
    public void Render_UnrepresentableTimeRange_FallsBackToNumericTicks() {
        var chart = Chart.Create().Size(480, 240).XAxis(x => x.TimeScale())
            .AddLine("Out of range", new[] { new ChartPoint(3_000_000, 1), new ChartPoint(3_000_100, 2) });
        Assert.Contains("data-cfx-role=\"axis-x-label\"", chart.ToSvg(), StringComparison.Ordinal);
        Assert.True(chart.ToPng().Length > 200);
    }

    [Fact]
    public void Render_LabelFormatter_OverridesTimeDefaults() {
        var chart = Chart.Create().Size(640, 300).XAxis(x => x.TimeScale())
            .AddLine("Latency", HourlyPoints(24));
        chart.Options.XAxis.LabelFormatter = value => "T" + DateTime.FromOADate(value).Hour.ToString(CultureInfo.InvariantCulture);
        var svg = chart.ToSvg();
        Assert.Contains(">T6</text>", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">06:00</text>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void DateTimeInputs_LocalAndUnspecified_NormalizeToUtcInstants() {
        var utc = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);
        var local = utc.ToLocalTime();
        var unspecified = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
        Assert.Equal(utc.ToOADate(), new ChartPoint(local, 1).X, 9);
        Assert.Equal(utc.ToOADate(), new ChartPoint(unspecified, 1).X, 9);
        Assert.Equal(utc.ToOADate(), new ChartAxisLabel(local, "noon").Value, 9);
        Assert.Equal(utc.ToOADate(), new ChartRangeBand(local, 1, 2).X, 9);
    }

    [Fact]
    public void DateTimeAxisLabels_AtSubmillisecondPoints_KeepTheSamePosition() {
        var origin = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var first = origin.AddTicks(1_000);
        var second = origin.AddTicks(2_000);
        var firstPoint = new ChartPoint(first, 1);
        var secondPoint = new ChartPoint(second, 2);

        Assert.Equal(firstPoint.X, new ChartAxisLabel(first, "first").Value);
        Assert.Equal(secondPoint.X, new ChartAxisLabel(second, "second").Value);
        Assert.True(firstPoint.X < secondPoint.X);

        var chart = Chart.Create().Size(640, 300).XAxis(x => x.TimeScale())
            .XDateLabels(new[] { first, second }, "HH:mm:ss.ffff")
            .AddLine("Submillisecond", new[] { firstPoint, secondPoint });
        string svg = chart.ToSvg();
        Assert.Contains("00:00:00.0001", svg, StringComparison.Ordinal);
        Assert.Contains("00:00:00.0002", svg, StringComparison.Ordinal);
        Assert.True(PngReader.Decode(chart.ToPng()).Width > 0);
    }

    [Fact]
    public void DateTimeInputs_DateBasedCharts_KeepWallClockDates() {
        var localDay = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Local);
        var wallClock = DateTime.SpecifyKind(localDay, DateTimeKind.Unspecified).ToOADate();
        var calendar = Chart.Create().AddCalendarHeatmap("Days", new[] { new ChartCalendarHeatmapItem(localDay, 3) });
        Assert.Equal(DateTime.SpecifyKind(localDay, DateTimeKind.Unspecified), calendar.Series[0].CalendarItems[0].Date);
        Assert.Equal(DateTimeKind.Unspecified, new ChartCalendarHeatmapItem(localDay, 1).Date.Kind);
        Assert.Equal(wallClock, Chart.Create().GanttToday(localDay).Options.Gantt.Today!.Value, 9);
        Assert.Equal(wallClock, Chart.Create().AddGanttTask("Task", localDay, localDay.AddDays(1)).Series[0].GanttItems[0].Start, 9);
    }

    [Fact]
    public void Render_MixedLocalAndUtcSeriesWithTimeZone_LineUpWithoutDoubleShift() {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus0530", TimeSpan.FromMinutes(330), "Test +05:30", "Test +05:30");
        var utcPoints = HourlyPoints(6);
        var localPoints = Enumerable.Range(0, 7).Select(hour => new ChartPoint(Day.AddHours(hour).ToLocalTime(), 10 + hour)).ToArray();
        Assert.Equal(utcPoints.Select(point => point.X), localPoints.Select(point => point.X));
        var chart = Chart.Create().Size(640, 300).XAxis(x => x.TimeScale(timeZone: zone)).AddLine("UTC", utcPoints).AddLine("Local", localPoints);
        var labels = XDocument.Parse(chart.ToSvg()).Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "axis-x-label").Select(element => element.Value).ToArray();
        Assert.Contains("06:00", labels);
        Assert.All(labels, label => Assert.Matches(@"^\d{2}:(00|30)$", label));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HourlyTicksOverARepeatedHour_ShowWhichOneIsMeant(bool timeline) {
        var axis = new ChartAxis().TimeScale(CentralTestZone()).TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Hour));
        var start = new DateTime(2026, 10, 24, 23, 0, 0);
        string[] labels;
        if (timeline) {
            var chart = Chart.Create().Size(1200, 300).AddStateTimelineLane("Service", new[] { new ChartStateTimelineSegment(start, start.AddHours(4), "Up") });
            chart.Options.XAxis = axis;
            labels = XDocument.Parse(chart.ToSvg()).Descendants().Where(element => ((string?)element.Attribute("data-cfx-role"))?.EndsWith("tick-label", StringComparison.Ordinal) == true).Select(element => element.Value).ToArray();
        } else {
            var ticks = ChartTicks.GenerateInside(axis, start.ToOADate(), start.AddHours(4).ToOADate());
            labels = ticks.Select(ChartAxisValueFormatter.Create(axis, ticks)).ToArray();
        }
        Assert.Equal(new[] { "01:00", "02:00 +02:00", "02:00 +01:00", "03:00", "04:00" }, labels);
    }

    [Theory]
    [InlineData(150, "2026-03-02 00:00:00.150")]
    [InlineData(-200, "2026-03-01 23:59:59.800")]
    public void AReadoutBesideMidnight_KeepsTheDateOfItsExactInstant(int milliseconds, string expected) {
        var midnight = new DateTime(2026, 3, 2, 0, 0, 0, DateTimeKind.Utc);
        var ticks = new[] { midnight.AddDays(-1), midnight.AddMilliseconds(100), midnight.AddMilliseconds(200) }.Select(time => ChartDateTime.ToOADate(time)).ToArray();
        var axis = new ChartAxis().TimeScale().SetTickValues(ticks);
        Assert.Equal(expected, ChartTimeScale.FormatTick(axis, ChartDateTime.ToOADate(midnight.AddMilliseconds(milliseconds)), ticks, retainDateContext: true));
    }

    [Fact]
    public void TicksBeforeTheOleEpoch_KeepTheirTimeOfDay() {
        // OLE dates before 1899-12-30 count the time forwards from a negative day: -1.25 is 06:00 on 29 December.
        var ticks = new[] { -1.25 - .1 / 86400, -1.25 };
        var axis = new ChartAxis().TimeScale().SetTickValues(ticks);
        Assert.StartsWith("06:00", ChartTimeScale.FormatAmongTicks(axis, -1.25, ticks));
    }

    [Fact]
    public void MillisecondTicks_ShowTheirMilliseconds() {
        var axis = new ChartAxis().TimeScale().TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Millisecond));
        var start = Day.AddHours(12);
        var ticks = ChartTicks.GenerateInside(axis, ChartDateTime.ToOADate(start), ChartDateTime.ToOADate(start.AddMilliseconds(3)));
        Assert.Equal(new[] { "12:00:00.000", "12:00:00.001", "12:00:00.002", "12:00:00.003" }, ticks.Select(ChartAxisValueFormatter.Create(axis, ticks)));
    }

    private static ChartPoint[] HourlyPoints(int count) =>
        Enumerable.Range(0, count + 1).Select(hour => new ChartPoint(Day.AddHours(hour), 40 + (hour * 7 % 11))).ToArray();

    private static string[] Labels(ChartAxis axis, IReadOnlyList<double> ticks) => ticks.Select(tick => ChartTimeScale.Format(axis, tick)).ToArray();

    private static TimeZoneInfo CentralTestZone() {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1),
            new DateTime(2099, 12, 31),
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday));
        return TimeZoneInfo.CreateCustomTimeZone("Test/Central", TimeSpan.FromHours(1), "Test Central", "TST", "TDT", new[] { rule });
    }
}
