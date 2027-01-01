using System.Globalization;
using System.Linq;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void DenseFinancialAndTotalLabelsAvoidCollisions() {
        string CloseFormatter(double value) => "Close " + value.ToString("0", CultureInfo.InvariantCulture);
        var candles = Enumerable.Range(1, 16)
            .Select(value => new ChartCandlestick(value, 40 + value * 0.2, 50 + value * 0.2, 35 + value * 0.2, 45 + value * 0.2))
            .ToArray();

        var candlestick = new Chart()
            .Size(300, 220)
            .DataLabels()
            .FormatValuesBy(CloseFormatter)
            .Candlestick("Windows", candles);
        AssertUsefulSubset(candlestick.ToSvg(), candles.Length, "Dense candlestick labels should avoid collisions.");
        Assert(candlestick.ToPng().Length > 64, "PNG candlestick label collision avoidance should render valid output.");

        var ohlc = new Chart()
            .Size(300, 220)
            .DataLabels()
            .FormatValuesBy(CloseFormatter)
            .Ohlc("Windows", candles);
        AssertUsefulSubset(ohlc.ToSvg(), candles.Length, "Dense OHLC labels should avoid collisions.");
        Assert(ohlc.ToPng().Length > 64, "PNG OHLC label collision avoidance should render valid output.");

        var deltas = Enumerable.Range(1, 16)
            .Select(value => new ChartPoint(value, value % 3 == 0 ? -3 : 5))
            .ToArray();
        var waterfall = new Chart()
            .Size(300, 220)
            .DataLabels()
            .FormatValuesBy(value => "Delta " + value.ToString("0", CultureInfo.InvariantCulture))
            .Waterfall("Delta", deltas);
        AssertUsefulSubset(waterfall.ToSvg(), deltas.Length + 1, "Dense waterfall labels should avoid collisions.");
        Assert(waterfall.ToPng().Length > 64, "PNG waterfall label collision avoidance should render valid output.");

        var stacked = new Chart()
            .Size(300, 220)
            .Bars(b => b.Stacked().ShowTotals())
            .FormatValuesBy(value => "Total " + value.ToString("0", CultureInfo.InvariantCulture))
            .Bar("Passed", Points(10, 12, 11, 13, 12, 11, 10, 12, 11, 13, 12, 11, 10, 12, 11, 13))
            .Bar("Warnings", Points(2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3));
        AssertUsefulStackTotalSubset(stacked.ToSvg(), 16, "Dense stacked total labels should avoid collisions.");
        Assert(stacked.ToPng().Length > 64, "PNG stacked total label collision avoidance should render valid output.");

        var horizontalStacked = new Chart()
            .Size(300, 220)
            .Bars(b => b.Stacked().ShowTotals())
            .FormatValuesBy(value => "Total " + value.ToString("0", CultureInfo.InvariantCulture))
            .HorizontalBar("Passed", Points(10, 12, 11, 13, 12, 11, 10, 12, 11, 13, 12, 11, 10, 12, 11, 13))
            .HorizontalBar("Warnings", Points(2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3));
        AssertUsefulStackTotalSubset(horizontalStacked.ToSvg(), 16, "Dense horizontal stack total labels should avoid collisions.");
        Assert(horizontalStacked.ToPng().Length > 64, "PNG horizontal stack total label collision avoidance should render valid output.");
    }

    private static void AssertUsefulStackTotalSubset(string svg, int itemCount, string message) {
        var labelCount = System.Xml.Linq.XDocument.Parse(svg).Descendants().Count(e => (string?)e.Attribute("data-cfx-role") == "stack-total-label" && !e.AncestorsAndSelf().Any(a => (string?)a.Attribute("display") == "none"));
        Assert(labelCount > 0 && labelCount <= itemCount, message);
        Assert(Rendering.ChartLabelScene.Inspect(svg, Typography.FontSpec.SystemSans()).LabelLabel == 0, message);
    }
}
