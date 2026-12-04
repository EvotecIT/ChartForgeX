using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// State marks whose chart registers no categories: well-known keys take the theme's status colours and legend labels,
/// other keys stay muted, and registered categories replace the defaults entirely.
/// </summary>
public sealed class StateCategoryDefaultTests {
    private static readonly DateTime Day = new(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc);
    private static readonly VisualStatusTokens Status = VisualTheme.Graphite().Resolve(ThemeMode.Light).Status;

    public static TheoryData<string, string, string> Families => new() {
        { "timeline", "state-timeline-segment", "state-legend-swatch" },
        { "gantt", "gantt-lane-item", "state-legend-swatch" },
        { "matrix", "heatmap-cell", "state-legend-swatch" }
    };

    [Theory]
    [MemberData(nameof(Families))]
    public void WellKnownKeysTakeTheThemesStatusColoursWithoutRegisteredCategories(string family, string markRole, string swatchRole) {
        var svg = XDocument.Parse(Chart(family).ToSvg());
        var marks = ByRole(svg, markRole);
        Assert.Equal(Status.Pass.Fill.ToCss(), Fill(marks.First(mark => Key(mark) == "up")).ToCss());
        Assert.Equal(Status.Critical.Fill.ToCss(), Fill(marks.First(mark => Key(mark) == "down")).ToCss());
        Assert.Equal(new[] { "up", "down", "critical" }, ByRole(svg, swatchRole).Select(Key).ToArray());
        Assert.Contains("Up", ByRole(svg, "legend-label").Select(label => label.Value));
        Assert.DoesNotContain("custom", ByRole(svg, swatchRole).Select(Key));
    }

    [Fact]
    public void RegisteredCategoriesReplaceTheDefaults() {
        var down = ChartColor.FromHex("#654321");
        var chart = Chart("timeline").StateCategories(new ChartStateCategory("up", "Running", ChartColor.FromHex("#123456")), new ChartStateCategory("down", "Stopped", down));
        var svg = XDocument.Parse(chart.ToSvg());
        Assert.Equal(new[] { "up", "down" }, ByRole(svg, "state-legend-swatch").Select(Key).ToArray());
        Assert.Equal(down.ToCss(), Fill(ByRole(svg, "state-timeline-segment").First(mark => Key(mark) == "down")).ToCss());
        Assert.NotEqual(Status.Critical.Fill.ToCss(), Fill(ByRole(svg, "state-timeline-segment").First(mark => Key(mark) == "critical")).ToCss());
    }

    [Fact]
    // An item added in the editor takes the same colour and label as the existing items of its category.
    public void TheScheduleEditorGetsTheDefaultCategories() {
        string html = Chart("gantt").ToInteractiveHtmlFragmentWithoutAssets(page => page.ScheduleEditing.Enabled = true);
        string json = System.Net.WebUtility.HtmlDecode(html);
        Assert.Contains("{\"key\":\"up\",\"label\":\"Up\"", json);
        Assert.Contains("{\"key\":\"critical\",", json);
        Assert.DoesNotContain("{\"key\":\"custom\",", json);
    }

    [Fact]
    // The category new items take is styled even when the data doesn't use it yet.
    public void TheEditorStylesTheNewItemCategory() {
        string json = System.Net.WebUtility.HtmlDecode(Chart("gantt").ToInteractiveHtmlFragmentWithoutAssets(page => {
            page.ScheduleEditing.Enabled = true; page.ScheduleEditing.NewItemCategory = "high";
        }));
        Assert.Contains("{\"key\":\"high\",\"label\":\"High\"", json);
    }

    private static Chart Chart(string family) {
        var chart = Core.Chart.Create().Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Light).Size(760, 320);
        string[] keys = { "up", "down", "critical", "custom" };
        switch (family) {
            case "timeline":
                return chart.AddStateTimelineLane("A", keys.Select((key, i) => new ChartStateTimelineSegment(Day.AddHours(i * 4), Day.AddHours(i * 4 + 4), key)));
            case "gantt":
                return chart.AddGanttLane("A", keys.Select((key, i) => new ChartGanttLaneItem(Day.AddHours(i * 4), Day.AddHours(i * 4 + 3), key)));
            default:
                return chart.XLabels("One", "Two", "Three", "Four").AddHeatmapCategoryRow("A", keys.Select(key => (ChartHeatmapCell?)new ChartHeatmapCell(key)).ToArray());
        }
    }

    private static string? Key(XElement element) => (string?)element.Attribute("data-cfx-status");

    private static XElement[] ByRole(XDocument svg, string role) => svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();

    private static ChartColor Fill(XElement element) => PreparedSvgTestExtensions.ParseRenderedColor((string)element.RenderedAttribute("fill")!);
}
