using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The ordinary SVG keeps long row labels, lane summaries and legend names inside their room when a browser font
/// runs wider than the measured one.</summary>
public sealed class DefaultSvgFittedTextTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly DateTime Start = new(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);
    // The renderer fits a label when a font this much wider than the measured one would reach its clip.
    private const double BrowserSlack = 1.25;

    public static IEnumerable<object[]> RowCases() => new[] {
        new object[] { "state timeline row label", "schedule-row-label" },
        new object[] { "state timeline lane summary", "lane-summary" },
        new object[] { "gantt row label", "schedule-row-label" }
    };

    [Theory]
    [MemberData(nameof(RowCases))]
    public void RowTextThatAWiderFontWouldCutKeepsItsPreparedWidth(string name, string role) {
        var chart = RowChart(name);
        var scene = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene;
        var svg = XElement.Parse(chart.ToSvg("rows"));
        var texts = svg.Descendants(Svg + "text").Where(node => (string?)node.Parent?.Attribute("data-cfx-role") == role).ToArray();
        var reaching = 0; var index = 0;
        for (var i = 1; i < scene.Nodes.Count; i++) {
            if (scene.Nodes[i] is not VisualSceneText { Role: { } nodeRole } label || nodeRole != role || label.Text.Lines.Count == 0) continue;
            var clip = Assert.IsType<VisualSceneGroup>(scene.Nodes[i - 1]).Clip!.Value;
            foreach (var line in label.Text.Lines) {
                var left = label.LineLeft(line);
                var text = texts[index++];
                Assert.Equal(line.Text, text.Value);
                if (left + line.Width * BrowserSlack <= clip.Right) { Assert.Null(text.Attribute("textLength")); continue; }
                reaching++;
                Assert.Equal("spacingAndGlyphs", (string?)text.Attribute("lengthAdjust"));
                Assert.InRange((double)text.Attribute("x")! + (double)text.Attribute("textLength")!, left, clip.Right + 0.01);
            }
        }
        Assert.Equal(texts.Length, index);
        Assert.True(reaching > 0, name + " has no label a wider font would cut.");
    }

    [Fact]
    public void TwoColumnLegendNamesEndBeforeTheNextName() {
        var chart = CompactWidthSetTests.Line(12);
        foreach (var name in new[] { "corp-dc002.corp.example network time offset", "corp-dc003.corp.example network time offset" })
            chart.AddLine(name, chart.Series[0].Points.Select(point => new ChartPoint(point.X, point.Y + 1)).ToArray());
        var labels = XElement.Parse(chart.ToSvg("legend")).Descendants(Svg + "text")
            .Where(text => (string?)text.Parent?.Attribute("data-cfx-role") == "legend-label").ToArray();
        Assert.Equal(3, labels.Length);
        var rows = labels.GroupBy(label => (double)label.Attribute("y")!).ToArray();
        Assert.Contains(rows, row => row.Count() > 1);
        foreach (var row in rows) {
            var ordered = row.OrderBy(label => (double)label.Attribute("x")!).ToArray();
            for (var i = 0; i < ordered.Length; i++) {
                Assert.Equal("spacingAndGlyphs", (string?)ordered[i].Attribute("lengthAdjust"));
                var end = (double)ordered[i].Attribute("x")! + (double)ordered[i].Attribute("textLength")!;
                if (i + 1 < ordered.Length) Assert.True(end < (double)ordered[i + 1].Attribute("x")!, ordered[i].Value + " reaches the next name.");
            }
        }
        // The interactive page fits its legend again in the browser, so its names keep the browser width.
        Assert.DoesNotContain("textLength=\"", chart.ToInteractiveHtmlFragment(), StringComparison.Ordinal);
    }

    [Fact]
    public void LegendsWithRoomKeepTheBrowserWidth() {
        var line = Chart.Create().Size(800, 320).AddLine("B", new[] { new ChartPoint(0, 1), new ChartPoint(1, 2) })
            .AddLine("C", new[] { new ChartPoint(0, 2), new ChartPoint(1, 3) });
        Assert.DoesNotContain("textLength", line.ToSvg("short"), StringComparison.Ordinal);
    }

    private static Chart RowChart(string name) {
        var chart = Chart.Create().Title("Targets").Size(640, 300);
        chart.Options.Theme = VisualTheme.Graphite().WithFontFamily("Segoe UI, system-ui, sans-serif");
        var hosts = new[] { "corp-dc001 · corp.example.com", "corp-dc002 · corp.example.com", "corp-dc003 · corp.example.com" };
        if (name.StartsWith("gantt", StringComparison.Ordinal)) {
            chart.StateCategories(new VisualStatusTokens().SeverityCategories());
            foreach (var host in hosts)
                chart.AddGanttLane(host + " maintenance window", new[] { new ChartGanttLaneItem(Start, Start.AddHours(4), "low") });
            return chart;
        }
        chart.StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromRgb(29, 138, 82)),
            new ChartStateCategory("down", "Down", ChartColor.FromRgb(200, 40, 40)));
        foreach (var host in hosts)
            chart.AddStateTimelineLane(host, Enumerable.Range(0, 8).Select(index => new ChartStateTimelineSegment(
                Start.AddHours(index), Start.AddHours(index + 1), index % 5 == 3 ? "down" : "up")), summary: "99.0% available over the last 30 days");
        return chart;
    }
}
