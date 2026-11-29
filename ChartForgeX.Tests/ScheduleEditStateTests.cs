using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Opt-in Gantt lane editing: the option contract and applying an accepted browser state back to the chart.</summary>
public sealed class ScheduleEditStateTests {
    private static readonly DateTime Day = new(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);
    private static double Oa(DateTime value) => value.ToOADate();
    private static string N(int hours) => Oa(Day.AddHours(hours)).ToString("R", System.Globalization.CultureInfo.InvariantCulture);

    internal static Chart Plan() => Chart.Create().Size(720, 300).Title("Change window")
        .StateCategories(new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb")), new ChartStateCategory("risky", "Risky", ChartColor.FromHex("#d4302f")))
        .AddGanttLane("DC1", new[] { new ChartGanttLaneItem(Day.AddHours(1), Day.AddHours(4), "planned", "Patch", "KB500"), new ChartGanttLaneItem(Day.AddHours(6), Day.AddHours(8), "risky", "Reboot") },
            id: new ChartSeriesId("dc1"))
        .AddGanttLane("DC2", new[] { new ChartGanttLaneItem(Day.AddHours(2), Day.AddHours(5), "planned", "Backup") }, id: new ChartSeriesId("dc2"))
        .AddGanttLane("DC3", Array.Empty<ChartGanttLaneItem>(), id: new ChartSeriesId("dc3"));

    // The state a reader produced: DC1's patch moved one hour and resized, the reboot regrouped to DC3,
    // DC2's backup deleted and a new item added on DC2.
    private static string Accepted() => "{\"lanes\":[" +
        "{\"id\":\"dc1\",\"items\":[{\"start\":" + N(2) + ",\"end\":" + N(6) + ",\"category\":\"planned\",\"sourceLane\":\"dc1\",\"source\":0}]}," +
        "{\"id\":\"dc2\",\"items\":[{\"start\":" + N(9) + ",\"end\":" + N(10) + ",\"category\":\"risky\",\"label\":\"Added\"}]}," +
        "{\"id\":\"dc3\",\"items\":[{\"start\":" + N(6) + ",\"end\":" + N(8) + ",\"category\":\"risky\",\"sourceLane\":\"dc1\",\"source\":1}]}]}";

    [Fact]
    public void ApplyingTheAcceptedStateKeepsIdentityLabelsDetailsAndFillPatterns() {
        var original = Plan();
        var id = new ChartObservationId("patch");
        original.Series[0].ObservationId(0, id).PointLabel(1, "Reboot caption").PointFillPattern(1, ChartFillPattern.Crosshatch);
        var chart = HtmlScheduleEditState.Parse(Accepted()).ApplyTo(original);
        var dc1 = Assert.Single(chart.Series[0].GanttLaneItems);
        Assert.Equal(Oa(Day.AddHours(2)), dc1.Start, 9); Assert.Equal(Oa(Day.AddHours(6)), dc1.End!.Value, 9);
        Assert.Equal("Patch", dc1.Label); Assert.Equal("KB500", dc1.Detail);
        Assert.Equal(id, chart.Series[0].ObservationIds[0]);
        var added = Assert.Single(chart.Series[1].GanttLaneItems);
        Assert.Equal("Added", added.Label); Assert.Equal("risky", added.Category);
        var regrouped = Assert.Single(chart.Series[2].GanttLaneItems);
        Assert.Equal("Reboot", regrouped.Label);
        Assert.Equal("Reboot caption", chart.Series[2].PointLabels[0]);
        Assert.Equal(ChartFillPattern.Crosshatch, chart.Series[2].PointFillPatterns[0]);
    }

    [Fact]
    public void StateRoundTripsThroughItsOwnJson() {
        var state = HtmlScheduleEditState.Parse(Accepted());
        var again = HtmlScheduleEditState.Parse(state.ToJson());
        Assert.Equal(state.ToJson(), again.ToJson());
        Assert.Equal(new[] { "dc1", "dc2", "dc3" }, again.Lanes.Select(lane => lane.Id));
        Assert.Equal(1, again.Lanes[2].Items[0].Source);
    }

    [Theory]
    [InlineData("{\"lanes\":[{\"id\":\"ghost\",\"items\":[]}]}", typeof(ArgumentException))]
    [InlineData("{\"lanes\":[{\"id\":\"dc1\",\"items\":[{\"start\":46322.5,\"end\":46322.1,\"category\":\"planned\"}]}]}", typeof(ArgumentOutOfRangeException))]
    [InlineData("{\"lanes\":[{\"id\":\"dc1\",\"items\":[{\"start\":46322.5,\"category\":\"\"}]}]}", typeof(FormatException))]
    [InlineData("{\"lanes\":[{\"id\":\"dc1\",\"items\":[]},{\"id\":\"dc1\",\"items\":[]}]}", typeof(FormatException))]
    [InlineData("{\"lanes\":[{\"id\":\"dc1\",\"items\":[]},{\"id\":\"dc2\",\"items\":[{\"start\":46322.5,\"category\":\"planned\",\"sourceLane\":\"dc1\",\"source\":8}]}]}", typeof(ArgumentException))]
    [InlineData("not json", typeof(FormatException))]
    public void InvalidStatesAreRejectedWithoutChangingTheChart(string json, Type error) {
        var chart = Plan();
        var before = chart.ToSvg();
        Assert.Throws(error, () => HtmlScheduleEditState.Parse(json).ApplyTo(chart));
        Assert.Equal(before, chart.ToSvg());
    }

    [Fact]
    public void AcceptedStateRendersTheSameItemsInSvgPngAndHtml() {
        var chart = HtmlScheduleEditState.Parse(Accepted()).ApplyTo(Plan());
        var svg = XDocument.Parse(chart.ToSvg());
        var items = svg.Descendants().Where(node => (string?)node.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.GanttLaneItem).ToArray();
        Assert.Equal(new[] { "dc1", "dc2", "dc3" }, items.Select(item => (string?)item.Attribute(ChartDomRoles.LaneIdAttribute)));
        Assert.Equal(Oa(Day.AddHours(2)), double.Parse((string)items[0].Attribute("data-cfx-start")!, System.Globalization.CultureInfo.InvariantCulture), 6);
        var request = VisualExportRequest.ForChart(chart);
        var scene = chart.Prepare(request.Context);
        Assert.Equal(chart.ToSvg(), scene.ToSvg());
        Assert.Equal(chart.ToPng(), scene.ToPng(request.RasterOptions));
        var html = chart.ToInteractiveHtmlPage();
        Assert.Equal(3, XDocument.Parse(chart.ToSvg()).Descendants().Count(node => (string?)node.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.GanttLaneItem));
        Assert.Contains("data-cfx-lane-id=\"dc3\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-schedule-edit=\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EditingIsOffByDefaultAndShipsItsBundleOnlyWhenEnabled() {
        var options = new HtmlChartInteractionOptions();
        Assert.False(options.ScheduleEditing.Enabled);
        var plain = Plan().ToInteractiveHtmlPage();
        Assert.DoesNotContain("data-cfx-feature=\"schedule-edit\"", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-schedule-source=\"", plain, StringComparison.Ordinal);
        Assert.Equal(Plan().ToInteractiveHtmlFragmentWithoutAssets(),
            Plan().ToInteractiveHtmlFragmentWithoutAssets(page => page.ScheduleEditing.Enabled = false));
        var edit = Plan().ToInteractiveHtmlPage(page => {
            page.ScheduleEditing.Enabled = true; page.ScheduleEditing.SnapMinutes = 30; page.ScheduleEditing.AllowDelete = false; page.ScheduleEditing.NewItemCategory = "risky";
        });
        Assert.Contains("data-cfx-feature=\"schedule-edit\"", edit, StringComparison.Ordinal);
        Assert.Contains("data-cfx-schedule-edit=\"{&quot;add&quot;:true,&quot;move&quot;:true,&quot;resize&quot;:true,&quot;regroup&quot;:true,&quot;delete&quot;:false,&quot;snapMinutes&quot;:30,&quot;newItemMinutes&quot;:60,&quot;category&quot;:&quot;risky&quot;}\"", edit, StringComparison.Ordinal);
        // Static exports never carry editing.
        Assert.DoesNotContain("schedule-edit", Plan().ToSvg(), StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.ScheduleEditing.SnapMinutes = 0);
    }
}
