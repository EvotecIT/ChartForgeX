using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Markup;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Classic Gantt tasks and state timeline segments: sections, editing targets and applying an accepted browser state.</summary>
public sealed class ScheduleEditTaskStateTests {
    internal static readonly DateTime Day = new(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc);
    private static readonly ChartStateCategory[] Categories = {
        new("up", "Up", ChartColor.FromHex("#218A63")), new("down", "Down", ChartColor.FromHex("#D4302F"))
    };

    private static string N(double days) => Day.AddDays(days).ToOADate().ToString("R", CultureInfo.InvariantCulture);

    internal static Chart Tasks(bool sections = true, bool reversed = false) {
        var chart = Chart.Create().Size(900, 460).Title("Release plan");
        chart.XAxis(axis => axis.Bounds(Day.AddDays(-2).ToOADate(), Day.AddDays(40).ToOADate()));
        chart.Options.YAxis.Reversed = reversed;
        ChartSeriesId Id(string value) => new(value);
        string? Section(string value) => sections ? value : null;
        chart.AddGanttTask("Discovery", Day, Day.AddDays(5), 1, group: Section("Plan"), id: Id("discovery"));
        chart.AddGanttTask("Design", Day.AddDays(5), Day.AddDays(12), .6, chart.Series[^1], ChartColor.FromHex("#7048E8"), Section("Plan"), Id("design"));
        chart.AddGanttTask("Build", Day.AddDays(12), Day.AddDays(24), .25, chart.Series[^1], group: Section("Deliver"), id: Id("build"));
        chart.AddGanttTask("Test", Day.AddDays(20), Day.AddDays(28), 0, chart.Series[^1], group: Section("Deliver"), id: Id("test"));
        chart.AddGanttMilestone("Ship", Day.AddDays(30), chart.Series[^1], group: Section("Deliver"), id: Id("ship"));
        return chart;
    }

    // "up" runs from midnight to 08:00 in two source segments, so the drawing joins them into one bar.
    internal static Chart States() => Chart.Create().Size(900, 340).Title("Service health").StateCategories(Categories)
        .XAxis(axis => axis.Bounds(Day.ToOADate(), Day.AddDays(1).ToOADate()))
        .AddStateTimelineLane("API", new[] {
            new ChartStateTimelineSegment(Day, Day.AddHours(6), "up", "Probe"), new ChartStateTimelineSegment(Day.AddHours(6), Day.AddHours(8), "up", "Probe"),
            new ChartStateTimelineSegment(Day.AddHours(8), Day.AddHours(10), "down", "Timeout"), new ChartStateTimelineSegment(Day.AddHours(12), Day.AddHours(24), "up")
        }, id: new ChartSeriesId("api"))
        .AddStateTimelineLane("DB", new[] { new ChartStateTimelineSegment(Day.AddHours(1), Day.AddHours(9), "up") }, id: new ChartSeriesId("db"));

    // The connector's stroke is wider than a row, so it only fits when the bars leave it a clear run between them.
    internal static Chart Blocked() {
        var chart = Chart.Create().Size(700, 340).Title("Handover").Theme(VisualTheme.Graphite().Configure(theme => theme.AxisStrokeWidth = 44));
        chart.XAxis(axis => axis.Bounds(Day.ToOADate(), Day.AddDays(20).ToOADate()));
        chart.AddGanttTask("First", Day, Day.AddDays(.5));
        chart.AddGanttTask("Prepare", Day.AddDays(2), Day.AddDays(4), id: new ChartSeriesId("prepare"));
        chart.AddGanttTask("Between", Day, Day.AddDays(.5));
        chart.AddGanttTask("Switch", Day.AddDays(1), Day.AddDays(4), dependsOn: chart.Series[1], id: new ChartSeriesId("switch"));
        return chart.AddGanttTask("Last", Day, Day.AddDays(.5));
    }

    [Fact]
    public void AConnectorWithoutRoomPaintsNothingInAnEditableSectionsPng() {
        static byte[] Png(bool editing) => new HtmlInteractiveChartRenderer().PrepareSection(Blocked(), configure: options => options.ScheduleEditing.Enabled = editing).PreparedVisual.ToPng();
        Assert.Equal(Png(editing: false), Png(editing: true));
    }

