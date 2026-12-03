using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;
using static ChartForgeX.Tests.ChartDataFixtures;

namespace ChartForgeX.Tests;

/// <summary>The data a chart hands to tables: rows, texts, gaps, periods, limits and unsupported kinds.</summary>
public sealed class ChartDataTableTests {
    [Fact]
    public void RowsJoinSeriesNewestFirstWithAxisTextsInstantsAndTheZoneLabel() {
        var table = Lines(2, 4).ToDataTable();
        Assert.Equal(ChartDataTableKind.Series, table.Kind);
        Assert.Equal("Response", table.Name);
        Assert.Equal(ZoneName, table.TimeZoneLabel);
        Assert.Equal(new[] { "corp-dc001", "corp-dc002" }, table.Columns.Select(column => column.Name));
        Assert.All(table.Columns, column => Assert.Equal(("Response time", 4, 4), (column.AxisTitle, column.PointCount, column.SourcePointCount)));
        Assert.Equal((4, 0), (table.TotalCount, table.OmittedCount));
        Assert.Equal(Start.AddMinutes(45), table.Rows[0].Instant);
        Assert.Equal(DateTimeKind.Utc, table.Rows[0].Instant!.Value.Kind);
        Assert.Equal("2026-11-27 01:45 " + ZoneName, table.Rows[0].Text);
        Assert.Equal(Lines(2, 4).Series[0].Points[0].Y, table.Rows[3].Cells[0].Value);
        Assert.Equal(Duration(table.Rows[3].Cells[0].Value!.Value), table.Rows[3].Cells[0].Text);
    }

