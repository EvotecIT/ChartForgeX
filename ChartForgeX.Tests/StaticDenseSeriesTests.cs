using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// A script-free drawing of a long series keeps the contour and everything the author said about a point. Prepared
/// visuals, enhance hooks and interactive HTML keep a description of every point.
/// </summary>
public sealed class StaticDenseSeriesTests {
    private const int Dense = DensePolyline.MinimumPoints + 904;

    [Fact]
    public void DenseLineLeavesPlainPointsToTheOutputsThatReadThem() {
        var chart = Line(Dense);
        Assert.Empty(Points(chart.ToSvg()));
        Assert.Empty(Points(chart.ToSvg("scope")));
        Assert.Empty(Points(chart.ToSvg(new VisualSvgOptions("policy"), null)));
        Assert.Empty(Points(Svg(chart.ToHtmlFragment())));
        Assert.Empty(Points(chart.ToVisualArtifact().ToSvg()));
        var grid = ChartGrid.Create().Add(chart);
        Assert.Empty(Points(grid.ToSvg()));
        Assert.Empty(Points(Svg(new HtmlChartGridRenderer().RenderFragment(grid))));

        var prepared = chart.Prepare(VisualExportRequest.ForChart(chart).Context);
        Assert.Equal(Dense, prepared.Regions.Count(region => region.Role == "point"));
        Assert.Equal(Dense, Points(prepared.ToSvg()).Length);
        Assert.Equal(Dense, Points(chart.ToSvg(new VisualSvgOptions("hooks").WithEnhanceHooks(), null)).Length);
        Assert.Equal(Dense, Points(Svg(PackedMarks.Expand(chart.ToInteractiveHtmlFragment()))).Length);
        // The series still says how many observations it draws.
        var series = Assert.Single(XDocument.Parse(chart.ToSvg()).Descendants(), element => (string?)element.Attribute("data-cfx-role") == "series");
        Assert.Equal(Dense.ToString(CultureInfo.InvariantCulture), (string?)series.Attribute("data-cfx-rendered-points"));
    }

    [Fact]
    public void SeriesBelowTheThresholdExportsWhatItPrepares() {
        var chart = Line(DensePolyline.MinimumPoints - 1);
        Assert.Equal(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg(), chart.ToSvg());
        Assert.Empty(Points(Line(DensePolyline.MinimumPoints).ToSvg()));
    }

    [Fact]
    public void DenseLineKeepsPointsWithATooltipOfTheirOwn() {
        var chart = Line(Dense);
        chart.Series[0].TooltipFormatter = context => context.Index == 700 ? "Outage" : null;
        var kept = Assert.Single(Points(chart.ToSvg()));
        Assert.Equal("700", (string?)kept.Attribute("data-cfx-point"));
        Assert.Equal("Outage", kept.Elements().Single(element => element.Name.LocalName == "title").Value);
    }

    [Fact]
    public void DenseLineKeepsAPointWithOnlyMarkOptions() {
        var points = Signal(Dense);
        points[700] = points[700].WithMarkOptions(new ChartMarkOptions(href: "/incident"));
        var kept = Assert.Single(Points(Chart.Create().Size(800, 400).Legend(false).AddLine("Signal", points).ToSvg()));
        Assert.Equal("700", (string?)kept.Attribute("data-cfx-point"));
    }

    [Fact]
    public void DenseLineKeepsTheMarkerOfItsLastPoint() {
        var chart = Line(Dense);
        chart.Options.Lines.MarkerMode = ChartLineMarkerMode.Last;
        var kept = Assert.Single(Points(chart.ToSvg()));
        Assert.Equal((Dense - 1).ToString(CultureInfo.InvariantCulture), (string?)kept.Attribute("data-cfx-point"));
    }

    [Fact]
    public void DenseLineKeepsEveryAuthoredPoint() {
        var points = Signal(Dense);
        points[700] = points[700].WithMarkOptions(new ChartMarkOptions(href: "/incident", tooltip: "Outage"));
        points[900] = points[900].WithMarkOptions(new ChartMarkOptions(keys: new[] { "row-9" }));
        var chart = Chart.Create().Size(800, 400).Legend(false).AddLine("Signal", points);
        chart.Series[0].PointColor(1_200, ChartColor.FromHex("#cc4048"));
        while (chart.Series[0].PointLabels.Count <= 1_500) chart.Series[0].PointLabels.Add(null);
        chart.Series[0].PointLabels[1_500] = "Deployed";

        var kept = Points(chart.ToSvg()).ToDictionary(element => (int)element.Attribute("data-cfx-point")!);
        Assert.Equal(new[] { 700, 900, 1_200, 1_500 }, kept.Keys.OrderBy(index => index));
        Assert.Equal("/incident", (string?)kept[700].Attribute("href"));
        Assert.Equal("Outage", kept[700].Elements().Single(element => element.Name.LocalName == "title").Value);
        Assert.Equal("[\"row-9\"]", (string?)kept[900].Attribute("data-cfx-keys"));
        Assert.Contains(kept[1_200].Descendants(), element => (string?)element.Attribute("data-cfx-role") == "marker");
        Assert.Equal("Deployed", (string?)kept[1_500].Attribute("data-cfx-authored-label"));
        // What a kept point says does not depend on the points around it.
        var complete = Points(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg())
            .ToDictionary(element => (int)element.Attribute("data-cfx-point")!);
        Assert.All(kept, pair => Assert.Equal(Facts(complete[pair.Key]), Facts(pair.Value)));
    }