    [Fact]
    public void AcceptedTasksKeepTheirIdentityProgressSectionAndDependencies() {
        var state = "{\"lanes\":[{\"id\":\"design\",\"items\":[{\"start\":" + N(8) + ",\"end\":" + N(16) + ",\"category\":\"task\",\"sourceLane\":\"design\",\"source\":0}]},"
            + "{\"id\":\"ship\",\"items\":[{\"start\":" + N(33) + ",\"end\":" + N(33) + ",\"category\":\"milestone\",\"sourceLane\":\"ship\",\"source\":0}]}]}";
        var chart = HtmlScheduleEditState.Parse(state).ApplyTo(Tasks());
        var design = chart.Series.Single(series => series.Id.Value == "design");
        Assert.Equal(Day.AddDays(8).ToOADate(), design.GanttItems[0].Start); Assert.Equal(Day.AddDays(16).ToOADate(), design.GanttItems[0].End);
        Assert.Equal(.6, design.GanttItems[0].Progress);
        Assert.Equal("Plan", design.LaneGroup);
        Assert.Equal(ChartColor.FromHex("#7048E8"), design.Color);
        Assert.Equal(Day.AddDays(33).ToOADate(), chart.Series[4].GanttItems[0].Start);
        Assert.True(chart.Series[4].GanttItems[0].IsMilestone);
        Assert.Equal(new[] { "discovery>design", "design>build", "build>test", "test>ship" },
            chart.GanttDependencies.Select(link => link.PredecessorId.Value + ">" + link.SuccessorId.Value));

        // SVG, PNG and HTML read the same accepted chart.
        var request = VisualExportRequest.ForChart(chart);
        var scene = chart.Prepare(request.Context);
        Assert.Equal(chart.ToSvg(), scene.ToSvg());
        Assert.Equal(chart.ToPng(), scene.ToPng(request.RasterOptions));
        var bar = Assert.Single(XDocument.Parse(chart.ToSvg()).Descendants(), node => (string?)node.Attribute("data-cfx-role") == "gantt-task" && (string?)node.Attribute("data-cfx-series-key") == "design");
        Assert.Equal(N(8), (string?)bar.Attribute("data-cfx-start"));
        Assert.Contains("data-cfx-start=\"" + N(8) + "\"", chart.ToInteractiveHtmlPage(), StringComparison.Ordinal);
    }

    [Fact]
    public void ARemovedTaskTakesOnlyItsOwnDependencies() {
        var chart = HtmlScheduleEditState.Parse("{\"lanes\":[{\"id\":\"build\",\"items\":[]}]}").ApplyTo(Tasks());
        Assert.DoesNotContain(chart.Series, series => series.Id.Value == "build");
        Assert.Equal(new[] { "discovery>design", "test>ship" }, chart.GanttDependencies.Select(link => link.PredecessorId.Value + ">" + link.SuccessorId.Value));
    }

    [Fact]
    public void AcceptedSegmentsKeepTheirDetailsAcrossLanes() {
        string At(double hours) => N(hours / 24);
        var state = "{\"lanes\":[{\"id\":\"api\",\"items\":[{\"start\":" + At(1) + ",\"end\":" + At(7) + ",\"category\":\"up\",\"sourceLane\":\"api\",\"source\":0}]},"
            + "{\"id\":\"db\",\"items\":[{\"start\":" + At(10) + ",\"end\":" + At(12) + ",\"category\":\"down\",\"sourceLane\":\"api\",\"source\":2}]}]}";
        var chart = HtmlScheduleEditState.Parse(state).ApplyTo(States());
        Assert.Equal("Probe", Assert.Single(chart.Series[0].StateTimelineSegments).Detail);
        var moved = Assert.Single(chart.Series[1].StateTimelineSegments);
        Assert.Equal("Timeout", moved.Detail); Assert.Equal("down", moved.State);
    }

    [Theory]
    [InlineData("{\"id\":\"ship\",\"items\":[{\"start\":46330,\"end\":46331,\"category\":\"milestone\",\"source\":0}]}")]
    [InlineData("{\"id\":\"design\",\"items\":[{\"start\":46305,\"end\":46305,\"category\":\"milestone\",\"source\":0}]}")]
    [InlineData("{\"id\":\"design\",\"items\":[{\"start\":46305,\"end\":null,\"category\":\"task\",\"source\":0}]}")]
    [InlineData("{\"id\":\"design\",\"items\":[{\"start\":46305,\"end\":46307,\"category\":\"task\",\"sourceLane\":\"build\",\"source\":0}]}")]
    public void AStateThatChangesTheKindOfATaskRowLeavesTheChartUnchanged(string lane) {
        var chart = Tasks();
        var before = chart.ToSvg();
        var state = HtmlScheduleEditState.Parse("{\"lanes\":[{\"id\":\"discovery\",\"items\":[]}," + lane + "]}");
        Assert.Throws<ArgumentException>(() => state.ApplyTo(chart));
        Assert.Equal(before, chart.ToSvg());
    }

