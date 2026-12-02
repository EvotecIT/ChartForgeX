using ChartForgeX.Rendering;
using ChartForgeX.SvgRaster;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class SvgRasterPaintBudgetTests {
    [Fact]
    public void SharedCanvasChargesVisibleContourSamplesFromEachPaintLayer() {
        const int size = 8;
        const int maximumWorkSamples = 400;
        const string backdrop = """<rect x="-4" y="-1" width="12" height="10" fill="#204060"/>""";
        const string overlay = """<rect x="2" y="2" width="4" height="4" fill="#C08040"/>""";
        const string start = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8">""";
        var source = start + backdrop + overlay + "</svg>";

        var oneLayer = SvgRasterParser.ParseDocument(start + backdrop + "</svg>");
        oneLayer.Resources = Resources();
        Assert.True(SvgRasterRenderer.TryRenderDocument(oneLayer, null, size, size, out var backdropPixels));
        Assert.Equal(new byte[] { 32, 64, 96, 255 }, backdropPixels.AsSpan(0, 4).ToArray());

        var twoLayers = SvgRasterParser.ParseDocument(source);
        twoLayers.Resources = Resources();
        var limit = Assert.Throws<VisualResourceLimitException>(() =>
            SvgRasterRenderer.TryRenderDocument(twoLayers, null, size, size, out _));
        Assert.Equal("NativeRasterResourceWorkSamples", limit.Limit);
        Assert.Equal(maximumWorkSamples, limit.Maximum);
        Assert.True(limit.Observed > limit.Maximum);

        Assert.True(SvgRasterRenderer.TryRenderDocument(source, null, size, size, out var unbounded));
        Assert.Equal(new byte[] { 192, 128, 64, 255 }, unbounded.AsSpan((3 * size + 3) * 4, 4).ToArray());

        static SvgRasterResourceContext Resources() =>
            new(new SvgRasterFilterContext(new SvgRasterFilterOptions(maximumWorkSamples: maximumWorkSamples)));
    }
}
