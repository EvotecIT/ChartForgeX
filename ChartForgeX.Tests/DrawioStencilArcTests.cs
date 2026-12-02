using System.Globalization;
using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioStencilArcTests {
    [Fact]
    public void StencilArcsRetainDrawioRadiusCorrectionAxisScaleAndSweep() {
        const string library = """
            <shapes name="probe">
              <shape name="Span" w="100" h="50" strokewidth="inherit">
                <background><path><move x="0" y="40"/><arc rx="40" ry="25" x-axis-rotation="0" large-arc-flag="0" sweep-flag="1" x="100" y="40"/><close/></path></background>
                <foreground><fill/></foreground>
              </shape>
              <shape name="Tilt" w="100" h="50" strokewidth="inherit">
                <foreground><path><move x="25" y="55"/><arc rx="60" ry="25" x-axis-rotation="30" large-arc-flag="1" sweep-flag="0" x="80" y="60"/></path><stroke/></foreground>
              </shape>
            </shapes>
            """;
        const string xml = """
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="span" parent="1" vertex="1" style="shape=probe.span;fillColor=#257350;strokeColor=none">
                <mxGeometry x="15" y="15" width="150" height="100" as="geometry"/>
              </mxCell>
              <mxCell id="tilt" parent="1" vertex="1" style="shape=probe.tilt;fillColor=none;strokeColor=#923F36">
                <mxGeometry x="100" y="195" width="150" height="100" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var options = new DrawioRenderOptions { RequireLossless = true };
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse(library));
        var result = Assert.Single(DrawioDocument.Parse(xml).Pages).Render(options);
        var nodes = result.Artifact.ToInterchangeEnvelope().Nodes;
        var span = nodes.Single(node => node.Id == "span");
        var tilt = nodes.Single(node => node.Id == "tilt");
        var spanPath = Assert.Single(span.Topology!.SurfacePaths);
        var tiltPath = Assert.Single(tilt.Topology!.SurfacePaths);

        // Control coordinates from draw.io Desktop 32.7.4 SVG export, normalized to each cell.
        AssertPath("M 0 80 C 0 45.48 33.58 17.5 75 17.5 C 116.42 17.5 150 45.48 150 80 L 0 80",
            spanPath.PathData);
        Assert.True(spanPath.Close);
        AssertPath("M 37.5 110 C 15.12 121.2 14.41 147.85 35.77 175.39 C 57.13 202.94 95.41 224.75 129.69 228.9 " +
            "C 163.98 233.06 186.02 218.56 183.77 193.33 C 181.53 168.11 155.54 138.22 120 120",
            tiltPath.PathData);
        Assert.False(tiltPath.Close);

        var png = RasterImageDecoder.Decode(result.Artifact.ToPng());
        int x = (int)span.X!.Value + 75;
        int y = (int)span.Y!.Value;
        Assert.Equal(new byte[] { 37, 115, 80, 255 }, png.Pixels.AsSpan(((y + 40) * png.Width + x) * 4, 4).ToArray());
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, png.Pixels.AsSpan(((y + 95) * png.Width + x) * 4, 4).ToArray());
    }

    private static void AssertPath(string expected, string actual) {
        var expectedTokens = expected.Split(' ');
        var actualTokens = actual.Split(' ');
        Assert.Equal(expectedTokens.Length, actualTokens.Length);
        foreach (var (reference, observed) in expectedTokens.Zip(actualTokens)) {
            if (double.TryParse(reference, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) {
                var coordinate = double.Parse(observed, CultureInfo.InvariantCulture);
                Assert.InRange(coordinate, value - .006, value + .006);
            } else {
                Assert.Equal(reference, observed);
            }
        }
    }
}
