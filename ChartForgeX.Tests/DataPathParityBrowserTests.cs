using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

// A step line, step area or stacked area drawn from its data takes the shape of its native drawing: the same step placement and
// outer treads, the same stacking order and baselines, and the same breaks at missing values. Both drawings are compared in their
// own plot, from the first to the last value tick, so layout differences outside the plot don't count.
public sealed class DataPathParityBrowserTests {
    private static readonly double?[][] Values = {
        new double?[] { 4, 6, null, 7, 5, 3 },
        new double?[] { 2, 3, 1, -4, 2, 2 },
        new double?[] { 1, null, -2, 2, 2, -1 }
    };

    private static Chart Build(string shape) {
        var time = shape.EndsWith("-time", StringComparison.Ordinal);
        var chart = Chart.Create().Title("Orders").Size(640, 360);
        double[] xs;
        if (time) {
            chart.Options.XAxis.TimeScale(TimeZoneInfo.Utc, true);
            xs = new[] { 0, 10, 25, 60, 70, 120 }.Select(minutes => ChartDataFixtures.Start.AddMinutes(minutes).ToOADate()).ToArray();
        } else {
            chart.XLabels("Mon", "Tue", "Wed", "Thu", "Fri", "Sat");
            xs = Enumerable.Range(1, 6).Select(day => (double)day).ToArray();
        }
        var kind = shape.Split('-')[0];
        var position = shape.Contains("-start", StringComparison.Ordinal) ? ChartStepPosition.Start
            : shape.Contains("-middle", StringComparison.Ordinal) ? ChartStepPosition.Middle : ChartStepPosition.End;
        // Lines and step areas stay above zero; stacks mix signs so both sides of the baseline stack.
        var count = kind == "stacked" || kind == "stackedstep" ? 3 : 2;
        for (var index = 0; index < count; index++) {
            var values = kind is "stacked" or "stackedstep" ? Values[index] : Values[index].Select(value => value is { } v ? Math.Abs(v) : (double?)null).ToArray();
            var points = ChartPoints.FromXY(xs, values);
            var name = "Series " + (index + 1);
            _ = kind switch {
                "stepline" => chart.AddStepLine(name, points),
                "steparea" => chart.AddStepArea(name, points),
                "themestep" => chart.AddSeries(ChartSeries.CreateLine(new ChartSeriesId("s" + index), name, points)),
                "themestepline" or "themesmooth" => chart.AddLine(name, points),
                _ => chart.AddStackedArea(name, points)
            };
            var series = chart.Series[index];
            if (kind == "stackedstep") series.Interpolation = ChartInterpolation.Step;
            if (series.Interpolation == ChartInterpolation.Step) series.StepPosition = position;
        }
        // A theme can make every line step; the series stay plain lines, from the factory or from AddLine.
        if (kind is "themestep" or "themestepline") chart.Options.Theme = new VisualThemeBuilder().Series(ChartSeriesKind.Line, line => line.Interpolation = ChartInterpolation.Step).Build();
        if (kind == "themesmooth") chart.Options.Theme = new VisualThemeBuilder().Series(ChartSeriesKind.Line, line => line.Interpolation = ChartInterpolation.Smooth).Build();
        return chart;
    }

