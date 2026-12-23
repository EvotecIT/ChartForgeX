using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>One Auto Gantt drawing follows the page in the light and in the dark colours.</summary>
public sealed class AutoThemeGanttTests {
    private static readonly DateTime Start = new(2026, 9, 24, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void SectionBandsTakeTheColoursOfTheModeThePageShows() {
        var html = new HtmlChartRenderer().RenderFragment(Sections(ThemeMode.Auto));
        var bands = Regex.Matches(html, "gantt-section-band\" fill=\"([^\"]*)\"").Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(2, bands.Length);
        Assert.All(bands, band => Assert.StartsWith("color-mix(in srgb, var(--cfx-auto-", band));
        var media = html.IndexOf("@media (prefers-color-scheme:dark)", StringComparison.Ordinal);
        Assert.True(media > 0);
        foreach (var (mode, rules) in new[] { (ThemeMode.Light, html.Substring(0, media)), (ThemeMode.Dark, html.Substring(media)) })
            Assert.Equal(Fills(Sections(mode), "gantt-section-band"), bands.Select(band => Mix(band, rules).ToCss()));
    }

    // Black or white is chosen against the bar, and a bar that is deep on a light page can be pale on a dark one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOpenEndArrowContrastsWithTheBarOfEitherMode(bool lanes) {
        Chart Draw(ThemeMode mode) => lanes ? OpenLane(mode) : OpenTask(mode);
        var light = Strokes(Draw(ThemeMode.Light)); var dark = Strokes(Draw(ThemeMode.Dark));
        Assert.True(light != dark, "The fixture needs ink that differs between the modes.");
        var auto = Strokes(Draw(ThemeMode.Auto).SvgColorVariables(AutoThemeStyle.ForHtml(VisualTheme.Graphite(), ThemeMode.Auto, null)!.Variables));
        Assert.Contains(light == "#FFFFFF" ? SvgColorVariables.LightWhiteInk : SvgColorVariables.LightBlackInk, auto);
    }

    private static Chart Sections(ThemeMode mode) {
        var chart = Chart.Create().Size(800, 400).Theme(VisualTheme.Graphite()).ThemeMode(mode).AddGanttTask("Research", 1, 4, 0).AddGanttTask("Build", 3, 8, 0);
        chart.Series[0].LaneGroup = "Design"; chart.Series[1].LaneGroup = "Delivery";
        return chart;
    }

    private static Chart OpenTask(ThemeMode mode) {
        var chart = Chart.Create().Size(800, 400).Theme(VisualTheme.Graphite()).ThemeMode(mode);
        foreach (var name in new[] { "Plan", "Build", "Ship", "Support" }) chart.AddGanttTask(name, Start, Start.AddDays(6), 0);
        chart.XAxis(axis => axis.Bounds(Start.ToOADate(), Start.AddDays(8).ToOADate()));
        chart.Series[3].ReplaceGanttItems(new[] { ChartGanttItem.OpenEnded(Start) });
        return chart;
    }

    private static Chart OpenLane(ThemeMode mode) => Chart.Create().Size(800, 400).Theme(VisualTheme.Graphite()).ThemeMode(mode).GanttLaneNow(Start.AddDays(3))
        .StateCategories((mode == ThemeMode.Dark ? VisualDesignTokens.GraphiteDark() : VisualDesignTokens.GraphiteLight()).Status.SeverityCategories())
        .AddGanttLane("Support", new[] { new ChartGanttLaneItem(Start, null, "critical") });

    private static IEnumerable<string> Fills(Chart chart, string role) => XDocument.Parse(chart.ToSvg()).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == role).Select(element => (string)element.Attribute("fill")!);

    private static string Strokes(Chart chart) => (string)XDocument.Parse(chart.ToSvg()).Descendants()
        .Single(element => (string?)element.Attribute("data-cfx-role") == "gantt-lane-open-end" && element.Attribute("stroke") != null).Attribute("stroke")!;

    // Evaluates "color-mix(in srgb, var(a, fallback) 96.5%, var(b, fallback))" with the declarations of one mode.
    private static ChartColor Mix(string paint, string rules) {
        var match = Regex.Match(paint, @"^color-mix\(in srgb, var\((?<a>[\w-]+), [^)]*\) (?<share>[\d.]+)%, var\((?<b>[\w-]+), [^)]*\)\)$");
        Assert.True(match.Success, paint);
        ChartColor Value(string name) => ChartColor.Parse(Regex.Match(rules, Regex.Escape(name) + @":var\([\w-]+,(#[0-9A-Fa-f]{6})\)").Groups[1].Value);
        return ChartColorMath.Blend(Value(match.Groups["a"].Value), Value(match.Groups["b"].Value),
            1 - double.Parse(match.Groups["share"].Value, CultureInfo.InvariantCulture) / 100);
    }
}
