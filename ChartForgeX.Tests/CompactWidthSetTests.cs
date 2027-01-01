using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The width set's drawings carry what a static page needs and nothing that only scripts read.</summary>
public sealed class CompactWidthSetTests {
    internal const string ZoneName = "(UTC+01:00) Central European Time (Warsaw)";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private static readonly DateTime Start = new(2026, 11, 27, 0, 0, 0, DateTimeKind.Utc);

    public static IEnumerable<object[]> Families() => Enum.GetValues<ChartSeriesKind>().Select(kind => new object[] { kind });

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryFamilyKeepsItsTooltipsNamesAndLinksWithoutMetadata(ChartSeriesKind kind) {
        var chart = (Chart)ExampleRecipes.ForKind(kind).Create();
        var drawings = Drawings(new HtmlChartRenderer().RenderWidths(chart, "family"));
        Assert.Equal(HtmlChartRenderer.StandardWidths.Count, drawings.Count);
        for (var i = 0; i < drawings.Count; i++) {
            var compact = drawings[i];
            Assert.DoesNotContain(compact.Descendants().Append(compact).Attributes(), attribute => attribute.Name.LocalName.StartsWith("data-", StringComparison.Ordinal));
            Assert.DoesNotContain(compact.Descendants(Svg + "g"), group => !group.HasElements && group.Attribute("aria-label") == null);
            var full = XElement.Parse(Full(chart, HtmlChartRenderer.StandardWidths[i]));
            Assert.Equal((string?)full.Attribute("role"), (string?)compact.Attribute("role"));
            Assert.Equal((string?)full.Attribute("aria-label"), (string?)compact.Attribute("aria-label"));
            Assert.Equal(full.Elements(Svg + "desc").Select(node => node.Value), compact.Elements(Svg + "desc").Select(node => node.Value));
            Assert.Equal(Links(full), Links(compact));
            Assert.Equal(Titles(Painted(full)), Titles(Painted(compact)));
            // Every name stays, also that of a mark without ink, such as a term that found no place.
            Assert.Empty(Names(full).Except(Names(compact)));
        }
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryIdIsReferencedAndUniqueAcrossWidthsAndFragments(ChartSeriesKind kind) {
        var chart = (Chart)ExampleRecipes.ForKind(kind).Create();
        var html = new HtmlChartRenderer().RenderWidths(chart, "first") + new HtmlChartRenderer().RenderWidths(chart, "second");
        var ids = Regex.Matches(html, " id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches("^cfx-[0-9a-f]{12}-(title|description|[0-9]+)$", id));
        var references = Regex.Matches(html, "url\\(#([^)]+)\\)|<use[^>]* href=\"#([^\"]+)\"").Select(match => match.Groups[1].Value + match.Groups[2].Value)
            .Concat(Regex.Matches(html, "aria-(?:labelledby|describedby)=\"([^\"]+)\"").SelectMany(match => match.Groups[1].Value.Split(' '))).ToHashSet();
        Assert.Equal(ids.Order(StringComparer.Ordinal), references.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ATimelineSegmentHasOneTooltipThatAlsoNamesItAndTheCaptionNamesTheZoneOnce() {
        var chart = Timeline(2, 24);
        var html = new HtmlChartRenderer().RenderWidths(chart, "timeline");
        foreach (var drawing in Drawings(html)) {
            var marks = drawing.Descendants().Where(node => (string?)node.Attribute("role") == "img").ToArray();
            Assert.Equal(48, marks.Length);
            Assert.All(marks, mark => {
                Assert.Null(mark.Attribute("aria-label"));
                Assert.StartsWith("corp-dc00", Assert.Single(mark.Descendants(Svg + "title")).Value, StringComparison.Ordinal);
            });
            Assert.Single(Regex.Matches(drawing.ToString(), Regex.Escape(ZoneName)));
            Assert.Contains(drawing.Descendants(Svg + "text"), text => text.Value == ZoneName);
        }
        Assert.Contains("corp-dc001 · Up · 2026-11-27 02:15 – 2026-11-27 02:30 (15m) · Bucket 5", html, StringComparison.Ordinal);
        // The same chart elsewhere still names the zone with each instant and keeps its metadata.
        Assert.False(chart.Options.XAxis.CaptionNamesTimeZone);
        Assert.Contains("2026-11-27 02:15 " + ZoneName, chart.ToSvg("timeline"), StringComparison.Ordinal);
        Assert.Contains("data-cfx-range-start-instant", chart.ToInteractiveHtmlFragment(), StringComparison.Ordinal);
    }

    [Fact]
    public void TimelineWidthsUsePreparedTooltipsOnPlainLanes() {
        var chart = Timeline(1, 2);
        chart.Series[0].TooltipFormatter = _ => "Authored status";
        var drawings = Drawings(new HtmlChartRenderer().RenderWidths(chart, "status", 800, 390)).ToArray();
        Assert.Equal(2, drawings.Length);
        foreach (var drawing in drawings) {
            Assert.Equal(2, drawing.Descendants(Svg + "title").Count(title => title.Value == "Authored status"));
        }
    }

    [Fact]
    public void TimelineWidthsKeepTheAuthoredLinkAndTooltipBesidePlainIntervals() {
        var chart = Timeline(1, 2);
        var series = chart.Series[0];
        var intervals = series.StateTimelineSegments.ToArray();
        intervals[1] = intervals[1].WithMarkOptions(new ChartMarkOptions(href: "#incident", tooltip: "Open incident"));
        series.ReplaceStateTimelineSegments(intervals);
        var html = new HtmlChartRenderer().RenderWidths(chart, "incident-timeline", 800, 390);
        var drawings = Drawings(html).ToArray();
        Assert.Equal(2, drawings.Length);
        foreach (var drawing in drawings) {
            var link = Assert.Single(drawing.Descendants(Svg + "a"));
            Assert.Equal("#incident", (string?)link.Attribute("href"));
            Assert.Contains(link.Descendants(Svg + "title"), title => title.Value == "Open incident");
            Assert.Contains(drawing.Descendants(Svg + "title"), title => title.Value.Contains("Bucket 0", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void WithoutACaptionEachInstantKeepsItsZone() {
        var chart = Timeline(1, 4);
        chart.Options.XAxis.ShowTimeZone = false;
        Assert.All(Drawings(new HtmlChartRenderer().RenderWidths(chart, "timeline")), drawing =>
            Assert.Contains("01:15 " + ZoneName, drawing.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void RowLabelsKeepTheirPreparedWidthInTheWidthSet() {
        var chart = Timeline(2, 8);
        Assert.All(Drawings(new HtmlChartRenderer().RenderWidths(chart, "labels")), drawing => {
            var labels = drawing.Descendants(Svg + "text").Where(text => text.Value.StartsWith("corp-dc", StringComparison.Ordinal)).ToArray();
            Assert.Equal(2, labels.Length);
            Assert.All(labels, label => Assert.True((double)label.Attribute("textLength")! > 0));
        });
    }

    [Fact]
    public void RepeatedHoursKeepTheirOffset() {
        var chart = new Chart().Size(800, 260).StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromRgb(29, 138, 82)));
        chart.Options.XAxis.TimeScale(Warsaw(), true, ZoneName);
        var first = new DateTime(2026, 10, 25, 0, 30, 0, DateTimeKind.Utc);
        chart.StateTimelineLane("dc", Enumerable.Range(0, 2).Select(index => new ChartStateTimelineSegment(first.AddHours(index), first.AddHours(index + 1), "up", "Hour " + index)));
        var titles = Titles(Drawings(new HtmlChartRenderer().RenderWidths(chart, "dst"))[0]);
        Assert.Contains("dc · Up · 2026-10-25 02:30 +02:00 – 2026-10-25 02:30 +01:00 (1h) · Hour 0", titles);
        Assert.Contains("dc · Up · 2026-10-25 02:30 +01:00 – 2026-10-25 03:30 (1h) · Hour 1", titles);
    }

    [Fact]
    public void ALinkedHeatmapCellIsOneNamedLink() {
        var html = new HtmlChartRenderer().RenderWidths(Heatmap(3, 6), "heatmap");
        foreach (var drawing in Drawings(html)) {
            var links = drawing.Descendants(Svg + "a").ToArray();
            Assert.NotEmpty(links);
            Assert.All(links, link => {
                Assert.Equal("0", (string?)link.Attribute("tabindex"));
                Assert.StartsWith("#target-", (string?)link.Attribute("href"), StringComparison.Ordinal);
                Assert.StartsWith("corp-dc", Assert.Single(link.Elements(Svg + "title")).Value, StringComparison.Ordinal);
                Assert.Null(link.Attribute("aria-label"));
                // A focus ring may not be clipped with the cells around it.
                Assert.DoesNotContain(link.Ancestors(Svg + "g"), group => group.Attribute("clip-path") is { } clip && Clip(drawing, clip.Value).Width < 300);
            });
            // Equal hatch tiles are written once.
            var tiles = drawing.Descendants(Svg + "pattern").Select(pattern => Regex.Replace(pattern.ToString(), " id=\"[^\"]+\"", string.Empty)).ToArray();
            Assert.NotEmpty(tiles);
            Assert.Equal(tiles.Length, tiles.Distinct().Count());
        }
    }

    [Fact]
    public void AHatchedCellLaysItsTileOnTheCellsOwnRectangle() {
        static string Box(XElement shape) => string.Join(" ", new[] { "x", "y", "width", "height", "rx" }.Select(name => (string?)shape.Attribute(name)));
        var html = new HtmlChartRenderer().RenderWidths(Heatmap(3, 6), "heatmap");
        foreach (var drawing in Drawings(html)) {
            var tiled = drawing.Descendants().Where(shape => ((string?)shape.Attribute("fill"))?.StartsWith("url(#", StringComparison.Ordinal) == true).ToArray();
            Assert.NotEmpty(tiled);
            var cells = drawing.Descendants(Svg + "rect").Except(tiled).Select(Box).ToHashSet(StringComparer.Ordinal);
            Assert.All(tiled, shape => {
                Assert.Equal(Svg + "rect", shape.Name);
                Assert.Contains(Box(shape), cells);
            });
        }
    }

    [Fact]
    public void CompactDrawingKeepsAuthoredLinksAndLabelsThatLookLikeResourceReferences() {
        var source = Full(Heatmap(3, 6), 800);
        var original = XElement.Parse(source);
        var clip = original.Descendants(Svg + "clipPath").First().Attribute("id")!.Value;
        var target = "#" + clip;
        var label = "Notes about url(" + target + ")";
        original.SetAttributeValue("aria-label", label);
        original.Descendants(Svg + "a").First().SetAttributeValue("href", target);

        var drawing = CompactSvgDrawing.Create(original.ToString(SaveOptions.DisableFormatting), "compact");
        var writer = new SvgMarkupWriter(4096);
        drawing.Root.Write(writer);
        var compact = XElement.Parse(writer.Build());

        Assert.Equal(label, (string?)compact.Attribute("aria-label"));
        Assert.Equal(target, (string?)compact.Descendants(Svg + "a").First().Attribute("href"));
        Assert.DoesNotContain(compact.Descendants(Svg + "clipPath"), node => (string?)node.Attribute("id") == clip);
    }

    [Fact]
    public void SizeFollowsTheMarksAndNotTheirMetadata() {
        var timeline = Measure(Timeline(5, 192));
        var larger = Measure(Timeline(5, 384));
        var segments = 5 * 192 * 3;
        Assert.InRange((larger.Bytes - timeline.Bytes) / (double)segments, 1, 260);
        Assert.InRange((larger.Elements - timeline.Elements) / (double)segments, 1.9, 2.4);

        var line = Measure(Line(192)); var longer = Measure(Line(950));
        Assert.InRange((longer.Bytes - line.Bytes) / (double)((950 - 192) * 3), 1, 18);
        Assert.Equal(line.Elements, longer.Elements);
        Assert.InRange(line.Elements, 1, 200);

        var heatmap = Measure(Heatmap(30, 24)); var small = Measure(Heatmap(15, 24));
        Assert.InRange((heatmap.Bytes - small.Bytes) / (double)(15 * 24 * 3), 1, 330);
        Assert.InRange((heatmap.Elements - small.Elements) / (double)(15 * 24 * 3), 1, 3.2);
    }

    [Fact]
    public void RepeatedPaintsSurviveStrictStylesAndSplitAssets() {
        var chart = Timeline(2, 24);
        var plain = new HtmlChartRenderer().RenderWidths(chart, "strict");
        var strict = new HtmlChartRenderer { Nonce = "n" }.RenderWidths(chart, "strict");
        Assert.DoesNotContain(" style=\"", strict, StringComparison.Ordinal);
        Assert.DoesNotMatch("<style(?! nonce=\"n\")", strict);
        var extracted = HtmlStrictStyles.Extract(plain);
        var split = HtmlExternalAssets.Split("<!doctype html><html><head><title>t</title></head><body>" + plain + "</body></html>", new HtmlAssetReferences("assets/"));
        var sheet = split.Files.Single(file => file.FileName.EndsWith(".css", StringComparison.Ordinal)).Content;
        foreach (var (markup, styles) in new[] { (strict, strict), (extracted.Markup, extracted.StyleSheet), (split.Html, sheet) }) {
            var classes = Regex.Matches(markup, "class=\"(cfx-p-[a-z2-7]{8})").Select(match => match.Groups[1].Value).Distinct().ToArray();
            Assert.NotEmpty(classes);
            Assert.All(classes, name => Assert.Contains("." + name + "{", styles, StringComparison.Ordinal));
        }
        // The drawing's own paint servers stay attributes. Only forced-colours rules name one, in browsers that look for it in the page.
        Assert.DoesNotContain("url(#", Regex.Replace(sheet, @"@media \(forced-colors:active\)\{(?:[^{}]|\{(?:[^{}]|\{[^{}]*\})*\})*\}", string.Empty), StringComparison.Ordinal);
        Assert.Contains("color-mix(in srgb, var(--cfx-auto-", sheet, StringComparison.Ordinal);
    }

    [Fact]
    public void PaintsThatCouldEndARuleStayAttributes() {
        var chart = new Chart().Title("Fonts").Size(600, 260).XLabels("a", "b", "c")
            .Theme(VisualTheme.Graphite().WithFontFamily("x}body{color:red")).Line("Passed", new[] { new ChartPoint(1, 2), new ChartPoint(2, 3), new ChartPoint(3, 1) });
        Assert.DoesNotContain("body{color:red", Regex.Match(new HtmlChartRenderer().RenderWidths(chart, "fonts"), "<style>.*?</style>", RegexOptions.Singleline).Value, StringComparison.Ordinal);
    }

    [Fact]
    public void FontsAreWrittenOncePerFragment() {
        var chart = new Chart().Title("Checks").Size(800, 300).XLabels("a", "b", "c").Line("Passed", new[] { new ChartPoint(1, 2), new ChartPoint(2, 3), new ChartPoint(3, 1) });
        var fonts = Regex.Matches(chart.ToSvg("fonts"), "@font-face").Count;
        Assert.NotEqual(0, fonts);
        Assert.Equal(fonts, Regex.Matches(new HtmlChartRenderer().RenderWidths(chart, "fonts"), "@font-face").Count);
    }

    [Theory]
    [InlineData("M 1 2 L 3 4 L 5 -6 Z", "M1 2L3 4 5 -6Z")]
    [InlineData("M 1 2 M 3 4 C 1 2 3 4 5 6 C 7 8 9 1 2 3", "M1 2M3 4C1 2 3 4 5 6 7 8 9 1 2 3")]
    [InlineData("M 0 0 A 5 5 0 0 1 10 10 Z M 1 1 L 2 2", "M0 0A5 5 0 0 1 10 10ZM1 1L2 2")]
    public void PathDataLosesOnlyOptionalSeparators(string data, string expected) => Assert.Equal(expected, CompactSvgDrawing.CompactPathData(data));

    [Trait("Category", "Browser")]
    [Fact]
    public async Task MarksAreNamedByTheirTooltipAndLinksStayFocusable() {
        if (!InteractiveChartBrowser.Enabled) return;
        await using var session = await InteractiveChartBrowser.OpenAsync("<!doctype html><html><body><div style=\"width:800px\">"
            + new HtmlChartRenderer().RenderWidths(Heatmap(3, 6), "heatmap") + "</div></body></html>", 900, 700);
        var link = session.Page.GetByRole(Microsoft.Playwright.AriaRole.Link, new() { Name = "corp-dc001, 06: Up. 99.5%", Exact = true });
        Assert.Equal(1, await link.CountAsync());
        await link.FocusAsync();
        Assert.Equal("#target-0", await session.Page.EvaluateAsync<string>("()=>document.activeElement.getAttribute('href')"));
    }

    private static TimeZoneInfo Warsaw() => TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    internal static Chart Timeline(int lanes, int segments) {
        var chart = new Chart().Title("Targets").Size(800, 384).StateCategories(
            new ChartStateCategory("up", "Up", VisualTheme.Graphite().Resolve(ThemeMode.Light).Status.Pass.Fill, emphasis: ChartStateEmphasis.Quiet),
            new ChartStateCategory("down", "Down", VisualTheme.Graphite().Resolve(ThemeMode.Light).Status.Critical.Fill),
            new ChartStateCategory("unobserved", "Not observable", VisualTheme.Graphite().Resolve(ThemeMode.Light).Status.Neutral.Fill, ChartStatePattern.Hatched));
        chart.Options.Theme = VisualTheme.Graphite().WithFontFamily("Segoe UI, system-ui, sans-serif");
        chart.Options.XAxis.TimeScale(Warsaw(), true, ZoneName);
        for (var lane = 0; lane < lanes; lane++)
            chart.StateTimelineLane("corp-dc00" + (lane + 1), Enumerable.Range(0, segments).Select(index => new ChartStateTimelineSegment(
                Start.AddMinutes(15 * index), Start.AddMinutes(15 * index + 15), index % 17 == 3 ? "down" : index % 29 == 7 ? "unobserved" : "up", "Bucket " + index.ToString(CultureInfo.InvariantCulture))));
        return chart;
    }

    internal static Chart Line(int points) {
        var chart = new Chart().Title("Response").Size(800, 320);
        chart.Options.Theme = VisualTheme.Graphite().WithFontFamily("Segoe UI, system-ui, sans-serif");
        chart.Options.XAxis.TimeScale(Warsaw(), true, ZoneName);
        return chart.Line("Median", Enumerable.Range(0, points).Select(index => new ChartPoint(Start.AddDays(index * 2d / points).ToOADate(), 8 + index * 7919 % 13 / 10d)).ToArray());
    }

    internal static Chart Heatmap(int rows, int columns) {
        var chart = new Chart().Title("Days").Size(800, 520).StateCategories(
            new ChartStateCategory("up", "Up", VisualTheme.Graphite().Resolve(ThemeMode.Light).Status.Pass.Fill, emphasis: ChartStateEmphasis.Quiet),
            new ChartStateCategory("unobserved", "Not observable", VisualTheme.Graphite().Resolve(ThemeMode.Light).Status.Neutral.Fill, ChartStatePattern.Hatched))
            .XLabels(Enumerable.Range(1, columns).Select(column => column.ToString("00", CultureInfo.InvariantCulture)).ToArray());
        chart.Options.Theme = VisualTheme.Graphite().WithFontFamily("Segoe UI, system-ui, sans-serif");
        for (var row = 0; row < rows; row++)
            chart.HeatmapCategoryRow("corp-dc" + (row + 1).ToString("000", CultureInfo.InvariantCulture), Enumerable.Range(0, columns).Select(column => (row * 5 + column) % 7 == 1
                ? (ChartHeatmapCell?)null : new ChartHeatmapCell((row + column) % 11 == 4 ? "unobserved" : "up", null, "99.5%", "#target-" + row)));
        return chart;
    }

    private static string Full(Chart chart, int width) {
        var size = chart.Options.Size;
        chart.Size(width, size.Height);
        try { return chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg(new VisualSvgOptions("full")); }
        finally { chart.Size(size.Width, size.Height); }
    }

    private static (int Bytes, int Elements) Measure(Chart chart) {
        var html = new HtmlChartRenderer().RenderWidths(chart, "measure");
        return (Encoding.UTF8.GetByteCount(html), Regex.Matches(html, "<[a-zA-Z]").Count);
    }

    private static IReadOnlyList<XElement> Drawings(string html) =>
        Regex.Matches(html, "<svg xmlns.*?</svg>", RegexOptions.Singleline).Select(match => XElement.Parse(match.Value)).ToArray();

    internal static string[] Titles(XElement drawing) => drawing.Descendants(Svg + "title").Where(title => title.Attribute("id") == null).Select(title => title.Value).Order(StringComparer.Ordinal).ToArray();

    internal static string[] Names(XElement drawing) => drawing.Descendants().Attributes("aria-label").Select(label => label.Value).Concat(Titles(drawing)).Distinct().ToArray();

    internal static string[] Links(XElement drawing) => drawing.Descendants(Svg + "a").Select(link => string.Join("|", new[] { "href", "tabindex", "target", "rel" }.Select(name => (string?)link.Attribute(name)))).ToArray();

    internal static XElement Painted(XElement drawing) {
        var copy = new XElement(drawing);
        while (copy.Descendants(Svg + "g").FirstOrDefault(group => group.Elements().All(child => child.Name == Svg + "title")) is { } empty) empty.Remove();
        return copy;
    }

    private static ChartRect Clip(XElement drawing, string reference) {
        var rect = drawing.Descendants(Svg + "clipPath").Single(clip => "url(#" + (string?)clip.Attribute("id") + ")" == reference).Elements().Single();
        return rect.Name != Svg + "rect" ? default : new ChartRect((double)rect.Attribute("x")!, (double)rect.Attribute("y")!, (double)rect.Attribute("width")!, (double)rect.Attribute("height")!);
    }
}