    [BrowserTheory]
    [InlineData("stepline-end")]
    [InlineData("stepline-start")]
    [InlineData("stepline-middle")]
    [InlineData("steparea-end")]
    [InlineData("steparea-start")]
    [InlineData("steparea-middle")]
    [InlineData("stacked")]
    [InlineData("stackedstep-start")]
    [InlineData("stackedstep-end")]
    [InlineData("stepline-end-time")]
    [InlineData("steparea-start-time")]
    [InlineData("stacked-time")]
    [InlineData("themestep")]
    [InlineData("themestepline")]
    public async Task DataDrawnPathsMatchTheNativeDrawing(string shape) {
        var chart = Build(shape);
        Assert.True(new HtmlChartRenderer().TryRenderData(chart, new HtmlWidthSetOptions(), "data", out var fragment));
        await using var session = await OpenAsync("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><style>#data,#native{width:640px}</style></head><body>"
            + "<div id=\"data\">" + fragment + "</div><div id=\"native\">" + chart.ToSvg() + "</div>"
            + "<script>" + HtmlChartDataAssets.ReaderScript.Replace("</", "<\\/") + "</script>"
            + "<script>" + HtmlDataChartAssets.Script.Replace("</", "<\\/") + "</script></body></html>", 740, 900);
        var shapes = await session.Page.EvaluateAsync<JsonElement>("""
            () => {
              const parse = d => {
                const paths = [];
                for (const [, command, x, y] of d.matchAll(/([MLZ])\s*(?:(-?[\d.]+(?:e[-+]?\d+)?)[\s,]+(-?[\d.]+(?:e[-+]?\d+)?))?/gi)) {
                  if (command === "M") paths.push([[+x, +y]]);
                  else if (command === "L") paths[paths.length - 1].push([+x, +y]);
                }
                return paths;
              };
              // The plot runs from the first to the last value tick; vertices are placed in it from 0 to 1, without repeats.
              const plot = lines => {
                const ys = lines.map(line => +line.getAttribute("y1")), left = +lines[0].getAttribute("x1");
                return { left, width: +lines[0].getAttribute("x2") - left, top: Math.min(...ys), bottom: Math.max(...ys), ticks: lines.length };
              };
              const place = (frame, paths) => paths.map(path => path.map(([x, y]) => [(x - frame.left) / frame.width, (frame.bottom - y) / (frame.bottom - frame.top)])
                .filter((point, index, all) => !index || Math.abs(point[0] - all[index - 1][0]) > 1e-6 || Math.abs(point[1] - all[index - 1][1]) > 1e-6));
              const native = document.querySelector("#native svg"), nativePlot = plot([...native.querySelectorAll('[data-cfx-role="grid-y"]')]);
              const nativeSeries = [...native.querySelectorAll('[data-cfx-role="series"]')].map(group => ({
                areas: place(nativePlot, [...group.querySelectorAll('[data-cfx-role="area"]')].flatMap(path => parse(path.getAttribute("d")))),
                lines: place(nativePlot, [...group.querySelectorAll('[data-cfx-role="line"]')].flatMap(path => parse(path.getAttribute("d"))))
              }));
              const data = document.querySelector("#data svg[data-cfx-renderer]");
              const dataPlot = plot([...data.children].filter(node => node.localName === "line" && node.getAttribute("y1") === node.getAttribute("y2")));
              // Each series draws its paths, then its marks.
              const dataSeries = [];
              let marked = true;
              for (const node of data.children) {
                if (node.localName === "g" && node.hasAttribute("data-cfx-series")) { marked = true; continue; }
                if (node.localName !== "path") continue;
                if (marked) dataSeries.push({ areas: [], lines: [] });
                marked = false;
                dataSeries[dataSeries.length - 1][node.getAttribute("fill") === "none" ? "lines" : "areas"].push(...place(dataPlot, parse(node.getAttribute("d"))));
              }
              return { native: nativeSeries, data: dataSeries, ticks: [nativePlot.ticks, dataPlot.ticks] };
            }
            """);
        var ticks = shapes.GetProperty("ticks");
        Assert.Equal(ticks[0].GetInt32(), ticks[1].GetInt32());
        var native = shapes.GetProperty("native");
        var data = shapes.GetProperty("data");
        Assert.Equal(native.GetArrayLength(), data.GetArrayLength());
        for (var series = 0; series < native.GetArrayLength(); series++)
            foreach (var part in new[] { "areas", "lines" })
                AssertSamePaths(native[series].GetProperty(part), data[series].GetProperty(part), shape + " series " + (series + 1) + " " + part);
        AssertNoConsoleErrors(session);
    }

    // The browser draws no curves, so a line chart that a theme makes smooth keeps its width set, which draws the curve.
    [BrowserFact]
    public async Task LinesASmoothThemeCurvesKeepTheirWidthSet() {
        var chart = Build("themesmooth");
        var renderer = new HtmlChartRenderer();
        Assert.False(renderer.TryRenderData(chart, new HtmlWidthSetOptions(), "data", out _));
        var straight = Build("themesmooth");
        straight.Options.Theme = VisualTheme.Graphite();
        await using var session = await OpenAsync("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"></head><body>"
            + "<div id=\"smooth\">" + renderer.RenderWidths(chart, "smooth") + "</div><div id=\"straight\">" + renderer.RenderWidths(straight, "straight") + "</div></body></html>", 740, 1400);
        // Curved paths in the drawing each width set shows.
        var curves = await session.Page.EvaluateAsync<int[]>("""
            () => ["#smooth", "#straight"].map(id => {
              const shown = [...document.querySelectorAll(id + " svg")].find(svg => svg.getClientRects().length);
              return [...shown.querySelectorAll("path")].filter(path => /[Cc]/.test(path.getAttribute("d") ?? "")).length;
            })
            """);
        Assert.Equal(curves[1] + 2, curves[0]);
        AssertNoConsoleErrors(session);
    }

    // Half a pixel in a plot about 550 pixels wide and 230 high; the native drawing writes three decimals.
    private static void AssertSamePaths(JsonElement expected, JsonElement actual, string what) {
        static string Text(JsonElement paths) => string.Join(" | ", paths.EnumerateArray().Select(path =>
            string.Join(" ", path.EnumerateArray().Select(point => point[0].GetDouble().ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + "," + point[1].GetDouble().ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))));
        var message = what + "\nnative: " + Text(expected) + "\ndata:   " + Text(actual);
        Assert.True(expected.GetArrayLength() == actual.GetArrayLength(), message);
        for (var path = 0; path < expected.GetArrayLength(); path++) {
            Assert.True(expected[path].GetArrayLength() == actual[path].GetArrayLength(), message);
            for (var point = 0; point < expected[path].GetArrayLength(); point++)
                for (var axis = 0; axis < 2; axis++)
                    Assert.True(Math.Abs(expected[path][point][axis].GetDouble() - actual[path][point][axis].GetDouble()) < .002, message);
        }
    }
}