    [Fact]
    public void TextsMatchTheReadoutsMarksCarryButWriteLargeAutomaticValuesInFull() {
        var currency = Chart.Create().XLabels("A", "B", "C").AddBar("Cost", Values(12.5, 1250000, -3)).AddLine("Rate", Values(.25, .5, .75));
        currency.Options.ValueFormat = ChartValueFormat.Number("#,0.00", CultureInfo.GetCultureInfo("pl-PL"));
        currency.Options.ValueUnit = "zł";
        var plain = Chart.Create().AddArea("Plain", Values(1, 20000, .0001));
        var horizontal = Chart.Create().AddHorizontalBar("Rows", Values(3, 4));
        horizontal.Options.XAxis.LabelFormatter = value => value.ToString("0.0", CultureInfo.InvariantCulture) + " GB";
        // The automatic format shortens a large readout (20k); the table writes it in full.
        foreach (var (chart, full) in new (Chart Chart, Dictionary<string, string>? Full)[] { (Lines(2, 12), null), (currency, null), (plain, new Dictionary<string, string> { ["20k"] = "20,000" }), (horizontal, null) }) {
            var svg = System.Xml.Linq.XElement.Parse(chart.ToSvg("marks"));
            var marks = svg.Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "point")
                .ToDictionary(node => ((string)node.Attribute("data-cfx-series")!, (string)node.Attribute("data-cfx-x")!), node => (string)node.Attribute("data-cfx-formatted-value")!);
            Assert.NotEmpty(marks);
            foreach (var row in chart.ToDataTable().Rows)
                for (var column = 0; column < row.Cells.Count; column++) {
                    var key = (column.ToString(CultureInfo.InvariantCulture), row.X.ToString("G17", CultureInfo.InvariantCulture));
                    Assert.Equal(full != null && full.TryGetValue(marks[key], out var text) ? text : marks[key], row.Cells[column].Text);
                }
        }
    }

    [Fact]
    public void AGapIsAnExplicitNullAndAMissingInstantIsNoSample() {
        var x = Enumerable.Range(0, 5).Select(index => Start.AddHours(index).ToOADate()).ToArray();
        var chart = Chart.Create()
            .AddLine("Gap", ChartPoints.FromXY(x, new double?[] { 1, null, 3, 4, null }))
            .AddLine("Break", new[] { new ChartPoint(x[0], 1), new ChartPoint(x[2], 2, breakBefore: true), new ChartPoint(x[4], 3) });
        chart.Options.XAxis.TimeScale();
        var table = chart.ToDataTable();
        ChartDataCellKind[] Kinds(int column) => table.Rows.Reverse().Select(row => row.Cells[column].Kind).ToArray();
        Assert.Equal(new[] { ChartDataCellKind.Value, ChartDataCellKind.Gap, ChartDataCellKind.Value, ChartDataCellKind.Value, ChartDataCellKind.Gap }, Kinds(0));
        // The broken line has a gap at the instant inside the break, and simply no sample at the instant it is drawn across.
        Assert.Equal(new[] { ChartDataCellKind.Value, ChartDataCellKind.Gap, ChartDataCellKind.Value, ChartDataCellKind.None, ChartDataCellKind.Value }, Kinds(1));
        Assert.All(table.Rows.SelectMany(row => row.Cells).Where(cell => cell.Kind != ChartDataCellKind.Value), cell => Assert.True(cell.Value == null && cell.Text == null));
        // Missing slots change neither the drawing nor the points.
        Assert.Equal(3, chart.Series[0].Points.Count);
        var original = new ChartPoint(x[2], 3, breakBefore: true);
        Assert.Equal(original, chart.Series[0].Points[1]);
        Assert.Equal(original.GetHashCode(), chart.Series[0].Points[1].GetHashCode());
    }

    [Fact]
    public void ASeriesWithNoFiniteObservationsRetainsItsExplicitSlots() {
        var values = ChartPoints.FromXY(new[] { 2d, 4 }, new double?[] { null, null });
        var chart = Chart.Create().AddLine("Unavailable", values).AddLine("Observed", new[] { new ChartPoint(1, 3), new ChartPoint(2, 4), new ChartPoint(3, 5) });
        Assert.Empty(chart.Series[0].Points);
        Assert.Equal(new[] { 1d, 2, 3, 4 }, chart.ToDataTable().Rows.Select(row => row.X));
        Assert.Equal(new[] { ChartDataCellKind.None, ChartDataCellKind.Gap, ChartDataCellKind.None, ChartDataCellKind.Gap },
            chart.ToDataTable().Rows.Select(row => row.Cells[0].Kind));
        chart.Series[0].Points.Clear();
        Assert.Equal(new[] { 1d, 2, 3 }, chart.ToDataTable().Rows.Select(row => row.X));
    }

    [Fact]
    public void DecimationRetainsMissingSlotsEvenWhenTheirNeighboursAreDropped() {
        var points = ChartPoints.FromXY(Enumerable.Range(0, 8).Select(index => (double)index),
            new double?[] { 1, 50, 1, null, 1, 1, 1, 1 }, ChartMissingDataPolicy.Connect);
        var chart = Chart.Create().AddDecimatedLine("Samples", points, 3, ChartDecimationMode.MinMax);
        Assert.Equal(new[] { 0d, 1, 7 }, chart.Series[0].Points.Select(point => point.X));
        var gap = Assert.Single(chart.ToDataTable().Rows, row => row.X == 3);
        Assert.Equal(ChartDataCellKind.Gap, gap.Cells[0].Kind);
    }

    [Fact]
    public void TheLimitAppliesBeforeFormatting() {
        var calls = 0;
        var chart = Lines(10, 1000, value => { calls++; return Duration(value); });
        var table = chart.ToDataTable(500);
        Assert.Equal((500, 1000, 500), (table.Rows.Count, table.TotalCount, table.OmittedCount));
        Assert.Equal(5000, calls);
        Assert.Equal(Start.AddMinutes(15 * 999), table.Rows[0].Instant);
        Assert.Equal(10000, chart.ToDataTable().Rows.Sum(row => row.Cells.Count));
        Assert.Empty(chart.ToDataTable(0).Rows);
        Assert.Throws<ArgumentOutOfRangeException>(() => chart.ToDataTable(-1));
        // Categories keep their order, and the limit keeps the first ones.
        var bars = Chart.Create().XLabels("A", "B", "C").AddBar("Bars", Values(1, 2, 3));
        Assert.Equal(new[] { "A", "B" }, bars.ToDataTable(2).Rows.Select(row => row.Text));
        Assert.False(bars.ToDataTable().IsTime);
    }

    [Fact]
    public void RepeatedHoursKeepTheirOffsetAndStayInOrder() {
        var table = Lines(1, 4, start: new DateTime(2026, 10, 25, 0, 30, 0, DateTimeKind.Utc), minutes: 60).ToDataTable();
        Assert.Equal(new[] { "04:30 " + ZoneName, "03:30 " + ZoneName, "02:30 " + ZoneName + " +01:00", "02:30 " + ZoneName + " +02:00" }.Select(text => "2026-10-25 " + text).Skip(1),
            table.Rows.Skip(1).Select(row => row.Text));
        Assert.Equal(3, table.Rows[0].Instant!.Value.Hour);
    }

    [Fact]
    public void PeriodsCarryLaneGroupStateDurationDetailLinkAndOpenEnd() {
        var table = Incidents().ToDataTable();
        Assert.Equal(ChartDataTableKind.Periods, table.Kind);
        var open = table.Periods[0];
        Assert.Equal(("Exchange", "site/mail", "Poznań / Mail", "critical", "Critical", false), (open.Lane, open.GroupKey, open.Group, open.State.Key, open.State.Text, open.State.IsQuiet));
        Assert.True(open.IsOpen);
        Assert.Null(open.End);
        Assert.Equal(("ongoing", "1h so far", "INC-2"), (open.EndText, open.DurationText, open.Label));
        Assert.Equal(TimeSpan.FromHours(1), open.Duration);
        var odd = table.Periods[1];
        Assert.Equal(("odd", "odd", "2026-11-27 04:01:30 " + ZoneName, "1m"), (odd.State.Key, odd.State.Text, odd.EndText, odd.DurationText));
        Assert.Equal(TimeSpan.FromSeconds(90), odd.Duration);
        Assert.Equal("DNS", table.Periods[2].Lane);
        Assert.Null(table.Periods[2].Group);
        var linked = table.Periods[3];
        Assert.Equal(("https://example.test/inc/1", "Queue <full>"), (linked.Href, linked.Detail));
        var unknown = Incidents();
        unknown.Options.Gantt.Today = null;
        Assert.Equal((null, string.Empty), (unknown.ToDataTable().Periods[0].Duration, unknown.ToDataTable().Periods[0].DurationText));
    }

    [Fact]
    public void TheStateFilterUsesTheQuietFlagBeforeTheLimit() {
        var chart = Timeline(2, 96);
        var all = chart.ToDataTable();
        Assert.Equal(192, all.Periods.Count);
        Assert.True(all.Periods[0].State.IsQuiet);
        var notUp = chart.ToDataTable(5, state => !state.IsQuiet);
        Assert.Equal((5, 12, 7), (notUp.Periods.Count, notUp.TotalCount, notUp.OmittedCount));
        Assert.All(notUp.Periods, period => Assert.Equal("down", period.State.Key));
        Assert.Equal(notUp.Periods.Select(period => period.Start).OrderByDescending(start => start), notUp.Periods.Select(period => period.Start));
        // Equal neighbouring segments are one period, as they are drawn.
        var merged = Chart.Create().AddStateTimelineLane("lane", Enumerable.Range(0, 3).Select(index => new ChartStateTimelineSegment(Start.AddHours(index), Start.AddHours(index + 1), "up")));
        Assert.Equal("3h", Assert.Single(merged.ToDataTable().Periods).DurationText);
    }

    [Fact]
    public void UnsupportedKindsAreReportedInsteadOfThrown() {
        foreach (var family in ExampleRecipes.ChartFamilies) {
            var chart = (Chart)family.Value.Create();
            var table = chart.ToDataTable();
            if (table.Kind != ChartDataTableKind.Unsupported) continue;
            Assert.NotEmpty(table.Unsupported);
            Assert.Empty(table.Rows);
            Assert.Empty(table.Periods);
        }
        var pie = Chart.Create().AddPie("Share", Values(1, 2)).ToDataTable();
        Assert.Equal((ChartSeriesKind.Pie, "Share"), (Assert.Single(pie.Unsupported).Kind, pie.Unsupported[0].Name));
        var mixed = Chart.Create().AddLine("Line", Values(1, 2)).AddRangeBand("Band", new[] { new ChartRangeBand(1, 0, 2), new ChartRangeBand(2, 1, 3) }).ToDataTable();
        Assert.Equal(ChartDataTableKind.Series, mixed.Kind);
        Assert.Equal("Band", Assert.Single(mixed.Unsupported).Name);
        Assert.Equal(ChartDataTableKind.Series, Chart.Create().ToDataTable().Kind);
    }

    private static ChartPoint[] Values(params double[] values) => values.Select((value, index) => new ChartPoint(index + 1, value)).ToArray();
}
