using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Rendering;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Checks that a value drawn on its own, such as a gauge centre, carries the chart's unit.</summary>
public sealed class ReadingUnitTests {
    private static string[] Texts(Chart chart) => XDocument.Parse(chart.ToSvg()).Descendants()
        .Where(element => element.Name.LocalName == "text").Select(element => element.Value.Replace('\u00A0', ' ')).ToArray();

    private static Chart Draw(string family) {
        var chart = Chart.Create().Size(640, 360).ValueUnit("ms");
        var layers = new[] { new ChartRadialLayer("Latency", 72) };
        return family switch {
            "gauge" => chart.AddGauge("Latency", 72),
            "needle" => chart.Gauge(gauge => gauge.Form = ChartGaugeForm.Needle).AddGauge("Latency", 72),
            "configured" => chart.Gauge(gauge => gauge.TickCount = 5).AddGauge("Latency", 72),
            "linear" => chart.AddLinearGauge("Latency", 72),
            "circle" => chart.AddCircle("Latency", 72),
            "layers" => chart.AddLayeredRadial("Latency", layers),
            "bars" => chart.AddProgressBars("Latency", new[] { new ChartProgressItem("API", 72) }),
            "bullet" => chart.AddBullet("Latency", 72, 80),
            "donut" => chart.AddDonut("Latency", new[] { new ChartPoint(0, 30), new ChartPoint(1, 42) }),
            _ => throw new ArgumentOutOfRangeException(nameof(family))
        };
    }

    [Theory]
    [InlineData("gauge")]
    [InlineData("needle")]
    [InlineData("configured")]
    [InlineData("linear")]
    [InlineData("circle")]
    [InlineData("layers")]
    [InlineData("bars")]
    [InlineData("bullet")]
    [InlineData("donut")]
    public void ReadingsCarryTheChartUnit(string family) {
        var texts = Texts(Draw(family));
        Assert.Contains("72 ms", texts);
        Assert.DoesNotContain("100 ms", texts);
    }

    // The B of a shortened value is a billion, so a unit spelled the same is still written. A format that writes the unit keeps one.
    [Theory]
    [InlineData(null, "1B B")]
    [InlineData("0' B'", "1000000000 B")]
    [InlineData("0'B'", "1000000000B")]
    public void AUnitSpelledLikeAMagnitudeIsWrittenOnce(string? format, string expected) {
        var gauge = Chart.Create().Size(640, 360).ValueUnit("B").AddGauge("Memory", 1e9, 0, 2e9);
        var bar = Chart.Create().Size(640, 360).ValueUnit("B").AddBar("Memory", new[] { new ChartPoint(0, 1e9) });
        if (format != null) gauge.Options.ValueFormat = bar.Options.ValueFormat = ChartValueFormat.Number(format);
        Assert.Contains(expected, Texts(gauge));
        var readout = XDocument.Parse(bar.ToSvg()).Descendants().Select(element => (string?)element.Attribute("data-cfx-formatted-value")).First(value => value != null);
        Assert.Equal(expected, readout!.Replace('\u00A0', ' '));
    }

    // The caller's own axis label already reads as it should; a shortened axis format does not write the unit.
    [Theory]
    [InlineData(false, 1, "1B")]
    [InlineData(true, 1e9, "1B B")]
    public void AxisTextNamesTheUnitOnce(bool shortened, double value, string expected) {
        var chart = Chart.Create().Size(640, 360).ValueUnit("B").AddBar("Memory", new[] { new ChartPoint(0, value) });
        if (shortened) chart.Options.YAxis.ValueFormat = ChartValueFormat.Compact(); else chart.Options.YAxis.Labels.Add(new ChartAxisLabel(1, "1B"));
        var readout = XDocument.Parse(chart.ToSvg()).Descendants().Select(element => (string?)element.Attribute("data-cfx-formatted-value")).First(text => text != null);
        Assert.Equal(expected, readout!.Replace('\u00A0', ' '));
        Assert.Contains(expected, chart.ToDataTable().Rows.SelectMany(row => row.Cells).Select(cell => (cell.Text ?? string.Empty).Replace('\u00A0', ' ')));
    }

    [Fact]
    public void ATransitionFrameKeepsTheAxisLabelOfAValue() {
        var chart = NativeCartesianValueBeforeControls.Model(true, "linear", 40).ValueUnit("B");
        chart.Options.YAxis.Labels.Add(new ChartAxisLabel(40, "40B"));
        var prepared = new HtmlInteractiveChartRenderer().PrepareSection(chart).PreparedVisual;
        var frame = prepared.Scene.ValueCapture!.Frame(prepared, new[] { 30d, 40, 60 });
        Assert.Equal(new[] { "30 B", "40B", "60 B" }, XDocument.Parse(frame.ToSvg()).Descendants()
            .Select(element => (string?)element.Attribute("data-cfx-formatted-value")).Where(text => text != null).Select(text => text!.Replace('\u00A0', ' ')));
    }

    // A label the caller wrote and a format that already writes the unit keep a single copy.
    [Fact]
    public void AuthoredReadingsKeepTheirText() {
        var chart = Chart.Create().Size(640, 360).ValueUnit("ms").AddGauge("Latency", 72);
        chart.Options.ValueFormat = ChartValueFormat.Number("0' ms'");
        Assert.Contains("72 ms", Texts(chart));
    }
}
