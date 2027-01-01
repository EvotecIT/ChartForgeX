using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class SonificationTests {
    private const string Button = " data-cfx-sonify=\"";
    private const string Bundle = "data-cfx-feature=\"sonification\"";

    private static string Page(Chart chart, bool enabled = true) => chart.ToInteractiveHtml(options => {
        if (enabled) options.Interaction.Enable(ChartInteractionFeatures.Sonification);
    });

    public static TheoryData<string, bool> Families => new() {
        { "line", true }, { "stepline", true }, { "area", true }, { "steparea", true }, { "stackedarea", true }, { "scatter", true }, { "bar", true }, { "horizontalbar", true },
        { "mixed", true }, { "both value axes", true }, { "both horizontal value axes", true }, { "pie", false }, { "candlestick", false }, { "bubble", false }, { "radar", false }, { "bar and range", false }, { "additional axis", false }
    };

    [Theory]
    [MemberData(nameof(Families))]
    public void OnlyChartsThatReadAsOneValuePerPositionGetTheButton(string family, bool supported) {
        var points = ChartPoints.FromValues(4, 9, 6);
        var chart = new Chart().XLabels("Mon", "Tue", "Wed");
        switch (family) {
            case "line": chart.Line("A", points); break;
            case "stepline": chart.StepLine("A", points); break;
            case "area": chart.Area("A", points); break;
            case "steparea": chart.StepArea("A", points); break;
            case "stackedarea": chart.StackedArea("A", points).StackedArea("B", points); break;
            case "scatter": chart.Scatter("A", points); break;
            case "bar": chart.Bar("A", points); break;
            case "horizontalbar": chart.HorizontalBar("A", points); break;
            case "mixed": chart.Bar("A", points).Line("B", points); break;
            case "both value axes": chart.Line("A", points).Line("B", points); chart.Series[1].SecondaryAxis(); break;
            case "both horizontal value axes": chart.HorizontalBar("A", points).HorizontalBar("B", points); chart.Series[1].SecondaryAxis(); break;
            case "pie": chart.Pie("A", points); break;
            case "candlestick": chart.Candlestick("A", new[] { new ChartCandlestick(1, 2, 5, 1, 4) }); break;
            case "bubble": chart.Bubble("A", new[] { new ChartBubble(1, 2, 3) }); break;
            case "radar": chart.Radar("A", points); break;
            case "bar and range": chart.Bar("A", points).RangeBand("B", new[] { new ChartRangeBand(1, 1, 2), new ChartRangeBand(2, 2, 3) }); break;
            case "additional axis":
                chart.Line("A", points).Line("B", points);
                chart.Series[1].ValueAxis(chart.ValueAxis(ChartAxisPlacement.End, "Extra"));
                break;
        }
        var page = Page(chart);
        Assert.Equal(supported, page.Contains(Button));
        Assert.Equal(supported, page.Contains(Bundle));
    }

    [Fact]
    public void PagesWithoutTheFeatureAndStaticExportsCarryNothingOfIt() {
        var chart = new Chart().Line("Requests", ChartPoints.FromValues(2, 7, 4));
        var plain = Page(chart, enabled: false);
        Assert.DoesNotContain(Button, plain);
        Assert.DoesNotContain(Bundle, plain);
        Assert.DoesNotContain("Listen to chart", plain);
        Assert.False(ChartInteractionFeatures.ReportReview.HasFlag(ChartInteractionFeatures.Sonification));
        Assert.DoesNotContain("sonify", chart.ToSvg());
    }

    [Theory]
    [InlineData("Primary")]
    [InlineData("Secondary")]
    public void HidingAllSeriesOfOneValueAxisKeepsTheButtonForTheOther(string hidden) {
        var chart = new Chart().Series(new ChartSeries(new ChartSeriesId("Primary"), "Requests", ChartSeriesKind.Line, ChartPoints.FromValues(2, 7, 4)))
            .Series(new ChartSeries(new ChartSeriesId("Secondary"), "Rate", ChartSeriesKind.Line, ChartPoints.FromValues(200, 400, 300)).SecondaryAxis());
        var section = new HtmlInteractiveChartRenderer().PrepareVisibilitySection(chart,
            new ChartVisibilityView(new[] { new ChartSeriesId(hidden) }, ChartVisibilityLabelLayering.PreserveOverlay, ChartVisibilityLayout.Reflow),
            configure: options => options.Interaction.Enable(ChartInteractionFeatures.Sonification));
        Assert.Contains(Button, section.Html);
    }

    [Fact]
    public void TranslatedTextTravelsOnTheButton() {
        var page = new Chart().Line("Żądania", ChartPoints.FromValues(2, 7, 4)).ToInteractiveHtml(options => {
            options.Interaction.Enable(ChartInteractionFeatures.Sonification);
            options.Localization[HtmlChartText.SonificationListen] = "Posłuchaj wykresu";
            options.Localization[HtmlChartText.SonificationFinished] = "Koniec";
        });
        Assert.Contains("aria-label=\"Posłuchaj wykresu\"", page);
        Assert.Contains("SonificationFinished&quot;:&quot;Koniec", page);
    }

    [Fact]
    public void DashboardShipsTheFeatureOnceWhenOneOfItsChartsCanPlay() {
        var line = new Chart().Line("A", ChartPoints.FromValues(2, 7, 4));
        var pie = new Chart().Pie("B", ChartPoints.FromValues(3, 7));
        string Dashboard(params Chart[] charts) => charts.ToInteractiveHtmlDashboard(options => options.Interaction.Enable(ChartInteractionFeatures.Sonification));
        var mixed = Dashboard(line, pie, line);
        Assert.Equal(2, mixed.Split(new[] { Button }, StringSplitOptions.None).Length - 1);
        Assert.Equal(1, mixed.Split(new[] { Bundle }, StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain(Bundle, Dashboard(pie));
    }
}
