using System.Diagnostics;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;
using Xunit.Abstractions;

namespace ChartForgeX.Tests;

/// <summary>What one chart costs a report in each form that serves every width: three native drawings, the chart as its data, and one drawing
/// the browser fits. The costs are compared with each other in the same run, so other work on the machine moves them alike.</summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class ReportWriteBudgetTests {
    private readonly ITestOutputHelper output;
    public ReportWriteBudgetTests(ITestOutputHelper output) => this.output = output;

    private static Chart Create(string kind) => kind switch {
        "line" => ChartDataFixtures.Lines(2, 96),
        "limit" => ChartDataFixtures.Lines(2, 96).AddHorizontalLine(30, "Limit"),
        "states" => States(8),
        "many-states" => States(60),
        _ => Chart.Create().Title("Share").Size(800, 300).AddDonut("Checks", ChartPoints.FromValues(60, 30, 10))
    };

    private static Chart States(int lanes) {
        var chart = Chart.Create().Title("Status").Size(800, 80 + lanes * 22).StateCategories(ChartDataFormTests.States);
        for (var lane = 0; lane < lanes; lane++) chart.AddStateTimelineLane("server-" + lane, Enumerable.Range(0, 24).Select(hour =>
            new ChartStateTimelineSegment(ChartDataFixtures.Start.AddHours(hour), ChartDataFixtures.Start.AddHours(hour + 1), (hour + lane) % 7 == 0 ? "down" : "up")));
        return chart;
    }

    private static string Widths(string kind) => new HtmlChartRenderer().RenderWidths(Create(kind), "chart");
    private static string One(string kind) => new HtmlResponsiveChartRenderer { IncludeSeriesData = false }.RenderFragment(Create(kind), 240, 1600);
    private static string Data(string kind) {
        Assert.True(new HtmlChartRenderer().TryRenderData(Create(kind), new HtmlWidthSetOptions(), "chart", out var html));
        return html;
    }

    [Theory]
    [InlineData("line")]
    [InlineData("limit")]
    [InlineData("states")]
    [InlineData("many-states")]
    public void ChartsWrittenAsDataAreUnderHalfTheirNativeDrawings(string kind) {
        int data = Data(kind).Length, widths = Widths(kind).Length;
        Assert.True(data * 2 <= widths, $"{kind}: {data} characters as data, {widths} as drawings.");
    }

    [Theory]
    [Trait("Category", "Performance")]
    [InlineData("line", true)]
    [InlineData("limit", true)]
    [InlineData("states", true)]
    [InlineData("many-states", true)]
    [InlineData("donut", false)]
    public void OneFormForEveryWidthTakesLessThanHalfTheTime(string kind, bool asData) {
        var forms = new (string Name, Func<string, string> Render)[] { ("widths", Widths), ("one drawing", One), ("data", Data) }.Take(asData ? 3 : 2).ToArray();
        foreach (var form in forms) for (var warm = 0; warm < 15; warm++) form.Render(kind);
        var times = forms.ToDictionary(form => form.Name, _ => new List<double>());
        var bytes = new Dictionary<string, long>();
        // Interleaved, so a busy moment costs every form the same.
        for (var run = 0; run < 25; run++) foreach (var form in forms) {
            var allocated = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            form.Render(kind);
            times[form.Name].Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            bytes[form.Name] = GC.GetAllocatedBytesForCurrentThread() - allocated;
        }
        double Median(string name) => times[name].OrderBy(value => value).ElementAt(12);
        foreach (var form in forms) output.WriteLine($"{kind} {form.Name}: {Median(form.Name):0.00} ms, {bytes[form.Name] / 1048576d:0.0} MiB, {form.Render(kind).Length / 1024d:0.0} KB");
        Assert.True(Median(asData ? "data" : "one drawing") <= Median("widths") / 2, $"{kind}: the single form isn't under half of the native widths.");
    }
}
