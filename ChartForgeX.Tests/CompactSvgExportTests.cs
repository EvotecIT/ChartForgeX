using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A compact SVG is complete on its own: it needs no stylesheet, and the ordinary SVG doesn't change.</summary>
public sealed class CompactSvgExportTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    public static IEnumerable<object[]> Families() => Enum.GetValues<ChartSeriesKind>().Select(kind => new object[] { kind });

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryFamilyKeepsItsTooltipsNamesAndLinksWithoutMetadata(ChartSeriesKind kind) {
        var chart = (Chart)ExampleRecipes.ForKind(kind).Create();
        var ordinary = chart.ToSvg("family");
        var full = XElement.Parse(ordinary);
        var compact = XElement.Parse(Compact(chart, "family"));
        Assert.DoesNotContain(compact.DescendantsAndSelf().Attributes(), attribute => attribute.Name.LocalName.StartsWith("data-", StringComparison.Ordinal) || attribute.Name.LocalName == "class");
        Assert.DoesNotContain(compact.Descendants(Svg + "g"), group => !group.HasElements && group.Attribute("aria-label") == null);
        Assert.Equal((string?)full.Attribute("role"), (string?)compact.Attribute("role"));
        Assert.Equal((string?)full.Attribute("aria-label"), (string?)compact.Attribute("aria-label"));
        Assert.Equal(full.Elements(Svg + "desc").Select(node => node.Value), compact.Elements(Svg + "desc").Select(node => node.Value));
        Assert.Equal(full.Elements(Svg + "style").Select(node => node.Value), compact.Elements(Svg + "style").Select(node => node.Value));
        Assert.Equal(CompactWidthSetTests.Links(full), CompactWidthSetTests.Links(compact));
        Assert.Equal(CompactWidthSetTests.Titles(CompactWidthSetTests.Painted(full)), CompactWidthSetTests.Titles(CompactWidthSetTests.Painted(compact)));
        Assert.Empty(CompactWidthSetTests.Names(full).Except(CompactWidthSetTests.Names(compact)));
        Assert.Equal(ordinary, chart.ToSvg("family"));
        Assert.Equal(ordinary, chart.ToSvg(new VisualSvgOptions(colorVariables: chart.Options.SvgColorVariables).WithCompactMarkup().WithCompactMarkup(false), "family"));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryIdIsReferencedAndUniqueAcrossDrawings(ChartSeriesKind kind) {
        var chart = (Chart)ExampleRecipes.ForKind(kind).Create();
        var html = Compact(chart, "first") + Compact(chart, "second") + new HtmlChartRenderer().RenderWidths(chart, "first");
        var ids = Regex.Matches(html, " id=\"([^\"]+)\"").Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(ids.Length, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches("^_?cfx-[0-9a-f]{12}-(title|description|[0-9]+)$", id));
        var references = Regex.Matches(html, "url\\(#([^)]+)\\)|<use[^>]* href=\"#([^\"]+)\"").Select(match => match.Groups[1].Value + match.Groups[2].Value)
            .Concat(Regex.Matches(html, "aria-(?:labelledby|describedby)=\"([^\"]+)\"").SelectMany(match => match.Groups[1].Value.Split(' '))).ToHashSet();
        Assert.Equal(ids.Order(StringComparer.Ordinal), references.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void DifferentDrawingsAndAnEquivalentFragmentCanShareAScope() {
        var chart = CompactWidthSetTests.Heatmap(3, 6);
        var other = CompactWidthSetTests.Timeline(2, 8);
        const string scope = "shared";
        var options = new VisualSvgOptions(scope).WithCompactMarkup();
        var drawing = chart.ToSvg(options, scope);
        var fragment = new HtmlChartRenderer().RenderFragment(chart, options);
        var svg = Regex.Matches(drawing + other.ToSvg(options, scope) + fragment, "<svg.*?</svg>", RegexOptions.Singleline)
            .Select(match => XElement.Parse(match.Value)).ToArray();
        Assert.Equal(3, svg.Length);
        var ids = svg.SelectMany(root => root.DescendantsAndSelf().Attributes("id").Select(attribute => attribute.Value)).ToArray();
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
        foreach (var root in svg) {
            var title = Assert.Single(root.Elements(Svg + "title"));
            Assert.Equal((string?)title.Attribute("id"), (string?)root.Attribute("aria-labelledby"));
        }
        Assert.Equal(drawing, chart.ToSvg(options, scope));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryMarkAndTextResolvesToTheSamePaintAndStyle(ChartSeriesKind kind) {
        var chart = (Chart)ExampleRecipes.ForKind(kind).Create();
        Assert.Equal(Resolved(XElement.Parse(Uncompacted(chart))), Resolved(XElement.Parse(Compact(chart, "paint"))));
    }

    [Fact]
    public void ATimelineSegmentIsOneNamedMarkAndTheCaptionNamesTheZoneOnce() {
        var chart = CompactWidthSetTests.Timeline(2, 24);
        var compact = XElement.Parse(Compact(chart, "timeline"));
        var marks = compact.Descendants().Where(node => (string?)node.Attribute("role") == "img").ToArray();
        Assert.Equal(48, marks.Length);
        Assert.All(marks, mark => {
            Assert.Null(mark.Attribute("aria-label"));
            Assert.StartsWith("corp-dc00", Assert.Single(mark.Descendants(Svg + "title")).Value, StringComparison.Ordinal);
        });
        Assert.Single(Regex.Matches(compact.ToString(), Regex.Escape(CompactWidthSetTests.ZoneName)));
        Assert.False(chart.Options.XAxis.CaptionNamesTimeZone);
        Assert.Contains("02:15 " + CompactWidthSetTests.ZoneName, chart.ToSvg("timeline"), StringComparison.Ordinal);
    }

    [Fact]
    public void PaintsNeedNoStylesheetAndCallerVariablesStay() {
        var chart = CompactWidthSetTests.Heatmap(3, 6);
        var literal = Compact(chart, "paint");
        Assert.DoesNotContain("<style", literal, StringComparison.Ordinal);
        Assert.DoesNotContain("var(", literal, StringComparison.Ordinal);
        chart.Options.ThemeMode = ThemeMode.Auto;
        var mapped = chart.ToSvg(new VisualSvgOptions(colorVariables: SvgColorVariables.SharedRoles()).WithCompactMarkup(), "paint");
        Assert.Contains("var(--hfx-color-text", mapped, StringComparison.Ordinal);
        Assert.Equal(Resolved(XElement.Parse(chart.ToSvg(new VisualSvgOptions(colorVariables: SvgColorVariables.SharedRoles()), "paint"))),
            Resolved(XElement.Parse(mapped)));
        // Under a strict policy the inline text style moves to classes, as it does for an ordinary drawing.
        Assert.DoesNotContain(" style=\"", HtmlStrictStyles.Extract(literal).Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void InheritedPaintStopsAtLinksForTextAndAtMarksWithoutTheirOwn() {
        const string text = "font-family=\"A\" font-size=\"12\" fill=\"#111\" style=\"white-space:pre\"";
        var compact = XElement.Parse(CompactSvgDrawing.CreateStandalone("<svg xmlns=\"http://www.w3.org/2000/svg\"><g opacity=\"0.5\">"
            + "<rect x=\"0\" fill=\"#111\" stroke=\"#222\" stroke-width=\"2\"/><rect x=\"1\" fill=\"#111\" stroke=\"#222\" stroke-width=\"2\"/>"
            + "<text x=\"0\" " + text + ">a</text><text x=\"1\" " + text + ">b</text><a href=\"#c\"><text x=\"2\" " + text + ">c</text></a></g></svg>", "p"));
        var group = Assert.Single(compact.Elements(Svg + "g"));
        // Text without an outline would take the stroke of the group.
        Assert.Null(group.Attribute("stroke"));
        Assert.All(compact.Descendants(Svg + "rect"), rect => Assert.Equal("#222", (string?)rect.Attribute("stroke")));
        Assert.Equal("#111", (string?)group.Attribute("fill"));
        var linked = Assert.Single(compact.Descendants(Svg + "a")).Element(Svg + "text")!;
        Assert.Equal("A, sans-serif", (string?)linked.Attribute("font-family"));
        Assert.Null(group.Elements(Svg + "text").First().Attribute("font-family"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinksKeepTheirLocalPaintAndEscapedNavigationText(bool authoredClasses) {
        const string caption = "A <B> & \"quotes\" 'apostrophe' 🙂";
        const string href = "/view?q=a&value=b";
        const string variable = "--mark-accent";
        var paint = ChartColor.FromHex("#2468AC").WithCssVariable(variable);
        var chart = Chart.Create().Title(caption).Size(600, 260).XLabels("a", "b", "c");
        chart.AddBar("Values", Enumerable.Range(1, 3).Select(index => new ChartPoint(index, index + 1)
            .WithMarkOptions(new ChartMarkOptions(href: href, tooltip: caption, accessibleLabel: caption,
                cssClass: authoredClasses ? "mark-" + index : null, dataAttributes: new Dictionary<string, string> { ["data-host"] = caption }))), paint);
        var full = XElement.Parse(chart.ToSvg("paint"));
        var compact = XElement.Parse(Compact(chart, "paint"));

        Assert.Equal(caption, (string?)compact.Attribute("aria-label"));
        Assert.Equal(3, compact.Descendants(Svg + "a").Count());
        Assert.All(compact.Descendants(Svg + "a"), link => {
            Assert.Equal(href, (string?)link.Attribute("href"));
            Assert.Equal("0", (string?)link.Attribute("tabindex"));
            Assert.Equal(caption, Assert.Single(link.Elements(Svg + "title")).Value);
            Assert.Equal(caption, (string?)link.Attribute("aria-label") ?? link.Element(Svg + "title")!.Value);
            Assert.Contains(link.Descendants().Attributes("fill"), attribute => attribute.Value.Contains("var(" + variable, StringComparison.Ordinal));
        });
        Assert.Equal(CompactWidthSetTests.Links(full), CompactWidthSetTests.Links(compact));
        Assert.DoesNotContain(compact.Descendants().Attributes(), attribute => attribute.Name.LocalName == "data-host");
        Assert.DoesNotContain(compact.DescendantsAndSelf(), node => node.Name.LocalName is "B" or "script");
    }

    [Theory]
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"9\" {0}/><line x1=\"4\" y1=\"0\" x2=\"13\" y2=\"9\" {0}/><line x1=\"8\" y1=\"0\" x2=\"17\" y2=\"9\" {0}/>", "M0 0L9 9M4 0L13 9M8 0L17 9")]
    // Crossing and touching lines would composite differently, and level lines are grid lines or marks.
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"9\" {0}/><line x1=\"9\" y1=\"0\" x2=\"0\" y2=\"9\" {0}/>", null)]
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"9\" {0}/><line x1=\"1\" y1=\"0\" x2=\"10\" y2=\"9\" {0}/>", null)]
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"9\" {0}/><line x1=\"0\" y1=\"5\" x2=\"9\" y2=\"14\" {0}><title>Mark</title></line>", null)]
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"9\" {0}/><line x1=\"0\" y1=\"5\" x2=\"9\" y2=\"14\" {0} opacity=\"0.5\"/>", null)]
    [InlineData("<line x1=\"0\" y1=\"0\" x2=\"9\" y2=\"0\" {0}/><line x1=\"0\" y1=\"5\" x2=\"9\" y2=\"5\" {0}/>", null)]
    public void OnlyHatchLinesThatNeverMeetBecomeOnePath(string lines, string? expected) {
        var compact = XElement.Parse(CompactSvgDrawing.CreateStandalone("<svg xmlns=\"http://www.w3.org/2000/svg\"><g opacity=\"0.9\">"
            + lines.Replace("{0}", "fill=\"none\" stroke=\"rgba(0,0,0,0.5)\" stroke-width=\"1.5\"", StringComparison.Ordinal) + "</g></svg>", "p"));
        Assert.Equal(expected, (string?)compact.Descendants(Svg + "path").SingleOrDefault()?.Attribute("d"));
        Assert.Equal(expected == null ? 2 : 0, compact.Descendants(Svg + "line").Count());
    }

    [Fact]
    public void AHatchStaysAVectorUnlessTheCallerAsksForTiles() {
        var chart = CompactWidthSetTests.Heatmap(3, 6);
        Assert.DoesNotContain("<pattern", Compact(chart, "hatch"), StringComparison.Ordinal);
        Assert.Contains("<pattern", chart.ToSvg(new VisualSvgOptions().WithPatternTiles().WithCompactMarkup(), "hatch"), StringComparison.Ordinal);
    }

    [Fact]
    public void TiledRegionHatchesKeepTheClipThatCutsOutHoles() {
        var map = new ChartMapDefinition("holes", "Holes", 12, 10, new[] {
            new ChartMapRegion("A", "Alpha", "M0,0 10,0 10,10 0,10Z M2,2 8,2 8,8 2,8Z"),
            new ChartMapRegion("B", "Beta", "M11,0 12,0 12,1 11,1Z")
        });
        var chart = Chart.Create().Size(320, 240).AddRegionMap("Holes", map, new[] {
            new ChartRegionMapItem("A", 100), new ChartRegionMapItem("B", 0)
        });
        chart.Series[0].PointFillPattern(0, ChartFillPattern.DiagonalForward);
        var drawing = XElement.Parse(chart.ToSvg(new VisualSvgOptions().WithPatternTiles().WithCompactMarkup(), "holes"));
        var patternIds = drawing.Descendants(Svg + "pattern").Attributes("id").Select(id => "url(#" + id.Value + ")").ToHashSet();
        var hatch = Assert.Single(drawing.Descendants(Svg + "path"), path => patternIds.Contains((string?)path.Attribute("fill") ?? ""));
        var clip = Assert.Single(hatch.AncestorsAndSelf().Attributes("clip-path"), attribute =>
            drawing.Descendants(Svg + "clipPath").Any(definition => attribute.Value == "url(#" + (string?)definition.Attribute("id") + ")"
                && definition.Element(Svg + "path")?.Attribute("clip-rule")?.Value == "evenodd"));
        Assert.NotEmpty(clip.Value);
    }

    [Fact]
    public void PageFontsStayBesideTheirText() {
        var chart = CompactWidthSetTests.Line(12);
        var compact = XElement.Parse(chart.ToSvg(new VisualSvgOptions().WithFontVariables("--body-font", "--chart-size").WithCompactMarkup(), "fonts"));
        Assert.All(compact.Descendants(Svg + "text"), text => {
            Assert.Equal("var(--body-font, inherit)", (string?)text.Parent!.Attribute("font-family"));
            Assert.Equal("var(--chart-size, inherit)", (string?)text.Parent!.Attribute("font-size"));
        });
    }

    [Fact]
    public void LabelsThatWouldReachTheirClipOrTheNextNameKeepTheirPreparedWidth() {
        var chart = CompactWidthSetTests.Line(12);
        foreach (var name in new[] { "corp-dc002.corp.example network time offset", "corp-dc003.corp.example network time offset" })
            chart.AddLine(name, chart.Series[0].Points.Select(point => new ChartPoint(point.X, point.Y + 1)).ToArray());
        var labels = XElement.Parse(Compact(chart, "legend")).Descendants(Svg + "text").Where(text => text.Value.StartsWith("corp-dc", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, labels.Length);
        Assert.All(labels, AssertReadableFittedLabel);
        Assert.DoesNotContain("textLength", chart.ToSvg("legend"), StringComparison.Ordinal);
        Assert.DoesNotContain("textLength", chart.ToSvg(new VisualSvgOptions(), "legend"), StringComparison.Ordinal);
        Assert.All(XElement.Parse(Compact(CompactWidthSetTests.Timeline(2, 8), "lanes")).Descendants(Svg + "text").Where(text => text.Value.StartsWith("corp-dc", StringComparison.Ordinal)),
            AssertReadableFittedLabel);

        static void AssertReadableFittedLabel(XElement label) {
            Assert.True((double)label.Attribute("textLength")! > 0);
            var font = label.AncestorsAndSelf().Attributes("font-size").First();
            Assert.True((double)font >= 10);
        }
    }

    [Fact]
    public void PieLegendFitsTheLabelBeforeTheRawValueAndPercentage() {
        const string name = "WWWWWWWWWWWW";
        var chart = Chart.Create().Size(600, 460).XLabels(name, "B", "C")
            .AddPie("Counts", new[] { new ChartPoint(1, 70000), new ChartPoint(2, 20000), new ChartPoint(3, 10000) });
        var ordinary = XElement.Parse(chart.ToSvg("pie"));
        var ordinaryLabel = Assert.Single(ordinary.Descendants(Svg + "text"), node =>
            node.Value == name && (string?)node.Parent?.Attribute("data-cfx-role") == "legend-label");
        var entry = ordinaryLabel.Parent!.Parent!;
        var value = Assert.Single(entry.Descendants(Svg + "text"), node => (string?)node.Parent?.Attribute("data-cfx-role") == "legend-value");
        var percentage = Assert.Single(entry.Descendants(Svg + "text"), node => (string?)node.Parent?.Attribute("data-cfx-role") == "legend-percentage");
        Assert.True((double)value.Attribute("x")! < (double)percentage.Attribute("x")!);

        var compact = XElement.Parse(Compact(chart, "pie"));
        var label = Assert.Single(compact.Descendants(Svg + "text"), node => node.Value == name);
        var length = (double)label.Attribute("textLength")!;
        Assert.InRange(length, 1, (double)value.Attribute("x")! - (double)label.Attribute("x")!);
    }

    [Fact]
    public void SizeFollowsTheMarks() {
        var timeline = Measure(CompactWidthSetTests.Timeline(5, 192)); var larger = Measure(CompactWidthSetTests.Timeline(5, 384));
        Assert.InRange((larger.Bytes - timeline.Bytes) / (5 * 192d), 1, 230);
        Assert.InRange((larger.Elements - timeline.Elements) / (5 * 192d), 1.9, 2.4);
        var line = Measure(CompactWidthSetTests.Line(192)); var longer = Measure(CompactWidthSetTests.Line(950));
        Assert.InRange((longer.Bytes - line.Bytes) / 758d, 1, 18);
        Assert.Equal(line.Elements, longer.Elements);
        Assert.InRange(line.Elements, 1, 60);
        var heatmap = Measure(CompactWidthSetTests.Heatmap(30, 24)); var small = Measure(CompactWidthSetTests.Heatmap(15, 24));
        Assert.InRange((heatmap.Bytes - small.Bytes) / (15 * 24d), 1, 400);
        // A hatched cell adds its clip and its lines to the cell.
        Assert.InRange((heatmap.Elements - small.Elements) / (15 * 24d), 1, 4);
    }

    [Fact]
    public void PoliciesThatNeedTheMetadataAreRejected() {
        var chart = CompactWidthSetTests.Line(12);
        Assert.Contains("fluid width", Assert.Throws<NotSupportedException>(() =>
            chart.ToSvg(new VisualSvgOptions().WithFluidWidth().WithCompactMarkup(), "a")).Message, StringComparison.Ordinal);
        Assert.Contains("enhance hooks", Assert.Throws<NotSupportedException>(() =>
            chart.ToSvg(new VisualSvgOptions().WithEnhanceHooks().WithCompactMarkup(), "a")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFragmentFollowsTheViewerAndStaysCompact() {
        var chart = CompactWidthSetTests.Timeline(1, 8);
        chart.Options.ThemeMode = ThemeMode.Auto;
        var html = new HtmlChartRenderer().RenderFragment(chart, new VisualSvgOptions("email", responsive: true).WithCompactMarkup());
        Assert.Contains("var(--cfx-auto-", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-role", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, Regex.Escape(CompactWidthSetTests.ZoneName)));
    }

    private static string Compact(Chart chart, string id) => chart.ToSvg(new VisualSvgOptions(colorVariables: chart.Options.SvgColorVariables).WithCompactMarkup(), id);

    // The same emission before its markup is reduced.
    private static string Uncompacted(Chart chart) =>
        chart.PrepareNamingTimeZoneOnce().ToSvg(new VisualSvgOptions("paint", chart.Options.SvgColorVariables));

    private static (int Bytes, int Elements) Measure(Chart chart) {
        var svg = Compact(chart, "measure");
        return (Encoding.UTF8.GetByteCount(svg), Regex.Matches(svg, "<[a-zA-Z]").Count);
    }

    // What each drawn shape and text computes to, in paint order, apart from lines, which may be drawn as one path. Equal definitions are written once, so a reference counts as one.
    private static List<string> Resolved(XElement root) {
        var result = new List<string>();
        foreach (var node in root.Descendants()) {
            if (node.Name.LocalName is not ("rect" or "path" or "ellipse" or "text") || Regex.IsMatch((string?)node.Attribute("d") ?? string.Empty, "^(M[^A-Z]+L[^A-Z]+){2,}$") || node.Ancestors().Any(item => item.Name.LocalName is "defs" or "clipPath" or "pattern")) continue;
            string? Inherited(string name) => node.AncestorsAndSelf().Select(item => (string?)item.Attribute(name)).FirstOrDefault(value => value != null);
            var stroke = Inherited("stroke") ?? "none"; var fill = Inherited("fill");
            var parts = new List<string?> { node.Name.LocalName, fill?.StartsWith("url(", StringComparison.Ordinal) == true ? "url" : fill, stroke };
            if (stroke != "none") parts.Add(Inherited("stroke-width"));
            if (node.Name.LocalName == "path" && fill != "none") parts.Add(Inherited("fill-rule"));
            if (node.Name.LocalName == "text") parts.AddRange(new[] { "font-family", "font-size", "font-weight", "font-style", "style" }.Select(Inherited).Append(node.Value));
            result.Add(string.Join("|", parts));
        }
        return result;
    }
}
