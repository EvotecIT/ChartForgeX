using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class InteractiveFrameAlignmentTests {
    [Fact]
    public void DefaultCenterEmitsNoAlignmentStylesOrAttribute() {
        Assert.Equal(HtmlChartFrameAlignment.Center, new HtmlChartInteractionOptions().FrameAlignment);

        var renderer = new HtmlInteractiveChartRenderer();
        var unset = renderer.RenderPage(Chart());
        var center = renderer.RenderPage(Chart(), options => options.FrameAlignment = HtmlChartFrameAlignment.Center);
        Assert.Equal(unset, center);
        Assert.DoesNotContain("data-cfx-frame-align", unset, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-frame-align", HtmlInteractiveChartRenderer.StyleSheet, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cfx-frame-align", renderer.RenderFragment(Chart()), StringComparison.Ordinal);

        var shared = renderer.RenderPage(Chart(), options => options.ExternalAssets = new HtmlAssetReferences("assets/"));
        Assert.Contains(HtmlInteractiveAssetFiles.ChartStyle.FileName, shared, StringComparison.Ordinal);
        Assert.DoesNotContain("cfx-frame-alignment", shared, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HtmlChartFrameAlignment.Start, "start")]
    [InlineData(HtmlChartFrameAlignment.End, "end")]
    public void StartAndEndAddOnlyTheRootAttribute(HtmlChartFrameAlignment alignment, string value) {
        var renderer = new HtmlInteractiveChartRenderer();
        var aligned = renderer.RenderFragmentWithoutAssets(Chart(), options => options.FrameAlignment = alignment);
        var attribute = " data-cfx-frame-align=\"" + value + "\"";
        Assert.Contains("data-cfx-toolbar=\"compact\"" + attribute, aligned, StringComparison.Ordinal);
        Assert.Equal(renderer.RenderFragmentWithoutAssets(Chart()), aligned.Replace(attribute, string.Empty));
    }

    [Fact]
    public void UndefinedAlignmentIsRejected() {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HtmlInteractiveChartRenderer()
            .RenderFragment(Chart(), options => options.FrameAlignment = (HtmlChartFrameAlignment)42));
    }

    internal static Chart Chart() => ChartForgeX.Core.Chart.Create().Size(480, 240).Title("Frame alignment")
        .AddLine("Series", new[] { new ChartPoint(0, 1), new ChartPoint(1, 3), new ChartPoint(2, 2) });
}
