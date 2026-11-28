using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Nested site, service and host lane groups for state timelines and Gantt lanes.</summary>
public sealed class LaneGroupTests {
    private static readonly DateTime Day = new(2026, 10, 27, 0, 0, 0, DateTimeKind.Utc);

    private static Chart Groups(Chart chart) => chart
        .AddLaneGroup("site/waw", "Warsaw")
        .AddLaneGroup("site/waw/ad", "Active Directory", "site/waw")
        .AddLaneGroup("site/waw/dns", "DNS", "site/waw", collapsed: true)
        .AddLaneGroup("site/krk", "Krakow");

    internal static Chart SiteServiceHosts() => Groups(Chart.Create().Size(720, 360).Title("Patching"))
        .StateCategories(new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb")))
        .AddGanttLane("DC1", new[] { new ChartGanttLaneItem(Day, Day.AddHours(4), "planned", "Window") }, group: "site/waw/ad", id: new ChartSeriesId("dc1"))
        .AddGanttLane("DC2", new[] { new ChartGanttLaneItem(Day.AddHours(2), Day.AddHours(6), "planned", "Nightly") }, group: "site/waw/ad", id: new ChartSeriesId("dc2"))
        .AddGanttLane("NS1", new[] { new ChartGanttLaneItem(Day.AddHours(1), Day.AddHours(3), "planned") }, group: "site/waw/dns", id: new ChartSeriesId("ns1"))
        .AddGanttLane("DC3", new[] { new ChartGanttLaneItem(Day.AddHours(5), Day.AddHours(8), "planned") }, group: "site/krk", id: new ChartSeriesId("dc3"));

    private static Chart StateHosts() => Groups(Chart.Create().Size(720, 360))
        .StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromHex("#1d8a52")))
        .AddStateTimelineLane("DC1", new[] { new ChartStateTimelineSegment(Day, Day.AddHours(12), "up") }, group: "site/waw/ad", id: new ChartSeriesId("dc1"))
        .AddStateTimelineLane("NS1", new[] { new ChartStateTimelineSegment(Day, Day.AddHours(12), "up") }, group: "site/waw/dns", id: new ChartSeriesId("ns1"))
        .AddStateTimelineLane("DC3", new[] { new ChartStateTimelineSegment(Day, Day.AddHours(12), "up") }, group: "site/krk", id: new ChartSeriesId("dc3"));

    private static XElement[] Headers(XDocument svg) => svg.Descendants()
        .Where(element => element.Attribute(ChartDomRoles.LaneGroupLevelAttribute) != null).ToArray();

    private static double PaintedLaneLabelX(XDocument svg, string id) {
        var row = Assert.Single(svg.Descendants(), node => (string?)node.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.ScheduleRow
            && (string?)node.Attribute(ChartDomRoles.LaneIdAttribute) == id);
        var label = Assert.Single(row.Descendants(), node => node.Name.LocalName == "text");
        return double.Parse((string)label.Attribute("x")!, CultureInfo.InvariantCulture);
    }

    [Fact]
    public void GanttLanes_NestedHeadersFollowSourceOrderWithStableIdsParentsAndLevels() {
        var svg = XDocument.Parse(SiteServiceHosts().ToSvg());
        var headers = Headers(svg);
        Assert.Equal(new[] { "site/waw", "site/waw/ad", "site/waw/dns", "site/krk" }, headers.Select(header => (string?)header.Attribute(ChartDomRoles.LaneGroupIdAttribute)));
        Assert.Equal(new[] { "Warsaw", "Active Directory", "DNS", "Krakow" }, headers.Select(header => header.Value));
        Assert.Equal(new[] { "1", "2", "2", "1" }, headers.Select(header => (string?)header.Attribute(ChartDomRoles.LaneGroupLevelAttribute)));
        Assert.Equal(new[] { null, "site/waw", "site/waw", null }, headers.Select(header => (string?)header.Attribute(ChartDomRoles.LaneGroupParentAttribute)));
        Assert.Equal(new[] { null, null, "true", null }, headers.Select(header => (string?)header.Attribute(ChartDomRoles.LaneGroupCollapsedAttribute)));
        // Each header sits above the rows that follow it, in source order.
        var tops = headers.Select(header => double.Parse((string)header.Attribute(ChartLaneGroupPlan.RowTopAttribute)!, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(tops.OrderBy(top => top), tops);
    }

    [Fact]
    public void GanttLanes_RowsAndMarksKeepLaneIdentityInnermostGroupAndEveryLaneInStaticOutput() {
        var svg = XDocument.Parse(SiteServiceHosts().ToSvg());
        var rows = svg.Descendants().Where(element => (string?)element.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.ScheduleRow).ToArray();
        Assert.Equal(new[] { "dc1", "dc2", "ns1", "dc3" }, rows.Select(row => (string?)row.Attribute(ChartDomRoles.LaneIdAttribute)));
        Assert.Equal(new[] { "site/waw/ad", "site/waw/ad", "site/waw/dns", "site/krk" }, rows.Select(row => (string?)row.Attribute(ChartDomRoles.LaneGroupIdAttribute)));
        var items = svg.Descendants().Where(element => (string?)element.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.GanttLaneItem).ToArray();
        // A collapsed group is a browser state only: static SVG keeps its lane visible and readable.
        Assert.Equal(new[] { "dc1", "dc2", "ns1", "dc3" }, items.Select(item => (string?)item.Attribute(ChartDomRoles.LaneIdAttribute)));
        Assert.All(items, item => Assert.Null(item.Attribute("data-cfx-visible")));
        Assert.Equal("site/waw/dns", (string?)items[2].Attribute(ChartDomRoles.LaneGroupIdAttribute));
        Assert.Equal(12, PaintedLaneLabelX(svg, "dc1") - PaintedLaneLabelX(svg, "dc3"), 3);
    }

    [Fact]
    public void StateTimeline_UsesTheSameNestedHeadersAndLaneGroups() {
        var svg = XDocument.Parse(StateHosts().ToSvg());
        Assert.Equal(new[] { "site/waw", "site/waw/ad", "site/waw/dns", "site/krk" }, Headers(svg).Select(header => (string?)header.Attribute(ChartDomRoles.LaneGroupIdAttribute)));
        Assert.All(Headers(svg), header => Assert.Contains(header.Descendants(), element => (string?)element.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.StateTimelineGroup));
        var segments = svg.Descendants().Where(element => (string?)element.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.StateTimelineSegment).ToArray();
        Assert.Equal(new[] { "site/waw/ad", "site/waw/dns", "site/krk" }, segments.Select(segment => (string?)segment.Attribute(ChartDomRoles.LaneGroupIdAttribute)));
        Assert.Equal(12, PaintedLaneLabelX(svg, "dc1") - PaintedLaneLabelX(svg, "dc3"), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeepGroupsKeepLaneNamesVisibleInNarrowCharts(bool gantt) {
        var chart = Chart.Create().Size(300, 600)
            .StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromHex("#218A63")));
        string? parent = null;
        for (var level = 1; level <= 8; level++) {
            var id = "level-" + level;
            chart.AddLaneGroup(id, "Group " + level, parent);
            parent = id;
        }
        if (gantt) chart.AddGanttLane("DC1", new[] { new ChartGanttLaneItem(Day, Day.AddHours(4), "up") }, group: parent);
        else chart.AddStateTimelineLane("DC1", new[] { new ChartStateTimelineSegment(Day, Day.AddHours(4), "up") }, group: parent);
        var label = Assert.Single(XDocument.Parse(chart.ToSvg()).Descendants(), node =>
            (string?)node.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.ScheduleRowLabel);
        Assert.Equal("DC1", label.Descendants().Single(node => node.Name.LocalName == "text").Value);
    }

    [Fact]
    public void SingleLevelGroupTextKeepsItsExistingHeaderWithoutNestedAttributes() {
        var chart = Chart.Create().Size(720, 260)
            .StateCategories(new ChartStateCategory("planned", "Planned", ChartColor.FromHex("#2563eb")))
            .AddGanttLane("Patching", new[] { new ChartGanttLaneItem(Day, Day.AddHours(4), "planned") }, group: "Operations");
        var svg = chart.ToSvg();
        Assert.DoesNotContain(ChartDomRoles.LaneGroupIdAttribute, svg, StringComparison.Ordinal);
        Assert.DoesNotContain(ChartLaneGroupPlan.RowTopAttribute, svg, StringComparison.Ordinal);
        var groupElements = XDocument.Parse(svg).Descendants().Where(element => element.Attribute(ChartDomRoles.LaneGroupAttribute) != null).ToArray();
        Assert.Equal(2, groupElements.Length);
        Assert.All(groupElements, element => Assert.DoesNotContain(element.Descendants(),
            child => (string?)child.Attribute(ChartDomRoles.RoleAttribute) == ChartDomRoles.GanttLaneItem));
    }

    [Fact]
    public void GroupsRejectDuplicateIdsAndUnregisteredParents() {
        var chart = Chart.Create().AddLaneGroup("site", "Site");
        Assert.Throws<ArgumentException>(() => chart.AddLaneGroup("site", "Again"));
        Assert.Throws<ArgumentException>(() => chart.AddLaneGroup("svc", "Service", "missing"));
        Assert.Throws<ArgumentException>(() => new ChartLaneGroup("loop", "Loop", "loop"));
        chart.Options.StateTimeline.Groups.Add(new ChartLaneGroup("orphan", "Orphan", "absent"));
        chart.AddGanttLane("Lane", new[] { new ChartGanttLaneItem(Day, Day.AddHours(1), "x") }, group: "orphan");
        Assert.Throws<InvalidOperationException>(() => chart.ToSvg());
    }

    [Fact]
    public void PrintedDataTablesNameTheFullGroupPath() {
        var html = new HtmlChartRenderer().RenderFragment(SiteServiceHosts(), new VisualSvgOptions("lanes"), ChartDataTableMode.Details);
        Assert.Contains("Patching — DC1 — Warsaw / Active Directory", html, StringComparison.Ordinal);
        Assert.Contains("Patching — NS1 — Warsaw / DNS", html, StringComparison.Ordinal);
    }

    [Fact]
    public void PngDrawsTheSameNestedRowsAsSvg() {
        var chart = SiteServiceHosts();
        var svg = chart.ToSvg();
        var png = chart.ToPng();
        Assert.True(png.Length > 1000);
        var scene = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        Assert.Equal(svg, scene.ToSvg());
        Assert.Equal(png, scene.ToPng(VisualExportRequest.ForChart(chart).RasterOptions));
    }

    [Fact]
    public void InteractivePagesShipTheScheduleBundleOnlyForRegisteredGroups() {
        var page = SiteServiceHosts().ToInteractiveHtmlPage();
        Assert.Contains("data-cfx-feature=\"schedule\"", page, StringComparison.Ordinal);
        Assert.Contains("data-cfx-lane-group-collapsed=\"true\"", page, StringComparison.Ordinal);
    }
}
