using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class WeekCalendarTests {
    private static readonly DateTime Monday = new(2026, 12, 7);

    [Fact]
    public void FullWindowEventsKeepBothContinuationMarks() {
        var week = WeekCalendarBlock.Create(Monday).AddEvent("Freeze", Monday, Monday.AddDays(2));
        var events = Marks(week, "week-event");
        Assert.Equal(2, events.Length);
        Assert.All(events, e => Assert.Contains("… – …", e.Value));
    }

    [Fact]
    public void SubMinuteEventsKeepTheirDurationInBothAccessibleLabels() {
        var start = Monday.AddHours(9);
        var week = WeekCalendarBlock.Create(Monday)
            .AddEvent("Probe", start.AddSeconds(10), start.AddSeconds(50).AddTicks(1));
        const string expected = "Probe · 2026-12-07 09:00:10 – 2026-12-07 09:00:50.0000001";
        var mark = Assert.Single(Marks(week, "week-event"));
        Assert.Equal(expected, (string?)mark.Attribute("aria-label"));
        Assert.Equal(expected, mark.Document!.Descendants().Single(e => e.Name.LocalName == "desc").Value);
    }

    [Fact]
    public void OverlapGroupsReleaseLanesAndRecoverFullWidth() {
        var week = WeekCalendarBlock.Create(Monday)
            .AddEvent("A", Monday.AddHours(9), Monday.AddHours(10))
            .AddEvent("B", Monday.AddHours(9.5), Monday.AddHours(10.5))
            .AddEvent("C", Monday.AddHours(10), Monday.AddHours(11))
            .AddEvent("D", Monday.AddHours(11), Monday.AddHours(12));
        var events = Marks(week, "week-event");
        Assert.Equal(new[] { "0", "1", "0", "0" }, events.Select(e => (string?)e.Attribute("data-cfx-lane")));
        Assert.Equal(new[] { "2", "2", "2", "1" }, events.Select(e => (string?)e.Attribute("data-cfx-lanes")));
        double Width(XElement e) => (double)e.Elements().First(x => x.Name.LocalName == "rect").Attribute("width")!;
        Assert.True(Width(events[3]) >= 2 * Width(events[0]));
    }

    [Fact]
    public void MidnightAndHiddenDaysDoNotCreateGhostEvents() {
        var week = WeekCalendarBlock.Create(Monday).VisibleDays(DayOfWeek.Wednesday, DayOfWeek.Monday)
            .VisibleHours(TimeSpan.FromHours(0), TimeSpan.FromHours(24)).WorkingHours(TimeSpan.FromHours(8), TimeSpan.FromHours(17)).CurrentTime(Monday.AddHours(9))
            .AddEvent("Night", Monday.AddHours(-2), Monday.AddHours(3))
            .AddEvent("Ends", Monday.AddHours(22), Monday.AddDays(1))
            .AddEvent("Hidden", Monday.AddDays(1), Monday.AddDays(2))
            .AddAllDayEvent("Span", Monday, Monday.AddDays(3))
            .AddAllDayEvent("One", Monday)
            .AddAllDayEvent("Hidden", Monday.AddDays(1));
        Assert.Equal(new[] { "Night", "Ends" }, Marks(week, "week-event").Select(e => (string?)e.Attribute("data-cfx-title")));
        Assert.Equal(new[] { "0", "1" }, Marks(week, "week-all-day").Select(e => (string?)e.Attribute("data-cfx-lane")));
        Assert.Single(Marks(week, "week-now"));
        Assert.Equal(4, Marks(week, "week-off-hours").Length);
    }

    [Fact]
    public void OvernightEventsSplitAndClipToTheVisibleWindow() {
        var week = WeekCalendarBlock.Create(Monday).VisibleHours(TimeSpan.FromHours(7), TimeSpan.FromHours(18))
            .AddEvent("A & B", Monday.AddHours(16), Monday.AddHours(34), outlined: true)
            .AddEvent("Before", Monday.AddHours(6), Monday.AddHours(7));
        var parts = Marks(week, "week-event");
        Assert.Equal(2, parts.Length);
        Assert.Contains("16:00 – …", parts[0].Value);
        Assert.Contains("… – 10:00", parts[1].Value);
        Assert.All(parts, p => Assert.Equal("A & B", (string?)p.Attribute("data-cfx-title")));
        Assert.Equal(week.ToPng(), week.ToPng());
    }

    [Fact]
    public void MinuteWindowsRespectWorkingDaysAndDescribeOnlyVisibleEvents() {
        var week = WeekCalendarBlock.Create(Monday).VisibleDays(DayOfWeek.Monday, DayOfWeek.Sunday)
            .VisibleHours(TimeSpan.FromMinutes(495), TimeSpan.FromMinutes(1080))
            .WorkingHours(TimeSpan.FromMinutes(510), TimeSpan.FromMinutes(1050), DayOfWeek.Sunday)
            .CurrentTime(Monday.AddHours(8).AddMinutes(10))
            .AddEvent("Early", Monday.AddHours(7), Monday.AddHours(8))
            .AddAllDayEvent("On call", Monday, Monday.AddDays(2))
            .AddEvent("Check", Monday.AddHours(9), Monday.AddHours(10));
        var svg = XDocument.Parse(week.ToSvg());
        var description = svg.Descendants().Single(e => e.Name.LocalName == "desc").Value;
        Assert.Contains("On call", description);
        Assert.Contains("Check", description);
        Assert.DoesNotContain("Early", description);
        Assert.Empty(Marks(week, "week-now"));
        Assert.Equal(3, Marks(week, "week-off-hours").Length);
    }

    [Fact]
    public void InvalidRangesAreRejectedAtTheCallSite() {
        var week = WeekCalendarBlock.Create(Monday);
        Assert.Throws<ArgumentOutOfRangeException>(() => week.AddAllDayEvent("Empty", Monday, Monday));
        Assert.Throws<ArgumentOutOfRangeException>(() => week.AddEvent("Empty", Monday, Monday));
        Assert.Throws<ArgumentOutOfRangeException>(() => week.VisibleHours(TimeSpan.FromHours(12), TimeSpan.FromHours(12)));
        Assert.Throws<ArgumentException>(() => week.VisibleDays(DayOfWeek.Monday, DayOfWeek.Monday));
    }

    private static XElement[] Marks(WeekCalendarBlock week, string role) =>
        XDocument.Parse(week.ToSvg()).Descendants().Where(e => (string?)e.Attribute("data-cfx-role") == role).ToArray();
}
