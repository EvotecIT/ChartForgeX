using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.SvgRaster;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// A script-free drawing of a long scatter writes its plain markers together. Every marker stays where it is and looks the same,
/// and what the author said about a point stays on an element of its own.
/// </summary>
public sealed class StaticDenseScatterTests {
    private const int Dense = DensePolyline.MinimumPoints + 904;

    [Fact]
    public void PlainMarkersShareOnePathInDrawingsAndKeepElementsWhereTheyAreRead() {
        var chart = Scatter(Cloud(Dense));
        var svg = chart.ToSvg();
        Assert.Empty(Role(svg, "point"));
        Assert.Equal(Dense, Subpaths(Assert.Single(Role(svg, "marker"))).Length);

        Assert.Equal(Dense, Role(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg(), "point").Length);
        Assert.Equal(Dense, Role(chart.ToSvg(new VisualSvgOptions("hooks").WithEnhanceHooks(), null), "point").Length);
        var html = PackedMarks.Expand(chart.ToInteractiveHtmlFragment());
        var start = html.IndexOf("<svg", StringComparison.Ordinal);
        Assert.Equal(Dense, Role(html[start..(html.IndexOf("</svg>", start, StringComparison.Ordinal) + 6)], "point").Length);
        Assert.Equal(DensePolyline.MinimumPoints - 1, Role(Scatter(Cloud(DensePolyline.MinimumPoints - 1)).ToSvg(), "point").Length);
    }

    [Fact]
    public void EveryMarkerStaysWhereTheCompleteDrawingPutsIt() {
        var chart = Scatter(Cloud(Dense));
        chart.Series[0].Markers.Radius = 4;
        var drawn = Subpaths(Assert.Single(Role(chart.ToSvg(), "marker"))).Select(start => (start.X + 4, start.Y)).ToArray();
        var complete = Role(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg(), "marker")
            .Select(marker => (Number(marker, "cx"), Number(marker, "cy"))).ToArray();
        Assert.Equal(complete.Length, drawn.Length);
        for (var i = 0; i < drawn.Length; i++) {
            // Both are written with three decimals.
            Assert.InRange(Math.Abs(complete[i].Item1 - drawn[i].Item1), 0, .0011);
            Assert.InRange(Math.Abs(complete[i].Item2 - drawn[i].Y), 0, .0011);
        }
    }

    [Fact]
    public void AuthoredPointsKeepTheirElementAndTheirPlaceInThePaintingOrder() {
        var points = Cloud(Dense);
        points[700] = points[700].WithMarkOptions(new ChartMarkOptions(href: "/incident", tooltip: "Outage"));
        var chart = Scatter(points);
        chart.Series[0].PointColor(1_200, ChartColor.FromHex("#cc4048"));
        chart.Series[0].PointMarkers(1_300, markers => markers.Radius = 9);
        chart.Series[0].TooltipFormatter = context => context.Index == 1_500 ? "Peak" : null;

        var svg = chart.ToSvg();
        Assert.Equal(new[] { "700", "1200", "1300", "1500" }, Role(svg, "point").Select(point => (string?)point.Attribute("data-cfx-point")));
        // Runs and authored markers alternate in the order of the points.
        Assert.Equal(new[] { 700, 1, 499, 1, 99, 1, 199, 1, Dense - 1_501 },
            Role(svg, "marker").Select(marker => marker.Name.LocalName == "path" ? Subpaths(marker).Length : 1));
    }

    [Theory]
    [InlineData("translucent")]
    [InlineData("outlined")]
    [InlineData("ringed")]
    [InlineData("pierced")]
    [InlineData("custom property")]
    public void MarkersWhoseOverlapsShowAreDrawnOneByOne(string look) {
        var chart = Scatter(look == "ringed" ? Spread(Dense) : Cloud(Dense));
        var markers = chart.Series[0].Markers;
        if (look == "translucent") chart.Series[0].Color = ChartColor.FromRgba(20, 90, 200, 90);
        if (look == "outlined") { markers.Stroke = ChartColor.White; markers.StrokeWidth = 1; }
        if (look == "ringed") { chart.Size(8_000, 6_000); markers.Radius = 3; }
        if (look == "custom property") chart.Series[0].Color = ChartColor.FromRgb(20, 90, 200).WithCssVariable("--signal");
        if (look == "pierced") markers.Shape = ChartMarkerShape.Pin;
        var document = XDocument.Parse(chart.ToSvg());
        Assert.Empty(Role(chart.ToSvg(), "point"));
        var uses = document.Descendants().Where(element => element.Name.LocalName == "use").ToArray();
        Assert.Equal(Dense, uses.Length);
        var id = Assert.Single(uses.Select(use => (string?)use.Attribute("href")).Distinct());
        Assert.Single(document.Descendants(), element => "#" + (string?)element.Attribute("id") == id);
    }

