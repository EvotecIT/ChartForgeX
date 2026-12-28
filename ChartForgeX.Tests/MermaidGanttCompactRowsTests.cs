using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Mermaid;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects compact Gantt rows and the shading of days that <c>excludes</c> removes from the schedule.</summary>
public sealed class MermaidGanttCompactRowsTests {
    private const string Tasks = "gantt\ndateFormat YYYY-MM-DD\nsection Design\nResearch :a, 2028-02-07, 2d\nSketch :b, 2028-02-08, 2d\nWire :c, 2028-02-10, 2d\nsection Build\nCode :d, 2028-02-10, 2d\nShip :e, 2028-02-14, 1d";

    [Theory]
    [InlineData("---\ndisplayMode: compact\n---\n")]
    [InlineData("---\nconfig:\n  gantt:\n    displayMode: compact\n---\n")]
    public void TasksThatDoNotOverlapShareTheFirstFreeRowOfTheirSection(string header) {
        var xml = Svg(header + Tasks, out var chart);
        Assert.True(chart.Options.Gantt.CompactRows);
        var tops = xml.Descendants().Where(node => Role(node) == "gantt-task-shape").Select(Top).ToArray();
        Assert.Equal(5, tops.Length);
        Assert.Equal(tops[0], tops[2]); Assert.NotEqual(tops[0], tops[1]);
        Assert.Equal(tops[3], tops[4]); Assert.Equal(3, tops.Distinct().Count());
        // Both sections keep one band each, whatever their row count.
        Assert.Equal(2, xml.Descendants().Count(node => Role(node) == "gantt-section-band"));
        foreach (var caption in new[] { "Research", "Sketch", "Wire", "Code", "Ship" }) Assert.Contains(xml.Descendants(), node => node.Name.LocalName == "text" && node.Value == caption);
    }

    [Fact]
    public void WithoutTheSettingEveryTaskKeepsItsRow() {
        var xml = Svg(Tasks, out var chart); Assert.False(chart.Options.Gantt.CompactRows);
        Assert.Equal(5, xml.Descendants().Where(node => Role(node) == "gantt-task-shape").Select(Top).Distinct().Count());
    }

    [Theory]
    [InlineData("---\ndisplayMode: dense\n---\n")]
    [InlineData("---\nconfig:\n  gantt:\n    displayMode: dense\n---\n")]
    public void AnUnknownDisplayModeIsReported(string header) {
        var result = MermaidRenderer.Render(header + Tasks);
        Assert.Contains(result.Diagnostics, item => item.Message.Contains("displayMode", StringComparison.Ordinal));
    }

    [Fact]
    public void ExcludedDaysAreShadedAsWholeRangesBehindTheTasks() {
        // Friday to Tuesday crosses one weekend; the Wednesday after it is excluded by date.
        var xml = Svg("gantt\ndateFormat YYYY-MM-DD\nexcludes weekends 2028-02-16\nWork :a, 2028-02-11, 5d", out _);
        var bands = xml.Descendants().Where(node => Role(node) == "annotation-band").ToArray();
        Assert.Equal(2, bands.Length);
        Assert.Equal(2, Number(bands[0], "width") / Number(bands[1], "width"), 2);
        var order = xml.Descendants().ToList();
        Assert.True(order.IndexOf(bands[1]) < order.FindIndex(node => Role(node) == "gantt-task-shape"));
    }

    [Fact]
    public void ScheduleWithoutExclusionsHasNoShading() =>
        Assert.DoesNotContain(Svg(Tasks, out _).Descendants(), node => Role(node) == "annotation-band");

    [Fact]
    public void CompactRowsWorkForChartsBuiltInCode() {
        var day = new DateTime(2028, 2, 7);
        var chart = Chart.Create().Size(800, 320).AddGanttTask("One", day, day.AddDays(1)).AddGanttTask("Two", day.AddDays(2), day.AddDays(3)).AddGanttTask("Three", day, day.AddDays(3));
        double[] Tops() => XDocument.Parse(chart.ToSvg()).Descendants().Where(node => Role(node) == "gantt-task-shape").Select(Top).ToArray();
        Assert.Equal(3, Tops().Distinct().Count());
        chart.Options.Gantt.CompactRows = true;
        var tops = Tops(); Assert.Equal(tops[0], tops[1]); Assert.NotEqual(tops[0], tops[2]);
        Assert.NotEmpty(chart.ToPng());
    }

    [Fact]
    public void NothingThatStartsAtAMilestoneCoversIt() {
        var xml = Svg("---\ndisplayMode: compact\n---\ngantt\ndateFormat YYYY-MM-DD\nBuild :2028-01-03, 2d\nReview :milestone, 2028-01-05, 0d\nSign off :milestone, 2028-01-05, 0d\nShip :2028-01-05, 2d", out _);
        // A covered milestone has no room for its name.
        foreach (var name in new[] { "Build", "Review", "Sign off", "Ship" }) Assert.Contains(xml.Descendants(), node => node.Name.LocalName == "text" && node.Value == name);
    }

