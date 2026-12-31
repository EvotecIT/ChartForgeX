using ChartForgeX.Core;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ScheduleClockTimeTests {
    private static readonly DateTime Start = new(2026, 7, 1, 9, 0, 0, DateTimeKind.Local);

    // The rules only differ on a machine whose zone is not UTC.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LocalReferencesOnASchedulePointAtTheSameClockTimeAsItsItems(bool gantt) {
        Assert.Equal(Draw(gantt, DateTimeKind.Unspecified), Draw(gantt, DateTimeKind.Local));
    }

    [Fact]
    public void LocalReferencesOnATimeAxisStayInstants() {
        var chart = new Chart().Line("Load", new[] { new Primitives.ChartPoint(Start, 1), new Primitives.ChartPoint(Start.AddHours(8), 2) })
            .VerticalLine(Start.AddHours(2));
        var utc = Start.ToUniversalTime();
        var same = new Chart().Line("Load", new[] { new Primitives.ChartPoint(utc, 1), new Primitives.ChartPoint(utc.AddHours(8), 2) })
            .VerticalLine(utc.AddHours(2));
        Assert.Equal(same.ToSvg(), chart.ToSvg());
    }

    private static string Draw(bool gantt, DateTimeKind kind) {
        var start = DateTime.SpecifyKind(Start, kind); var end = start.AddHours(8);
        var chart = gantt ? new Chart().GanttTask("Build", start, end).GanttToday(start.AddHours(1)) : new Chart().TimelineItem("Build", start, end);
        return chart.Size(640, 240).VerticalBand(start.AddHours(2), start.AddHours(3), "Freeze").VerticalLine(start.AddHours(5), "Release")
            .XDateLabels(new[] { start, end }, "HH:mm").ToSvg();
    }
}
