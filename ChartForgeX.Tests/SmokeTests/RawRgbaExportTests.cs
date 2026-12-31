using System.Linq;
using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Topology;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void RawRgbaRenderingAvoidsEncodedRoundTrips() {
        var chart = SampleChart();
        AssertRgbaParity(chart.ToRgbaImage(), chart.ToPng(), "Chart");

        var chartGrid = new ChartGrid()
            .PanelSize(180, 120)
            .Add(new Chart().Size(180, 120).Line("Values", Points(1, 2, 3)));
        AssertRgbaParity(chartGrid.ToRgbaImage(), chartGrid.ToPng(), "ChartGrid");

        var metric = new MetricCard().Size(180, 100).Metric("CPU", "42%");
        AssertRgbaParity(metric.ToRgbaImage(), metric.ToPng(), "IVisualBlock");

        var visualGrid = Visual.MetricStrip("Endpoint", new[] { metric });
        AssertRgbaParity(visualGrid.ToRgbaImage(), visualGrid.ToPng(), "VisualGrid");

        var canvas = new VisualCanvas(240, 120)
            .BackdropStyle(VisualCanvasBackdropStyle.Transparent)
            .Text(20, 32, 200, "Direct RGBA", 20, ChartColor.FromHex("#60A5FA"));
        AssertRgbaParity(canvas.ToRgbaImage(), canvas.ToPng(), "VisualCanvas");

        var topology = CreateSampleTopologyChart();
        var topologyOptions = new TopologyRenderOptions { IncludeLegend = false };
        AssertRgbaParity(topology.ToRgbaImage(topologyOptions), topology.ToPng(topologyOptions), "TopologyChart");
    }

    private static void AssertRgbaParity(RgbaImage direct, byte[] png, string surface) {
        var decoded = RasterImageDecoder.Decode(png);
        Assert(direct.Width == decoded.Width && direct.Height == decoded.Height, surface + " direct RGBA dimensions should match PNG rendering.");
        Assert(direct.Pixels.Length == checked(direct.Width * direct.Height * 4), surface + " direct RGBA output should expose a complete pixel buffer.");
        Assert(direct.Pixels.SequenceEqual(decoded.Pixels), surface + " direct RGBA pixels should match lossless PNG rendering.");
    }
}
