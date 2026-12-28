using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>The renderer writes a responsive drawing byte for byte as the reference pass rewrites the static one.</summary>
public sealed class ResponsiveDrawingTests {
    private static readonly ChartColor Red = ChartColor.FromHex("#FF0000");

    [Theory]
    [InlineData(null)]
    [InlineData("first")]
    [InlineData("A scope with <markup> & a long, readable name")]
    public void ChartsMatchTheReferenceInEveryScope(string? scope) {
        foreach (var (name, chart) in Charts()) {
            var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
            var expected = Matches(prepared, HtmlChartLayoutSpecification.DrawingOptions(chart, scope), name);
            Assert.StartsWith("<svg ", expected);
        }
    }

    [Fact]
    public void ScenesMatchTheReferenceWhereChartsRarelyGo() {
        var fill = ChartFill.Pattern(new RgbaImage(2, 1, new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 }), 8, 8);
        var scenes = new Dictionary<string, Action<VisualSceneBuilder>> {
            ["clip around an inset rectangle"] = scene => Clipped(scene, new ChartRect(12, 12, 20, 20), 0),
            ["clip a pixel inside"] = scene => Clipped(scene, new ChartRect(11, 11, 78, 78), 0),
            ["clip less than a pixel inside"] = scene => Clipped(scene, new ChartRect(10.6, 11, 20, 20), 0),
            ["clip that rounds to a pixel inside"] = scene => Clipped(scene, new ChartRect(10.99999, 11, 20, 20), 0),
            ["clip around a stroked rectangle"] = scene => Clipped(scene, new ChartRect(12, 12, 20, 20), 2),
            ["clip shared with a kept one"] = scene => {
                Clipped(scene, new ChartRect(12, 12, 20, 20), 0);
                Clipped(scene, new ChartRect(2, 2, 20, 20), 0);
            },
            ["clip around two rectangles"] = scene => {
                using (scene.PushClip(new ChartRect(10, 10, 80, 80))) {
                    scene.Rect(new ChartRect(12, 12, 20, 20), Red); scene.Rect(new ChartRect(40, 12, 20, 20), Red);
                }
            },
            ["nested clips"] = scene => {
                using (scene.PushClip(new ChartRect(5, 5, 90, 90))) Clipped(scene, new ChartRect(12, 12, 20, 20), 0);
            },
            ["characters markup escapes"] = scene => {
                using (scene.PushGroup("mark", "point", new Dictionary<string, string> { ["aria-label"] = "a\tb\nc\r\nd\u0001 <\"&'> 😀 \ud800" }))
                    scene.Text("one\ttwo <&> \"quoted\" 'single'", 10, 30, 12, Red);
            },
            ["empty group"] = scene => { using (scene.PushGroup(null, null)) { } }
        };
        foreach (var item in scenes) {
            var builder = new VisualSceneBuilder(new VisualSize(100, 100), new FontSpec());
            item.Value(builder);
            foreach (var responsive in new[] { false, true })
                Matches(new PreparedVisual(builder.Build()), new VisualSvgOptions(responsive: responsive).WithPatternTiles().WithoutProductFonts(), item.Key);
        }

