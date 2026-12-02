using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioStencilTests {
    private const string StencilXml = """
        <shape name="Release Box" w="100" h="50" aspect="fixed" strokewidth="inherit">
          <background>
            <path>
              <move x="0" y="0"/><line x="100" y="0"/><line x="100" y="50"/>
              <line x="0" y="50"/><close/>
            </path>
          </background>
          <foreground>
            <fillstroke/>
            <fillcolor color="#2144A8"/>
            <ellipse x="40" y="20" w="20" h="10"/><fill/>
          </foreground>
        </shape>
        """;

    [Fact]
    public void InlineAndRegisteredStencilsProduceTheSameNativeVectorSurface() {
        var page = ParsePage(Inline(StencilXml), "mxgraph.example.release_box");
        var options = new DrawioRenderOptions { RequireLossless = true };
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse("<shapes name='mxgraph.other'>" + StencilXml + "</shapes>"));
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse("<shapes name='mxgraph.example'>" + StencilXml + "</shapes>"));
        var result = page.Render(options);
        Assert.Empty(result.Diagnostics);

        var artifact = result.Artifact;
        var svg = XDocument.Parse(artifact.ToSvg());
        var paths = svg.Descendants().Where(element =>
            element.Name.LocalName == "path" && (string?)element.Attribute("data-cfx-role") == "topology-node-surface").ToArray();
        Assert.Equal(4, paths.Length);
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "image");
        Assert.Contains("topology-node-surface", artifact.ToHtmlPage(), StringComparison.Ordinal);

        var envelope = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson());
        var inline = envelope.Nodes.Single(node => node.Id == "inline");
        var named = envelope.Nodes.Single(node => node.Id == "named");
        Assert.Equal(inline.Topology!.SurfacePaths.Select(path => path.PathData), named.Topology!.SurfacePaths.Select(path => path.PathData));
        Assert.Equal(2, inline.Topology.SurfacePaths.Count);
        Assert.Equal(envelope.Nodes[0].Topology!.SurfacePaths.Select(path => path.PathData),
            envelope.ToTopologyChart().Nodes[0].SurfacePaths.Select(path => path.PathData));

        var png = RasterImageDecoder.Decode(artifact.ToPng());
        AssertPixel(inline, 30, 10, new byte[] { 255, 255, 255, 255 });
        AssertPixel(inline, 30, 35, new byte[] { 225, 125, 35, 255 });
        AssertPixel(inline, 50, 50, new byte[] { 33, 68, 168, 255 });
        AssertPixel(named, 50, 50, new byte[] { 33, 68, 168, 255 });

        void AssertPixel(VisualArtifactInterchangeNode node, int x, int y, byte[] expected) {
            var pixel = ((int)node.Y!.Value + y) * png.Width + (int)node.X!.Value + x;
            Assert.Equal(expected, png.Pixels.AsSpan(pixel * 4, 4).ToArray());
        }
    }

    [Fact]
    public void UnsupportedInstructionsKeepSupportedPaintWithCellDiagnosticsAndFallback() {
        var mixed = StencilXml.Replace("</foreground>", "<image src='https://invalid.example/icon.png' x='0' y='0' w='10' h='10'/></foreground>",
            StringComparison.Ordinal);
        var page = ParsePage(Inline(mixed), "stencil(!!!)");
        var result = page.Render();
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.CellId == "inline" && diagnostic.Code == "UnsupportedStencilInstruction");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.CellId == "named" && diagnostic.Code == "InvalidStencil");
        var prepared = result.Artifact.ToInterchangeEnvelope();
        Assert.Equal(2, prepared.Nodes.Single(node => node.Id == "inline").Topology!.SurfacePaths.Count);
        Assert.Empty(prepared.Nodes.Single(node => node.Id == "named").Topology!.SurfacePaths);
        Assert.DoesNotContain("invalid.example", result.Artifact.ToSvg(), StringComparison.Ordinal);
        Assert.Throws<DrawioFidelityException>(() => page.Render(new DrawioRenderOptions { RequireLossless = true }));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(0, false)]
    public void StrictStackingChecksStencilInkThatExtendsOutsideItsCell(int groupX, bool overlapsInk) {
        const string offsetStencil = """
            <shape name="Offset" w="10" h="10">
              <foreground><rect x="20" y="0" w="10" h="10"/><fill/></foreground>
            </shape>
            """;
        var page = Assert.Single(DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="stencil" parent="1" vertex="1" style="shape=probe.offset;fillColor=#FF0000">
                <mxGeometry width="10" height="10" as="geometry"/>
              </mxCell>
              <mxCell id="later" parent="1" vertex="1" style="group;fillColor=#0000FF;strokeColor=none">
                <mxGeometry x="{groupX}" width="10" height="10" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);
        var options = new DrawioRenderOptions { RequireLossless = true };
        options.StencilLibraries.Add(DrawioStencilLibrary.Parse(offsetStencil, "probe"));

        if (overlapsInk) {
            var failure = Assert.Throws<DrawioFidelityException>(() => page.Render(options));
            Assert.Contains(failure.Diagnostics, diagnostic => diagnostic.Code == "StackingApproximated" && diagnostic.CellId == "later");
        } else {
            Assert.Empty(page.Render(options).Diagnostics);
        }
    }

    private static DrawioPage ParsePage(string firstShape, string secondShape) =>
        Assert.Single(DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="inline" parent="1" vertex="1" style="shape={firstShape};fillColor=#E17D23;strokeColor=#101010">
                <mxGeometry x="20" y="20" width="100" height="100" as="geometry"/>
              </mxCell>
              <mxCell id="named" parent="1" vertex="1" style="shape={secondShape};fillColor=#E17D23;strokeColor=#101010">
                <mxGeometry x="150" y="20" width="100" height="100" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);

    private static string Inline(string stencil) {
        using var buffer = new MemoryStream();
        using (var deflate = new DeflateStream(buffer, CompressionLevel.Optimal, leaveOpen: true)) {
            var encoded = Encoding.UTF8.GetBytes(Uri.EscapeDataString(stencil));
            deflate.Write(encoded, 0, encoded.Length);
        }
        return "stencil(" + Convert.ToBase64String(buffer.ToArray()) + ")";
    }
}
