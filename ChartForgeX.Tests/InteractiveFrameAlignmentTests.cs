using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class InteractiveFrameAlignmentTests {
    [Fact]
    public void CenterIsTheDefaultAndKeepsTheExistingMarkup() {
        Assert.Equal(HtmlChartFrameAlignment.Center, new HtmlChartInteractionOptions().FrameAlignment);

        var renderer = new HtmlInteractiveChartRenderer();
        var unset = renderer.RenderPage(Chart());
        var center = renderer.RenderPage(Chart(), options => options.FrameAlignment = HtmlChartFrameAlignment.Center);
        Assert.Equal(unset, center);
        Assert.DoesNotMatch("<section[^>]*data-cfx-frame-align", unset);
    }

    [Theory]
    [InlineData(HtmlChartFrameAlignment.Start, "start")]
    [InlineData(HtmlChartFrameAlignment.End, "end")]
    public void StartAndEndAddOnlyTheRootAttribute(HtmlChartFrameAlignment alignment, string value) {
        var renderer = new HtmlInteractiveChartRenderer();
        var aligned = renderer.RenderFragment(Chart(), options => options.FrameAlignment = alignment);
        var attribute = " data-cfx-frame-align=\"" + value + "\"";
        Assert.Contains("data-cfx-toolbar=\"compact\"" + attribute, aligned, StringComparison.Ordinal);
        Assert.Equal(renderer.RenderFragment(Chart()), aligned.Replace(attribute, string.Empty));
    }

    [Fact]
    public void AlignmentRulesShipInTheSharedChartStylesheet() {
        var style = HtmlInteractiveAssetFiles.ChartStyle.Content;
        Assert.Contains("[data-cfx-frame-align=\"start\"] > .cfx-frame", style, StringComparison.Ordinal);
        Assert.Contains("[data-cfx-frame-align=\"end\"] > .cfx-frame", style, StringComparison.Ordinal);
    }

    [Fact]
    public void UndefinedAlignmentIsRejected() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlInteractiveChartRenderer()
            .RenderFragment(Chart(), options => options.FrameAlignment = (HtmlChartFrameAlignment)42));
    }

    internal static Chart Chart() => ChartForgeX.Core.Chart.Create().Size(480, 240).Title("Frame alignment")
        .AddLine("Series", new[] { new ChartPoint(0, 1), new ChartPoint(1, 3), new ChartPoint(2, 2) });
}