        var images = new VisualSceneNode[3];
        for (var i = 0; i < images.Length; i++)
            images[i] = VisualSceneChartFills.ApplyFill(new VisualSceneRectangle(new ChartRect(8, 8 + i * 30, 32, 24), 0, Red, ChartColor.Black, 2, "fill-surface", "fill-" + i), fill);
        var svg = Matches(new PreparedVisual(new VisualScene(new VisualSize(48, 100), images, Array.Empty<VisualDiagnostic>(), Array.Empty<VisualSemanticRegion>())),
            new VisualSvgOptions().WithPatternTiles().WithoutProductFonts(), "equal image fills");
        Assert.Single(XDocument.Parse(svg).Descendants(), element => element.Name.LocalName == "pattern");
    }

    [Fact]
    public void LinkedCellsKeepTheirNamesAndPaintWithoutLosingNeighbouringMarks() {
        var chart = LinkedHeatmap(labels: false);
        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        var root = XDocument.Parse(prepared.ToSvg(HtmlChartLayoutSpecification.DrawingOptions(chart, "cells").ForResponsiveLayout(480))).Root!;
        var cells = root.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "heatmap-cell").ToArray();
        Assert.Equal(6, cells.Length);
        var links = cells.Where(cell => cell.Name.LocalName == "a").ToArray();
        Assert.Equal(new[] { "#one", "#two", "#four" }, links.Select(link => (string?)link.Attribute("href")));
        Assert.All(links, link => {
            Assert.Null(link.Attribute("id"));
            Assert.Null(link.Attribute("tabindex"));
            Assert.Equal("title", link.Elements().First().Name.LocalName);
        });
        Assert.Contains("Up & running", links[0].Elements().First().Value);
        Assert.Contains("max-width:480px", (string?)root.Attribute("style"));
    }

    private static void Clipped(VisualSceneBuilder scene, ChartRect bounds, double strokeWidth) {
        using (scene.PushClip(new ChartRect(10, 10, 80, 80)))
            scene.Rect(bounds, Red, strokeWidth > 0 ? ChartColor.Black : null, strokeWidth);
    }

    private static string Matches(PreparedVisual prepared, VisualSvgOptions options, string name) {
        var expected = ReferenceCompactSvg.Compact(prepared.ToSvg(options), 480).ToString(SaveOptions.DisableFormatting);
        var actual = prepared.ToSvg(options.ForResponsiveLayout(480));
        Assert.True(expected == actual, name + "\nexpected " + expected + "\nactual   " + actual);
        return actual;
    }

    private static IEnumerable<(string Name, Chart Chart)> Charts() {
        yield return ("linked heatmap", LinkedHeatmap(labels: false));
        yield return ("linked heatmap with labels", LinkedHeatmap(labels: true));
        foreach (var kind in new[] { ChartFillPattern.DiagonalForward, ChartFillPattern.DiagonalBackward, ChartFillPattern.Crosshatch }) {
            yield return ("hatched bars " + kind, Hatched(Sized().AddBar("Bars", Values(3, 8, 5)), kind));
            yield return ("hatched area " + kind, Hatched(Sized().AddArea("Area", Values(3, 8, 5)), kind));
            yield return ("hatched slices " + kind, Hatched(Sized().AddPie("Slices", Values(3, 8, 5)), kind));
            yield return ("hatched rings " + kind, Hatched(Sized().AddDonut("Rings", Values(3, 8, 5)), kind));
        }

        yield return ("points outside the plot", Sized().AddLine("Line", Values(3, 80, 5, -40, 6)).AddScatter("Points", Values(3, 80, 5, -40, 6)).YAxis(axis => axis.Bounds(0, 10)));
        yield return ("effects", Sized().Theme(VisualTheme.Graphite().WithEffects(VisualThemeEffects.Frosted(ThemeMode.Light), VisualThemeEffects.Elevated(ThemeMode.Dark)))
            .AddLine("Line", Values(3, 8, 5)).AddBar("Bars", Values(3, 8, 5)));
        yield return ("markup in names", Sized().Title("Up & <running>\t\"now\"\nand later").AddLine("Line \"a\" & 'b'\r\nsecond", Values(3, 8, 5)).XLabels("<a>", "b\nc", "d & e"));
        yield return ("empty", Sized().AddLine("Nothing", Array.Empty<ChartPoint>()));
    }

    private static Chart Sized() => Chart.Create().Size(480, 300).Title("Checks").Subtitle("Every hour").Legend();

    private static Chart Hatched(Chart chart, ChartFillPattern pattern) {
        chart.Series[0].FillPattern = pattern;
        return chart;
    }

    private static ChartPoint[] Values(params double[] values) => values.Select((value, index) => new ChartPoint(index, value)).ToArray();

    private static Chart LinkedHeatmap(bool labels) => Sized().DataLabels(labels).StateCategories(
            new ChartStateCategory("up", "Up", ChartColor.FromHex("#2F9E44")),
            new ChartStateCategory("slow", "Slow", ChartColor.FromHex("#E8A317"), ChartStatePattern.Hatched),
            new ChartStateCategory("down", "Down", ChartColor.FromHex("#D6336C"), ChartStatePattern.CrossHatched))
        .AddHeatmapCategoryRow("West", new[] {
            new ChartHeatmapCell("up", tooltip: "Up & running\nsince \"May\"", href: "#one"),
            new ChartHeatmapCell("down", tooltip: "Down\tnow", href: "#two"), new ChartHeatmapCell("slow", tooltip: "No link")
        })
        .AddHeatmapCategoryRow("East", new[] {
            new ChartHeatmapCell("up"), new ChartHeatmapCell("slow", tooltip: "Slow <again>", href: "#four"), new ChartHeatmapCell("down")
        });
}