    [Theory]
    [InlineData("markers")]
    [InlineData("identities")]
    [InlineData("labels")]
    [InlineData("series-options")]
    public void SeriesThatSpeakForEveryPointKeepThemAll(string authored) {
        var chart = Line(Dense);
        var series = chart.Series[0];
        if (authored == "markers") chart.Options.Lines.MarkerMode = ChartLineMarkerMode.All;
        if (authored == "identities") series.ObservationIds(Enumerable.Range(0, Dense).Select(index => new ChartObservationId("row-" + index)));
        if (authored == "labels") series.ShowDataLabels = true;
        if (authored == "series-options") series.MarkOptions = new ChartMarkOptions(cssClass: "signal");
        Assert.Equal(Dense, Points(chart.ToSvg()).Length);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CondensedContourKeepsEveryColumnExtremeAndEveryBreak(bool horizontal) {
        const double column = VisualCartesianCompiler.StaticDenseColumn;
        var source = Enumerable.Range(0, 40_000)
            .Select(i => new ChartPoint(i / 400d, 50 + Math.Sin(i * .7) * 20 + (i == 12_345 ? 90 : 0), i is 9_007 or 9_008 or 20_000)).ToArray();
        var points = horizontal ? source.Select(point => new ChartPoint(point.Y, point.X, point.BreakBefore)).ToArray() : source;
        var reduced = DensePolyline.Condense(points, column, horizontal);

        Assert.InRange(reduced.Count, 2, 100 / column * 4 + 20);
        Assert.Contains(points[12_345], reduced);
        double Along(ChartPoint point) => horizontal ? point.Y : point.X;
        double Across(ChartPoint point) => horizontal ? point.X : point.Y;
        var expected = ChartPointSegments.Split(points).ToArray();
        var actual = ChartPointSegments.Split(reduced).ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (var segment = 0; segment < expected.Length; segment++) {
            var kept = actual[segment].GroupBy(point => Math.Floor(Along(point) / column)).ToDictionary(group => group.Key, group => group.ToArray());
            foreach (var run in expected[segment].GroupBy(point => Math.Floor(Along(point) / column))) {
                // Entering and leaving points keep every line between two columns exact.
                Assert.Equal(run.First(), kept[run.Key][0]);
                Assert.Equal(run.Last(), kept[run.Key][^1]);
                Assert.Equal(run.Min(Across), kept[run.Key].Min(Across));
                Assert.Equal(run.Max(Across), kept[run.Key].Max(Across));
            }
        }
    }

    [Theory]
    [InlineData("line", true)]
    [InlineData("horizontal", true)]
    [InlineData("step", true)]
    [InlineData("area", true)]
    [InlineData("dashed", false)]
    [InlineData("smooth", false)]
    public void DrawnContourThinsOnlyWhereTheStrokeAllowsIt(string form, bool thins) {
        var chart = Chart.Create().Size(600, 300).Legend(false);
        var points = Signal(40_000);
        if (form == "area") chart.AddArea("Signal", points); else chart.AddLine("Signal", points);
        var series = chart.Series[0];
        if (form == "horizontal") chart.Options.Lines.Orientation = ChartOrientation.Horizontal;
        if (form == "step") series.Interpolation = ChartInterpolation.Step;
        if (form == "smooth") series.Interpolation = ChartInterpolation.Smooth;
        if (form == "dashed") series.StrokeStyle = new ChartStrokeStyle(dash: new double[] { 4, 2 });
        var complete = Contours(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg());
        var drawn = Contours(chart.ToSvg());
        Assert.Equal(complete.Length, drawn.Length);
        for (var path = 0; path < drawn.Length; path++) {
            if (thins) Assert.True(drawn[path].Length < complete[path].Length / 2, form + " keeps " + drawn[path].Length + " of " + complete[path].Length + " numbers.");
            else Assert.Equal(complete[path], drawn[path]);
            // Both ends and the spike survive.
            Assert.Equal(complete[path].Take(2), drawn[path].Take(2));
            Assert.Equal(complete[path].TakeLast(2), drawn[path].TakeLast(2));
            for (var axis = 0; axis < 2; axis++) {
                Assert.Equal(complete[path].Where((_, i) => i % 2 == axis).Min(), drawn[path].Where((_, i) => i % 2 == axis).Min());
                Assert.Equal(complete[path].Where((_, i) => i % 2 == axis).Max(), drawn[path].Where((_, i) => i % 2 == axis).Max());
            }
        }
    }

    private static ChartPoint[] Signal(int count) => Enumerable.Range(0, count)
        .Select(index => new ChartPoint(index, Math.Sin(index * .013) * 40 + index % 17 + (index == count * 3 / 7 ? 160 : 0))).ToArray();

    private static Chart Line(int count) => Chart.Create().Size(800, 400).Legend(false).AddLine("Signal", Signal(count));

    private static string Svg(string html) {
        var start = html.IndexOf("<svg", StringComparison.Ordinal);
        return html[start..(html.IndexOf("</svg>", start, StringComparison.Ordinal) + "</svg>".Length)];
    }

    private static XElement[] Points(string svg) => XDocument.Parse(svg).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == "point").ToArray();

    // Generated DOM ids name the drawing and the node order.
    private static string[] Facts(XElement point) => point.Attributes().Where(attribute => attribute.Name != "id")
        .Select(attribute => attribute.Name + "=" + attribute.Value).ToArray();

    private static double[][] Contours(string svg) => XDocument.Parse(svg).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") is "line" or "area" && element.Attribute("d") != null)
        .Select(element => ((string)element.Attribute("d")!).Split(' ').Where(token => token.Length > 1 || char.IsDigit(token[0]))
            .Select(token => double.Parse(token, CultureInfo.InvariantCulture)).ToArray()).ToArray();
}
