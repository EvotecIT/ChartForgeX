using System.Text.Json;
using System.Xml.Linq;
using ChartForgeX.Core;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ChartStackPositionTests {
    public static TheoryData<string, ChartSeriesKind> Samples() {
        var data = new TheoryData<string, ChartSeriesKind>();
        foreach (var sample in Fixture().EnumerateArray())
            foreach (var kind in new[] { ChartSeriesKind.Bar, ChartSeriesKind.HorizontalBar }) data.Add(sample.GetProperty("name").GetString()!, kind);
        return data;
    }

    // tests/chart-runtime/standalone-windows.test.js restacks the same charts from the positions written here.
    [Theory]
    [MemberData(nameof(Samples))]
    public void SvgNamesTheStackPositionsThatRawCoordinatesCannotTellApart(string name, ChartSeriesKind kind) {
        var sample = Fixture().EnumerateArray().Single(item => item.GetProperty("name").GetString() == name);
        var chart = new Chart().Size(800, 440).Bars(b => b.Stacked());
        foreach (var series in sample.GetProperty("series").EnumerateArray())
            chart.Series(new ChartSeries("S" + chart.Series.Count, kind, series.EnumerateArray().Select(point => new ChartPoint(point[0].GetDouble(), point[1].GetDouble()))));

        var marks = XDocument.Parse(chart.ToSvg()).Descendants().Where(node => node.Attribute("data-cfx-stack-end") != null)
            .ToDictionary(node => (Series: (int)node.Attribute("data-cfx-series")!, Point: (int)node.Attribute("data-cfx-source-point")!), node => (string?)node.Attribute("data-cfx-stack-position"));

        var expected = sample.GetProperty("positions").EnumerateArray().SelectMany((row, series) => row.EnumerateArray().Select((position, point) => ((series, point), position.GetString()))).ToArray();
        Assert.Equal(expected.Length, marks.Count);
        foreach (var (key, position) in expected) Assert.Equal(position, marks[key]);
    }

    private static JsonElement Fixture() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(TestRepository.Root, "tests", "chart-runtime", "fixtures", "stack-positions.json"))).RootElement;
}
