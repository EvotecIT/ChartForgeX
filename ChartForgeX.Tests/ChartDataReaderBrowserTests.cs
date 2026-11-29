using System.Globalization;
using System.Text;
using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;
using static ChartForgeX.Tests.ChartDataFixtures;

namespace ChartForgeX.Tests;

/// <summary>The reader gives a browser the rows and texts the C# table gives a host, from the block alone.</summary>
public sealed class ChartDataReaderBrowserTests {
    private static IEnumerable<(string Name, Chart Chart)> Charts() {
        foreach (var family in ExampleRecipes.ChartFamilies) yield return (family.Key.ToString(), (Chart)family.Value.Create());
        yield return ("ten-series", Lines(10, 1000));
        yield return ("timeline", Timeline(4, 240));
        yield return ("incidents", Incidents());
        yield return ("autumn", Lines(2, 40, start: new DateTime(2026, 10, 24, 22, 0, 0, DateTimeKind.Utc)));
        yield return ("spring", Lines(1, 40, start: new DateTime(2026, 3, 28, 22, 0, 0, DateTimeKind.Utc)));
        yield return ("new-york", Lines(1, 60, zone: TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), start: new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc)));
        yield return ("kolkata", Lines(1, 5, zone: TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"), minutes: .5));
        yield return ("milliseconds", Lines(1, 9, minutes: .0000125));
        foreach (var culture in new[] { "pl-PL", "de-DE", "en-US", "fr-FR", "ar-SA" }) {
            var info = CultureInfo.GetCultureInfo(culture);
            var chart = Lines(2, 50, value => ((value - 5) * 12345.678).ToString("#,0.00", info) + " zł");
            chart.Options.XAxis.Culture = info;
            chart.Options.ValueFormat = ChartValueFormat.Number("N1", info);
            yield return (culture, chart);
        }
        var x = Enumerable.Range(0, 8).Select(index => Start.AddMinutes(index * 7).ToOADate()).ToArray();
        var gaps = Chart.Create().AddLine("Gap", ChartPoints.FromXY(x, new double?[] { null, 1, null, null, 3, 4, 1e-12, null }))
            .AddLine("Break", new[] { new ChartPoint(x[0], 1), new ChartPoint(x[3], 2, breakBefore: true), new ChartPoint(x[6], 1e21), new ChartPoint(x[6], -0.04) });
        gaps.Options.XAxis.TimeScale();
        yield return ("gaps", gaps);
        var breaks = Chart.Create().AddLine("Breaks", Enumerable.Range(0, 50).Select(index => new ChartPoint(index * 2, index, index % 3 == 2)))
            .AddLine("Other times", Enumerable.Range(0, 50).Select(index => new ChartPoint(index * 2 + 1, index)));
        yield return ("packed-breaks", breaks);
        var sparse = Chart.Create()
            .AddLine("Break spanning the window", new[] { new ChartPoint(Start, 4), new ChartPoint(Start.AddHours(10), 5, breakBefore: true) })
            .AddLine("Other times", Enumerable.Range(1, 9).Select(index => new ChartPoint(Start.AddHours(index), index)));
        sparse.Options.XAxis.TimeScale();
        yield return ("sliced-breaks", sparse);
        var unavailable = Chart.Create().AddLine("Unavailable", ChartPoints.FromXY(new[] { 2d, 4 }, new double?[] { null, null }))
            .AddLine("Observed", new[] { new ChartPoint(1, 3), new ChartPoint(2, 4), new ChartPoint(3, 5) });
        yield return ("unavailable", unavailable);
        var rounding = Chart.Create().AddLine("Half", Enumerable.Range(0, 60).Select(index => new ChartPoint(index / 3d, (index - 30) * .05)));
        rounding.Options.ValueFormat = ChartValueFormat.Number("0.0");
        yield return ("rounding", rounding);
        var mixedPrecision = Chart.Create().AddLine("Wide range", new[] { new ChartPoint(1, 1e10), new ChartPoint(2, 1e-9) });
        yield return ("mixed-precision", mixedPrecision);
        yield return ("empty", Chart.Create().AddLine("None", Array.Empty<ChartPoint>()));
    }

    [Fact]
    [Trait("Category", "Browser")]
    public async Task EveryTextValueGapAndPeriodMatchesTheTable() {
        if (!InteractiveChartBrowser.Enabled) return;
        var charts = Charts().ToArray();
        var body = new StringBuilder();
        int? Limit(string name) => name == "sliced-breaks" ? 5 : null;
        foreach (var (name, chart) in charts) body.Append("<section id=\"c-" + name + "\">").Append(ChartDataBlockTests.Render(chart, maxRows: Limit(name))).Append("</section>");
        await using var session = await InteractiveChartBrowser.OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + body
            + HtmlChartDataAssets.InlineMarkup(hover: false) + "</body></html>", 900, 700);
        Assert.Null(await session.Page.EvaluateAsync<string?>("() => CfxEnhance.data(document.body) && CfxEnhance.data(document.body.appendChild(document.createElement('p')))"));
        foreach (var (name, chart) in charts) {
            var actual = await session.Page.EvaluateAsync<string>("""
                name => { const d = CfxEnhance.data(document.getElementById('c-' + name));
                  return JSON.stringify([d.kind, d.name, d.total, d.omitted, d.zone, d.categoryTitle, d.unsupported.map(u => [u.key, u.name, u.kind]),
                    d.series.map(s => [s.key, s.name, s.kind, s.axis, s.points]),
                    d.rows().map(r => [r.instant == null ? r.x : Math.round(r.instant * 10), r.text, r.cells.map(c => c === undefined ? 'none' : c && [c.value, c.text])]),
                    d.periods().map(p => [p.laneKey, p.lane, p.groupKey, p.group, p.stateKey, p.stateText, p.quiet, Math.round(p.start * 10), p.startText, p.end == null ? null : Math.round(p.end * 10), p.endText, p.open, p.duration == null ? null : Math.round(p.duration * 10), p.durationText, p.label, p.detail, p.href])]); }
                """, name);
            var table = chart.ToDataTable(Limit(name));
            object? Number(double value) => Math.Abs(value) < 1e15 && value == Math.Floor(value) ? (long)value : value;
            long Tenths(DateTime instant) => (instant.Ticks - DateTime.UnixEpoch.Ticks) / 1000;
            var expected = JsonSerializer.Serialize(new object?[] { table.Kind.ToString().ToLowerInvariant(), table.Name, table.TotalCount, table.OmittedCount, table.TimeZoneLabel, table.CategoryTitle,
                table.Unsupported.Select(series => new[] { series.Key, series.Name, series.Kind.ToString() }),
                table.Columns.Select(column => new object[] { column.Key, column.Name, column.Kind.ToString(), column.AxisTitle, column.PointCount }),
                table.Rows.Select(row => new object?[] { row.Instant.HasValue ? Tenths(row.Instant.Value) : Number(row.X), row.Text, row.Cells.Select(cell => cell.Kind switch {
                    ChartDataCellKind.None => "none", ChartDataCellKind.Gap => null, _ => (object?)new[] { Number(cell.Value!.Value), cell.Text } }) }),
                table.Periods.Select(period => new object?[] { period.LaneKey, period.Lane, period.GroupKey, period.Group, period.State.Key, period.State.Text, period.State.IsQuiet, Tenths(period.Start), period.StartText,
                    period.End.HasValue ? Tenths(period.End.Value) : null, period.EndText, period.IsOpen, period.Duration?.Ticks / 1000, period.DurationText, period.Label, period.Detail, period.Href }) });
            AssertSame(name, JsonDocument.Parse(expected).RootElement, JsonDocument.Parse(actual).RootElement);
        }
    }

    // Numbers compare as doubles: both sides write the same value, not necessarily the same digits.
    private static void AssertSame(string path, JsonElement expected, JsonElement actual) {
        Assert.True(expected.ValueKind == actual.ValueKind, path + ": " + expected + " / " + actual);
        if (expected.ValueKind == JsonValueKind.Array) {
            Assert.True(expected.GetArrayLength() == actual.GetArrayLength(), path + " has " + actual.GetArrayLength() + " entries instead of " + expected.GetArrayLength());
            for (var index = 0; index < expected.GetArrayLength(); index++) AssertSame(path + "/" + index, expected[index], actual[index]);
        } else if (expected.ValueKind == JsonValueKind.Number) Assert.True(expected.GetDouble() == actual.GetDouble(), path + ": " + expected + " / " + actual);
        else Assert.True(expected.ToString() == actual.ToString(), path + ": " + expected + " / " + actual);
    }

    [Fact]
    [Trait("Category", "Browser")]
    public async Task HostileTextIsReadAsTextAndNothingRuns() {
        if (!InteractiveChartBrowser.Enabled) return;
        const string hostile = "</script><script>window.pwned=1</script><img src=x onerror=\"window.pwned=2\">\u2028'\"&amp;";
        var chart = Chart.Create().Title(hostile).AddLine(hostile, new[] { new ChartPoint(1, 1), new ChartPoint(2, 2) });
        chart.Options.YAxis.LabelFormatter = value => hostile + value;
        chart.Options.XAxis.Labels.Add(new ChartAxisLabel(1, hostile));
        await using var session = await InteractiveChartBrowser.OpenAsync("<!doctype html><html><head><meta charset=\"utf-8\"></head><body>" + ChartDataBlockTests.Render(chart) + HtmlChartDataAssets.InlineMarkup() + "</body></html>", 900, 700);
        var page = session.Page;
        Assert.Equal(new[] { hostile, hostile, hostile, hostile + "1" }, await page.EvaluateAsync<string[]>("() => { const d = CfxEnhance.data(document.querySelector('.chartforgex-widths')), r = d.rows()[0]; return [d.name, d.series[0].name, r.text, r.cells[0].text]; }"));
        await page.Locator(".cfx-h-stop").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        Assert.Contains(hostile + "1", await page.Locator("#cfx-e-tip").TextContentAsync(), StringComparison.Ordinal);
        Assert.Equal(hostile, await page.Locator(".cfx-h-stop").GetAttributeAsync("aria-label"));
        Assert.Equal(0, await page.Locator("#cfx-e-tip img, #cfx-e-tip script").CountAsync());
        Assert.False(await page.EvaluateAsync<bool>("() => 'pwned' in window"));
    }
}