    [Theory]
    [InlineData("circle")]
    [InlineData("translucent")]
    [InlineData("outlined")]
    [InlineData("Square")]
    [InlineData("Diamond")]
    [InlineData("Triangle")]
    [InlineData("Plus")]
    [InlineData("Cross")]
    [InlineData("Star")]
    [InlineData("Heart")]
    [InlineData("Pin")]
    public void DrawingLooksLikeTheCompleteOne(string look) {
        var chart = Scatter(Cloud(Dense)).Size(500, 300);
        var markers = chart.Series[0].Markers;
        if (Enum.TryParse<ChartMarkerShape>(look, out var shape)) markers.Shape = shape;
        if (look == "translucent") chart.Series[0].Color = ChartColor.FromRgba(20, 90, 200, 90);
        if (look == "outlined") { markers.Stroke = ChartColor.White; markers.StrokeWidth = 1; }
        var complete = SvgRasterizer.Rasterize(chart.Prepare(VisualExportRequest.ForChart(chart).Context).ToSvg(), 1000, 600).Image.Pixels;
        foreach (var svg in new[] { chart.ToSvg(), chart.ToCompactSvg() }) {
            var drawn = SvgRasterizer.Rasterize(svg, 1000, 600).Image.Pixels;
            Assert.Equal(complete.Length, drawn.Length);
            // One path has one antialiased edge where separate markers blend theirs, so only edge pixels may differ, and little.
            var apart = 0;
            for (var i = 0; i < drawn.Length; i++) if (Math.Abs(complete[i] - drawn[i]) > 64) apart++;
            Assert.True(apart < drawn.Length / 400, apart + " of " + drawn.Length + " samples differ for " + look);
        }
    }

    [Fact]
    public void CaptionsStillAvoidTheMarkers() {
        var chart = Scatter(Cloud(Dense)).AddNote(new ChartPoint(2_000, 20), "Release").AddHorizontalLine(10, "Target");
        static string[] Captions(string svg) => XDocument.Parse(svg).Descendants()
            .Where(element => element.Name.LocalName == "text" && element.Value is "Release" or "Target")
            .Select(text => text.Value + " " + (string?)text.Attribute("x") + " " + (string?)text.Attribute("y")).ToArray();
        var drawn = Captions(chart.ToSvg());
        Assert.NotEmpty(drawn);
        Assert.Equal(Captions(chart.ToSvg(new VisualSvgOptions("hooks").WithEnhanceHooks(), null)), drawn);
    }

    [Fact]
    public void FluidDrawingMovesEachMarkerWithTheWidth() {
        var uses = XDocument.Parse(Scatter(Cloud(Dense)).ToSvg(new VisualSvgOptions("fluid").WithFluidWidth(), null)).Descendants()
            .Where(element => element.Name.LocalName == "use").ToArray();
        Assert.Equal(Dense, uses.Length);
        Assert.All(uses, use => Assert.EndsWith("%", (string)use.Attribute("x")!, StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyMarkersAtOnePlaceBecomeOne() {
        var points = Cloud(Dense);
        points[11] = points[10];
        points[21] = new ChartPoint(points[20].X + .05, points[20].Y);
        Assert.Equal(Dense - 1, Subpaths(Assert.Single(Role(Scatter(points).ToSvg(), "marker"))).Length);
    }

    private static Chart Scatter(ChartPoint[] points) => Chart.Create().Size(800, 400).Legend(false).AddScatter("Signal", points);

    private static ChartPoint[] Cloud(int count) => Enumerable.Range(0, count)
        .Select(index => new ChartPoint(index, Math.Sin(index * .013) * 40 + index % 17)).ToArray();

    private static ChartPoint[] Spread(int count) => Enumerable.Range(0, count).Select(index => new ChartPoint(index % 80, index / 80)).ToArray();

    private static XElement[] Role(string svg, string role) => XDocument.Parse(svg).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();

    private static double Number(XElement element, string name) => double.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    private static (double X, double Y)[] Subpaths(XElement path) => ((string)path.Attribute("d")!).Split('M', StringSplitOptions.RemoveEmptyEntries)
        .Select(subpath => subpath.Substring(0, subpath.IndexOfAny(new[] { 'a', 'l', 'c' })).Split(' '))
        .Select(start => (double.Parse(start[0], CultureInfo.InvariantCulture), double.Parse(start[1], CultureInfo.InvariantCulture))).ToArray();
}