    // The state an untouched page exports, with its version.
    private static HtmlScheduleEditState Rendered(Chart chart) {
        var html = chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        var source = System.Net.WebUtility.HtmlDecode(html.Split("data-cfx-schedule-source=\"")[1].Split('"')[0]);
        using var json = System.Text.Json.JsonDocument.Parse(source);
        var lanes = json.RootElement.GetProperty("lanes").EnumerateArray().Select(lane => {
            var id = lane.GetProperty("id").GetString();
            var items = lane.GetProperty("items").EnumerateArray().SelectMany(item => item.TryGetProperty("parts", out var parts)
                ? parts.EnumerateArray().Select(part => (Item: item, Part: part, Source: part.GetProperty("source").GetInt32())) : new[] { (Item: item, Part: item, Source: -1) });
            return "{\"id\":\"" + id + "\",\"items\":[" + string.Join(",", items.Select((entry, index) => "{\"start\":" + entry.Part.GetProperty("start").GetRawText()
                + ",\"end\":" + entry.Part.GetProperty("end").GetRawText() + ",\"category\":" + entry.Item.GetProperty("category").GetRawText()
                + ",\"sourceLane\":\"" + id + "\",\"source\":" + (entry.Source < 0 ? index : entry.Source) + "}")) + "]}";
        });
        return HtmlScheduleEditState.Parse("{\"version\":" + json.RootElement.GetProperty("version").GetRawText() + ",\"lanes\":[" + string.Join(",", lanes) + "]}");
    }

    [Fact]
    public void AStateFromAnotherVersionOfTheScheduleIsRefused() {
        foreach (var source in new Func<Chart>[] { () => Tasks(), States, ScheduleEditStateTests.Plan }) {
            var state = Rendered(source());
            Assert.NotNull(state.Version);
            Assert.Equal(state.Version, HtmlScheduleEditState.Parse(state.ToJson()).Version);
            Assert.True(state.Matches(source()));
            state.ApplyTo(source());
        }

        var tasks = Rendered(Tasks());
        var changed = Tasks();
        changed.Series[3].UpdateGanttItem(0, new ChartGanttItem(Day.AddDays(21).ToOADate(), Day.AddDays(28).ToOADate(), 0));
        var before = changed.ToSvg();
        Assert.False(tasks.Matches(changed));
        Assert.Contains("changed after the edited page was rendered", Assert.Throws<ArgumentException>(() => tasks.ApplyTo(changed)).Message);
        Assert.Equal(before, changed.ToSvg());

        // The same dates and category in another kind of row aren't the same items.
        static Chart Row(bool lane) => lane
            ? Chart.Create().Size(700, 300).AddGanttLane("API", new[] { new ChartGanttLaneItem(Day, Day.AddHours(6), "up") }, id: new ChartSeriesId("api"))
            : Chart.Create().Size(700, 300).AddStateTimelineLane("API", new[] { new ChartStateTimelineSegment(Day, Day.AddHours(6), "up") }, id: new ChartSeriesId("api"));
        Assert.False(Rendered(Row(lane: true)).Matches(Row(lane: false)));

        // Neither is another item with the same dates and its own ID.
        static Chart Named(string id) { var chart = Row(lane: true); chart.Series[0].ObservationId(0, new ChartObservationId(id)); return chart; }
        Assert.True(Rendered(Named("patch")).Matches(Named("patch")));
        Assert.False(Rendered(Named("patch")).Matches(Named("reboot")));

        // A name, a color, progress, row order or a new task doesn't make the edits wrong.
        var renamed = Tasks();
        renamed.Series[0].Name = "Research"; renamed.Series[0].Color = ChartColor.FromHex("#7048E8");
        var build = renamed.Series[2].GanttItems[0];
        renamed.Series[2].UpdateGanttItem(0, new ChartGanttItem(build.Start, build.End, .9));
        renamed.AddGanttTask("Review", Day.AddDays(31), Day.AddDays(33), id: new ChartSeriesId("review"));
        tasks.ApplyTo(renamed);
        Assert.Equal(.9, renamed.Series[2].GanttItems[0].Progress);
        Assert.Equal(6, renamed.Series.Count);
    }