    [Fact]
    public void AnExclusionWithATimeShadesTheDayItMoves() {
        // The first task never reaches the excluded time; the second one skips that day.
        var xml = Svg("gantt\ndateFormat YYYY-MM-DD HH:mm\nexcludes 2028-02-15 12:00\nEarly :2028-02-13 09:00, 1d\nWork :2028-02-14 12:00, 3d", out var chart);
        var band = Assert.Single(chart.Annotations, item => item.Kind == ChartAnnotationKind.VerticalBand);
        Assert.Equal(new DateTime(2028, 2, 15).ToOADate(), band.Value); Assert.Equal(new DateTime(2028, 2, 16).ToOADate(), band.EndValue);
        Assert.Single(xml.Descendants(), node => Role(node) == "annotation-band");
    }

    [Fact]
    public void TheLastDayOfTheCalendarCanBeExcluded() {
        Svg("gantt\ndateFormat YYYY-MM-DD HH:mm\nexcludes friday\nWork :9999-12-30 00:00, 9999-12-31 12:00", out var chart);
        Assert.Contains(chart.Annotations, item => item.Kind == ChartAnnotationKind.VerticalBand && item.Label == "Excluded 9999-12-31");
    }

    [Fact]
    public void WithoutRowNamesADataLabelStaysOnTheTask() {
        var day = new DateTime(2028, 2, 7); var chart = Chart.Create().Size(800, 320).AddGanttTask("One", day, day.AddDays(4), .5);
        chart.Options.Gantt.CompactRows = true; chart.Options.YAxis.Visible = false; chart.Series[0].ShowDataLabels = true;
        Assert.Contains(XDocument.Parse(chart.ToSvg()).Descendants(), node => node.Name.LocalName == "text" && node.Value == "50%");
    }

    [Fact]
    public void AnEditablePageKeepsTheRowHeightWhenEveryTaskGetsItsRow() {
        const string Header = "---\ndisplayMode: compact\n---\n";
        var source = "gantt\ndateFormat YYYY-MM-DD\n" + string.Join("\n", Enumerable.Range(1, 9).Select(day => "Task " + day + " :2028-03-0" + day + ", 1d"));
        double[] Heights(string text) {
            Svg(text, out var chart); var html = chart.ToInteractiveHtmlFragment(options => options.ScheduleEditing.Enabled = true); var start = html.IndexOf("<svg", StringComparison.Ordinal);
            var svg = XDocument.Parse(html.Substring(start, html.IndexOf("</svg>", start, StringComparison.Ordinal) + 6 - start));
            return svg.Descendants().Where(node => Role(node) == "gantt-task-shape").Select(node => Number(node.DescendantsAndSelf().First(item => item.Attribute("height") != null), "height")).ToArray();
        }
        var own = Heights(source); Assert.Equal(9, own.Length); Assert.Equal(own, Heights(Header + source));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinksGoAroundTheNamesBesideBars(bool reversed) {
        var day = new DateTime(2028, 1, 1);
        var chart = Chart.Create().Size(960, 320);
        ChartSeries Task(string name, int start, int days) { chart.AddGanttTask(name, day.AddDays(start), day.AddDays(start + days)); return chart.Series[chart.Series.Count - 1]; }
        var prepare = Task("Prepare notes", 0, 1); var announce = Task("Announce it", 5, 1); var ship = Task("Ship", 10, 6);
        var collect = Task("Collect feedback", 6, 4); var close = Task("Close the milestone", 16, 1);
        chart.AddGanttDependency(prepare, announce).AddGanttDependency(prepare, ship).AddGanttDependency(announce, collect).AddGanttDependency(ship, close);
        foreach (var series in new[] { collect, close }) series.LaneGroup = "Later";
        foreach (var series in new[] { prepare, announce, ship }) series.LaneGroup = "Build";
        chart.Options.Gantt.CompactRows = true; chart.Options.XAxis.Reversed = reversed;
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context); var svg = XDocument.Parse(prepared.ToSvg());
        Assert.DoesNotContain(prepared.Diagnostics, item => item.Code == "gantt.dependency-insufficient-space");
        var names = prepared.Regions.Where(region => region.Role == ChartDomRoles.ScheduleRowLabel).Select(region => region.Bounds).ToArray(); Assert.Equal(5, names.Length);
        var links = svg.Descendants().Where(node => Role(node) is "gantt-dependency-line" or "gantt-dependency-arrow").ToArray(); Assert.Equal(8, links.Length);
        foreach (var link in links) {
            var at = ((string)link.Attribute("d")!).Split(new[] { 'M', 'L', ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            for (var index = 0; index + 3 < at.Length; index += 2) Assert.DoesNotContain(names, name =>
                Math.Min(at[index], at[index + 2]) < name.Right && Math.Max(at[index], at[index + 2]) > name.Left && Math.Min(at[index + 1], at[index + 3]) < name.Bottom && Math.Max(at[index + 1], at[index + 3]) > name.Top);
        }
    }

    private static XDocument Svg(string source, out Chart chart) {
        var result = MermaidRenderer.Render(source); Assert.Empty(result.Diagnostics);
        chart = Assert.IsType<Chart>(result.Artifact!.Model); Assert.NotEmpty(result.Artifact.ToPng());
        return XDocument.Parse(result.Artifact.ToSvg());
    }
    private static string? Role(XElement node) => (string?)node.Attribute("data-cfx-role");
    private static double Number(XElement node, string name) => double.Parse((string)node.Attribute(name)!, CultureInfo.InvariantCulture);
    private static double Top(XElement node) => node.Attribute("y") != null ? Number(node, "y") : Number(node.DescendantsAndSelf().First(item => item.Attribute("y") != null), "y");
}
