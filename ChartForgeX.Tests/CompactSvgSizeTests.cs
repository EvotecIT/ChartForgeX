using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A static drawing writes only the clips that cut something and path data no longer than it needs.</summary>
public sealed class CompactSvgSizeTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Fact]
    public void ALineChartClipsItsPlotOnlyWhereALineReachesItsEdge() {
        // A time series starts and ends on the plot's edges, where the clip cuts the round caps; category points sit inside.
        foreach (var (chart, clips) in new[] { (TwoLines(time: true), 1), (TwoLines(time: false), 0) }) {
            foreach (var drawing in Drawings(new HtmlChartRenderer().RenderWidths(chart, "lines"))) {
                Assert.Equal(clips, drawing.Descendants(Svg + "clipPath").Count());
                Assert.Equal(clips, drawing.Descendants().Count(node => node.Attribute("clip-path") != null));
                // A line key keeps the square ends its clip used to cut, as butt caps.
                Assert.Equal(2, drawing.Descendants(Svg + "line").Count(line => (string?)line.Attribute("stroke-linecap") == "butt"));
            }
            // The ordinary SVG keeps every clip for scripts that zoom and pan it.
            Assert.True(XElement.Parse(chart.ToSvg("lines")).Descendants(Svg + "clipPath").Count() >= 4);
        }
    }

    [Fact]
    public void AStateTimelineAndItsLegendNeedNoClips() {
        foreach (var drawing in Drawings(new HtmlChartRenderer().RenderWidths(CompactWidthSetTests.Timeline(2, 24).ThemeMode(ThemeMode.Light), "timeline")))
            Assert.Empty(drawing.Descendants(Svg + "clipPath"));
        // A wide host font can take a legend that fills its width past its end, so only that clip may stay in an Auto drawing.
        foreach (var drawing in Drawings(new HtmlChartRenderer().RenderWidths(CompactWidthSetTests.Timeline(2, 24), "timeline")))
            Assert.True(drawing.Descendants(Svg + "clipPath").Count() <= 1);
    }

    // When the page sets the text font or size, the prepared text bounds don't hold, so every clip stays.
    [Fact]
    public void PageFontsKeepTheClips() {
        var chart = CompactWidthSetTests.Timeline(2, 24);
        int Clips(VisualSvgOptions export) => XElement.Parse(chart.ToSvg(export, "timeline")).Descendants(Svg + "clipPath").Count();
        foreach (var options in new[] { new VisualSvgOptions().WithFontVariables(sizeVariable: "--chart-font-size"), new VisualSvgOptions().WithSharedDesignRoles() })
            Assert.Equal(Clips(options), Clips(options.WithCompactMarkup()));
    }

    // A host page may draw shared-font text in a wider font, so a clip close to the text's end stays; one with room goes.
    [Theory]
    [InlineData(1.35, 1)]
    [InlineData(2, 0)]
    public void ASharedHostFontKeepsTheClipsCloseToTheEndOfText(double width, int kept) {
        VisualScene Label(ChartRect? clip) {
            var builder = new VisualSceneBuilder(new VisualSize(200, 100), FontSpec.SystemSans());
            using (clip.HasValue ? builder.PushClip(clip.Value) : null) builder.Text("label", 40, 50, 12, ChartColor.Black);
            return builder.Build();
        }
        var text = Label(null).Nodes.OfType<VisualSceneText>().Single();
        var clip = new ChartRect(20, 20, 20 + text.Text.Lines[0].Width * width, 60);
        int Clips(VisualSvgOptions options) => XElement.Parse(new PreparedVisual(Label(clip)).ToSvg(options.WithCompactMarkup())).Descendants(Svg + "clipPath").Count();
        Assert.Equal(0, Clips(new VisualSvgOptions()));
        Assert.Equal(kept, Clips(new VisualSvgOptions().WithSharedFont()));
    }

    // A glyph that hangs left of its origin reaches past a clip set on the text's own left edge.
    [Fact]
    public void TextClipsHoldTheGlyphsInk() {
        VisualScene Label(bool clip) {
            var builder = new VisualSceneBuilder(new VisualSize(200, 60), FontSpec.SystemSans());
            using (clip ? builder.PushClip(new ChartRect(20, 0, 180, 60)) : null) builder.Text("jump", 20, 36, 24, ChartColor.Black);
            return builder.Build();
        }
        var text = Label(false).Nodes.OfType<VisualSceneText>().Single().Text;
        Assert.True(text.Face.Font!.MeasureGlyphInk(text.Lines[0].Glyphs, text.Size, text.Face.SynthesizeItalic)!.Value.X < 0);
        var svg = XElement.Parse(new PreparedVisual(Label(true)).ToSvg(new VisualSvgOptions().WithCompactMarkup()));
        Assert.Single(svg.Descendants(Svg + "clipPath"));
    }

    [Theory]
    [InlineData("M 10.1234 20.5678 L 30.004 20.5678 L 30.004 40 Z", "M10.12 20.57H30V40Z")]
    [InlineData("M 100 100 L 101.5 102.25 L 103 104.5 L 104 103", "M100 100l3 4.5 1-1.5")]
    [InlineData("M 0.5 -0.25 L 0.75 -0.5 L 0.25 0.125", "M.5-.25.75-.5.25.13")]
    [InlineData("M 0 0 L 5 5 Z M 1 1 L 2 2", "M0 0 5 5ZM1 1 2 2")]
    [InlineData("M 200 200 C 210.004 200 220.004 210 230.004 210", "M200 200c10 0 20 10 30 10")]
    public void PathDataIsRoundedToHundredthsAndWrittenInItsShortestForm(string data, string expected) =>
        Assert.Equal(expected, CompactSvgPathData.Shorten(data));

    // Rounding the ends of an almost full slice together would leave an arc from a point to itself, which draws nothing.
    [Fact]
    public void ArcsKeepTheirDigits() {
        var svg = Chart.Create().Size(300, 300).AddPie("Share", new[] { new ChartPoint(0, 200000), new ChartPoint(1, 1) }).ToCompactSvg("pie");
        Assert.Contains("A90 90 0 1 1 149.997 84Z", svg);
    }

    // Each left-out point may be close to the chord of its own step and still drift far from the run's final chord.
    [Theory]
    [InlineData("M10 10L10.8 10.98L11.6 11.96L12.4 12.94L13.2 13.93L13.99 14.91L14.79 15.9")]
    [InlineData(null)]
    public void StraightenedRunsPassWithinHalfAHundredthOfEveryPoint(string? data) {
        data ??= "M " + string.Join(" L ", Enumerable.Range(0, 10001).Select(i => F(i / 100d) + " " + F(0.01 * (i / 100d) * (i / 100d))));
        // Measured from the points as rounded, which is what the rest of the path is drawn through.
        var rounded = Absolute(data).Select(point => (Math.Round(point.X, 2, MidpointRounding.AwayFromZero), Math.Round(point.Y, 2, MidpointRounding.AwayFromZero))).ToList();
        var drawn = Absolute(CompactSvgPathData.Shorten(data)!);
        Assert.True(drawn.Count < rounded.Count);
        Assert.All(rounded, point => Assert.True(Distance(point, drawn) <= 0.005 + 1e-9, point.ToString()));
    }

    // Rounding or straightening changes a dense line's length, which would move every later dash; a dashed stroke keeps every digit.
    [Theory]
    [InlineData("<path stroke-dasharray=\"4 2\" {0}/>")]
    [InlineData("<g stroke-dasharray=\"4 2\"><path {0}/></g>")]
    [InlineData("<path style=\"stroke-dasharray:4 2\" {0}/>")]
    public void DashedStrokesKeepTheirLength(string markup) {
        var points = Enumerable.Range(0, 201).Select(i => (X: i / 10d, Y: Math.Floor(i / 2d) / 10d + i % 2 * 0.004)).ToArray();
        var data = "M " + string.Join(" L ", points.Select(point => F(point.X) + " " + F(point.Y)));
        var path = string.Format(CultureInfo.InvariantCulture, markup, "fill=\"none\" stroke=\"#000\" stroke-width=\"2\" d=\"" + data + "\"");
        var svg = XElement.Parse(CompactSvgDrawing.CreateStandalone("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\">" + path + "</svg>", "dash"));
        var drawn = Absolute((string)svg.Descendants(Svg + "path").Single().Attribute("d")!);
        Assert.Equal(points.Length, drawn.Count);
        Assert.All(points.Zip(drawn), pair => { Assert.Equal(pair.First.X, pair.Second.X, 9); Assert.Equal(pair.First.Y, pair.Second.Y, 9); });
    }

    private static double Distance((double X, double Y) point, IReadOnlyList<(double X, double Y)> line) {
        var best = double.MaxValue;
        for (var i = 0; i + 1 < line.Count; i++) {
            var (ax, ay) = line[i]; var (bx, by) = line[i + 1];
            var (dx, dy) = (bx - ax, by - ay);
            var length = dx * dx + dy * dy;
            var t = length == 0 ? 0 : Math.Clamp(((point.X - ax) * dx + (point.Y - ay) * dy) / length, 0, 1);
            best = Math.Min(best, Math.Sqrt(Math.Pow(point.X - ax - t * dx, 2) + Math.Pow(point.Y - ay - t * dy, 2)));
        }
        return best;
    }

    [Fact]
    public void RelativeStepsNeverCarryRoundingIntoLaterPoints() {
        var points = Enumerable.Range(0, 2000).Select(i => (X: 40.1234 + i * 0.3333333, Y: 150 + 80 * Math.Sin(i / 7d))).ToArray();
        var data = "M " + string.Join(" L ", points.Select(point => F(point.X) + " " + F(point.Y)));
        var shortened = CompactSvgPathData.Shorten(data)!;
        Assert.True(shortened.Length < data.Length / 2);
        var drawn = Absolute(shortened);
        // Every drawn point is an original point rounded where it lies, and every original point stays on the drawn line.
        var rounded = points.Select(point => (Math.Round(point.X, 2, MidpointRounding.AwayFromZero), Math.Round(point.Y, 2, MidpointRounding.AwayFromZero))).ToArray();
        Assert.All(drawn, point => Assert.Contains(rounded, original => Math.Abs(original.Item1 - point.X) < 1e-9 && Math.Abs(original.Item2 - point.Y) < 1e-9));
        Assert.Equal(rounded[^1].Item1, drawn[^1].X, 9);
        Assert.Equal(rounded[^1].Item2, drawn[^1].Y, 9);
    }

    private static Chart TwoLines(bool time) {
        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var chart = Chart.Create().Size(1100, 320);
        if (time) chart.Options.XAxis.TimeScale(TimeZoneInfo.Utc, showTimeZone: true, label: "UTC");
        else chart.XLabels(Enumerable.Range(1, 24).Select(hour => hour.ToString("00", CultureInfo.InvariantCulture)).ToArray());
        for (var series = 0; series < 2; series++)
            chart.AddLine("Target " + series, Enumerable.Range(0, 24).Select(index => new ChartPoint(time ? start.AddHours(index).ToOADate() : index + 1,
                20 + 10 * series + 8 * Math.Sin(index / 5d + series))).ToArray());
        return chart;
    }

    private static IReadOnlyList<XElement> Drawings(string html) =>
        Regex.Matches(html, "<svg.*?</svg>", RegexOptions.Singleline).Select(match => XElement.Parse(match.Value)).ToArray();

    private static string F(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    // The end points of a path of movetos and straight lines, as a browser places them.
    private static List<(double X, double Y)> Absolute(string data) {
        var points = new List<(double X, double Y)>();
        double x = 0, y = 0;
        foreach (var command in SvgPathData.Parse(data).Commands) {
            var relative = char.IsLower(command.Command);
            switch (char.ToUpperInvariant(command.Command)) {
                case 'M': case 'L': x = (relative ? x : 0) + command.Values[0]; y = (relative ? y : 0) + command.Values[1]; break;
                case 'H': x = (relative ? x : 0) + command.Values[0]; break;
                case 'V': y = (relative ? y : 0) + command.Values[0]; break;
                default: throw new InvalidOperationException("Unexpected command " + command.Command);
            }
            points.Add((x, y));
        }
        return points;
    }
}