    [Fact]
    public void TheEditorsDataLeavesTooltipTextToTheDrawing() {
        var chart = Tasks();
        chart.Series[2].UpdateGanttItem(0, chart.Series[2].GanttItems[0].WithMarkOptions(new ChartMarkOptions(tooltip: "Needs a sign-off")));
        var html = chart.ToInteractiveHtmlPage(options => options.ScheduleEditing.Enabled = true);
        Assert.DoesNotContain("sign-off", html.Split("data-cfx-schedule-source=\"")[1].Split('"')[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ASecondStateFromTheSamePageIsRefusedOnceTheFirstChangedTheChart() {
        var page = Rendered(States());
        var json = page.ToJson();
        var first = HtmlScheduleEditState.Parse(json.Replace(N(1d / 24), N(2d / 24), StringComparison.Ordinal));
        var chart = first.ApplyTo(States());
        Assert.Equal(Day.AddHours(2).ToOADate(), chart.Series[1].StateTimelineSegments[0].Start);
        Assert.False(first.Matches(chart));
        Assert.Throws<ArgumentException>(() => first.ApplyTo(chart));

        // JSON without a version, saved by an earlier release or written by a host, is applied as before.
        HtmlScheduleEditState.Parse(json.Replace("\"version\":\"" + page.Version + "\",", "", StringComparison.Ordinal)).ApplyTo(chart);
        Assert.Equal(Day.AddHours(1).ToOADate(), chart.Series[1].StateTimelineSegments[0].Start);
    }

    [Fact]
    public void TargetsLimitWhatTheEditorMayChange() {
        static string Page(Chart chart, HtmlChartScheduleEditingTargets targets) => chart.ToInteractiveHtmlPage(options => {
            options.ScheduleEditing.Enabled = true;
            options.ScheduleEditing.Targets = targets;
        });
        const string bundle = "data-cfx-feature=\"schedule-edit\"";
        Assert.Contains(bundle, Page(Tasks(), HtmlChartScheduleEditingTargets.All), StringComparison.Ordinal);
        Assert.DoesNotContain(bundle, Page(Tasks(), HtmlChartScheduleEditingTargets.GanttLanes), StringComparison.Ordinal);
        Assert.DoesNotContain(bundle, Page(States(), HtmlChartScheduleEditingTargets.GanttTasks), StringComparison.Ordinal);
        Assert.Contains("data-cfx-schedule-targets=\"StateTimelines\"", Page(States(), HtmlChartScheduleEditingTargets.StateTimelines), StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlChartInteractionOptions().ScheduleEditing.Targets = (HtmlChartScheduleEditingTargets)64);
    }

    [Fact]
    public void StaticDrawingsCarryNoEditingOrCollapseMetadata() {
        foreach (var chart in new[] { Tasks(), States() }) {
            var svg = chart.ToSvg();
            foreach (var name in new[] { "data-cfx-section-slot", "data-cfx-link-layout", "data-cfx-row-top", "data-cfx-schedule-link" })
                Assert.DoesNotContain(name, svg, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void MarkupSectionsMatchTheCSharpOnes() {
        const string commands = "id plan\ntitle Release plan\ntype gantt\ntask Design 2026-10-05 2026-10-12 section=Plan\n"
            + "task Build 2026-10-12 2026-10-20 section=Deliver\nmilestone Ship 2026-10-21 section=Deliver";
        const string table = "```chartforgex timeline v1 {#plan title=\"Release plan\" type=gantt}\n| kind | label | start | end | section |\n| --- | --- | --- | --- | --- |\n"
            + "| task | Design | 2026-10-05 | 2026-10-12 | Plan |\n| task | Build | 2026-10-12 | 2026-10-20 | Deliver |\n| milestone | Ship | 2026-10-21 | | Deliver |\n```";
        var direct = new MarkupTimelineParser().Parse(commands);
        Assert.Empty(direct.Diagnostics);
        var fenced = new VisualMarkupParser().Parse(table);
        Assert.Empty(fenced.Diagnostics);
        foreach (var chart in new[] { direct.Document!.Chart, Assert.IsType<Chart>(Assert.Single(fenced.Artifacts).Model) }) {
            Assert.Equal(new[] { "Plan", "Deliver" }, XDocument.Parse(chart.ToSvg()).Descendants()
                .Where(node => (string?)node.Attribute("data-cfx-role") == "gantt-section").Select(node => (string?)node.Attribute("data-section")));
        }
    }
}
