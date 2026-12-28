using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Core;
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

    private static XDocument Svg(string source, out Chart chart) {
        var result = MermaidRenderer.Render(source); Assert.Empty(result.Diagnostics);
        chart = Assert.IsType<Chart>(result.Artifact!.Model); Assert.NotEmpty(result.Artifact.ToPng());
        return XDocument.Parse(result.Artifact.ToSvg());
    }
    private static string? Role(XElement node) => (string?)node.Attribute("data-cfx-role");
    private static double Number(XElement node, string name) => double.Parse((string)node.Attribute(name)!, CultureInfo.InvariantCulture);
    private static double Top(XElement node) => node.Attribute("y") != null ? Number(node, "y") : Number(node.DescendantsAndSelf().First(item => item.Attribute("y") != null), "y");
}
