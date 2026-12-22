using System.Globalization;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class HtmlCalendarRangePresetTests {
    private static readonly TimeZoneInfo Warsaw = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    private static DateTime Start(DateTime end, HtmlChartXRangePreset preset, TimeZoneInfo? zone = null) {
        var chart = Chart.Create().Size(640, 360).XAxis(x => x.TimeScale(zone).Bounds(ChartDateTime.ToOADate(end.AddYears(-6)), ChartDateTime.ToOADate(end)))
            .AddLine("Readings", new[] { new ChartPoint(end.AddYears(-6), 2), new ChartPoint(end, 4) });
        var html = new HtmlInteractiveChartRenderer().PrepareSection(chart, configure: options => {
            options.XNavigation.Enabled = true; options.XNavigation.RangePresets.Add(preset);
        }).Html;
        var span = double.Parse(Regex.Match(html, "data-cfx-x-preset=\"([^\"]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);
        return DateTime.SpecifyKind(DateTime.FromOADate(Math.Round((ChartDateTime.ToOADate(end) - span) * 86400) / 86400), DateTimeKind.Utc);
    }

    private static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0) => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void LatestPeriodsKeepTheDayAndTimeAndClampToShorterMonths() {
        Assert.Equal(Utc(2026, 2, 28, 9, 30), Start(Utc(2026, 3, 31, 9, 30), HtmlChartXRangePreset.Last("1M", HtmlChartCalendarUnit.Month)));
        Assert.Equal(Utc(2025, 12, 31), Start(Utc(2026, 3, 31), HtmlChartXRangePreset.Last("1Q", HtmlChartCalendarUnit.Quarter)));
        Assert.Equal(Utc(2023, 2, 28), Start(Utc(2024, 2, 29), HtmlChartXRangePreset.Last("1Y", HtmlChartCalendarUnit.Year)));
        Assert.Equal(Utc(2026, 3, 17), Start(Utc(2026, 3, 31), HtmlChartXRangePreset.Last("2W", HtmlChartCalendarUnit.Week, 2)));
        Assert.Equal(Utc(2026, 3, 30), Start(Utc(2026, 3, 31), HtmlChartXRangePreset.Last("1D", HtmlChartCalendarUnit.Day)));
    }

    [Fact]
    public void PeriodsToDateStartWithTheCurrentPeriod() {
        var end = Utc(2026, 11, 18, 15); // A Wednesday.
        Assert.Equal(Utc(2026, 1, 1), Start(end, HtmlChartXRangePreset.ToDate("YTD", HtmlChartCalendarUnit.Year)));
        Assert.Equal(Utc(2026, 10, 1), Start(end, HtmlChartXRangePreset.ToDate("QTD", HtmlChartCalendarUnit.Quarter)));
        Assert.Equal(Utc(2026, 11, 1), Start(end, HtmlChartXRangePreset.ToDate("MTD", HtmlChartCalendarUnit.Month)));
        Assert.Equal(Utc(2026, 11, 16), Start(end, HtmlChartXRangePreset.ToDate("WTD", HtmlChartCalendarUnit.Week)));
        Assert.Equal(Utc(2026, 11, 18), Start(end, HtmlChartXRangePreset.ToDate("Today", HtmlChartCalendarUnit.Day)));
    }

    [Fact]
    public void ThePeriodsLastInstantStillBelongsToIt() {
        // 23:59:59.9999 on 31 March rounds to April at millisecond precision.
        var end = ChartDateTime.FromOrderedOaDate(46112.99999999884);
        Assert.Equal(Utc(2026, 3, 1), Start(DateTime.SpecifyKind(end, DateTimeKind.Utc), HtmlChartXRangePreset.ToDate("MTD", HtmlChartCalendarUnit.Month)));
    }

    [Fact]
    public void RangesFollowTheDisplayZoneAcrossClockChanges() {
        // 00:30 on 1 January in Warsaw is still the old year in UTC.
        Assert.Equal(Utc(2025, 12, 31, 23), Start(Utc(2025, 12, 31, 23, 30), HtmlChartXRangePreset.ToDate("YTD", HtmlChartCalendarUnit.Year), Warsaw));
        // Noon to noon over the March change is 23 hours.
        Assert.Equal(Utc(2026, 3, 28, 11), Start(Utc(2026, 3, 29, 10), HtmlChartXRangePreset.Last("1D", HtmlChartCalendarUnit.Day), Warsaw));
        // 02:30 on 29 March doesn't exist in Warsaw, so the range starts when the clocks have changed.
        Assert.Equal(Utc(2026, 3, 29, 1), Start(Utc(2026, 4, 29, 0, 30), HtmlChartXRangePreset.Last("1M", HtmlChartCalendarUnit.Month), Warsaw));
    }

    [Fact]
    public void RangesLongerThanTheDataSelectEverythingAndInvalidOnesAreRefused() {
        Assert.True(Start(Utc(2026, 3, 31), HtmlChartXRangePreset.Last("10Y", HtmlChartCalendarUnit.Year, 10)) == Utc(2020, 3, 31));
        Assert.Throws<ArgumentException>(() => HtmlChartXRangePreset.ToDate(" ", HtmlChartCalendarUnit.Year));
        Assert.Throws<ArgumentOutOfRangeException>(() => HtmlChartXRangePreset.Last("0M", HtmlChartCalendarUnit.Month, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HtmlChartXRangePreset.ToDate("?", (HtmlChartCalendarUnit)9));
        var numeric = Chart.Create().AddLine("Readings", ChartPoints.FromValues(2, 5, 3));
        var error = Assert.Throws<InvalidOperationException>(() => new HtmlInteractiveChartRenderer().PrepareSection(numeric, configure: options => {
            options.XNavigation.Enabled = true; options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.ToDate("YTD", HtmlChartCalendarUnit.Year));
        }));
        Assert.Contains("YTD", error.Message);
        // Far more periods than there are dates still means the complete range.
        var html = new HtmlInteractiveChartRenderer().PrepareSection(Chart.Create().XAxis(x => x.TimeScale())
            .AddLine("Readings", new[] { new ChartPoint(Utc(2026, 1, 1), 1), new ChartPoint(Utc(2026, 2, 1), 2) }), configure: options => {
                options.XNavigation.Enabled = true; options.XNavigation.RangePresets.Add(HtmlChartXRangePreset.Last("All", HtmlChartCalendarUnit.Quarter, int.MaxValue));
            }).Html;
        var span = double.Parse(Regex.Match(html, "data-cfx-x-preset=\"([^\"]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.True(Math.Abs(span - 31) < 1);
    }
}
